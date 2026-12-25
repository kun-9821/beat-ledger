using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

using BeatLedger.Plugins;
using Microsoft.Data.Sqlite;

namespace BeatLedger
{
    /// <summary>
    /// CPI (https://cpi.makecir.com/scores/tables): SP☆12 difficulty per clear lamp (EASY / CLEAR / HARD / EXH / FC), as 適正CPI
    /// (the CPI of players who clear it half the time) and 個人差度. The page holds all five tabs; it is read once when the player asks
    /// (the site has no robots.txt and no API), or from the page saved by the browser. Kept in the cpi_sp table; the SP trees get
    /// a group per lamp with folders of 50 CPI
    /// </summary>
    static class CpiTable
    {
        const string Table = "cpi_sp";
        const string PageUrl = "https://cpi.makecir.com/scores/tables";

        /// <summary>Tab id on the page, column prefix, folder group name</summary>
        static readonly (string tab, string col, string name)[] Lamps =
        {
            ("easy", "ec", "CPI:EC"), ("clear", "cl", "CPI:CL"), ("hard", "hc", "CPI:HC"), ("exh", "exh", "CPI:EXH"), ("fc", "fc", "CPI:FC"),
        };
        const int Step = 50;

        /// <summary>(song, chart) → per lamp (as Lamps): 適正CPI and the text when there is none, loaded on every reload of the views</summary>
        static Dictionary<(string, string), (double? value, string note)[]> cpis = new();
        static HashSet<int> levels = new();

        public static void Initialize(IClientHost host)
        {
            host.AddFolderGroups(Groups);
            host.OnReload(c => levels = DifficultyTables.RatedLevels(c, Table));
            host.OnReload(c => cpis = DifficultyTables.Rows(c, $"SELECT song_id, difficulty, {string.Join(", ", Lamps.Select(l => $"{l.col}, {l.col}_note"))} FROM {Table} WHERE song_id IS NOT NULL")
                .GroupBy(r => ((string)r[0], (string)r[1])).ToDictionary(g => g.Key, g =>
                {
                    var r = g.First();
                    return Lamps.Select((_, i) => (r[2 + i * 2] == null ? (double?)null : Convert.ToDouble(r[2 + i * 2]), (string)r[3 + i * 2])).ToArray();
                }));
            /* Right of Lv, in the folders of ☆12 charts only: the value rounded, inf, or - (not computed) */
            var columns = new List<ScoreColumn>();
            for (int i = 0; i < Lamps.Length; i++)
            {
                int lamp = i;
                columns.Add(new ScoreColumn
                {
                    Header = "CPI " + Lamps[i].name.Substring(4), Width = 70, Align = HorizontalAlignment.Right, NextToLevel = true,
                    ShownFor = DifficultyTables.ShownForRatedLevels(() => levels, r => cpis.ContainsKey((r.SongId, r.Difficulty))), ShownNote = DifficultyTables.Sp12Note,
                    Text = r => cpis.TryGetValue((r.SongId, r.Difficulty), out var x) ? (x[lamp].value?.ToString("F0") ?? x[lamp].note) : null,
                    SortKey = r => !cpis.TryGetValue((r.SongId, r.Difficulty), out var x) ? -1.0
                        : x[lamp].value ?? (x[lamp].note == "inf" ? 1e9 : 2e9),
                });
            }
            foreach (var column in columns) { host.AddScoreColumn(column); }
            host.AddDifficultyTable(new DifficultyTable
            {
                Key = "cpi", Columns = columns,
                Title = "CPI", PlaySide = "SP☆12", Url = PageUrl,
                Description = "EASY〜FC の適正CPI（フォルダは 50 刻み）",
                Current = c => DifficultyTables.Current(c, Table),
                Delete = c => DifficultyTables.Exec(c, $"DELETE FROM {Table}"),
                Import = owner => ShowImport(host, owner),
            });
        }

        static IEnumerable<PluginFolderGroup> Groups(SqliteConnection c)
        {
            string In(string where) => $"(song_id, difficulty) IN (SELECT song_id, difficulty FROM {Table} WHERE song_id IS NOT NULL AND {where})";
            foreach (var (_, col, name) in Lamps)
            {
                var folders = DifficultyTables.Rows(c, $"SELECT DISTINCT CAST({col} / {Step} AS INTEGER) FROM {Table} WHERE {col} IS NOT NULL AND song_id IS NOT NULL ORDER BY 1")
                    .Select(r => Convert.ToInt32(r[0]) * Step)
                    .Select(v => new PluginFolder { Name = $"{v}～{v + Step}", Condition = In($"{col} >= {v} AND {col} < {v + Step}") }).ToList();
                foreach (var (note, label) in new[] { ("inf", "inf"), ("-", "算出対象外") })
                {
                    if (DifficultyTables.Rows(c, $"SELECT 1 FROM {Table} WHERE {col}_note = $n AND song_id IS NOT NULL LIMIT 1", ("$n", note)).Count > 0)
                    {
                        folders.Add(new PluginFolder { Name = label, Condition = In($"{col}_note = '{note}'") });
                    }
                }
                if (folders.Count > 0) { yield return new PluginFolderGroup { Key = "cpi." + col, Name = name, PlaySide = "SP", Folders = folders, DifficultyTable = true }; }
            }
        }

        /* ---- Parsing the page ---- */

        public sealed class Row
        {
            public int Id { get; init; }
            public string Title { get; init; }
            /// <summary>Per lamp column: (適正CPI, 個人差度, note)</summary>
            public Dictionary<string, (double? cpi, double? pd, string note)> Values { get; } = new();
        }

        static readonly Regex CellRe = new(@"<a href=""/scores/view/(\d+)"">(.*?)</a>\s*<div class=""small-txt""[^>]*>\s*(.*?)\s*</div>", RegexOptions.Singleline);
        static readonly Regex SuffixRe = new(@"^(.*\S)\s+\[([LHAN])\]$");

