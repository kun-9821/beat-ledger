namespace Reflux.ScoreManager
{
    /// <summary>
    /// Notes an assist option takes out of judging, from the chart's counts (chart_notes, read by the core from the chart the game
    /// loaded). The chart in memory is the one as authored, so the counts are the same whatever the options.
    /// AUTO SCRATCH: every scratch note and the end of each backspin scratch (Acid Pumper SPA 2026-11-15: 68 + 5 out of 1267).
    /// LEGACY NOTE: the end of each charge note and each backspin scratch (Timepiece phase II (CN Ver.) SPN 2026-11-15: 53 out of 501,
    /// the judges added up to 448; Acid Pumper SPA: 120 + 5 out of 1267, the judges added up to 1142).
    /// </summary>
    public static class AssistNotes
    {
        /// <summary>(count, label) of the notes taken out, null when the assist takes none out or the chart's counts aren't known</summary>
        public static (int count, string label)? Removed(string assist, (int scratch, int charge, int backspin)? counts, int factor)
        {
            if (counts is not { } c) { return null; }
            switch (assist)
            {
                case "AUTO SCRATCH":
                    {
                        int n = (c.scratch + c.backspin) * factor;
                        return (n, c.backspin > 0 ? $"皿 {c.scratch * factor}＋BSS終点 {c.backspin * factor}" : $"皿 {n}");
                    }
                case "LEGACY NOTE":
                    {
                        int n = (c.charge + c.backspin) * factor;
                        if (n == 0) { return null; }
                        return (n, c.backspin > 0 ? $"CN終点 {c.charge * factor}＋BSS終点 {c.backspin * factor}" : $"CN終点 {n}");
                    }
                default:
                    return null;
            }
        }

        /// <summary>"scratch,charge,backspin" from the play query, null when absent</summary>
        public static (int scratch, int charge, int backspin)? ParseCounts(string text)
        {
            if (string.IsNullOrEmpty(text)) { return null; }
            var v = text.Split(',');
            return v.Length == 3 && int.TryParse(v[0], out var s) && int.TryParse(v[1], out var c) && int.TryParse(v[2], out var b) ? (s, c, b) : null;
        }
    }
}
