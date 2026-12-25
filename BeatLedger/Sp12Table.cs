using System.Text.Json;

using BeatLedger.Plugins;
using Microsoft.Data.Sqlite;

namespace BeatLedger
{
    /// <summary>
    /// The SP☆12 reference table (https://iidx-sp12.github.io/, ☆12参考表): 地力 / 個人差 F .. S+ for the normal and the hard clear of
    /// each chart. The page builds its table from songs.json (a public GitHub Pages repository, no robots.txt), read once when the
    /// player asks, or from a saved songs.json. Kept in the sp12_tier table; the SP trees get a group for ノマゲ and ハード
    /// </summary>
    static class Sp12Table
    {
        const string Table = "sp12_tier";
        const string PageUrl = "https://iidx-sp12.github.io/";
        const string JsonUrl = "https://iidx-sp12.github.io/songs.json";

        /// <summary>(song, chart) → the ratings, loaded on every reload of the views</summary>
        static Dictionary<(string, string), (string normal, double? normalValue, string hard, double? hardValue)> ratings = new();
        static HashSet<int> levels = new();

        public static void Initialize(IClientHost host)
        {
            host.AddFolderGroups(Groups);
            host.OnReload(c => levels = DifficultyTables.RatedLevels(c, Table));
            host.OnReload(c => ratings = DifficultyTables.Rows(c, $"SELECT song_id, difficulty, normal, normal_value, hard, hard_value FROM {Table} WHERE song_id IS NOT NULL")
                .GroupBy(r => ((string)r[0], (string)r[1])).ToDictionary(g => g.Key, g =>
                {
                    var r = g.First();
                    return ((string)r[2], r[3] == null ? (double?)null : Convert.ToDouble(r[3]), (string)r[4], r[5] == null ? (double?)null : Convert.ToDouble(r[5]));
                }));
            /* Right of Lv, in the folders of ☆12 charts only */
            var normal = new ScoreColumn
            {
                Header = "参考表N", Width = 85, NextToLevel = true, ShownFor = DifficultyTables.ShownForRatedLevels(() => levels, r => ratings.ContainsKey((r.SongId, r.Difficulty))), ShownNote = DifficultyTables.Sp12Note,
                Text = r => ratings.TryGetValue((r.SongId, r.Difficulty), out var x) ? x.normal : null,
                SortKey = r => ratings.TryGetValue((r.SongId, r.Difficulty), out var x) && x.normalValue is double v ? v : -1,
            };
            var hard = new ScoreColumn
            {
                Header = "参考表H", Width = 85, NextToLevel = true, ShownFor = DifficultyTables.ShownForRatedLevels(() => levels, r => ratings.ContainsKey((r.SongId, r.Difficulty))), ShownNote = DifficultyTables.Sp12Note,
                Text = r => ratings.TryGetValue((r.SongId, r.Difficulty), out var x) ? x.hard : null,
                SortKey = r => ratings.TryGetValue((r.SongId, r.Difficulty), out var x) && x.hardValue is double v ? v : -1,
            };
            host.AddScoreColumn(normal);
            host.AddScoreColumn(hard);
            host.AddDifficultyTable(new DifficultyTable
            {
                Key = "sp12", Columns = new[] { normal, hard },
                Title = "☆12参考表", PlaySide = "SP☆12", Url = PageUrl,
                Description = "ノマゲ・ハードの地力／個人差 F〜S+",
                Current = c => DifficultyTables.Current(c, Table),
                Delete = c => DifficultyTables.Exec(c, $"DELETE FROM {Table}"),
                Import = owner => ShowImport(host, owner),
            });
        }

