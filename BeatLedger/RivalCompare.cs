namespace BeatLedger
{
    /// <summary>
    /// ライバル比較: how a chart stands against one rival, the counts of the outcomes, the filter (which charts the list and the
    /// folders' counts take) and its SQL, and a rival's scores as chart rows (the breakdown bars of the rival, the chart lists)
    /// </summary>
    static class RivalCompare
    {
        /// <summary>
        /// One chart against one rival on one axis (clear lamp or EX score): both played → win / draw / lose;
        /// only the rival played (my NO PLAY, LOCKED, NOT DISPLAYED) → TheirsOnly; else Other (only I played, or neither)
        /// </summary>
        public enum Vs { Win, Draw, Lose, TheirsOnly, Other }

        public static readonly Vs[] AllVs = { Vs.Win, Vs.Draw, Vs.Lose, Vs.TheirsOnly, Vs.Other };

        /// <summary>Which charts are compared: every chart, those both played, or those only the rival played</summary>
        public enum Target { All, Both, TheirsOnly }

        /// <summary>
        /// What is compared: the EX score and the clear lamp of a chart, or the song's DJ POINT (DJP: each player's highest chart of the
        /// song on the side, so the two may come from different charts). Score first: rivals are compared by the EX score first in IIDX
        /// </summary>
        public enum Axis { Score, Clear, Djp }

        public static readonly Axis[] Axes = { Axis.Score, Axis.Clear, Axis.Djp };

        public static string AxisName(Axis a) => a switch { Axis.Score => "スコア", Axis.Clear => "クリア", _ => "DJP" };

        /// <summary>What an axis counts: charts, or songs for DJP</summary>
        public static string Unit(Axis a) => a == Axis.Djp ? "曲" : "譜面";

        public static string Name(Vs v) => v switch
        {
            Vs.Win => "勝ち",
            Vs.Draw => "引き分け",
            Vs.Lose => "負け",
            Vs.TheirsOnly => "相手だけプレー済み",
            _ => "比較外（自分だけプレー済み・両方 NO PLAY）",
        };

        public static readonly Color WinFill = Color.FromArgb(40, 115, 215);
        public static readonly Color DrawFill = Color.FromArgb(150, 156, 168);
        public static readonly Color LoseFill = Color.FromArgb(215, 55, 55);
        public static readonly Color TheirsOnlyFill = Color.FromArgb(242, 172, 172);

        public static Color Fill(Vs v) => v switch
        {
            Vs.Win => WinFill,
            Vs.Draw => DrawFill,
            Vs.Lose => LoseFill,
            Vs.TheirsOnly => TheirsOnlyFill,
            _ => LampBars.NoPlayFill,
        };

        /// <summary>Counts of the outcomes of one axis (the charts in each Vs)</summary>
        public sealed class Tally
        {
            readonly int[] counts = new int[AllVs.Length];
            public int this[Vs v] => counts[(int)v];
            public void Add(Vs v) => counts[(int)v]++;
            public int Total => counts.Sum();
            public int Both => this[Vs.Win] + this[Vs.Draw] + this[Vs.Lose];
            /// <summary>The charts a bar counts: those both played (Target.Both), else every chart</summary>
            public int Counted(Target target) => target == Target.Both ? Both : Total;
            public string Text => $"{this[Vs.Win]}勝 {this[Vs.Lose]}敗 {this[Vs.Draw]}分";
        }

        /// <summary>Clear lamp and EX score counts (charts) and the DJP counts (songs) against one rival</summary>
        public sealed record Tallies(Tally Clear, Tally Score, Tally Djp)
        {
            public Tallies() : this(new Tally(), new Tally(), new Tally()) { }
            public Tally Of(Axis a) => a switch { Axis.Score => Score, Axis.Clear => Clear, _ => Djp };
        }

        /// <summary>A rival's DJ POINT of a song: the value and the chart it comes from, with the rival's lamp, DJ LEVEL and EX score there</summary>
        public readonly record struct SongDjp(double djp, string diff, string lamp, string djLevel, int ex, int notes);

        /// <summary>The rivals' DJ POINT of each song of the side: (rival index, song id) → SongDjp</summary>
        public sealed class SongDjps : Dictionary<(int rival, string song), SongDjp> { }

        /// <summary>The DJP mode's rival cell: the chart the rival's DJ POINT comes from, with the rival's lamp and DJ LEVEL there</summary>
        public static ChartRow DjpRow(ChartRow mine, SongDjp t)
        {
            var r = mine.Copy();
            r.Difficulty = t.diff;
            r.ClearMark = MarkOfLamp.GetValueOrDefault(t.lamp ?? "", "NO PLAY");
            r.DjLevel = t.djLevel;
            r.ExScore = t.ex;
            r.Notes = t.notes;
            return r;
        }

        /// <summary>A DJ POINT as the game shows it (two decimals): the DJP outcomes compare these</summary>
        public static double Round2(double? v) => Math.Round(v ?? 0, 2, MidpointRounding.AwayFromZero);

        /// <summary>My DJ POINT of the chart's song (0 when none)</summary>
        public static double MyDjp(ChartRow r) => Round2(r.SongDjPoint);

        /// <summary>The rival's DJ POINT of the song and its chart, null when the rival has none</summary>
        public static SongDjp? TheirDjp(SongDjps map, ChartRow r, int rival) =>
            map != null && map.TryGetValue((rival, r.SongId), out var t) && t.djp > 0 ? t : null;

        /// <summary>A song against a rival on DJP: both have one → win / draw / lose; only the rival → TheirsOnly; else Other</summary>
        public static Vs OfDjp(double mine, double theirs) =>
            theirs <= 0 ? Vs.Other : mine <= 0 ? Vs.TheirsOnly : mine > theirs ? Vs.Win : mine < theirs ? Vs.Lose : Vs.Draw;

        /// <summary>My song's DJ POINT minus the rival's, null unless both have one</summary>
        public static double? DjpGap(SongDjps map, ChartRow r, int rival) =>
            MyDjp(r) is var mine && mine > 0 && TheirDjp(map, r, rival) is { } t ? Round2(mine - t.djp) : null;

        /// <summary>My lamp rank 0 (NO PLAY, LOCKED, NOT DISPLAYED) .. 7 (FULL COMBO, PERFECT), same as ScoreDatabase.LampRank</summary>
        public static int MyRank(ChartRow r)
        {
            int i = Array.IndexOf(Names.ClearMarks, r.ClearMark); /* NOT DISPLAYED, LOCKED, NO PLAY, FAILED .. PERFECT CLEAR */
            return i < 3 ? 0 : Math.Min(i - 2, 7);
        }

        public static int RivalRank(string lamp) => lamp switch
        {
            "F" => 1, "AC" => 2, "EC" => 3, "NC" => 4, "HC" => 5, "EX" => 6, "FC" => 7, "PFC" => 7, _ => 0,
        };

        /// <summary>The rival's score of the chart, null when the rival hasn't played it</summary>
        public static (int ex, string lamp)? Theirs(ChartRow r, int rival) =>
            r.Rivals != null && r.Rivals.TryGetValue(rival, out var s) && RivalRank(s.lamp) > 0 ? s : null;

        /// <summary>The chart against the rival on the clear lamp (score false) or the EX score</summary>
        public static Vs Of(ChartRow r, int rival, bool score)
        {
            int mine = MyRank(r);
            var theirs = Theirs(r, rival);
            if (theirs == null) { return Vs.Other; }
            if (mine == 0) { return Vs.TheirsOnly; }
            int sign = score ? Math.Sign((r.ExScore ?? 0) - theirs.Value.ex) : Math.Sign(mine - RivalRank(theirs.Value.lamp));
            return sign > 0 ? Vs.Win : sign < 0 ? Vs.Lose : Vs.Draw;
        }

        /// <summary>My EX score minus the rival's, null unless both played</summary>
        public static int? Gap(ChartRow r, int rival) =>
            MyRank(r) > 0 && Theirs(r, rival) is { } t ? (r.ExScore ?? 0) - t.ex : null;

        /// <summary>
        /// The counts against every rival: the charts of rows on the clear lamp and the EX score, and the songs of djpRows (each song once,
        /// its DJ POINT from all its charts of the side) on DJP
        /// </summary>
        public static Dictionary<int, Tallies> Count(IEnumerable<ChartRow> rows, IReadOnlyList<RivalInfo> rivals, IEnumerable<ChartRow> djpRows = null,
            SongDjps songDjps = null)
        {
            var map = rivals.ToDictionary(rv => rv.Index, _ => new Tallies());
            foreach (var r in rows)
            {
                foreach (var rv in rivals)
                {
                    var t = map[rv.Index];
                    t.Clear.Add(Of(r, rv.Index, false));
                    t.Score.Add(Of(r, rv.Index, true));
                }
            }
            if (djpRows == null || songDjps == null) { return map; }
            foreach (var song in djpRows.GroupBy(r => r.SongId))
            {
                double mine = song.Max(MyDjp);
                foreach (var rv in rivals)
                {
                    double theirs = songDjps.TryGetValue((rv.Index, song.Key), out var t) ? t.djp : 0;
                    map[rv.Index].Djp.Add(OfDjp(mine, theirs));
                }
            }
            return map;
        }

        /// <summary>The filter of the list and the folders' counts: which charts, and the outcomes of the clear lamp and the EX score</summary>
        /// <param name="Djp">The DJP outcome: used in the DJP mode (the chart scope DJP対象譜面) only, where Clear / Score aren't</param>
        public sealed record Filter(Target Target, Vs? Clear, Vs? Score, bool Or, Vs? Djp = null)
        {
            public static readonly Filter None = new(Target.All, null, null, false);
            /// <summary>The first filter (and the one clearing the charts only the rival played): the charts both played</summary>
            public static readonly Filter Default = new(Target.Both, null, null, false);

            static readonly string[] TargetKeys = { "all", "both", "theirs" };
            static readonly Dictionary<Vs, string> VsKeys = new() { [Vs.Win] = "win", [Vs.Lose] = "lose", [Vs.Draw] = "draw" };
            static Vs? VsOf(string key) => VsKeys.FirstOrDefault(kv => kv.Value == key) is { Value: not null } kv ? kv.Key : null;

            /// <summary>The filter saved in client.json (Default for what it doesn't know)</summary>
            public static Filter Load(ClientSettings s)
            {
                int target = Array.IndexOf(TargetKeys, s.RivalFilterTarget);
                return new(target < 0 ? Target.Both : (Target)target, VsOf(s.RivalFilterClear), VsOf(s.RivalFilterScore), s.RivalFilterOr,
                    VsOf(s.RivalFilterDjp));
            }

            public void Save(ClientSettings s)
            {
                s.RivalFilterTarget = TargetKeys[(int)Target];
                s.RivalFilterClear = Clear is Vs c ? VsKeys[c] : null;
                s.RivalFilterScore = Score is Vs v ? VsKeys[v] : null;
                s.RivalFilterOr = Or;
                s.RivalFilterDjp = Djp is Vs d ? VsKeys[d] : null;
            }
            /// <summary>No filter in the mode (djp: the DJP mode)</summary>
            public bool IsNone(bool djp) => Target == Target.All && (djp ? Djp == null : Clear == null && Score == null);
            public Vs? Of(Axis a) => a switch { Axis.Score => Score, Axis.Clear => Clear, _ => Djp };

            /// <summary>"クリア負け または スコア負け", "DJP負け", "相手だけプレー済み", "両方プレー済み"; null for none</summary>
            public string Text(bool djp)
            {
                if (Target == Target.TheirsOnly) { return "相手だけプレー済み"; }
                var parts = new List<string>();
                if (djp && Djp is Vs d) { parts.Add("DJP" + Name(d)); }
                if (!djp && Score is Vs s) { parts.Add("スコア" + Name(s)); }
                if (!djp && Clear is Vs c) { parts.Add("クリア" + Name(c)); }
                if (parts.Count == 0) { return Target == Target.Both ? "両方プレー済み" : null; }
                return string.Join(Or ? " または " : " かつ ", parts);
            }
        }

        /// <summary>
        /// The filter as an SQL condition on v_chart against a rival of the side, null for none (as ScoreDatabase.RivalOutcomeCondition);
        /// in the DJP mode on the songs' DJ POINT (ScoreDatabase.RivalDjpCondition)
        /// </summary>
        public static string Condition(Filter f, int rival, bool djp)
        {
            if (f.IsNone(djp)) { return null; }
            string Cmp(Vs? v) => v switch
            {
                Vs.Win => "> ",
                Vs.Lose => "< ",
                Vs.Draw => "= ",
                _ => null,
            };
            if (djp) { return ScoreDatabase.RivalDjpCondition(rival, f.Target == Target.TheirsOnly, Cmp(f.Djp)); }
            if (f.Target == Target.TheirsOnly) { return ScoreDatabase.RivalTheirsOnlyCondition(rival); }
            return ScoreDatabase.RivalOutcomeCondition(rival, Cmp(f.Clear), Cmp(f.Score), f.Or);
        }

        static readonly Dictionary<string, string> MarkOfLamp = new()
        {
            ["F"] = "FAILED", ["AC"] = "ASSIST CLEAR", ["EC"] = "EASY CLEAR", ["NC"] = "CLEAR", ["HC"] = "HARD CLEAR",
            ["EX"] = "EXHARD CLEAR", ["FC"] = "FULLCOMBO CLEAR", ["PFC"] = "PERFECT CLEAR",
        };

        /// <summary>DJ LEVEL of an EX score, as v_rival_chart (MAX at the maximum)</summary>
        static string DjLevel(int ex, int notes, string lamp)
        {
            if (ex <= 0) { return lamp == "NP" || RivalRank(lamp) == 0 ? "NO PLAY" : "F"; }
            if (notes <= 0) { return "F"; }
            if (ex >= notes * 2) { return "MAX"; }
            string[] levels = { "AAA", "AA", "A", "B", "C", "D", "E" };
            for (int i = 0; i < levels.Length; i++)
            {
                if ((long)ex * 9 >= (long)notes * 2 * (8 - i)) { return levels[i]; }
            }
            return "F";
        }

        /// <summary>
        /// The chart with the rival's score in place of mine (as a row of v_rival_chart: MyExScore / MyClearMark are mine),
        /// for the rival's breakdown bars and its chart lists
        /// </summary>
        public static ChartRow RivalRow(ChartRow mine, int rival)
        {
            var r = mine.Copy();
            r.MyExScore = mine.ExScore;
            r.MyClearMark = mine.ClearMark;
            r.MissCount = r.PGreat = r.Great = r.Bad = r.Poor = null;
            r.ClearCount = r.PlayCount = null;
            r.DjPoint = r.SongDjPoint = null;
            r.IsSongBest = false;
            r.PackNotPurchased = false;
            if (mine.ClearMark == "NOT DISPLAYED") { r.DjLevel = "NOT DISPLAYED"; r.ExScore = null; return r; }
            if (mine.Rivals != null && mine.Rivals.TryGetValue(rival, out var s) && RivalRank(s.lamp) > 0)
            {
                r.ClearMark = MarkOfLamp[s.lamp];
                r.ExScore = s.ex;
                r.DjLevel = DjLevel(s.ex, mine.Notes, s.lamp);
            }
            else
            {
                r.ClearMark = r.DjLevel = "NO PLAY";
                r.ExScore = null;
            }
            return r;
        }
    }
}
