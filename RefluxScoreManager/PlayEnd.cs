namespace Reflux.ScoreManager
{
    /// <summary>
    /// How a play ended before the end: the gauge ran out ("dead"), the player closed it ("quit") or left 50 or more notes in a
    /// row unhit ("idle"). The core tells them apart from 2026-11-15 (resultKind, from the end state in the judge data).
    /// For older plays it is inferred only where it is sure:
    ///  - a gauge that can't run out mid-song (OFF / ASSIST EASY / EASY) with fewer than 50 POOR (so not left unhit) → quit
    ///  - HARD / EX HARD with fewer BAD + POOR than the fewest that can empty the gauge → quit. HARD loses at most 10 % per
    ///    BAD / POOR and half below 30 %, so it takes at least 13; EX HARD loses at most 20 %, at least 5
    ///  - otherwise unknown (null)
    /// </summary>
    public static class PlayEnd
    {
        const int HardMinMisses = 13, ExHardMinMisses = 5, IdleNotes = 50;

        /// <summary>dead / quit when sure, else null. Only for plays ended prematurely</summary>
        public static string Infer(string gauge, int? bad, int? poor)
        {
            if (bad == null || poor == null) { return null; }
            if (gauge is "OFF" or "ASSIST EASY" or "EASY") { return poor < IdleNotes ? "quit" : null; }
            int misses = bad.Value + poor.Value;
            return gauge switch
            {
                "HARD" when misses < HardMinMisses => "quit",
                "EX HARD" when misses < ExHardMinMisses => "quit",
                _ => null,
            };
        }

        /// <summary>The play history's 途中終了 column</summary>
        public static string Label(PlayRow r) => !r.PrematureEnd ? "" : r.ResultKind switch
        {
            "dead" => "落ち",
            "quit" => "閉じた",
            "idle" => "放置",
            _ => "途中",
        };
    }
}
