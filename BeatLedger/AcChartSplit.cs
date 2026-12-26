using System.Text;

namespace BeatLedger
{
    /// <summary>
    /// Charts that differ between INFINITAS and the arcade (same song and difficulty, another chart: a revival with new charts ...).
    /// AC比較 doesn't compare them: the view shows an INFINITAS-only row and an arcade-only row (ScoreDatabase.RefreshAcSplits → ac_split).
    /// The arcade CSV has no notes, so this is a list:
    ///   ac-different-charts.tsv       next to the exe, shipped with the client: "song_id &lt;TAB&gt; difficulty (or *) [&lt;TAB&gt; memo]"
    ///   ac-different-charts.user.tsv  in the data folder, the user's corrections (right-click in AC比較), wins over the bundled list:
    ///                                 "song_id &lt;TAB&gt; difficulty &lt;TAB&gt; different | same [&lt;TAB&gt; memo]"
    /// An arcade EX score over the INFINITAS chart's maximum (notes × 2) also splits the chart, unless the user says "same".
    /// </summary>
    public sealed class AcChartSplits
    {
        public const string BundledFileName = "ac-different-charts.tsv";
        public const string UserFileName = "ac-different-charts.user.tsv";
        public static string BundledPath => Path.Combine(AppPaths.ExeDirectory, BundledFileName);
        public static string UserPath => AppPaths.Data(UserFileName);

        /// <summary>Why a chart is split (ac_split.reason); Same: the user says the charts are the same (not split)</summary>
        public const string Bundled = "bundled", User = "user", Auto = "auto", Same = "same";

        const string Different = "different", AllCharts = "*";

        /// <summary>Bundled entries: (song, difficulty or "*" for all)</summary>
        public HashSet<(string songId, string difficulty)> BundledCharts { get; } = new();
        /// <summary>The user's entries: (song, difficulty) → true = different, false = same</summary>
        public Dictionary<(string songId, string difficulty), bool> UserCharts { get; } = new();
        public List<string> Warnings { get; } = new();

        public static AcChartSplits Load()
        {
            var s = new AcChartSplits();
            foreach (var (cols, where) in Lines(BundledPath))
            {
                if (cols.Length < 2 || cols[0].Length != 5 || !ValidDifficulty(cols[1])) { s.Warnings.Add($"{where}: 形式が違います"); continue; }
                s.BundledCharts.Add((cols[0], cols[1]));
            }
            foreach (var (cols, where) in Lines(UserPath))
            {
                if (cols.Length < 3 || cols[0].Length != 5 || !ValidDifficulty(cols[1]) || cols[2] is not (Different or Same))
                {
                    s.Warnings.Add($"{where}: 形式が違います");
                    continue;
                }
                s.UserCharts[(cols[0], cols[1])] = cols[2] == Different;
            }
            return s;
        }

        static bool ValidDifficulty(string d) => d == AllCharts || (d.Length == 3 && Names.ChartTypes.ContainsKey(d[2]) && d[..2] is "SP" or "DP");

        static IEnumerable<(string[] cols, string where)> Lines(string path)
        {
            if (!File.Exists(path)) { yield break; }
            int no = 0;
            foreach (var line in File.ReadLines(path, Encoding.UTF8))
            {
                no++;
                var l = line.TrimStart('\uFEFF').TrimEnd('\r');
                if (l.Length == 0 || l[0] == '#' || l.StartsWith("song_id\t", StringComparison.Ordinal)) { continue; }
                yield return (l.Split('\t').Select(c => c.Trim()).ToArray(), $"{Path.GetFileName(path)} {no} 行目");
            }
        }

        static bool Matches(HashSet<(string, string)> set, string songId, string difficulty) =>
            set.Contains((songId, difficulty)) || set.Contains((songId, AllCharts));

        /// <summary>
        /// The reason of each chart (of <paramref name="charts"/>: every chart on either side) that is split, plus Same where the user's
        /// "same" overrides the bundled list or the EX check. <paramref name="overMax"/>: charts whose arcade EX exceeds the INFINITAS maximum
        /// </summary>
        public Dictionary<(string songId, string difficulty), string> Resolve(IEnumerable<(string songId, string difficulty)> charts,
            ISet<(string songId, string difficulty)> overMax)
        {
            var result = new Dictionary<(string, string), string>();
            foreach (var key in charts.Distinct())
            {
                string reason = Matches(BundledCharts, key.songId, key.difficulty) ? Bundled : overMax.Contains(key) ? Auto : null;
                if (UserCharts.TryGetValue(key, out var different) || UserCharts.TryGetValue((key.songId, AllCharts), out different))
                {
                    /* User only where the user's line splits what wouldn't be split anyway: ByDefault tells the two apart */
                    reason = different ? reason ?? User : reason == null ? null : Same;
                }
                if (reason != null) { result[key] = reason; }
            }
            return result;
        }

        /// <summary>
        /// Record the user's choice for a chart: the line of the chart is replaced (no line when the choice is what the bundled list and
        /// the EX check already give: <paramref name="byDefault"/>)
        /// </summary>
        public static void SetUser(string songId, string difficulty, bool different, bool byDefault, string memo)
        {
            var path = UserPath;
            var lines = File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8).ToList() : new List<string>();
            if (lines.Count == 0)
            {
                lines.Add("# Beat Ledger - corrections of ac-different-charts.tsv by the user (this file wins)");
                lines.Add("# Columns (tab separated): song_id <TAB> difficulty <TAB> different | same <TAB> memo. UTF-8.");
                lines.Add("song_id\tdifficulty\tkind\tmemo");
            }
            lines.RemoveAll(l => l.Length > 0 && l[0] != '#' && l.Split('\t') is var c && c.Length >= 2 && c[0] == songId && c[1] == difficulty);
            if (different != byDefault)
            {
                lines.Add($"{songId}\t{difficulty}\t{(different ? Different : Same)}\t{(memo ?? "").Replace('\t', ' ')}");
            }
            File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        }

        /// <summary>Whether a chart of this reason (ac_split.reason, null when not there) is split without the user's line</summary>
        public static bool ByDefault(string reason) => reason is Bundled or Auto or Same;
    }
}
