namespace BeatLedger
{
    /// <summary>
    /// Stacked bars of charts by clear lamp or by DJ LEVEL, the best on the left: the kinds and their colors, the layout of a bar's
    /// segments, their painting and tooltip. Shared by 曲スコア一覧's breakdown (FolderBreakdown) and the statistics' bars (StatsBars).
    /// The HTML export has the same colors (RSM.BD_LAMPS / RSM.BD_DJ in common.js)
    /// </summary>
    static class LampBars
    {
        /// <summary>One segment kind: the name, the short text in the bar, the fill and the marks it counts</summary>
        /// <remarks>Long: the text in the bar when it fits (else Short)</remarks>
        public record Part(string Name, string Short, Color Fill, string[] Marks, bool Ranked = true, string Long = null);

        /// <summary>A share right of the statistics' bars. OrBetter: "EASY 以上" (false: the name alone, PLAYED / MAX). Default: shown until 右の割合 is changed</summary>
        public record Share(string Name, string Short, Func<ChartRow, bool> Test, bool OrBetter = true, bool Default = true)
        {
            /// <summary>The column's heading: "EASY以上", "PLAYED"</summary>
            public string Head => OrBetter ? Short + "以上" : Short;
            /// <summary>In a menu, tooltip or title: "EASY 以上", "PLAYED"</summary>
            public string Text => OrBetter ? Short + " 以上" : Short;
        }

        /// <summary>A segment as laid out: the part, its charts, the charts of it and better, the counted charts of the bar, the rectangle</summary>
        public record Segment(Part Part, List<ChartRow> Rows, int AtLeast, int Total, Rectangle Rect, string Bar);

        public const string LampBar = "クリアランプ";
        public const string DjBar = "DJ LEVEL";
        public const string LockedName = "未解禁";
        public static readonly string[] LockedMarks = { "LOCKED", "NOT DISPLAYED" };
        public static readonly Color NoPlayFill = Color.FromArgb(222, 226, 232);
        public static readonly Color LockedFill = Color.FromArgb(242, 243, 246);
        static readonly Color EdgeColor = Color.FromArgb(200, 204, 212);

        public static readonly Part[] Lamps =
        {
            /* PERFECT counts as FC: the game keeps no PERFECT and lights the folder FC (as the folder lamps and DJ POINT) */
            new("FULLCOMBO CLEAR", "FC", Color.FromArgb(0, 155, 165), new[] { "FULLCOMBO CLEAR", "PERFECT CLEAR" }),
            new("EXHARD CLEAR", "EXH", Color.FromArgb(235, 185, 0), new[] { "EXHARD CLEAR" }),
            new("HARD CLEAR", "HARD", Color.FromArgb(215, 45, 45), new[] { "HARD CLEAR" }),
            new("CLEAR", "CLEAR", Color.FromArgb(30, 110, 230), new[] { "CLEAR" }),
            new("EASY CLEAR", "EASY", Color.FromArgb(65, 165, 50), new[] { "EASY CLEAR" }),
            new("ASSIST CLEAR", "ASSIST", Color.FromArgb(145, 85, 215), new[] { "ASSIST CLEAR" }),
            /* 統計 with 段位Gクリア on only (its rows get this clear mark; elsewhere no chart has it, so the part never shows) */
            new(ScoreDatabase.DanClearName, "段位G", Color.FromArgb(190, 135, 85), new[] { ScoreDatabase.DanClearName }),
            new("FAILED", "FAILED", Color.FromArgb(110, 115, 125), new[] { "FAILED" }),
            new("NO PLAY", "NO PLAY", NoPlayFill, new[] { "NO PLAY" }, false),
            new(LockedName, LockedName, LockedFill, LockedMarks, false),
        };

