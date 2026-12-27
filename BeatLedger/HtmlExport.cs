using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BeatLedger
{
    /// <summary>
    /// Writes a static site of one player: the 曲スコア一覧, 自己ベスト更新, プレー履歴 (client.json HtmlExportPlays), 統計 and AC比較 tabs
    /// in one page (no rivals). The AC比較 data (data\ac.js, data\ac-NN.js) is in HtmlExportAc.cs, the プレー履歴 data (data\plays.js),
    /// its images and the size estimate in HtmlExportPlays.cs.
    ///   index.html, assets\ (the page's css / js: embedded resources, HtmlSite\)
    ///   data\charts.js  songs, charts and the folders that don't depend on the scores (Lv, series, pack, initial): changes with the game
    ///   data\scores.js  my best of every chart and the clear mark / DJ LEVEL folders: changes after playing
    ///   data\pb.js      the personal best updates
    ///   data\plays.js   every play (null when the tab isn't exported)
    ///   images\         the result screenshots of those updates (JPEG), and of the other plays when the プレー履歴 tab has them
    ///                   (client.json HtmlExportPlayImages)
    /// The data files are scripts, not JSON, so the page also works from file://. index.html loads every file with its content hash
    /// (?v=...), so a browser keeps the unchanged ones cached. Nothing has the export time, so the files stay the same when nothing
    /// changed (a commit of the folder is then empty); the data files have one chart / update per line for small diffs.
    /// Images are written only when missing (an existing one is kept), and the ones no longer referenced are deleted. They are all
    /// written again when the rival name masking (its setting, or ResultMask.Revision while it is on) changed, as recorded in site-export.json; a change of their size or JPEG quality
    /// (client.json HtmlImageWidth / HtmlImageQuality) only applies to the images written from then on (in a git repository, writing
    /// them all again would add them all to its history), unless refreshImages (--refresh-images).
    /// The parts SP, DP and DB can be left out (PartCodes: the export window's checks, --sides): their data is not written.
    /// An analytics code (a page view counter) goes into index.html only when given (the export window's check and code, --analytics-file).
    /// Used from the 自己ベスト更新 tab's button and from the command line (BeatLedger.exe --export-html, see CommandLine).
    /// </summary>
    public static partial class HtmlExport
    {
        public sealed record Result(int Updates, int Charts, int Images, int ImagesWritten, int ImagesDeleted, int ImagesMissing, string IndexPath,
            int? Plays = null);

        const string ImageDir = "images";
        const string ManifestFile = "site-export.json";
        const string ResourcePrefix = "HtmlSite/";
        /// <summary>Files of the first version (自己ベスト更新 only), deleted when found</summary>
        static readonly string[] OldFiles = { "data.js", "pb.css", "pb.js", "pb-export.json" };
        /// <summary>Folder groups whose charts don't depend on the scores (into charts.js); the others go to scores.js</summary>
        static readonly int[] StaticGroups = { ScoreDatabase.GroupLevel, ScoreDatabase.GroupSeries, ScoreDatabase.GroupPack, ScoreDatabase.GroupInitial };
        /// <summary>Only files of this form are deleted from images\ (anything else put there is left alone)</summary>
        static readonly Regex ImageName = new(@"^(\d{8}T\d{6}Z|\d{8})_\d+_[A-Z]{3}(_p?\d+)?\.(jpg|png)$", RegexOptions.IgnoreCase);
        static readonly JsonSerializerOptions Json = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>
        /// The image settings of the last export. Only a change of MaskRivalNames, or of MaskRevision while it is on, writes every image
        /// again (MaskRevision is 0 in the manifests written before it existed)
        /// </summary>
        record Manifest(int Version, bool MaskRivalNames, int JpegQuality, int ImageWidth, int MaskRevision = 0);

        /// <summary>
        /// Exports the site of a player. The database is read before the first await (call it on the thread that owns the database);
        /// images are fetched from the local cache or the core (ScreenshotStore.Client) and converted on the thread pool.
        /// The score list and the statistics are the database's scores (those of the player the core reads).
        /// </summary>
        public static async Task<Result> RunAsync(ScoreDatabase db, string playerId, ClientSettings settings, string outDir,
            IEnumerable<string> parts, bool refreshImages, Action<string> log, string analytics = null)
        {
            PbUpdates.DanAboveAssist = settings.PbDanAboveAssist;
            PbUpdates.ShowBest = settings.PbShowBest;
            var exported = PartSet(parts);
            /* DOUBLE BATTLE goes in by the export's DB part alone (not the window's 表示 > DOUBLE BATTLE): DoubleBattle.Show, shared
               with the window, is changed only while the database is read (before the first await) */
            bool shown = DoubleBattle.Show;
            DoubleBattle.Show = exported.Contains("DB");
            List<PlayRow> plays;
            List<PbUpdate> updates;
            List<ChartRow> charts;
            List<FolderGroupInfo> groups;
            Dictionary<int, List<(string song, string diff)>> folderCharts;
            var acFiles = new Dictionary<string, string>();
            HashSet<string> acNames;
            string dbData;
            var baselines = db.GetBaselines();
            try
            {
                plays = db.GetPlays(playerId, null, null, null, null, null).Where(p => exported.Contains(PartOf(p))).ToList();
                updates = PbUpdates.Compute(plays, baselines).OrderByDescending(u => u.Play.Time).ToList();
                charts = db.GetCharts("SP", null).Concat(db.GetCharts("DP", null))
                    .OrderBy(c => c.SongId, StringComparer.Ordinal).ThenBy(c => c.Difficulty, StringComparer.Ordinal).ToList();
                groups = db.GetFolderTree("SP", plugins: false);
                folderCharts = db.GetFolderCharts(groups.SelectMany(g => g.Folders).ToList());
                foreach (var f in groups.SelectMany(g => g.Folders).Where(f => f.Condition == ScoreDatabase.FavoriteCondition))
                {
                    folderCharts[-f.FolderId] = db.GetDbFavoriteCharts(); /* DOUBLE BATTLE uses the DP favorites (AppendGroups) */
                }
                /* The folders that depend on the scores (scores.js) hold no chart of a part left out */
                foreach (var f in groups.Where(g => !StaticGroups.Contains(g.GroupId)).SelectMany(g => g.Folders))
                {
                    if (folderCharts.TryGetValue(f.FolderId, out var list)) { folderCharts[f.FolderId] = list.Where(k => exported.Contains(k.diff[..2])).ToList(); }
                    if (!exported.Contains("DB")) { folderCharts.Remove(-f.FolderId); }
                }
                acNames = AcData(db, charts, groups, acFiles, exported);
                dbData = DoubleBattleData(db, playerId, charts);
            }
            finally { DoubleBattle.Show = shown; }
            var lastPlay = plays.FirstOrDefault()?.Time;
            var keys = PageKeys(updates);
            bool exportPlays = settings.HtmlExportPlays;
            var playImages = PlayImageNames(plays, updates, keys, exportPlays && settings.HtmlExportPlayImages);

            Directory.CreateDirectory(outDir);
            var imageDir = Path.Combine(outDir, ImageDir);
            Directory.CreateDirectory(imageDir);

            /* The rival name masking changed since the last export: write every image again (not for the size or quality) */
            var imageSettings = ImageSettings.Of(settings);
            var manifest = new Manifest(1, settings.PbHtmlMaskRivalNames, imageSettings.Quality, imageSettings.Width, ResultMask.Revision);
            var manifestPath = Path.Combine(outDir, ManifestFile);
            try
            {
                var last = File.Exists(manifestPath) ? JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifestPath)) : null;
                if (last != null && last.MaskRivalNames != manifest.MaskRivalNames)
                {
                    log("ライバルの名前を隠す設定が前回と違うため、画像をすべて書き直します");
                    refreshImages = true;
                }
                else if (last != null && manifest.MaskRivalNames && last.MaskRevision != manifest.MaskRevision)
                {
                    log("ライバルの名前を隠す処理が新しくなったため、画像をすべて書き直します");
                    refreshImages = true;
                }
            }
            catch (JsonException) { refreshImages = true; }

            ResultMask.RivalSides = Sides.Where(s => db.GetRivals(s).Any(r => !r.Csv)).ToHashSet();
            var (images, written, missing) = await WriteImages(playImages, imageDir, refreshImages, settings.PbHtmlMaskRivalNames, imageSettings, log);
            int deleted = 0;
            foreach (var file in Directory.GetFiles(imageDir))
            {
                var name = Path.GetFileName(file);
                if (ImageName.IsMatch(name) && !images.Values.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    File.Delete(file);
                    deleted++;
                }
            }

            /* Data */
            var files = new Dictionary<string, string>
            {
                ["data/pb.js"] = PbData(updates, keys, images, baselines.takenAt.TryGetValue(playerId, out var at) ? at : null, ChartIndex(charts),
                    settings.PbHtmlComments),
                ["data/plays.js"] = exportPlays ? PlaysData(plays, updates, keys, images, ChartIndex(charts), settings.PbHtmlComments) : "window.RSM_PLAYS = null;\n",
                ["data/charts.js"] = ChartsData(charts, groups, folderCharts),
                ["data/scores.js"] = ScoresData(charts, groups, folderCharts, exported),
                ["data/db.js"] = dbData,
            };
            foreach (var (path, content) in acFiles) { files[path] = content; }
            files["data/tables.js"] = TablesData(db, charts, settings);
            /* The page */
            var asm = typeof(HtmlExport).Assembly;
            string index = null;
            foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith(ResourcePrefix)).OrderBy(n => n))
            {
                var path = res[ResourcePrefix.Length..].Replace('\\', '/');
                using var stream = asm.GetManifestResourceStream(res);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                var text = reader.ReadToEnd().Replace("\r\n", "\n");
                if (path == "index.html") { index = text; } else { files[path] = text; }
            }
            if (index == null) { throw new InvalidOperationException("埋め込みリソース HtmlSite/index.html がありません"); }
            var djName = settings.DjNames.GetValueOrDefault(playerId);
            var profile = settings.Profiles.GetValueOrDefault(playerId);
            var dans = new[] { ("SP", profile?.GradeSp), ("DP", profile?.GradeDp) }.Where(d => d.Item2 >= 0 && exported.Contains(d.Item1)).ToList();
            var title = $"INFINITAS スコア {(djName != null ? "DJ " + djName + " " : "")}"
                + (dans.Count > 0 ? string.Join(" ", dans.Select(d => Dan.Label(d.Item1, d.Item2))) + " " : "") + Names.FormatInfinitasId(playerId);
            var meta = new
            {
                title = "INFINITAS スコア", app = "Beat Ledger " + typeof(HtmlExport).Assembly.GetName().Version?.ToString(3), djName, player = Names.FormatInfinitasId(playerId), lastPlay = lastPlay?.ToLocalTime().ToString("yyyy/MM/dd"),
                /* Dan grades: [side, grade_id, name] (none and unknown left out), the prefecture's name */
                dans = dans.Count > 0 ? dans.Select(d => new object[] { d.Item1, d.Item2, Dan.Name(d.Item2) }).ToList() : null,
                pref = Dan.Pref(profile?.PrefId),
                /* The parts exported (SP, DP, DB): the page shows only these */
                sides = PartCodes.Where(exported.Contains).ToList(),
            };
            files["data/meta.js"] = "window.RSM_META = " + JsonSerializer.Serialize(meta, Json) + ";\n";
            /* {{path}} → path?v=<hash of the content>, {{title}} → the title */
            index = Regex.Replace(index, @"\{\{([^}]+)\}\}", m =>
                m.Groups[1].Value == "title" ? System.Net.WebUtility.HtmlEncode(title)
                : files.TryGetValue(m.Groups[1].Value, out var content) ? m.Groups[1].Value + "?v=" + Hash(content)
                : throw new InvalidOperationException($"index.html の {m.Value} に当たるファイルがありません"));
            files["index.html"] = WithAnalytics(index, analytics);

            foreach (var (path, content) in files)
            {
                var full = Path.Combine(outDir, path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                WriteIfChanged(full, content);
            }
            WriteIfChanged(manifestPath, JsonSerializer.Serialize(manifest) + "\n");
            foreach (var old in OldFiles.Select(f => Path.Combine(outDir, f)).Where(File.Exists)) { File.Delete(old); }
            DeleteOldAcFiles(Path.Combine(outDir, "data"), acNames);
            await Plugins.PluginHost.HtmlExported(new Plugins.HtmlExportContext { Directory = outDir, InfinitasId = playerId, Connection = db.Connection, Log = log });

            return new Result(updates.Count, charts.Count, images.Count, written, deleted, missing, Path.Combine(outDir, "index.html"),
                exportPlays ? plays.Count : null);
        }

        /// <summary>
        /// The parts the export can have (the export window's checks, --sides): SP, DP and DOUBLE BATTLE (DB, every category). A part
        /// left out has no data at all (its scores, updates, plays, arcade scores); the songs and charts of charts.js stay whole
        /// </summary>
        public static readonly string[] PartCodes = { "SP", "DP", "DB" };

        #region Analytics
        /// <summary>
        /// The analytics code of the export window (a page view counter such as Cloudflare Web Analytics: the HTML its service gives,
        /// put at the top of index.html's &lt;head&gt; as it is). Kept in this file so that the window's command line can name it (--analytics-file)
        /// </summary>
        public static string AnalyticsPath => AppPaths.Data("html-analytics.html");

        /// <summary>The code made ready to insert (line ends as the page's, trimmed); null when empty</summary>
        public static string NormalizeAnalytics(string code)
        {
            var text = code?.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        /// <summary>Why the code can't go in (null when it can): it must be HTML (begin with a tag), not a bare ID</summary>
        public static string AnalyticsError(string code)
        {
            var text = NormalizeAnalytics(code);
            if (text == null) { return "コードが空です。"; }
            if (!text.StartsWith('<')) { return "計測サービスが示す HTML（<script ...> などのタグ）をそのまま貼ってください。"; }
            return null;
        }

        /// <summary>
        /// The code put at the top of &lt;head&gt; (as Google Tag Manager asks), just after its &lt;meta charset&gt; (which must stay in
        /// the first 1024 bytes); after the {{...}} replacement, so the code is never read as a placeholder
        /// </summary>
        static string WithAnalytics(string index, string code)
        {
            var text = NormalizeAnalytics(code);
            if (text == null) { return index; }
            var m = HeadTop.Match(index);
            if (!m.Success) { throw new InvalidOperationException("index.html に <head> がありません"); }
            int at = m.Index + m.Length;
            return index[..at] + "<!-- analytics (HTML export option) -->\n" + text + "\n" + index[at..];
        }

        /// <summary>&lt;head&gt; and the &lt;meta charset&gt; right after it, with its line end</summary>
        static readonly Regex HeadTop = new(@"<head\b[^>]*>\n?(<meta\s+charset[^>]*>\n?)?", RegexOptions.IgnoreCase);
        #endregion

        /// <summary>The parts given, known ones only; every part when none is given</summary>
        public static HashSet<string> PartSet(IEnumerable<string> parts)
        {
            var set = (parts ?? PartCodes).Select(p => p.Trim().ToUpperInvariant()).Where(PartCodes.Contains).ToHashSet();
            return set.Count > 0 ? set : PartCodes.ToHashSet();
        }

        /// <summary>The part of a play: DB for DOUBLE BATTLE (stored under the SP chart), else SP / DP</summary>
        public static string PartOf(PlayRow p) => p.Battle ? "DB" : p.Difficulty[..2];

        /// <summary>The number of plays of the player in each part (DOUBLE BATTLE counted whether or not the window shows it)</summary>
        public static Dictionary<string, int> PlayCounts(ScoreDatabase db, string playerId)
        {
            bool shown = DoubleBattle.Show;
            DoubleBattle.Show = true;
            try
            {
                var plays = db.GetPlays(playerId, null, null, null, null, null);
                return PartCodes.ToDictionary(p => p, p => plays.Count(x => PartOf(x) == p));
            }
            finally { DoubleBattle.Show = shown; }
        }

        #region Data files
        /* Every value is a code (index, short code or number); the names are in the maps at the top of charts.js / pb.js.
           Rows are arrays without the trailing nulls, one per line */
        static string Line(object value) => JsonSerializer.Serialize(value, Json);

        static string Row(params object[] values)
        {
            int n = values.Length;
            while (n > 0 && values[n - 1] == null) { n--; }
            return Line(values.Take(n));
        }

        static void AppendRows(StringBuilder sb, string name, IReadOnlyList<string> rows, bool last = false)
        {
            sb.Append('"').Append(name).Append("\": [\n");
            for (int i = 0; i < rows.Count; i++) { sb.Append(rows[i]).Append(i + 1 < rows.Count ? ",\n" : "\n"); }
            sb.Append(last ? "]\n" : "],\n");
        }

        static Dictionary<(string, string), int> ChartIndex(List<ChartRow> charts) =>
            charts.Select((c, i) => (c, i)).ToDictionary(x => (x.c.SongId, x.c.Difficulty), x => x.i);

        /// <summary>
        /// The page's name of each update, without the time of day (the site shows no play times, only the days):
        /// yyyyMMdd (local)_song id_difficulty, with _2, _3 ... for the later updates of the same chart on the same day.
        /// Used in the address (#pb/2026-11/20261111_10041_SPH) and as the image name (images/20261111_10041_SPH.jpg)
        /// </summary>
        static Dictionary<PbUpdate, (string key, int n)> PageKeys(List<PbUpdate> updates)
        {
            var keys = new Dictionary<PbUpdate, (string, int)>();
            var count = new Dictionary<string, int>();
            foreach (var u in updates.OrderBy(u => u.Play.Time))
            {
                /* DOUBLE BATTLE as DBA (the SP chart's letter) */
                var key = $"{u.Local:yyyyMMdd}_{u.Play.SongId}_{u.Play.DifficultyLabel}";
                int n = count[key] = count.GetValueOrDefault(key) + 1;
                keys[u] = (n > 1 ? $"{key}_{n}" : key, n);
            }
            return keys;
        }

        /// <summary>window.RSM_PB: the updates (codes; the texts are made by the page as on the tab), newest first, without the time of day</summary>
        static string PbData(List<PbUpdate> updates, Dictionary<PbUpdate, (string key, int n)> keys, Dictionary<PlayRow, string> images, DateTime? baseline,
            Dictionary<(string, string), int> chartIndex, bool comments)
        {
            var options = updates.Select(u => u.Play.Options ?? "").Distinct().OrderBy(o => o, StringComparer.Ordinal).ToList();
            var bases = new[] { "", "ゲーム", "基準", "履歴" };
            var sb = new StringBuilder("window.RSM_PB = {\n");
            sb.Append("\"baseline\": ").Append(Line(baseline?.ToLocalTime().ToString("yyyy/MM/dd"))).Append(",\n");
            sb.Append("\"showBest\": ").Append(PbUpdates.ShowBest ? "true" : "false").Append(",\n");
            sb.Append("\"lampOrder\": ").Append(Line(PbUpdates.LampOrderCodes)).Append(",\n");
            sb.Append("\"lampNames\": ").Append(Line(PbUpdates.LampOrderCodes.ToDictionary(c => c, PbUpdates.LampName))).Append(",\n");
            sb.Append("\"bases\": ").Append(Line(bases)).Append(",\n");
            sb.Append("\"options\": ").Append(Line(options)).Append(",\n");
            AppendRows(sb, "updates", updates.Select(u =>
            {
                var p = u.Play;
                int flags = (u.First ? 1 : 0) | (u.Lamp ? 2 : 0) | (u.Grade ? 4 : 0) | (u.Ex ? 8 : 0) | (u.Miss ? 16 : 0);
                /* The chart by its index in charts.js; a chart missing there by its title, difficulty, level and song id */
                object chart = chartIndex.TryGetValue((p.SongId, p.Difficulty), out var ci) ? ci : new object[] { p.Title, p.Difficulty, p.Level, p.SongId };
                /* [local date, chart, flags (1 first, 2 lamp, 4 DJ LEVEL, 8 EX, 16 miss), lamp before, after, DJ LEVEL before, after,
                    EX before, after, miss before, after, compared with (bases), options, 1 / 2 when there is an image (images/<page key>.jpg / .png),
                    n of the page key when not 1, DOUBLE BATTLE category (index in db.js + 1; the chart is then the SP chart),
                    the player's comment on the play (client.json PbHtmlComments)].
                   The order of the rows is the order of the plays (the page sorts a day by it) */
                var (_, n) = keys[u];
                int? dbCat = p.Battle ? Array.FindIndex(DoubleBattle.Categories, c => c.code == p.DbCategory) + 1 : null;
                return Row(u.Local.ToString("yyyy-MM-dd"), chart, flags, u.PrevLamp, u.NewLamp, u.PrevGrade, u.NewGrade ?? p.Grade,
                    u.PrevEx, p.ExScore, u.PrevMiss, p.MissCount, Math.Max(0, Array.IndexOf(bases, u.Basis)), options.IndexOf(p.Options ?? ""),
                    images.TryGetValue(u.Play, out var img) ? (img.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? 2 : 1) : null, n > 1 ? n : (dbCat != null ? 0 : null), dbCat,
                    comments ? p.Comment : null);
            }).ToList(), last: true);
            return sb.Append("};\n").ToString();
        }

        /// <summary>
        /// Sorted chart indexes, short: a positive n is the next index n after the previous one (the first after -1),
        /// a negative -k is k more indexes right after the previous one (a run)
        /// </summary>
        static List<int> Gaps(IEnumerable<int> sorted)
        {
            var tokens = new List<int>();
            int prev = -1;
            foreach (var i in sorted)
            {
                if (i == prev + 1 && tokens.Count > 0) { if (tokens[^1] < 0) { tokens[^1]--; } else { tokens.Add(-1); } }
                else { tokens.Add(i - prev); }
                prev = i;
            }
            return tokens;
        }

        /// <summary>
        /// window.RSM_TABLES: the difficulty tables of other sites imported and checked in the 難易度表... window (the plugins' ones only
        /// while the plugin is loaded): name, play style, URL, contents, import date (no time), the levels rated, the columns, the
        /// folder groups by side ([folder id, name, gaps] as charts.js), and one line per chart with a value: [chart index, cell...],
        /// a cell being the text, or [text, sort number] when the column sorts by a number other than the text
        /// </summary>
        static string TablesData(ScoreDatabase db, List<ChartRow> charts, ClientSettings settings)
        {
            Plugins.PluginHost.Reload(db); /* the columns' values are loaded on a reload (the command line has had none) */
            var c = db.Connection;
            var index = ChartIndex(charts);
            var excluded = settings.HtmlExcludedTables ?? new();
            var groupsBySide = Sides.ToDictionary(s => s, s => Plugins.PluginHost.FolderGroups(c, s).Where(g => g.DifficultyTable).ToList());
            var blocks = new List<string>();
            foreach (var t in Plugins.PluginHost.DifficultyTables.Where(t => t.Key != null && !excluded.Contains(t.Key)))
            {
                (int rows, string at) current;
                try { current = t.Current(c); } catch (Exception) { continue; }
                if (current.rows == 0 || current.at == null) { continue; }
                var values = new List<string>();
                var levels = new SortedSet<int>();
                for (int i = 0; i < charts.Count; i++)
                {
                    var cells = t.Columns.Select(col => Cell(col, charts[i])).ToList();
                    if (cells.All(x => x == null)) { continue; }
                    values.Add(Row(new object[] { i }.Concat(cells).ToArray()));
                    levels.Add(charts[i].Level);
                }
                var head = new
                {
                    key = t.Key, name = t.Title, target = t.PlaySide, url = t.Url, desc = t.Description,
                    imported = DateTime.Parse(current.at, null, System.Globalization.DateTimeStyles.RoundtripKind).ToLocalTime().ToString("yyyy-MM-dd"),
                    levels,
                    cols = t.Columns.Select(col => new { h = col.Header, r = col.Align == HorizontalAlignment.Right }).ToList(),
                };
                var sb = new StringBuilder("{\"table\": ").Append(Line(head)).Append(",\n\"groups\": [\n");
                var groups = Sides.SelectMany(s => groupsBySide[s].Where(g => g.Key != null && g.Key.StartsWith(t.Key + ".", StringComparison.Ordinal)).Select(g => (s, g))).ToList();
                var folderCharts = db.GetFolderCharts(groups.SelectMany(x => x.g.Folders).ToList());
                for (int k = 0; k < groups.Count; k++)
                {
                    var (side, g) = groups[k];
                    sb.Append("{\"id\": ").Append(g.GroupId).Append(", \"side\": ").Append(Line(side)).Append(", \"name\": ").Append(Line(g.Name)).Append(", \"folders\": [\n");
                    for (int j = 0; j < g.Folders.Count; j++)
                    {
                        var f = g.Folders[j];
                        var gaps = Gaps(folderCharts[f.FolderId].Select(x => index.TryGetValue(x, out var n) ? n : -1).Where(n => n >= 0).OrderBy(n => n));
                        sb.Append(Line(new object[] { f.FolderId, f.Name, gaps })).Append(j + 1 < g.Folders.Count ? ",\n" : "\n");
                    }
                    sb.Append("]}").Append(k + 1 < groups.Count ? ",\n" : "\n");
                }
                sb.Append("],\n");
                AppendRows(sb, "values", values, last: true);
                blocks.Add(sb.Append('}').ToString());
            }
            return "window.RSM_TABLES = [\n" + string.Join(",\n", blocks) + (blocks.Count > 0 ? "\n" : "") + "];\n";
        }

        /// <summary>A table's cell: null when empty, the text, or [text, number] when the column sorts by another number</summary>
        static object Cell(Plugins.ScoreColumn col, ChartRow r)
        {
            string text;
            try { text = col.Text?.Invoke(r); } catch (Exception) { return null; }
            if (string.IsNullOrEmpty(text)) { return null; }
            object key;
            try { key = col.SortKey?.Invoke(r); } catch (Exception) { key = null; }
            if (key is IConvertible conv && key is not string)
            {
                double d = conv.ToDouble(System.Globalization.CultureInfo.InvariantCulture);
                bool same = double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) && t == d;
                return same ? text : new object[] { text, Math.Round(d, 4) };
            }
            return text;
        }

        /// <summary>A folder by a clear mark / DJ LEVEL: the page picks the charts itself</summary>
        static readonly Regex MarkCondition = new(@"^(clear_mark|dj_level) = '([^']*)'$");

        /// <summary>
        /// One folder per line: [folder id, name, gaps of the chart indexes (Gaps)] (+ the gaps of the SP charts DOUBLE BATTLE uses instead,
        /// when folderCharts has them under -folder id: MY FAVORITE), or [folder id, name, "cm" / "dl", clear mark / DJ LEVEL index] for a
        /// folder of one clear mark / DJ LEVEL
        /// </summary>
        static void AppendGroups(StringBuilder sb, List<FolderGroupInfo> groups, Dictionary<int, List<(string song, string diff)>> folderCharts,
            Dictionary<(string, string), int> chartIndex, bool statics)
        {
            var list = groups.Select((g, order) => (g, order)).Where(x => StaticGroups.Contains(x.g.GroupId) == statics).ToList();
            sb.Append("\"groups\": [\n");
            for (int i = 0; i < list.Count; i++)
            {
                var (g, order) = list[i];
                sb.Append("{\"id\": ").Append(g.GroupId).Append(", \"order\": ").Append(order).Append(", \"name\": ").Append(Line(g.Name)).Append(", \"folders\": [\n");
                for (int j = 0; j < g.Folders.Count; j++)
                {
                    var f = g.Folders[j];
                    var m = MarkCondition.Match(f.Condition ?? "");
                    var mark = m.Success ? Array.IndexOf(m.Groups[1].Value == "clear_mark" ? Names.ClearMarks : Names.DjLevels, m.Groups[2].Value) : -1;
                    List<int> Indexes(int key) => Gaps(folderCharts[key].Select(k => chartIndex.TryGetValue(k, out var n) ? n : -1).Where(n => n >= 0).OrderBy(n => n));
                    object row = mark >= 0
                        ? new object[] { f.FolderId, f.Name, m.Groups[1].Value == "clear_mark" ? "cm" : "dl", mark }
                        : folderCharts.ContainsKey(-f.FolderId)
                            ? new object[] { f.FolderId, f.Name, Indexes(f.FolderId), Indexes(-f.FolderId) }
                            : new object[] { f.FolderId, f.Name, Indexes(f.FolderId) };
                    sb.Append(Line(row)).Append(j + 1 < g.Folders.Count ? ",\n" : "\n");
                }
                sb.Append("]}").Append(i + 1 < list.Count ? ",\n" : "\n");
            }
            sb.Append("]\n");
        }

        static readonly string[] Sides = { "SP", "DP" };
        /// <summary>Difficulty letters in Names.ChartTypeOrder order (B N H A L)</summary>
        static readonly string DiffLetters = string.Concat(Names.ChartTypeOrder.Select(t => Names.ChartTypes.First(kv => kv.Value == t).Key));

        /// <summary>window.RSM_CHARTS: songs, charts (index = position, shared with scores.js and pb.js) and the folders that don't depend on the scores</summary>
        static string ChartsData(List<ChartRow> charts, List<FolderGroupInfo> groups, Dictionary<int, List<(string song, string diff)>> folderCharts)
        {
            var songs = charts.Select(c => c.SongId).Distinct().ToList();
            var bySong = charts.GroupBy(c => c.SongId).ToDictionary(g => g.Key, g => g.First());
            var sb = new StringBuilder("window.RSM_CHARTS = {\n");
            sb.Append("\"sides\": ").Append(Line(Sides)).Append(",\n");
            sb.Append("\"chartTypes\": ").Append(Line(Names.ChartTypeOrder)).Append(",\n");
            sb.Append("\"diffLetters\": ").Append(Line(DiffLetters)).Append(",\n");
            sb.Append("\"clearMarks\": ").Append(Line(Names.ClearMarks)).Append(",\n");
            sb.Append("\"djLevels\": ").Append(Line(Names.DjLevels)).Append(",\n");
            sb.Append("\"series\": ").Append(Line(charts.GroupBy(c => c.SeriesNo).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => g.First().SeriesName))).Append(",\n");
            /* [song id, title, artist, genre, series number, BPM max, charts, BPM text when not just the max].
               charts: 3 numbers per chart: side × 5 + chart type (sides, chartTypes / diffLetters), level, notes.
               A chart's index is its position counted over the songs (charts are sorted by song, so it is the position in `charts`) */
            var chartsBySong = charts.GroupBy(c => c.SongId).ToDictionary(g => g.Key, g => g.ToList());
            AppendRows(sb, "songs", songs.Select(id =>
            {
                var s = bySong[id];
                var list = chartsBySong[id].SelectMany(c => new[]
                {
                    Array.IndexOf(Sides, c.PlaySide) * Names.ChartTypeOrder.Length + Array.IndexOf(Names.ChartTypeOrder, c.ChartType), c.Level, c.Notes,
                });
                return Row(s.SongId, s.Title, s.Artist, s.Genre, s.SeriesNo, s.BpmMax, list, s.Bpm == s.BpmMax.ToString() ? null : s.Bpm);
            }).ToList());
            AppendGroups(sb, groups, folderCharts, ChartIndex(charts), true);
            return sb.Append("};\n").ToString();
        }

        /// <summary>
        /// DJ POINT × 10000 as the page works it out from the EX score, the clear mark and the DJ LEVEL (v_chart uses the game's lamp
        /// and grade, the same except for LOCKED / NOT DISPLAYED charts with a score; those carry their own value)
        /// </summary>
        static long? PageDjPoint(ChartRow c)
        {
            if (!(c.ExScore > 0)) { return null; }
            int lamp = c.ClearMark switch
            {
                "EASY CLEAR" => 5, "CLEAR" => 10, "HARD CLEAR" => 20, "EXHARD CLEAR" => 25, "FULLCOMBO CLEAR" or "PERFECT CLEAR" => 30, _ => 0,
            };
            int grade = c.DjLevel switch { "A" => 10, "AA" => 15, "AAA" or "MAX" => 20, _ => 0 };
            return c.ExScore.Value * (100L + lamp + grade);
        }

        /// <summary>
        /// window.RSM_SCORES: my best of each chart (same order as charts.js) and the folders that depend on the scores.
        /// DJ POINT is worked out by the page (PageDjPoint), and so are the song's DJ POINT and its best chart (as v_chart: highest
        /// DJ POINT, then the difficulty). The judge counts (only for plays Reflux recorded) are last, as they are mostly missing
        /// </summary>
        static string ScoresData(List<ChartRow> charts, List<FolderGroupInfo> groups, Dictionary<int, List<(string song, string diff)>> folderCharts,
            HashSet<string> parts)
        {
            var sb = new StringBuilder("window.RSM_SCORES = {\n");
            /* [clear mark (clearMarks), DJ LEVEL (djLevels), EX, miss, clear rate × 100, clear count, play count, PG, GR, BAD, POOR,
                DJ POINT × 10000 when not PageDjPoint (-1 for none)].
               A chart of a side left out: [] (no score), or only LOCKED / NOT DISPLAYED (the DOUBLE BATTLE charts of the SP ones follow it) */
            AppendRows(sb, "scores", charts.Select(c =>
            {
                if (!parts.Contains(c.PlaySide))
                {
                    return c.ClearMark is "LOCKED" or "NOT DISPLAYED" ? Row(Array.IndexOf(Names.ClearMarks, c.ClearMark), Array.IndexOf(Names.DjLevels, c.DjLevel)) : Row();
                }
                long? djp = c.DjPoint.HasValue ? (long)Math.Round(c.DjPoint.Value * 10000) : null;
                return Row(
                    Array.IndexOf(Names.ClearMarks, c.ClearMark), Array.IndexOf(Names.DjLevels, c.DjLevel), c.ExScore, c.MissCount,
                    c.ClearRate.HasValue ? (long)Math.Round(c.ClearRate.Value * 100) : null, c.ClearCount, c.PlayCount,
                    c.PGreat, c.Great, c.Bad, c.Poor,
                    djp == PageDjPoint(c) ? (long?)null : djp ?? -1);
            }).ToList());
            AppendGroups(sb, groups, folderCharts, ChartIndex(charts), false);
            return sb.Append("};\n").ToString();
        }

        /// <summary>
        /// window.RSM_DB: the DOUBLE BATTLE bests by category (null when the DB part isn't exported: DoubleBattle.Show as RunAsync sets it). The page makes
        /// the DB charts from the SP charts (notes × 2); only the charts with a best are here:
        /// categories [code, name], scores { code: [[SP chart index, clear mark, DJ LEVEL, EX, miss, clear count, play count, PG, GR, BAD, POOR]] }
        /// </summary>
        static string DoubleBattleData(ScoreDatabase db, string playerId, List<ChartRow> charts)
        {
            if (!DoubleBattle.Show) { return "window.RSM_DB = null;\n"; }
            var index = ChartIndex(charts);
            var sb = new StringBuilder("window.RSM_DB = {\n");
            sb.Append("\"categories\": ").Append(Line(DoubleBattle.Categories.Select(c => new[] { c.code, c.name }))).Append(",\n");
            sb.Append("\"scores\": {\n");
            db.DoubleBattlePlayer = playerId;
            try
            {
                for (int k = 0; k < DoubleBattle.Categories.Length; k++)
                {
                    var code = DoubleBattle.Categories[k].code;
                    var rows = db.GetCharts(code, null).Where(c => (c.PlayCount ?? 0) > 0 && index.ContainsKey((c.SongId, c.Difficulty)))
                        .OrderBy(c => index[(c.SongId, c.Difficulty)]).ToList();
                    AppendRows(sb, code, rows.Select(c => Row(index[(c.SongId, c.Difficulty)],
                        Array.IndexOf(Names.ClearMarks, c.ClearMark), Array.IndexOf(Names.DjLevels, c.DjLevel), c.ExScore, c.MissCount,
                        c.ClearCount, c.PlayCount, c.PGreat, c.Great, c.Bad, c.Poor)).ToList(), last: k + 1 == DoubleBattle.Categories.Length);
                }
            }
            finally { db.DoubleBattlePlayer = null; }
            return sb.Append("}\n};\n").ToString();
        }
        #endregion

        #region Images
        /// <summary>
        /// Images of the plays given (the updates', and the other plays' for the プレー履歴 tab; PlayImageNames): kept when already
        /// there, else made from the screenshot (local cache or the core). Left out when the screenshot was deleted (the core's list is
        /// known and neither it nor the cache has it)
        /// </summary>
        static async Task<(Dictionary<PlayRow, string> images, int written, int missing)> WriteImages(List<(PlayRow play, string name)> wanted,
            string imageDir, bool refresh, bool mask, ImageSettings format, Action<string> log)
        {
            var images = new Dictionary<PlayRow, string>();
            int written = 0, missing = 0;
            bool coreFailed = false;
            var unsupported = new List<string>();
            foreach (var (play, key) in wanted)
            {
                /* The image already written: .jpg, or .png (オリジナルのまま of a PNG screenshot) */
                var name = File.Exists(Path.Combine(imageDir, key + ".png")) && !File.Exists(Path.Combine(imageDir, key + ".jpg")) ? key + ".png" : key + ".jpg";
                bool exists = File.Exists(Path.Combine(imageDir, name));
                /* An image of the first versions, named by the UTC play time: renamed (the site shows no play times) */
                var old = Path.Combine(imageDir, ScreenshotStore.KeyOf(play) + ".jpg");
                if (!exists && File.Exists(old))
                {
                    File.Move(old, Path.Combine(imageDir, name));
                    exists = true;
                }
                /* Deleted from Beat Ledger: neither the core (its list was received) nor the local cache has it any more.
                   Left out, so the unused file is removed below */
                if (ScreenshotStore.AvailableKnown && !ScreenshotStore.Has(play)) { continue; }
                if (exists && !refresh)
                {
                    images[play] = name;
                    continue;
                }
                if (!ScreenshotStore.Has(play) && !exists) { continue; }
                string src = null;
                try
                {
                    src = coreFailed ? ScreenshotStore.LocalPathOf(play) : await ScreenshotStore.GetFileAsync(play);
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
                {
                    log($"Reflux API Server から画像を取れませんでした（以降は手元の画像だけ使います）: {e.Message}");
                    coreFailed = true;
                }
                if (src == null)
                {
                    /* Kept as it was when it can't be made again */
                    if (exists) { images[play] = name; } else { missing++; }
                    continue;
                }
                var (status, ext) = await Task.Run(() => WriteImage(src, Path.Combine(imageDir, key), mask, play, format));
                if (status == null)
                {
                    /* The rivals' names could not be hidden: not published (tried again by the next export) */
                    unsupported.Add(name);
                    missing++;
                    continue;
                }
                /* The one of the other format, if any, is no longer used (deleted below) */
                images[play] = key + ext;
                written++;
            }
            if (unsupported.Count > 0)
            {
                log($"ライバルの名前を隠す場所が見つからない画像が {unsupported.Count} 枚あったので、書き出しませんでした: {string.Join(", ", unsupported.Take(5))}{(unsupported.Count > 5 ? " ..." : "")}");
                log("  INFINITAS の更新でリザルト画面が変わり、この版のマスクが対応していない可能性があります（次の書き出しでまた試します）");
            }
            return (images, written, missing);
        }

        /// <summary>
        /// The screenshot as JPEG of the width and quality asked (made narrower only, keeping the shape), with the rivals' names hidden
        /// when asked (kept as it is when the screen has no rival panel). Nothing is written, and null returned, when the names should be
        /// there but were not found (ResultMask.MaybeUnsupported). オリジナルのまま (ImageSettings.Original): the screenshot's own file as
        /// it is (PNG stays PNG), or, when the names were painted over, saved again as PNG (a PNG screenshot) (PngWriter) or JPEG of quality 95.
        /// dest is the path without the extension; returns the extension written
        /// </summary>
        static (ResultMask.Status? status, string ext) WriteImage(string src, string dest, bool mask, PlayRow play, ImageSettings format)
        {
            var status = ResultMask.Status.Masked;
            string ext = ".jpg", tmp;
            using (var original = Image.FromStream(new MemoryStream(File.ReadAllBytes(src))))
            {
                using var masked = mask ? ResultMask.Apply(original, out status) : null;
                if (mask && ResultMask.MaybeUnsupported(status, play)) { return (null, null); }
                var image = masked ?? original;
                if (format.Original)
                {
                    bool png = !original.RawFormat.Equals(ImageFormat.Jpeg);
                    ext = png ? ".png" : ".jpg";
                    tmp = dest + ext + ".tmp";
                    if (masked == null && (png ? original.RawFormat.Equals(ImageFormat.Png) : true)) { File.Copy(src, tmp, true); }
                    else if (png)
                    {
                        /* Filtered and deflated like the screenshot itself (GDI+'s PNG is about 1.5 times as large) */
                        using var copy = image is Bitmap ? null : new Bitmap(image);
                        PngWriter.Save(image as Bitmap ?? copy, tmp, System.IO.Compression.CompressionLevel.Optimal);
                    }
                    else { SaveJpeg(image, tmp, 95); }
                    File.Move(tmp, dest + ext, true);
                    return (status, ext);
                }
                tmp = dest + ext + ".tmp";
                bool resize = format.Width > 0 && image.Width > format.Width;
                if (masked == null && !resize && original.RawFormat.Equals(ImageFormat.Jpeg) && format.Quality >= ImageSettings.Standard.Quality)
                {
                    File.Copy(src, tmp, true);
                }
                else
                {
                    using var resized = resize ? Resize(image, format.Width) : null;
                    SaveJpeg(resized ?? image, tmp, format.Quality);
                }
            }
            File.Move(tmp, dest + ext, true);
            return (status, ext);
        }

        static void SaveJpeg(Image image, string path, int quality)
        {
            var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
            image.Save(path, codec, parameters);
        }

        static Bitmap Resize(Image image, int width)
        {
            int height = (int)Math.Round((double)image.Height * width / image.Width);
            var bmp = new Bitmap(width, height);
            using var g = Graphics.FromImage(bmp);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(image, 0, 0, width, height);
            return bmp;
        }
        #endregion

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
