namespace BeatLedger
{
    /// <summary>One play that updated at least one of the bests</summary>
    public sealed class PbUpdate
    {
        public PlayRow Play;
        public DateTime Local;
        /// <summary>The chart's first play: no earlier play to compare with, or compared with NO PLAY (never played)</summary>
        public bool First;
        public bool Lamp, Ex, Miss;
        /// <summary>The DJ LEVEL went up (always with an EX score update)</summary>
        public bool Grade;
        public string PrevGrade, NewGrade;
        public string PrevLamp;
        /// <summary>The play's lamp as shown here: the play's own, or DAN for a DAN gauge play survived to the end</summary>
        public string NewLamp;
        public int? PrevEx, PrevMiss;
        /// <summary>What the play was compared with: ゲーム / 基準 / 履歴 (empty for a first record)</summary>
        public string Basis = "";
    }

    /// <summary>
    /// Personal best updates picked from the play table (the 自己ベスト更新 tab and its HTML export): plays that raised the clear lamp,
    /// raised the EX score or lowered the miss count. Each play is compared with, in this order: the game's best just before the play
    /// recorded by the core (prev_*), the player's baseline (score_baseline, an older copy of the scores) for plays after it, the earlier
    /// plays of the same chart. A play with none of them is the chart's first record.
    /// </summary>
    public static class PbUpdates
    {
        /// <summary>Lamp codes from worst to best</summary>
        /// DAN (段位Gクリア) is the tab's own: a play with the DAN gauge survived to the end. The game keeps no lamp for it (the result
        /// shows NO PLAY), so it isn't a clear lamp anywhere else (no DJ POINT either). It ranks between ASSIST CLEAR and EASY CLEAR
        /// (an assist clear can be the easier one), or between FAILED and ASSIST CLEAR when the option is off.
        static readonly string[] DanAboveAssistOrder = { "NP", "F", "AC", "DAN", "EC", "NC", "HC", "EX", "FC", "PFC" };
        static readonly string[] DanBelowAssistOrder = { "NP", "F", "DAN", "AC", "EC", "NC", "HC", "EX", "FC", "PFC" };
        static string[] LampOrder = DanAboveAssistOrder;

        /// <summary>client.json の PbDanAboveAssist (one setting for the tab and the export)</summary>
        public static bool DanAboveAssist
        {
            get => LampOrder == DanAboveAssistOrder;
            set => LampOrder = value ? DanAboveAssistOrder : DanBelowAssistOrder;
        }

        /// <summary>The lamp codes from worst to best as set now (for the HTML export)</summary>
        public static IReadOnlyList<string> LampOrderCodes => LampOrder;

        /// <summary>PFC ranks as FC: INFINITAS keeps a PERFECT as FULLCOMBO, so the game's best stays FC after one</summary>
        public static int LampRank(string lamp) => Math.Min(Math.Max(0, Array.IndexOf(LampOrder, lamp)), Array.IndexOf(LampOrder, "FC"));
        public static string LampName(string lamp) => lamp == "DAN" ? "段位Gクリア" : lamp != null && Names.LampToClearMark.TryGetValue(lamp, out var n) ? n : lamp ?? "";

        /// <summary>
        /// The lamp of a play for this tab: NO PLAY (or no lamp) with a score and a miss count is a DAN gauge play survived to the end
        /// (a DAN gauge play that ran out of gauge has no miss count, like any play ended prematurely)
        /// </summary>
        static string PlayLamp(PlayRow p) =>
            (p.Lamp == null || p.Lamp == "NP") && !p.PrematureEnd && (p.ExScore ?? 0) > 0 && p.MissCount.HasValue && p.Gauge != "EROSION" ? "DAN" : p.Lamp;

        static string N(int? v) => v?.ToString() ?? "-";

        public static readonly string[] GradeOrder = { "F", "E", "D", "C", "B", "A", "AA", "AAA" };

        /// <summary>DJ LEVEL of an EX score: the k-th level from F needs k/9 of the max (notes × 2). null when unknown</summary>
        public static string GradeOf(int? ex, int? notes)
        {
            if (!ex.HasValue || !notes.HasValue || notes <= 0) { return null; }
            int k = 0;
            while (k < 7 && ex.Value * 9 >= notes.Value * 2 * (k + 2)) { k++; }
            return GradeOrder[k];
        }