        public static readonly Part[] DjLevels =
        {
            /* MAX counts in AAA (as PERFECT in FC): the segment is every AAA and MAX, split in its tooltip into MAX, MAX- and AAA+ */
            new("AAA以上", "AAA", Color.FromArgb(215, 160, 0), new[] { "MAX", "AAA" }, Long: "AAA以上"),
            new("AA", "AA", Color.FromArgb(145, 155, 175), new[] { "AA" }),
            new("A", "A", Color.FromArgb(40, 140, 80), new[] { "A" }),
            new("B", "B", Color.FromArgb(70, 120, 190), new[] { "B" }),
            new("C", "C", Color.FromArgb(110, 150, 205), new[] { "C" }),
            new("D", "D", Color.FromArgb(145, 172, 215), new[] { "D" }),
            new("E", "E", Color.FromArgb(175, 193, 225), new[] { "E" }),
            new("F", "F", Color.FromArgb(200, 210, 232), new[] { "F" }),
            new("NO PLAY", "NO PLAY", NoPlayFill, new[] { "NO PLAY" }, false),
            new(LockedName, LockedName, LockedFill, LockedMarks, false),
        };

        /// <summary>The parts of a bar, and the mark of a chart they are matched by</summary>
        public static Part[] PartsOf(string bar) => bar == DjBar ? DjLevels : Lamps;
        public static Func<ChartRow, string> MarkOf(string bar) => bar == DjBar ? r => r.DjLevel : r => r.ClearMark;

        public static bool IsLocked(ChartRow r) => LockedMarks.Contains(r.ClearMark);

        /// <summary>MAX-: AAA past the half way to MAX (EX ≥ 17/18 of the maximum, as the folder lamps), or MAX</summary>
        public static bool IsMaxMinus(ChartRow r) =>
            r.DjLevel == "MAX" || (r.DjLevel == "AAA" && r.Notes > 0 && (long)(r.ExScore ?? 0) * 18 >= (long)r.Notes * 2 * 17);

        static Func<ChartRow, bool> Marks(params string[] marks) => r => marks.Contains(r.ClearMark);
        static Func<ChartRow, bool> Levels(params string[] levels) => r => levels.Contains(r.DjLevel);

        /// <summary>The shares right of the bars: PLAYED, ASSIST .. EXHARD, FC or better (PERFECT as FC); PLAYED, B .. MAX-, MAX</summary>
        public static readonly Share[] LampShares =
        {
            new("PLAYED", "PLAYED", Marks("FAILED", ScoreDatabase.DanClearName, "ASSIST CLEAR", "EASY CLEAR", "CLEAR", "HARD CLEAR", "EXHARD CLEAR", "FULLCOMBO CLEAR", "PERFECT CLEAR"), false, false),
            new("ASSIST CLEAR", "ASSIST", Marks("ASSIST CLEAR", "EASY CLEAR", "CLEAR", "HARD CLEAR", "EXHARD CLEAR", "FULLCOMBO CLEAR", "PERFECT CLEAR")),
            new("EASY CLEAR", "EASY", Marks("EASY CLEAR", "CLEAR", "HARD CLEAR", "EXHARD CLEAR", "FULLCOMBO CLEAR", "PERFECT CLEAR")),
            new("CLEAR", "CLEAR", Marks("CLEAR", "HARD CLEAR", "EXHARD CLEAR", "FULLCOMBO CLEAR", "PERFECT CLEAR")),
            new("HARD CLEAR", "HARD", Marks("HARD CLEAR", "EXHARD CLEAR", "FULLCOMBO CLEAR", "PERFECT CLEAR")),
            new("EXHARD CLEAR", "EXH", Marks("EXHARD CLEAR", "FULLCOMBO CLEAR", "PERFECT CLEAR")),
            new("FULLCOMBO CLEAR", "FC", Marks("FULLCOMBO CLEAR", "PERFECT CLEAR"), Default: false),
        };
        public static readonly Share[] DjShares =
        {
            /* PLAYED: has a score (EX above 0) */
            new("PLAYED", "PLAYED", r => (r.ExScore ?? 0) > 0, false, false),
            new("B", "B", Levels("B", "A", "AA", "AAA", "MAX")),
            new("A", "A", Levels("A", "AA", "AAA", "MAX")),
            new("AA", "AA", Levels("AA", "AAA", "MAX")),
            new("AAA", "AAA", Levels("AAA", "MAX")),
            new("MAX-", "MAX-", IsMaxMinus),
            new("MAX", "MAX", Levels("MAX"), false, false),
        };
        public static Share[] SharesOf(string bar) => bar == DjBar ? DjShares : LampShares;

