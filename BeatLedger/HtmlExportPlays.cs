using System.Text;

namespace BeatLedger
{
    /// <summary>
    /// The プレー履歴 tab of the HTML export (client.json HtmlExportPlays): data\plays.js with every play of the player, the result
    /// screenshots of the plays that are no personal best update (client.json HtmlExportPlayImages), and the size estimate the export
    /// window shows before writing.
    /// </summary>
    public static partial class HtmlExport
    {
        /// <summary>
        /// The images to write: the updates' (named by their page key, as before), then, when playImages, every other play that has a
        /// screenshot: yyyyMMdd (local)_song id_chart_p<m>, m counting the plays of that chart on that day (no time of day on the site)
        /// </summary>
        static List<(PlayRow play, string name)> PlayImageNames(List<PlayRow> plays, List<PbUpdate> updates,
            Dictionary<PbUpdate, (string key, int n)> keys, bool playImages)
        {
            var list = updates.Select(u => (u.Play, keys[u].key)).ToList();
            if (!playImages) { return list; }
            var pbPlays = updates.Select(u => u.Play).ToHashSet();
            var count = new Dictionary<string, int>();
            foreach (var p in plays.OrderBy(p => p.Time))
            {
                var key = $"{p.Time.ToLocalTime():yyyyMMdd}_{p.SongId}_{p.DifficultyLabel}";
                int m = count[key] = count.GetValueOrDefault(key) + 1;
                if (!pbPlays.Contains(p) && ScreenshotStore.Has(p)) { list.Add((p, $"{key}_p{m}")); }
            }
            return list;
        }

        /// <summary>
        /// window.RSM_PLAYS: every play of the player, newest first, without the time of day (the rows are in the order of the plays).
        /// [local date, chart (index in charts.js, else [title, difficulty, level, song id]), lamp code (lampNames), DJ LEVEL, EX, miss,
        ///  PG, GR, GD, BAD, POOR, CB, FAST, SLOW, gauge %, options (index), end (ends index: 落ち / 閉じた ...), where it ended (DEAD),
        ///  image file name (images/<name>: .jpg, or .png for オリジナルのまま of a PNG screenshot), n of its 自己ベスト更新 row's key (1, 2 ...) when the play is an update,
        ///  DOUBLE BATTLE category (index in db.js + 1; the chart is then the SP chart), the player's comment (PbHtmlComments)]
        /// </summary>
        static string PlaysData(List<PlayRow> plays, List<PbUpdate> updates, Dictionary<PbUpdate, (string key, int n)> keys,
            Dictionary<PlayRow, string> images, Dictionary<(string, string), int> chartIndex, bool comments)
        {
            var pbN = updates.ToDictionary(u => u.Play, u => keys[u].n);
            var ordered = plays.OrderByDescending(p => p.Time).ToList();
            var options = ordered.Select(p => p.Options ?? "").Distinct().OrderBy(o => o, StringComparer.Ordinal).ToList();
            var ends = new List<string> { "" };
            var lamps = ordered.Select(p => p.Lamp).Where(l => l != null).Distinct().ToList();
            var sb = new StringBuilder("window.RSM_PLAYS = {\n");
            sb.Append("\"lampNames\": ").Append(Line(lamps.ToDictionary(l => l, l => Names.LampToClearMark.TryGetValue(l, out var n) ? n : l))).Append(",\n");
            sb.Append("\"options\": ").Append(Line(options)).Append(",\n");
            var rows = ordered.Select(p =>
            {
                var end = PlayEnd.Label(p);
                if (!ends.Contains(end)) { ends.Add(end); }
                object chart = chartIndex.TryGetValue((p.SongId, p.Difficulty), out var ci) ? ci : new object[] { p.Title, p.Difficulty, p.Level, p.SongId };
                int? dbCat = p.Battle ? Array.FindIndex(DoubleBattle.Categories, c => c.code == p.DbCategory) + 1 : null;
                return Row(p.Time.ToLocalTime().ToString("yyyy-MM-dd"), chart, p.Lamp, p.Grade, p.ExScore, p.MissCount,
                    p.PGreat, p.Great, p.Good, p.Bad, p.Poor, p.ComboBreak, p.Fast, p.Slow, p.GaugePercent,
                    options.IndexOf(p.Options ?? ""), end == "" ? null : ends.IndexOf(end), p.EndText == "" ? null : p.EndText,
                    images.TryGetValue(p, out var img) ? img : null, pbN.TryGetValue(p, out var n) ? n : null,
                    dbCat, comments ? p.Comment : null);
            }).ToList();
            sb.Append("\"ends\": ").Append(Line(ends)).Append(",\n");
            AppendRows(sb, "plays", rows, last: true);
            return sb.Append("};\n").ToString();
        }