        /// <summary>client.json の PbShowBest: a field the play didn't update shows the best it was compared with (the best after the play)
        /// beside the play's value, when they differ: 2244（ベスト 2489）. A first record has no best</summary>
        public static bool ShowBest = true;

        /* The best's DJ LEVEL is the play's when the EX score went up, else the one compared with */
        static string BestGrade(PbUpdate u) => u.Ex ? u.NewGrade : u.PrevGrade;

        /// <summary>Whether the field shows the best beside the play's value (shown in gray)</summary>
        public static bool LampHasBest(PbUpdate u) => ShowBest && !u.First && !u.Lamp && u.PrevLamp != null && LampRank(u.PrevLamp) != LampRank(u.NewLamp);
        public static bool GradeHasBest(PbUpdate u) => ShowBest && !u.First && !u.Grade && BestGrade(u) is string g && g != (u.NewGrade ?? u.Play.Grade);
        public static bool ExHasBest(PbUpdate u) => ShowBest && !u.First && !u.Ex && u.PrevEx.HasValue && u.PrevEx != u.Play.ExScore;
        public static bool MissHasBest(PbUpdate u) => ShowBest && !u.First && !u.Miss && u.PrevMiss.HasValue && u.PrevMiss != u.Play.MissCount;

        static string WithBest(string play, string best) => $"{play}（ベスト {best}）";

        public static string GradeText(PbUpdate u) => u.Grade && !u.First ? $"{u.PrevGrade} → {u.NewGrade}"
            : GradeHasBest(u) ? WithBest(u.NewGrade ?? u.Play.Grade ?? "-", BestGrade(u)) : u.NewGrade ?? u.Play.Grade ?? "";

        /// <summary>The 自己ベスト更新 tab's lamp cell (the clear marks as the 表示設定 writes them)</summary>
        public static string LampText(PbUpdate u) => u.Lamp && !u.First ? $"{ShownLamp(u.PrevLamp)} → {ShownLamp(u.NewLamp)}"
            : LampHasBest(u) ? WithBest(ShownLamp(u.NewLamp), ShownLamp(u.PrevLamp)) : ShownLamp(u.NewLamp);

        static string ShownLamp(string lamp) => ColumnLayout.ClearMarkText(LampName(lamp));

        public static string ExText(PbUpdate u) => u.Ex && !u.First ? $"{N(u.PrevEx)} → {N(u.Play.ExScore)}（+{u.Play.ExScore - (u.PrevEx ?? 0)}）"
            : ExHasBest(u) ? WithBest(N(u.Play.ExScore), N(u.PrevEx)) : N(u.Play.ExScore);

        public static string MissText(PbUpdate u) => u.Miss && !u.First
            ? u.PrevMiss.HasValue ? $"{u.PrevMiss} → {u.Play.MissCount}（-{u.PrevMiss - u.Play.MissCount}）" : $"- → {u.Play.MissCount}"
            : MissHasBest(u) ? WithBest(N(u.Play.MissCount), N(u.PrevMiss)) : N(u.Play.MissCount);

        public static string Kinds(PbUpdate u)
        {
            var kinds = new List<string>();
            if (u.Lamp) { kinds.Add("ランプ"); }
            if (u.Grade) { kinds.Add("DJレベル"); }
            if (u.Ex) { kinds.Add("スコア"); }
            if (u.Miss) { kinds.Add("ミス"); }
            return (u.First ? "初記録: " : "") + string.Join("・", kinds);
        }

        static (string lamp, int? ex, int? miss) Better((string lamp, int? ex, int? miss) a, (string lamp, int? ex, int? miss) b) => (
            LampRank(b.lamp) > LampRank(a.lamp) ? b.lamp : a.lamp,
            (b.ex ?? -1) > (a.ex ?? -1) ? b.ex : a.ex,
            b.miss.HasValue && (!a.miss.HasValue || b.miss < a.miss) ? b.miss : a.miss);

