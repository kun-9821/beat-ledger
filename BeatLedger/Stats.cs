namespace BeatLedger
{
    /// <summary>One row of a statistics table. Section rows only have a label.</summary>
    public class StatsRow
    {
        public string Label { get; init; }
        public bool IsSection { get; init; }
        public string[] Values { get; init; }
        /// <summary>Section the row belongs to (for window titles)</summary>
        public string Section { get; init; }
        /// <summary>Charts behind a cell of this row (applied to the column's charts), null when there is nothing to list</summary>
        public Func<ChartRow, bool> Filter { get; init; }
    }

    /// <summary>Statistics table: rows = metrics, columns = categories (+ Total as the last column)</summary>
    public class StatsTable
    {
        public string[] Columns { get; init; }
        public List<StatsRow> Rows { get; } = new();
        /// <summary>Charts of each column, same order as Columns</summary>
        public List<List<ChartRow>> ColumnRows { get; init; }
        /// <summary>True when the rows are a rival's charts</summary>
        public bool Rival { get; set; }

        /// <summary>Charts behind a cell, null when the row has no chart list</summary>
        public List<ChartRow> ChartsOf(StatsRow row, int column) =>
            row?.Filter == null || ColumnRows == null || column < 0 || column >= ColumnRows.Count ? null : ColumnRows[column].Where(row.Filter).ToList();
    }

    public static class StatsCalculator
    {
        /* Display order of the count rows (best first, as in the old Excel sheet) */
        static readonly string[] ClearOrder =
        {
            "PERFECT CLEAR", "FULLCOMBO CLEAR", "EXHARD CLEAR", "HARD CLEAR", "CLEAR", "EASY CLEAR",
            "ASSIST CLEAR", "FAILED", "NO PLAY", "LOCKED", "NOT DISPLAYED",
        };
        static readonly string[] DjLevelOrder = { "MAX", "AAA", "AA", "A", "B", "C", "D", "E", "F", "NO PLAY", "LOCKED", "NOT DISPLAYED" };
        /* Rate rows are cumulative: "HARD CLEAR以上" etc. */
        const int ClearRateRows = 7;   /* PERFECT .. ASSIST CLEAR */
        const int DjLevelRateRows = 9; /* MAX .. F */

        /// <param name="categories">Columns: name and the charts that belong to it</param>
        /// <param name="all">Charts of the Total column (normally the union of the categories)</param>
        /// <param name="includeLocked">Rate denominator: true = all charts, false = unlocked charts only</param>
        /// <param name="doubleBattle">DOUBLE BATTLE charts: no DJ POINT or clear rate rows</param>
        /// <param name="dan">段位Gクリア on: its row between ASSIST CLEAR and FAILED (the rows have the clear mark ScoreDatabase.DanClearName)</param>
        public static StatsTable Build(IReadOnlyList<(string name, List<ChartRow> rows)> categories, List<ChartRow> all, bool includeLocked,
            bool doubleBattle = false, bool dan = false)
        {
            var clearOrder = dan ? ClearOrder.Take(ClearRateRows).Append(ScoreDatabase.DanClearName).Concat(ClearOrder.Skip(ClearRateRows)).ToArray() : ClearOrder;
            int clearRateRows = dan ? ClearRateRows + 1 : ClearRateRows;
            /* includeLocked counts every chart, also NOT DISPLAYED (not shown in the game); otherwise only unlocked, shown charts */
            int Denominator(List<ChartRow> rs) => includeLocked ? rs.Count : Unlocked(rs);
            var denomName = includeLocked ? "分母: 全譜面" : "分母: 解禁済み譜面";
            var cols = categories.Select(c => c.rows).Append(all).ToList();
            var table = new StatsTable { Columns = categories.Select(c => c.name).Append("Total").ToArray(), ColumnRows = cols };

            string section = "";
            void Section(string label)
            {
                section = label;
                table.Rows.Add(new StatsRow { Label = label, IsSection = true });
            }
            void Row(string label, Func<List<ChartRow>, string> value, Func<ChartRow, bool> filter) =>
                table.Rows.Add(new StatsRow { Label = label, Values = cols.Select(value).ToArray(), Section = section, Filter = filter });

            Section(doubleBattle ? "譜面数" : "譜面数・DJ POINT");
            Row("譜面数", rs => rs.Count.ToString("N0"), r => true);
            Row("解禁済み譜面数", rs => Unlocked(rs).ToString("N0"), r => r.ClearMark != "LOCKED" && r.ClearMark != "NOT DISPLAYED");
            if (!doubleBattle)
            {
                Row("1譜面の最大 DJ POINT", rs => Fmt(rs.Max(r => r.DjPoint)), r => r.DjPoint.HasValue);
                Row("DJ POINT 合計（全譜面）", rs => Fmt(rs.Sum(r => r.DjPoint ?? 0)), r => r.DjPoint.HasValue);
                Row("DJ POINT 合計（曲ごとの最高譜面のみ）", rs => Fmt(rs.Where(r => r.IsSongBest).Sum(r => r.DjPoint ?? 0)), r => r.IsSongBest);
            }
            Row("プレー回数の合計", rs => rs.Any(r => r.PlayCount.HasValue) ? rs.Sum(r => r.PlayCount ?? 0).ToString("N0") : "-", r => r.PlayCount > 0);
            if (!doubleBattle) Row("全国クリアレートの平均（値のある譜面）", rs => rs.Any(r => r.ClearRate.HasValue) ? rs.Where(r => r.ClearRate.HasValue).Average(r => r.ClearRate.Value).ToString("F2") + "%" : "-",
                r => r.ClearRate.HasValue);

            Section("クリアマーク");
            foreach (var mark in clearOrder)
            {
                Row(mark, rs => rs.Count(r => r.ClearMark == mark).ToString("N0"), r => r.ClearMark == mark);
            }
            Section($"クリアマーク（以上の割合、{denomName}）");
            for (int i = 0; i < clearRateRows; i++)
            {
                var marks = clearOrder.Take(i + 1).ToHashSet();
                Row($"{clearOrder[i]} 以上", rs => Rate(rs.Count(r => marks.Contains(r.ClearMark)), Denominator(rs)), r => marks.Contains(r.ClearMark));
            }

            Section("DJ LEVEL");
            foreach (var level in DjLevelOrder)
            {
                Row(level, rs => rs.Count(r => r.DjLevel == level).ToString("N0"), r => r.DjLevel == level);
            }
            Section($"DJ LEVEL（以上の割合、{denomName}）");
            for (int i = 0; i < DjLevelRateRows; i++)
            {
                var levels = DjLevelOrder.Take(i + 1).ToHashSet();
                Row($"{DjLevelOrder[i]} 以上", rs => Rate(rs.Count(r => levels.Contains(r.DjLevel)), Denominator(rs)), r => levels.Contains(r.DjLevel));
            }
            return table;
        }

        static int Unlocked(List<ChartRow> rs) => rs.Count(r => r.ClearMark != "LOCKED" && r.ClearMark != "NOT DISPLAYED");
        static string Fmt(double? v) => v.HasValue ? v.Value.ToString("N2") : "-";
        static string Rate(int n, int total) => total == 0 ? "-" : ((double)n / total).ToString("0.00%");

        /// <summary>Chart types that exist in the rows, in the fixed type order (DP has no BEGINNER)</summary>
        public static string[] ChartTypesOf(List<ChartRow> rows) =>
            Names.ChartTypeOrder.Where(t => rows.Any(r => r.ChartType == t)).ToArray();

        /// <summary>Category list "by chart type"</summary>
        public static List<(string, List<ChartRow>)> ByChartType(List<ChartRow> rows, string[] types) =>
            types.Select(t => (t, rows.Where(r => r.ChartType == t).ToList())).ToList();
    }
}