        /// <summary>
        /// What an export would write, roughly (the export window shows it before writing). The images of the plays that are no update
        /// (PlayImages, PlayImageBytes, NewPlayImages) are counted whether or not they are written (WithPlayImages). The bytes of an image
        /// already in the folder are its file's (kept as it is), the others' NewImageBytes each (ImageSettings.EstimateBytes)
        /// </summary>
        public sealed record Estimate(int Plays, int PbImages, int PlayImages, bool WithPlayImages, long PbImageBytes, long PlayImageBytes,
            long NewImageBytes, long DataBytes, long PlaysDataBytes, long FolderBytes, int NewPbImages, int NewPlayImages)
        {
            public int Images => PbImages + (WithPlayImages ? PlayImages : 0);
            public int NewImages => NewPbImages + (WithPlayImages ? NewPlayImages : 0);
            public long ImageBytes => PbImageBytes + (WithPlayImages ? PlayImageBytes : 0);
            public long Total => DataBytes + PlaysDataBytes + ImageBytes;
        }

        /// <summary>Bytes of a line of data\plays.js, about (measured: 963 KB for 9,296 plays)</summary>
        const int PlayLineBytes = 105;

        /// <summary>
        /// Rough size of the export of the player into outDir with the プレー履歴 tab (plays), its images (playImages) and the image
        /// settings. An image already in outDir\images is kept as it is (its own size) unless refresh; the others are written with the
        /// settings. The data other than plays.js is the size of outDir\data when it is there, else worked out from the number of updates.
        /// Reads the database: call it on the thread that owns it
        /// </summary>
        public static Estimate EstimateSize(ScoreDatabase db, string playerId, string outDir, IEnumerable<string> parts, bool plays, bool playImages,
            ImageSettings format, bool refresh)
        {
            var exported = PartSet(parts);
            List<PlayRow> all;
            bool shown = DoubleBattle.Show;
            DoubleBattle.Show = exported.Contains("DB");
            try { all = db.GetPlays(playerId, null, null, null, null, null).Where(p => exported.Contains(PartOf(p))).ToList(); }
            finally { DoubleBattle.Show = shown; }
            var updates = PbUpdates.Compute(all, db.GetBaselines());
            var keys = PageKeys(updates);
            var wanted = PlayImageNames(all, updates, keys, true);
            string imageDir = null, dataDir = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(outDir))
                {
                    imageDir = Path.Combine(outDir, ImageDir);
                    dataDir = Path.Combine(outDir, "data");
                }
            }
            catch (ArgumentException) { /* not a path */ }
            var existing = imageDir != null && Directory.Exists(imageDir)
                ? Directory.GetFiles(imageDir).Where(f => ImageName.IsMatch(Path.GetFileName(f))).Select(f => new FileInfo(f))
                    .ToDictionary(f => f.Name, f => f.Length, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            /* The images there now (deleted by the export when no longer used) and the ones to write */
            string Existing(string key) => existing.ContainsKey(key + ".jpg") ? key + ".jpg" : existing.ContainsKey(key + ".png") ? key + ".png" : null;
            var has = wanted.Where(w => Existing(w.name) != null || ScreenshotStore.Has(w.play)).ToList();
            long newBytes = format.EstimateBytes();
            int pbImages = 0, playImageCount = 0, newPb = 0, newPlay = 0;
            long pbBytes = 0, playBytes = 0;
            foreach (var (play, name) in has)
            {
                bool kept = !refresh && Existing(name) != null;
                long bytes = kept ? existing[Existing(name)] : newBytes;
                if (!name.Contains("_p")) { pbImages++; pbBytes += bytes; if (!kept) { newPb++; } }
                else { playImageCount++; playBytes += bytes; if (!kept) { newPlay++; } }
            }

            long dataBytes;
            var dataFiles = dataDir != null && Directory.Exists(dataDir) ? Directory.GetFiles(dataDir, "*.js").Select(f => new FileInfo(f)).ToList() : new();
            if (dataFiles.Count > 0)
            {
                dataBytes = dataFiles.Where(f => !f.Name.Equals("plays.js", StringComparison.OrdinalIgnoreCase)).Sum(f => f.Length) + 400_000 /* assets */;
            }
            else
            {
                /* charts.js + scores.js + assets about 1 MB, an update about 70 bytes, an imported AC version about 250 KB */
                dataBytes = 1_000_000 + updates.Count * 70L + db.GetAcImports().Select(a => a.VersionNo).Distinct().Count() * 250_000L;
            }
            long folderBytes = existing.Values.Sum() + dataFiles.Sum(f => f.Length);
            return new Estimate(all.Count, pbImages, playImageCount, plays && playImages, pbBytes, playBytes, newBytes, dataBytes,
                plays ? all.Count * (long)PlayLineBytes : 0, folderBytes, newPb, newPlay);
        }