        /// <summary>By grade as the site sorts them (its value: 個人差 half a step below 地力): 個人差F, 地力F, 個人差E .. 個人差S+, 地力S+, then the charts not rated</summary>
        static IEnumerable<PluginFolderGroup> Groups(SqliteConnection c)
        {
            string In(string where) => $"(song_id, difficulty) IN (SELECT song_id, difficulty FROM {Table} WHERE song_id IS NOT NULL AND {where})";
            foreach (var (col, name) in new[] { ("normal", "☆12参考表:ノマゲ"), ("hard", "☆12参考表:ハード") })
            {
                var labels = DifficultyTables.Rows(c, $"SELECT {col}, MIN({col}_value) FROM {Table} WHERE song_id IS NOT NULL AND {col} IS NOT NULL GROUP BY {col}")
                    .Select(r => (label: (string)r[0], value: r[1] == null ? 0 : Convert.ToDouble(r[1])))
                    .OrderBy(x => x.value).ThenBy(x => x.label, StringComparer.Ordinal).ToList();
                var folders = labels.Select(x => new PluginFolder { Name = x.label, Condition = In($"{col} = '{x.label.Replace("'", "''")}'") }).ToList();
                if (DifficultyTables.Rows(c, $"SELECT 1 FROM {Table} WHERE song_id IS NOT NULL AND {col} IS NULL LIMIT 1").Count > 0)
                {
                    folders.Add(new PluginFolder { Name = "未評価", Condition = In($"{col} IS NULL") });
                }
                if (folders.Count > 0) { yield return new PluginFolderGroup { Key = "sp12." + col, Name = name, PlaySide = "SP", Folders = folders, DifficultyTable = true }; }
            }
        }

        public sealed record Row(string Name, string Chart, string Normal, double? NormalValue, string Hard, double? HardValue, int? Version);

        /// <summary>The charts of songs.json; empty when it is not that file</summary>
        public static List<Row> Parse(string json)
        {
            var rows = new List<Row>();
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) { return rows; }
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) { continue; }
                string Str(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String && v.GetString().Trim().Length > 0 ? v.GetString().Trim() : null;
                double? Num(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
                var name = Str("name");
                var chart = Str("difficulty");
                if (name == null || chart == null) { continue; }
                var normal = Str("normal");
                var hard = Str("hard");
                rows.Add(new Row(name, chart, normal, normal == null ? null : Num("n_value"), hard, hard == null ? null : Num("h_value"), (int?)Num("version")));
            }
            return rows.GroupBy(r => (r.Name, r.Chart)).Select(g => g.First()).ToList();
        }

        public static DifficultyTables.ImportResult Import(SqliteConnection c, List<Row> rows)
        {
            var charts = DifficultyTables.Rows(c, "SELECT song_id, difficulty FROM chart WHERE play_side = 'SP'").Select(r => ((string)r[0], (string)r[1])).ToHashSet();
            var matcher = new SongMatcher(c);
            var noSong = new List<string>();
            var noChart = new List<string>();
            int matched = 0;
            var now = DateTime.UtcNow.ToString("o");
            using var tx = c.BeginTransaction();
            DifficultyTables.Exec(c, $"DELETE FROM {Table}", tx);
            foreach (var r in rows)
            {
                var label = $"{r.Name} [{r.Chart}]";
                var songId = matcher.Resolve(r.Name);
                string diff = null;
                if (songId == null) { noSong.Add(label); }
                else if (!charts.Contains((songId, "SP" + r.Chart))) { noChart.Add(label); songId = null; }
                else { diff = "SP" + r.Chart; matched++; }
                DifficultyTables.Exec(c, $@"INSERT INTO {Table} (name, chart, song_id, difficulty, normal, normal_value, hard, hard_value, version, imported_at)
                    VALUES ($n, $c, $s, $d, $nl, $nv, $hl, $hv, $v, $at)", tx,
                    ("$n", r.Name), ("$c", r.Chart), ("$s", songId), ("$d", diff), ("$nl", r.Normal), ("$nv", r.NormalValue),
                    ("$hl", r.Hard), ("$hv", r.HardValue), ("$v", r.Version), ("$at", now));
            }
            tx.Commit();
            return new DifficultyTables.ImportResult(rows.Count, matched, noSong, noChart);
        }

        static async Task ShowImport(IClientHost host, IWin32Window owner)
        {
            var (count, at) = await host.WithDatabaseAsync(c => DifficultyTables.Current(c, Table));
            var source = DifficultyTables.AskSource(owner, "☆12参考表の取り込み",
                $"{PageUrl} の SP☆12 の表（ノマゲ・ハードの地力／個人差 F〜S+）を取り込みます。前回の内容は全部置き換わります。", count, at, "保存した songs.json を読む...");
            string json;
            if (source == DialogResult.Yes)
            {
                json = await DifficultyTables.DownloadAsync(host, owner, JsonUrl, "☆12参考表");
                if (json == null) { return; }
            }
            else if (source == DialogResult.No)
            {
                using var open = new OpenFileDialog { Filter = "JSON (*.json)|*.json|すべてのファイル (*.*)|*.*" };
                if (open.ShowDialog(owner) != DialogResult.OK) { return; }
                json = await File.ReadAllTextAsync(open.FileName);
            }
            else { return; }
            List<Row> rows;
            try { rows = Parse(json); }
            catch (JsonException) { rows = new(); }
            if (rows.Count == 0)
            {
                MessageBox.Show(owner, "表のデータが見つかりませんでした（形が変わったのかもしれません）。", "☆12参考表", MessageBoxButtons.OK, MessageBoxIcon.Information);
                host.SetStatus("");
                return;
            }
            var result = await host.WithDatabaseAsync(c => Import(c, rows));
            host.ReloadViews();
            DifficultyTables.ShowReport(owner, "☆12参考表の取り込み", DifficultyTables.Report(result, "曲はあるが INFINITAS にその譜面が無い"));
            host.SetStatus($"☆12参考表: {result.Matched} / {result.Rows} 譜面を取り込みました");
        }
    }
}
