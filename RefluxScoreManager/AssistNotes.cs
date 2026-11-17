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
        /// <summary>Notes taken out, their description, the notes left to judge, and whether that is an estimate</summary>
        public sealed record Result(int Removed, string Label, int Net, bool Estimated);

        /// <summary>
        /// For a play with AUTO SCRATCH / LEGACY NOTE: from the chart's counts when known (exact). Otherwise from the judges of a play
        /// played to the end: PGREAT + GREAT + GOOD + COMBO BREAK is the notes judged, except that a failed charge note end may not be
        /// counted (no-assist plays 2026-11-15: 134 of 147 matched, the rest 1..8 short). LEGACY NOTE has no charge note ends, so it is
        /// taken as exact (2 of 2 matched); AUTO SCRATCH keeps them, so it is an estimate (2 of 2 were 1..2 short). Null otherwise
        /// </summary>
        public static Result Of(PlayRow r)
        {
            if (r.Notes is not int notes || (r.Assist != "AUTO SCRATCH" && r.Assist != "LEGACY NOTE")) { return null; }
            if (r.ChartCounts != null)
            {
                return Removed(r.Assist, r.ChartCounts, r.Battle ? 2 : 1) is { } e ? new Result(e.count, e.label, notes - e.count, false) : null;
            }
            if (r.PrematureEnd || r.PGreat is not int pg || r.Great is not int gr || r.Good is not int gd || r.ComboBreak is not int cb) { return null; }
            int judged = pg + gr + gd + cb, removed = notes - judged;
            if (removed < 0) { return null; }
            return r.Assist == "LEGACY NOTE"
                ? new Result(removed, $"CN・BSS終点 {removed}", judged, false)
                : new Result(removed, $"≈皿 {removed}", judged, true);
        }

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