        /// <summary>1,234 KB / 12.3 MB</summary>
        public static string FormatBytes(long bytes) => bytes < 1_000_000 ? $"{Math.Max(1, (bytes + 500) / 1000):N0} KB"
            : bytes < 100_000_000 ? $"{bytes / 1e6:N1} MB" : $"{bytes / 1e6:N0} MB";
    }

    /// <summary>
    /// Width (px, 0 = as taken; made narrower only) and JPEG quality of the result screenshots of the HTML export, and the presets of
    /// the export window. Quality 0 is オリジナルのまま (Original): the screenshot's file as it is, PNG staying PNG
    /// </summary>
    public sealed record ImageSettings(int Width, int Quality)
    {
        public static readonly ImageSettings Standard = new(1920, 90);
        public static readonly ImageSettings OriginalFile = new(0, 0);
        public static readonly (string name, ImageSettings value)[] Presets =
        {
            ("標準", Standard), ("軽め", new(1600, 80)), ("小さめ", new(1280, 75)), ("オリジナルのまま", OriginalFile),
        };

        public bool Original => Quality == 0;

        public static ImageSettings Of(ClientSettings s) => s.HtmlImageQuality <= 0 ? OriginalFile
            : new(Math.Max(0, s.HtmlImageWidth), Math.Min(s.HtmlImageQuality, 100));

        public override string ToString() => Original ? "撮ったまま。PNG は PNG のまま" : $"{(Width > 0 ? Width + "px" : "元の大きさ")}・品質 {Quality}";

        /// <summary>
        /// Bytes of a 1920×1080 result screen written with these settings, about. Measured on 12 screens: 1920px q90 490 KB, q80 370 KB,
        /// q70 310 KB, 1600px q80 280 KB, 1280px q85 230 KB, q75 180 KB; the width counts as (width / 1920)^1.6
        /// </summary>
        public long EstimateBytes()
        {
            /* A PNG screenshot as it is: 1.2 GB for 849 */
            if (Original) { return 1_450_000; }
            (int q, double f)[] quality = { (100, 2.2), (95, 1.35), (90, 1), (85, 0.86), (80, 0.75), (75, 0.69), (70, 0.63), (60, 0.55), (50, 0.48), (30, 0.36), (1, 0.2) };
            int k = Array.FindIndex(quality, x => x.q <= Quality);
            double factor = k <= 0 ? quality[0].f
                : quality[k - 1].f + (quality[k].f - quality[k - 1].f) * (quality[k - 1].q - Quality) / (quality[k - 1].q - quality[k].q);
            double width = Width > 0 && Width < 1920 ? Width / 1920.0 : 1;
            return (long)(490_000 * factor * Math.Pow(width, 1.6));
        }
    }
}