        /// <summary>
        /// Walks the plays oldest first and keeps the best lamp / EX score / miss count by player and chart.
        /// Plays ended prematurely are skipped (the game does not keep them as the best either).
        /// </summary>
        public static List<PbUpdate> Compute(List<PlayRow> plays,
            (Dictionary<(string id, string song, string diff), (string lamp, int ex, int? miss)> scores, Dictionary<string, DateTime> takenAt) baselines)
        {
            var best = new Dictionary<(string, string, string), (string lamp, int? ex, int? miss)>();
            var baselined = new HashSet<(string, string, string)>();
            /* Charts with a DAN gauge clear: the game's best (prev_*) never has it, so it is kept here */
            var danCleared = new HashSet<(string, string, string)>();
            var result = new List<PbUpdate>();
            foreach (var p in plays.OrderBy(p => p.Time))
            {
                /* H-RANDOM: the game keeps no best for it, so it is not a personal best (play history only). DOUBLE BATTLE: the game keeps
                   none either, compared with the earlier DB plays of the same category only (DoubleBattle; its lamp and miss count are the
                   client's). A play ended before the end (closed on the HARD gauge, DEAD on the result screen) still counts: the game keeps its EX
                   score and FAILED lamp. It has no miss count, so the miss count isn't compared. (A quick retry isn't recorded at all:
                   no result screen, and the game keeps nothing of it) */
                if ((p.Hran || p.Special != null) && !p.Battle) { continue; }
                var key = (p.InfinitasId, p.SongId, p.Battle ? p.Difficulty + "/" + p.DbCategory : p.Difficulty);
                var lamp = PlayLamp(p);
                bool known = best.TryGetValue(key, out var b);
                string basis = "履歴";
                if (p.PrevLamp != null)
                {
                    /* The game's own best just before the play: includes plays before the history and plays Reflux missed */
                    b = (p.PrevLamp, p.PrevExScore, p.PrevMissCount);
                    if (danCleared.Contains(key) && LampRank(b.lamp) < LampRank("DAN")) { b.lamp = "DAN"; }
                    known = true;
                    basis = "ゲーム";
                    baselined.Add(key);
                }
                else if (!p.Battle && !baselined.Contains(key) && baselines.takenAt.TryGetValue(p.InfinitasId, out var at) && p.Time >= at)
                {
                    /* First play of the chart after the baseline: the baseline holds every play before it (charts missing from it were unplayed) */
                    baselined.Add(key);
                    var s = baselines.scores.TryGetValue(key, out var v) ? (v.lamp, (int?)v.ex, v.miss) : ("NP", (int?)0, (int?)null);
                    if (s.Item1 == "NP" && s.Item2 == 0) { s.Item3 = null; }
                    b = known ? Better(b, s) : s;
                    known = true;
                    basis = "基準";
                }
                PbUpdate u;
                if (!known)
                {
                    u = new PbUpdate { First = true, Lamp = LampRank(lamp) > 0, Ex = (p.ExScore ?? 0) > 0, Miss = p.MissCount.HasValue };
                    b = ("NP", null, null);
                    basis = "";
                }
                else
                {
                    u = new PbUpdate
                    {
                        Lamp = LampRank(lamp) > LampRank(b.lamp),
                        Ex = p.ExScore.HasValue && p.ExScore > (b.ex ?? 0),
                        Miss = p.MissCount.HasValue && (!b.miss.HasValue || p.MissCount < b.miss),
                        /* Compared with NO PLAY (never played before, per the game or the baseline): the chart's first play */
                        First = LampRank(b.lamp) == 0 && (b.ex ?? 0) == 0,
                    };
                }
                /* DJ LEVEL from the EX scores (the one compared with has no DJ LEVEL of its own) */
                var newGrade = GradeOf(p.ExScore, p.Notes) ?? p.Grade;
                var prevGrade = GradeOf(b.ex, p.Notes);
                u.Grade = u.Ex && newGrade != null && (u.First ? newGrade != "F"
                    : prevGrade != null && Array.IndexOf(GradeOrder, newGrade) > Array.IndexOf(GradeOrder, prevGrade));
                if (u.Lamp || u.Ex || u.Miss)
                {
                    u.PrevGrade = prevGrade;
                    u.NewGrade = newGrade;
                    u.Play = p;
                    u.Local = p.Time.ToLocalTime();
                    u.PrevLamp = b.lamp;
                    u.NewLamp = lamp;
                    u.PrevEx = b.ex;
                    u.PrevMiss = b.miss;
                    u.Basis = basis;
                    result.Add(u);
                }
                if (u.Lamp && lamp == "DAN") { danCleared.Add(key); }
                best[key] = (u.Lamp ? lamp : b.lamp, u.Ex ? p.ExScore : b.ex, u.Miss ? p.MissCount : b.miss);
            }
            return result;
        }
    }
}
