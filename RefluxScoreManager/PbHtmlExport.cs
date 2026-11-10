using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Reflux.ScoreManager
{
    /// <summary>
    /// Writes one player's personal best updates (the 自己ベスト更新 tab) as a static site: index.html + pb.css + pb.js (embedded
    /// resources, PbHtml\) + data.js (the updates; a script, not JSON, so the page also works from file://) + images\ (the result
    /// screenshots of those updates only, JPEG). Images are written only when missing (an existing one is kept), and the ones no longer
    /// referenced are deleted, so a daily export into a git work tree commits only the difference. They are all written again when the
    /// image settings (rival name masking, quality) changed, as recorded in pb-export.json. Nothing has the export time, so the files
    /// stay the same when there was no new update (a commit of the folder is then empty).
    /// Used from the tab's button and from the command line (RefluxScoreManager.exe --export-pb, see CommandLine).
    /// </summary>
    public static class PbHtmlExport
    {
        public sealed record Result(int Updates, int Images, int ImagesWritten, int ImagesDeleted, int ImagesMissing, string IndexPath);

        const int JpegQuality = 90;
        const string ImageDir = "images";
        const string ManifestFile = "pb-export.json";
        /// <summary>Only files of this form are deleted from images\ (anything else put there is left alone)</summary>
        static readonly Regex ImageName = new(@"^\d{8}T\d{6}Z_\d+_[A-Z]{3}\.jpg$", RegexOptions.IgnoreCase);
        static readonly JsonSerializerOptions Json = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        };

        record Manifest(int Version, bool MaskRivalNames, int JpegQuality);

        /// <summary>
        /// Exports the updates of a player. The database is read before the first await (call it on the thread that owns the database);
        /// images are fetched from the local cache or the core (ScreenshotStore.Client) and converted on the thread pool.
        /// </summary>
        public static async Task<Result> RunAsync(ScoreDatabase db, string playerId, ClientSettings settings, string outDir,
            bool refreshImages, Action<string> log)
        {
            PbUpdates.DanAboveAssist = settings.PbDanAboveAssist;
            var baselines = db.GetBaselines();
            var updates = PbUpdates.Compute(db.GetPlays(playerId, null, null, null, null, null), baselines)
                .OrderByDescending(u => u.Play.Time).ToList();
            var lastPlay = db.GetPlays(playerId, null, null, null, null, null).FirstOrDefault()?.Time;

            Directory.CreateDirectory(outDir);
            var imageDir = Path.Combine(outDir, ImageDir);
            Directory.CreateDirectory(imageDir);

            /* Image settings changed since the last export: write every image again */
            var manifest = new Manifest(1, settings.PbHtmlMaskRivalNames, JpegQuality);
            var manifestPath = Path.Combine(outDir, ManifestFile);
            try
            {
                if (File.Exists(manifestPath) && JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifestPath)) != manifest)
                {
                    log("画像の設定が前回と違うため、画像をすべて書き直します");
                    refreshImages = true;
                }
            }
            catch (JsonException) { refreshImages = true; }

            /* Images: kept when already there, else made from the screenshot (local cache or the core) */
            var images = new Dictionary<PbUpdate, string>();
            var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int written = 0, missing = 0;
            bool coreFailed = false;
            foreach (var u in updates)
            {
                var name = ScreenshotStore.KeyOf(u.Play) + ".jpg";
                var dest = Path.Combine(imageDir, name);
                bool exists = File.Exists(dest);
                if (exists && !refreshImages)
                {
                    images[u] = name;
                    referenced.Add(name);
                    continue;
                }
                if (!ScreenshotStore.Has(u.Play) && !exists) { continue; }
                string src = null;
                try
                {
                    src = coreFailed ? ScreenshotStore.LocalPathOf(u.Play) : await ScreenshotStore.GetFileAsync(u.Play);
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
                {
                    log($"コアから画像を取れませんでした（以降は手元の画像だけ使います）: {e.Message}");
                    coreFailed = true;
                }
                if (src == null)
                {
                    /* Kept as it was when it can't be made again */
                    if (exists) { images[u] = name; referenced.Add(name); }
                    else { missing++; }
                    continue;
                }
                var mask = settings.PbHtmlMaskRivalNames;
                await Task.Run(() => WriteImage(src, dest, mask));
                images[u] = name;
                referenced.Add(name);
                written++;
            }

            int deleted = 0;
            foreach (var file in Directory.GetFiles(imageDir))
            {
                var name = Path.GetFileName(file);
                if (ImageName.IsMatch(name) && !referenced.Contains(name))
                {
                    File.Delete(file);
                    deleted++;
                }
            }

            /* The page */
            string idText = Names.FormatInfinitasId(playerId);
            var meta = new
            {
                title = "INFINITAS 自己ベスト更新",
                player = idText,
                lastPlay = lastPlay?.ToLocalTime().ToString("yyyy/MM/dd HH:mm"),
                baseline = baselines.takenAt.TryGetValue(playerId, out var at) ? at.ToLocalTime().ToString("yyyy/MM/dd HH:mm") : null,
                danAboveAssist = settings.PbDanAboveAssist,
            };
            var data = new StringBuilder();
            data.Append("window.PB_DATA = {\n\"meta\": ").Append(JsonSerializer.Serialize(meta, Json)).Append(",\n\"updates\": [\n");
            for (int i = 0; i < updates.Count; i++)
            {
                data.Append(JsonSerializer.Serialize(Row(updates[i], images.GetValueOrDefault(updates[i])), Json));
                data.Append(i + 1 < updates.Count ? ",\n" : "\n");
            }
            data.Append("]};\n");

            var css = Resource("pb.css");
            var js = Resource("pb.js");
            var dataJs = data.ToString();
            var html = Resource("index.html")
                .Replace("{{title}}", System.Net.WebUtility.HtmlEncode($"{meta.title} {idText}"))
                .Replace("{{css}}", "pb.css?v=" + Hash(css))
                .Replace("{{js}}", "pb.js?v=" + Hash(js))
                .Replace("{{data}}", "data.js?v=" + Hash(dataJs));
            WriteIfChanged(Path.Combine(outDir, "pb.css"), css);
            WriteIfChanged(Path.Combine(outDir, "pb.js"), js);
            WriteIfChanged(Path.Combine(outDir, "data.js"), dataJs);
            var index = Path.Combine(outDir, "index.html");
            WriteIfChanged(index, html);
            WriteIfChanged(manifestPath, JsonSerializer.Serialize(manifest) + "\n");

            return new Result(updates.Count, referenced.Count, written, deleted, missing, index);
        }

        /// <summary>One update for the page: the texts as on the tab, the flags and the sort keys</summary>
        static object Row(PbUpdate u, string image) => new
        {
            t = u.Local.ToString("yyyy-MM-dd HH:mm"),
            ti = u.Play.Title,
            df = u.Play.Difficulty,
            lv = u.Play.Level,
            f = u.First ? 1 : 0,
            lf = u.Lamp ? 1 : 0,
            gf = u.Grade ? 1 : 0,
            ef = u.Ex ? 1 : 0,
            mf = u.Miss ? 1 : 0,
            nl = u.NewLamp,
            lr = PbUpdates.LampRank(u.NewLamp),
            lt = PbUpdates.LampText(u),
            gi = Array.IndexOf(PbUpdates.GradeOrder, u.NewGrade ?? u.Play.Grade),
            gt = PbUpdates.GradeText(u) ?? "",
            ex = u.Play.ExScore,
            et = PbUpdates.ExText(u),
            ms = u.Play.MissCount,
            mt = PbUpdates.MissText(u),
            kd = PbUpdates.Kinds(u),
            bs = u.Basis,
            op = u.Play.Options,
            img = image == null ? null : ImageDir + "/" + image,
        };

        /// <summary>The screenshot as JPEG, with the rivals' names hidden when asked (kept as it is when no rival panel was found)</summary>
        static void WriteImage(string src, string dest, bool mask)
        {
            var tmp = dest + ".tmp";
            using (var original = Image.FromStream(new MemoryStream(File.ReadAllBytes(src))))
            {
                using var masked = mask ? ResultMask.Apply(original) : null;
                if (masked == null && original.RawFormat.Equals(ImageFormat.Jpeg))
                {
                    File.Copy(src, tmp, true);
                }
                else
                {
                    var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                    using var parameters = new EncoderParameters(1);
                    parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)JpegQuality);
                    (masked ?? original).Save(tmp, codec, parameters);
                }
            }
            File.Move(tmp, dest, true);
        }

        static string Resource(string name)
        {
            using var stream = typeof(PbHtmlExport).Assembly.GetManifestResourceStream("PbHtml." + name)
                ?? throw new InvalidOperationException($"埋め込みリソース PbHtml.{name} がありません");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd().Replace("\r\n", "\n");
        }

        static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..10].ToLowerInvariant();

        /// <summary>Writes UTF-8 (no BOM) with LF, only when the content differs (through a temporary file, so a reader never sees half of it)</summary>
        static void WriteIfChanged(string path, string content)
        {
            var bytes = new UTF8Encoding(false).GetBytes(content);
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) { return; }
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            File.Move(tmp, path, true);
        }
    }
}
