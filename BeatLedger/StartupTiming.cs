using System.Diagnostics;

namespace BeatLedger
{
    /// <summary>
    /// How long each step of the start took (from Main to the views filled after the first sync), written to the log once, so a
    /// slow start can be traced to its step. Steps measured by Mark (since the previous mark) or Measure (one piece of work)
    /// </summary>
    static class StartupTiming
    {
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static readonly List<string> parts = new();
        static long last;
        static bool done;

        public static bool Running => !done;

        /// <summary>The time since the previous mark, as a step</summary>
        public static void Mark(string step)
        {
            if (done) { return; }
            long now = clock.ElapsedMilliseconds;
            parts.Add($"{step} {now - last}");
            last = now;
        }

        /// <summary>The time of one piece of work, as a step (not moving the mark)</summary>
        public static T Measure<T>(string step, Func<T> work)
        {
            if (done) { return work(); }
            var sw = Stopwatch.StartNew();
            try { return work(); }
            finally { parts.Add($"{step} {sw.ElapsedMilliseconds}"); }
        }

        public static void Measure(string step, Action work) => Measure(step, () => { work(); return 0; });

        /// <summary>A step measured elsewhere (not moving the mark)</summary>
        public static void Add(string step, long ms)
        {
            if (!done) { parts.Add($"{step} {ms}"); }
        }

        /// <summary>Writes the steps to the log (once)</summary>
        public static void Finish(string end)
        {
            if (done) { return; }
            Mark(end);
            done = true;
            AppLog.Write("BeatLedger", $"起動の時間（ms）: 計 {clock.ElapsedMilliseconds}: {string.Join(", ", parts)}");
        }
    }
}