        /// <summary>
        /// What some charts hold that their part's name doesn't tell: "PERFECT 3" of FC charts, "MAX 1・MAX- 12・AAA+ 40" of AAA charts
        /// (MAX- not MAX, AAA+ below MAX-); null when there is nothing to tell
        /// </summary>
        public static string Detail(IEnumerable<ChartRow> rows, string bar)
        {
            var list = rows.ToList();
            if (bar == DjBar)
            {
                var aaa = list.Where(r => r.DjLevel == "AAA" || r.DjLevel == "MAX").ToList();
                if (aaa.Count == 0) { return null; }
                int max = aaa.Count(r => r.DjLevel == "MAX"), minus = aaa.Count(IsMaxMinus) - max;
                return (max > 0 ? $"MAX {max:N0}・" : "") + $"MAX- {minus:N0}・AAA+ {aaa.Count - max - minus:N0}";
            }
            int perfect = list.Count(r => r.ClearMark == "PERFECT CLEAR");
            return perfect > 0 ? $"PERFECT {perfect:N0}" : null;
        }

        /// <summary>The charts in the bars: without LOCKED / NOT DISPLAYED unless includeLocked (the statistics' denominators)</summary>
        public static List<ChartRow> Counted(List<ChartRow> rows, bool includeLocked) =>
            includeLocked ? rows : rows.Where(r => !IsLocked(r)).ToList();

        /// <summary>The segments of one bar from left to right; the counted charts fill [left, right)</summary>
        public static List<Segment> LayOutBar(string bar, List<ChartRow> counted, int left, int right, int y, int height)
        {
            var result = new List<Segment>();
            if (counted.Count == 0 || right <= left) { return result; }
            var parts = PartsOf(bar);
            var mark = MarkOf(bar);
            /* Every chart in exactly one part: a mark the parts don't know counts as NO PLAY */
            var noPlay = parts.First(p => p.Name == "NO PLAY");
            var groups = parts.ToDictionary(p => p, _ => new List<ChartRow>());
            foreach (var r in counted)
            {
                var m = mark(r);
                groups[parts.FirstOrDefault(p => p.Marks.Contains(m)) ?? noPlay].Add(r);
            }
            int total = counted.Count, atLeast = 0, done = 0;
            foreach (var p in parts)
            {
                var g = groups[p];
                if (g.Count == 0) { continue; }
                if (p.Ranked) { atLeast += g.Count; }
                /* Edges from the running total, so the segments fill the bar without rounding gaps */
                int x0 = left + (int)Math.Round((double)(right - left) * done / total);
                done += g.Count;
                int x1 = left + (int)Math.Round((double)(right - left) * done / total);
                if (x1 <= x0) { x1 = x0 + 1; }
                result.Add(new Segment(p, g, p.Ranked ? atLeast : 0, total, new Rectangle(x0, y, x1 - x0, height), bar));
            }
            return result;
        }

        /// <summary>Paints the segments (the hovered one lighter), their texts and thin lines of the background between them</summary>
        public static void PaintBars(Graphics g, IReadOnlyList<Segment> segments, Segment hover, Font font, Color back, int pad)
        {
            using var small = new Font(font.FontFamily, font.SizeInPoints * 0.92f, FontStyle.Bold);
            foreach (var s in segments)
            {
                using (var fill = new SolidBrush(s == hover ? Lighten(s.Part.Fill) : s.Part.Fill)) { g.FillRectangle(fill, s.Rect); }
                if (s.Part.Fill == LockedFill || s.Part.Fill == NoPlayFill)
                {
                    using var edge = new Pen(EdgeColor);
                    g.DrawRectangle(edge, s.Rect.X, s.Rect.Y, s.Rect.Width - 1, s.Rect.Height - 1);
                }
                DrawText(g, s, small, pad);
            }
            using var gap = new Pen(back);
            foreach (var s in segments)
            {
                if (segments.Any(o => o.Bar == s.Bar && o.Rect.Y == s.Rect.Y && o.Rect.Left >= s.Rect.Right))
                {
                    g.DrawLine(gap, s.Rect.Right - 1, s.Rect.Top, s.Rect.Right - 1, s.Rect.Bottom - 1);
                }
            }
        }