        /// <summary>The charts of the page (every tab); empty when it is not the page</summary>
        public static List<Row> Parse(string html)
        {
            var rows = new Dictionary<int, Row>();
            var starts = Lamps.Select(l => html.IndexOf($"<div id=\"{l.tab}\" class=\"tab-pane", StringComparison.Ordinal)).ToArray();
            for (int i = 0; i < Lamps.Length; i++)
            {
                if (starts[i] < 0) { continue; }
                int end = starts.Where(s => s > starts[i]).DefaultIfEmpty(html.Length).Min();
                foreach (Match m in CellRe.Matches(html.Substring(starts[i], end - starts[i])))
                {
                    int id = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    if (!rows.TryGetValue(id, out var row)) { rows[id] = row = new Row { Id = id, Title = WebUtility.HtmlDecode(m.Groups[2].Value).Trim() }; }
                    var parts = m.Groups[3].Value.Split('/').Select(p => p.Trim()).ToArray();
                    double? Num(int k) => k < parts.Length && double.TryParse(parts[k], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && !double.IsInfinity(v) ? v : null;
                    var cpi = Num(0);
                    row.Values[Lamps[i].col] = (cpi, Num(1), cpi == null ? parts[0] : null);
                }
            }
            return rows.Values.OrderBy(r => r.Id).ToList();
        }

        /* ---- Import ---- */

        public static DifficultyTables.ImportResult Import(SqliteConnection c, List<Row> rows)
        {
            /* SP☆12 charts of each song: the page names the chart only when it is not the usual one */
            var lv12 = DifficultyTables.Rows(c, "SELECT song_id, difficulty FROM chart WHERE play_side = 'SP' AND level = 12")
                .GroupBy(r => (string)r[0]).ToDictionary(g => g.Key, g => g.Select(r => (string)r[1]).ToList());
            var matcher = new SongMatcher(c);
            var noSong = new List<string>();
            var noChart = new List<string>();
            int matched = 0;
            var now = DateTime.UtcNow.ToString("o");
            var cols = Lamps.SelectMany(l => new[] { l.col, l.col + "_pd", l.col + "_note" }).ToList();
            using var tx = c.BeginTransaction();
            DifficultyTables.Exec(c, $"DELETE FROM {Table}", tx);
            foreach (var r in rows)
            {
                var m = SuffixRe.Match(r.Title);
                var (baseTitle, suffix) = m.Success ? (m.Groups[1].Value, m.Groups[2].Value) : (r.Title, null);
                var songId = matcher.Resolve(baseTitle);
                string diff = null;
                if (songId == null) { noSong.Add(r.Title); }
                else
                {
                    var charts = lv12.TryGetValue(songId, out var l) ? l : new List<string>();
                    diff = suffix != null ? "SP" + suffix : charts.Count == 1 ? charts[0] : charts.Contains("SPA") ? "SPA" : null;
                    if (diff == null || !charts.Contains(diff)) { noChart.Add(r.Title); songId = null; diff = null; }
                    else { matched++; }
                }
                var args = new List<(string, object)> { ("$id", r.Id), ("$t", r.Title), ("$s", songId), ("$d", diff), ("$at", now) };
                foreach (var (_, col, _) in Lamps)
                {
                    r.Values.TryGetValue(col, out var v);
                    args.Add(("$" + col, v.cpi)); args.Add(("$" + col + "_pd", v.pd)); args.Add(("$" + col + "_note", v.note));
                }
                DifficultyTables.Exec(c, $"INSERT INTO {Table} (cpi_id, title, song_id, difficulty, {string.Join(", ", cols)}, imported_at) " +
                                         $"VALUES ($id, $t, $s, $d, {string.Join(", ", cols.Select(x => "$" + x))}, $at)", tx, args.ToArray());
            }
            tx.Commit();
            return new DifficultyTables.ImportResult(rows.Count, matched, noSong, noChart);
        }

        /* ---- UI ---- */

        static async Task ShowImport(IClientHost host, IWin32Window owner)
        {
            var (count, at) = await host.WithDatabaseAsync(c => DifficultyTables.Current(c, Table));
            var source = DifficultyTables.AskSource(owner, "CPI の取り込み",
                $"{PageUrl} の SP☆12 の難易度表（EASY・CLEAR・HARD・EXH・FC の適正CPI と個人差度）を取り込みます。前回の内容は全部置き換わります。",
                count, at, "保存したページ(.html)を読む...");
            string html;
            if (source == DialogResult.Yes)
            {
                html = await DifficultyTables.DownloadAsync(host, owner, PageUrl, "CPI の難易度表");
                if (html == null) { return; }
            }
            else if (source == DialogResult.No)
            {
                using var open = new OpenFileDialog { Filter = "HTML (*.html;*.htm)|*.html;*.htm|すべてのファイル (*.*)|*.*" };
                if (open.ShowDialog(owner) != DialogResult.OK) { return; }
                html = await File.ReadAllTextAsync(open.FileName);
            }
            else { return; }
            var rows = Parse(html);
            if (rows.Count == 0)
            {
                MessageBox.Show(owner, "難易度表が見つかりませんでした（ページの形が変わったのかもしれません）。", "CPI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                host.SetStatus("");
                return;
            }
            var result = await host.WithDatabaseAsync(c => Import(c, rows));
            host.ReloadViews();
            DifficultyTables.ShowReport(owner, "CPI の取り込み", DifficultyTables.Report(result, "INFINITAS にその譜面（SP☆12）が無い"));
            host.SetStatus($"CPI: {result.Matched} / {result.Rows} 譜面を取り込みました");
        }
    }
}