        /// <summary>The PERFECT CLEAR charts in the FC segment</summary>
        public static int Perfects(Segment s) => s.Bar == DjBar ? 0 : s.Rows.Count(r => r.ClearMark == "PERFECT CLEAR");

        /// <summary>The FC segment is "FC/PFC" when it has a PERFECT, for those who care</summary>
        static string ShortOf(Segment s) => Perfects(s) > 0 ? "FC/PFC" : s.Part.Long ?? s.Part.Short;

        public static string NameOf(Segment s) => Perfects(s) > 0 ? "FULLCOMBO / PERFECT CLEAR" : s.Part.Name;

        /// <summary>The title of a segment's chart list: "DJ LEVEL: AAA以上（MAX- 12・AAA+ 40）"</summary>
        public static string TitleOf(Segment s) => $"{s.Bar}: {NameOf(s)}" + (Detail(s.Rows, s.Bar) is string d ? $"（{d}）" : "");

        /// <summary>"HARD 52%" when it fits, else "52%", else nothing</summary>
        static void DrawText(Graphics g, Segment s, Font font, int pad)
        {
            var percent = Percent(s.Rows.Count, s.Total);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            var room = s.Rect.Width - pad;
            string text = null;
            foreach (var t in new[] { $"{ShortOf(s)} {percent}", $"{s.Part.Short} {percent}", percent })
            {
                if (TextRenderer.MeasureText(g, t, font, Size.Empty, flags).Width <= room) { text = t; break; }
            }
            if (text == null) { return; }
            TextRenderer.DrawText(g, text, font, s.Rect, TextColor(s.Part.Fill), flags);
        }

        /// <summary>The lines of a segment's tooltip (without the line on clicking)</summary>
        public static List<string> TipLines(Segment s)
        {
            var lines = new List<string> { $"{s.Bar}: {NameOf(s)}  {s.Rows.Count:N0} 譜面（{Percent(s.Rows.Count, s.Total)}）" };
            int perfect = Perfects(s);
            if (perfect > 0) { lines.Add($"うち PERFECT CLEAR: {perfect:N0} 譜面"); }
            if (s.Bar == DjBar && s.Part.Marks.Contains("AAA")) { lines.Add($"うち {Detail(s.Rows, s.Bar)}"); }
            if (s.Part.Ranked && s.Part != PartsOf(s.Bar)[0])
            {
                lines.Add($"{s.Part.Name} 以上: {s.AtLeast:N0} 譜面（{Percent(s.AtLeast, s.Total)}）");
            }
            return lines;
        }

        /// <summary>Whole percents from 10 %, one decimal below 10 % and from 99 % (99.7 %: not all of them); never 100 % unless it is all of them</summary>
        public static string Percent(int n, int total)
        {
            if (total == 0) { return "-"; }
            double p = n * 100.0 / total;
            if (p >= 99 && n < total) { return (Math.Floor(p * 10) / 10).ToString("0.0") + "%"; }
            if (p >= 10) { return (n < total ? Math.Min(Math.Round(p), 99) : 100).ToString("0") + "%"; }
            return (n > 0 ? Math.Max(Math.Round(p, 1), 0.1) : 0).ToString("0.#") + "%";
        }

        /// <summary>Black on light fills, white on dark ones</summary>
        static Color TextColor(Color fill) => fill.R * 0.299 + fill.G * 0.587 + fill.B * 0.114 > 160 ? Color.FromArgb(40, 40, 40) : Color.White;

        static Color Lighten(Color c) => Color.FromArgb(c.R + (255 - c.R) / 4, c.G + (255 - c.G) / 4, c.B + (255 - c.B) / 4);
    }
}
