using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BeatLedger
{
    /// <summary>
    /// Hides the rivals' DJ NAMEs on a result screen screenshot (for posting it on social media), keeping the player's own name.
    /// The rival panel has had three layouts; each is found by a fixed part of its frame, in 1920x1080 coordinates
    /// (other sizes are scaled). Tuned on 475 real screenshots from 2021-10 to 2026-11:
    ///   Current (2024-03 -): RIVAL / RADAR tabs. With the RADAR tab shown there are no names, so nothing is masked.
    ///     On the 2P side the panel is on the left, moved by -1340 (not mirrored), and the tabs are under the INFORMATION box
    ///   2022-04 - 2024-02: framed "RIVAL RANKING" box
    ///   2021-10 - 2022-03: "RIVAL RANKING" without a box, the player's row is yellow
    /// The TARGET row on the score side (left on 1P; on 2P the current layout moves it by +1350) shows a rival's name when the
    /// target is "ライバル" (a purple label; "ライバルトップ", "ライバル平均" and the other targets have no name). It is hidden too,
    /// also on the RADAR tab
    /// </summary>
    public static class ResultMask
    {
        /// <summary>
        /// The version of what is found and masked; the HTML export writes its images again when it changes (site-export.json).
        /// 1: the 2P side and the TARGET row. 2: rivals who have not played the chart (score 0) are left as they are
        /// </summary>
        public const int Revision = 2;

        /// <summary>What Apply found: the rival panel (masked), the RADAR tab (no names to hide), or neither</summary>
        public enum Status { Masked, Radar, NotFound }

        /// <summary>
        /// The game's rivals of each play side (SP / DP), set when the views are loaded and by the HTML export: a normal play of a
        /// side with rivals always shows the rival panel or the RADAR tab
        /// </summary>
        public static HashSet<string> RivalSides { get; set; }

        /// <summary>
        /// Neither panel was found on the result of a normal play (not DOUBLE BATTLE / BATTLE, not with a premium option, which show no
        /// rival panel) of a side with rivals: the result screen may have changed with an update of INFINITAS, which this version
        /// does not know (the names are not hidden)
        /// </summary>
        public static bool MaybeUnsupported(Status status, PlayRow play) =>
            status == Status.NotFound && play != null && play.Time >= CurrentLayoutSince && !play.Battle && string.IsNullOrEmpty(play.Special)
            && (RivalSides == null || (play.Difficulty?.Length >= 2 && RivalSides.Contains(play.Difficulty[..2])));

        /// <summary>The current layout's start: older screenshots are known (some have no rival panel, e.g. DP in 2021-10), not a sign of a change</summary>
        static readonly DateTime CurrentLayoutSince = new(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc);

        public const string UnsupportedMessage =
            "ライバル欄が見つかりません。INFINITAS の更新でリザルト画面が変わり、この版のマスクが対応していない可能性があります（名前は隠れていません）";
        /// <param name="TargetLabel">The "ライバル" label of the TARGET row</param>
        /// <param name="TargetName">The rival's name right of it</param>
        /// <param name="BarX">The left end of the DJ LEVEL bar under a row's name: filled from there for any score above 0</param>
        /// <param name="BarDy">The bar's top, from the row's center (8 high)</param>
        /// <param name="BarGray">The empty bar is light gray (2021): only colored pixels count, not bright ones</param>
        /// <param name="BarMin">The fraction of filled pixels in its first 10 columns for a played chart</param>
        sealed record Layout(string Name, int NameX0, int NameX1, double RowY0, double RowStep, int HalfHeight, int DiffX0, int DiffX1,
            Rectangle TargetLabel, Rectangle TargetName, int BarX, int BarDy, bool BarGray, double BarMin);

        static readonly Layout Current = new("current", 1488, 1604, 297, 106, 16, 1745, 1830,
            Rectangle.FromLTRB(42, 686, 116, 709), Rectangle.FromLTRB(222, 684, 345, 710), 1408, 33, false, 0.3);
        const int Shift2P = -1340;
        /// <summary>The score side moves the other way on 2P</summary>
        const int TargetShift2P = 1350;
        static readonly Layout Current2P = Current with
        {
            Name = "current-2p", NameX0 = Current.NameX0 + Shift2P, NameX1 = Current.NameX1 + Shift2P,
            DiffX0 = Current.DiffX0 + Shift2P, DiffX1 = Current.DiffX1 + Shift2P, BarX = Current.BarX + Shift2P,
            TargetLabel = Moved(Current.TargetLabel, TargetShift2P), TargetName = Moved(Current.TargetName, TargetShift2P),
        };
        static readonly Layout Boxed = new("2022", 1478, 1604, 312, 120, 20, 1722, 1808,
            Rectangle.FromLTRB(45, 688, 130, 712), Rectangle.FromLTRB(212, 683, 350, 715), 1356, 41, false, 0.3);
        static readonly Layout Plain = new("2021", 1142, 1284, 274, 127.5, 20, 0, 0,
            Rectangle.FromLTRB(64, 612, 156, 640), Rectangle.FromLTRB(220, 608, 350, 642), 1162, 39, true, 0.12);

        static Rectangle Moved(Rectangle r, int dx) { r.Offset(dx, 0); return r; }
        const int Rows = 6;

        /// <summary>Pixels of an image, read in 1920x1080 coordinates</summary>
        sealed class Pixels
        {
            readonly byte[] data;
            readonly int stride, width, height;
            readonly double sx, sy;

            public Pixels(Bitmap bmp)
            {
                width = bmp.Width;
                height = bmp.Height;
                sx = width / 1920.0;
                sy = height / 1080.0;
                var bd = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    stride = bd.Stride;
                    data = new byte[stride * height];
                    Marshal.Copy(bd.Scan0, data, 0, data.Length);
                }
                finally { bmp.UnlockBits(bd); }
            }

            /// <summary>(r, g, b) at a 1920x1080 position</summary>
            public (int R, int G, int B) At(int x, int y)
            {
                int px = Math.Clamp((int)(x * sx), 0, width - 1), py = Math.Clamp((int)(y * sy), 0, height - 1);
                int i = py * stride + px * 4;
                return (data[i + 2], data[i + 1], data[i]);
            }

            /// <summary>Fraction of the pixels in [x0, x1) x [y0, y1) that match</summary>
            public double Fraction(int x0, int y0, int x1, int y1, Func<int, int, int, bool> match)
            {
                int hit = 0, all = 0;
                for (int y = y0; y < y1; y++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        var (r, g, b) = At(x, y);
                        all++;
                        if (match(r, g, b)) { hit++; }
                    }
                }
                return all == 0 ? 0 : (double)hit / all;
            }

            /// <summary>Fraction of the columns in [x0, x1) with a matching pixel somewhere in [y0, y1): finds thin lines in scaled images</summary>
            public double ColumnFraction(int x0, int y0, int x1, int y1, Func<int, int, int, bool> match)
            {
                int hit = 0;
                for (int x = x0; x < x1; x++)
                {
                    for (int y = y0; y < y1; y++)
                    {
                        var (r, g, b) = At(x, y);
                        if (match(r, g, b)) { hit++; break; }
                    }
                }
                return x1 <= x0 ? 0 : (double)hit / (x1 - x0);
            }

            public Rectangle ToImage(Rectangle r) => Rectangle.FromLTRB((int)(r.Left * sx), (int)(r.Top * sy),
                (int)Math.Ceiling(r.Right * sx), (int)Math.Ceiling(r.Bottom * sy));
        }

        static double Lum(int r, int g, int b) => r * 0.299 + g * 0.587 + b * 0.114;

        static Layout Detect(Pixels p)
        {
            /* 2021: a white line under YOUR RANK with a black line above it */
            if (p.ColumnFraction(1160, 215, 1700, 218, (r, g, b) => Lum(r, g, b) > 200) > 0.9
                && p.ColumnFraction(1160, 210, 1700, 214, (r, g, b) => Lum(r, g, b) < 80) > 0.9) { return Plain; }
            /* 2022: the cyan top edge of the box (also when it is still fading in) with black below it */
            if (p.ColumnFraction(1340, 119, 1880, 121, (r, g, b) => b > 150 && g > 110 && b > r * 2) > 0.7
                && p.ColumnFraction(1340, 122, 1880, 124, (r, g, b) => Lum(r, g, b) < 40) > 0.7) { return Boxed; }
            /* Current: the RIVAL tab is selected (blue; grey when RADAR is shown) */
            if (p.Fraction(1366, 66, 1392, 88, (r, g, b) => b > 150 && g > r * 1.8 && b >= g) > 0.9) { return Current; }
            /* Current, 2P: the RIVAL tab (when not covered by the INFORMATION box) or the cyan bottom edge of the YOUR RANK box,
               which is only there on the RIVAL tab */
            if (p.Fraction(1366 + Shift2P, 66, 1392 + Shift2P, 88, (r, g, b) => b > 150 && g > r * 1.8 && b >= g) > 0.9
                || p.ColumnFraction(1380 + Shift2P, 221, 1880 + Shift2P, 226, (r, g, b) => b > 150 && g > 110 && b > r * 2) > 0.8) { return Current2P; }
            return null;
        }

        /// <summary>The rivals' name areas (1920x1080 coordinates), without the player's own row. null when no rival panel was found</summary>
        static List<Rectangle> FindNames(Pixels p, out Layout layout)
        {
            layout = Detect(p);
            if (layout == null) { return null; }
            var rows = new List<(Rectangle Rect, double OwnScore, bool Played)>();
            for (int i = 0; i < Rows; i++)
            {
                int yc = (int)Math.Round(layout.RowY0 + layout.RowStep * i);
                var rect = Rectangle.FromLTRB(layout.NameX0, yc - layout.HalfHeight, layout.NameX1, yc + layout.HalfHeight);
                /* Empty rows (fewer rivals) have no text */
                if (p.Fraction(rect.Left, rect.Top, rect.Right, rect.Bottom, (r, g, b) => Lum(r, g, b) > 170) < 0.03) { continue; }
                double own = layout == Plain
                    /* The player's row is yellow */
                    ? p.Fraction(1150, yc - 40, 1860, yc + 50, (r, g, b) => r > 200 && g > 150 && b < 100)
                    /* The player's row has no score difference: the fewest lit pixels there */
                    : -p.Fraction(layout.DiffX0, yc - 12, layout.DiffX1, yc + 12, (r, g, b) => Math.Max(r, Math.Max(g, b)) > 110);
                rows.Add((rect, own, Played(p, layout, yc)));
            }
            if (rows.Count == 0) { return new List<Rectangle>(); }
            var mine = rows.MaxBy(r => r.OwnScore);
            /* A rival who has not played the chart (score 0) is left as is (the user's choice: nothing to hide there) */
            return rows.Where(r => r != mine && r.Played).Select(r => r.Rect).ToList();
        }

        /// <summary>
        /// Whether the row's rival has played the chart: the DJ LEVEL bar is filled from its left end for any score above 0, and stays
        /// dark gray (light gray in 2021) at 0. A row still fading in shows the background through the bar and counts as played (masked).
        /// Tuned on 1031 screenshots from 2021-10 to 2026-12
        /// </summary>
        static bool Played(Pixels p, Layout layout, int yc)
        {
            return p.Fraction(layout.BarX, yc + layout.BarDy, layout.BarX + 10, yc + layout.BarDy + 8, (r, g, b) =>
            {
                int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
                return (max - min > 50 && max > 90) || (!layout.BarGray && Lum(r, g, b) > 85);
            }) >= layout.BarMin;
        }

        /// <summary>The rival's name in the TARGET row, when the target is "ライバル": the purple label and white letters right of it</summary>
        static Rectangle? FindTargetName(Pixels p, Layout layout)
        {
            var l = layout.TargetLabel;
            var n = layout.TargetName;
            if (p.Fraction(l.Left, l.Top, l.Right, l.Bottom, (r, g, b) => b >= r + 20 && r >= g + 30 && b > 180) < 0.1) { return null; }
            if (p.Fraction(n.Left, n.Top, n.Right, n.Bottom, (r, g, b) => Lum(r, g, b) > 180 && Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) < 60) < 0.05)
            {
                return null;
            }
            return n;
        }

        /// <summary>The RADAR tab (current layout, 1P / 2P): the purple YOUR RADAR RANKING bar under the panel</summary>
        static bool IsRadar(Pixels p)
        {
            static bool Purple(int r, int g, int b) => b > 140 && r > 60 && g < r && g < 90;
            return p.Fraction(1400, 290, 1880, 304, Purple) > 0.5 || p.Fraction(1400 + Shift2P, 290, 1880 + Shift2P, 304, Purple) > 0.5;
        }

        /// <summary>
        /// A copy of the image with the rivals' names painted over in the color of the name bar.
        /// null when no rival panel and no rival's name in the TARGET row were found (another screen, or the RADAR tab)
        /// </summary>
        public static Bitmap Apply(Image source) => Apply(source, out _);

        public static Bitmap Apply(Image source, out Status status)
        {
            var bmp = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) { g.DrawImage(source, 0, 0, source.Width, source.Height); }
            var p = new Pixels(bmp);
            var names = FindNames(p, out var layout);
            /* Without the rival panel (RADAR tab) the TARGET row can still show a rival: try the current layout's sides */
            var target = layout != null
                ? FindTargetName(p, layout)
                : FindTargetName(p, Current) ?? FindTargetName(p, Current2P);
            if (target != null) { (names ??= new List<Rectangle>()).Add(target.Value); }
            if (names == null)
            {
                status = IsRadar(p) ? Status.Radar : Status.NotFound;
                bmp.Dispose();
                return null;
            }
            status = Status.Masked;
            using (var g = Graphics.FromImage(bmp))
            {
                foreach (var rect in names)
                {
                    using var brush = new SolidBrush(Background(p, rect));
                    g.FillRectangle(brush, p.ToImage(rect));
                }
            }
            return bmp;
        }

        /// <summary>The darker 40% of the area, averaged: the bar behind the letters</summary>
        static Color Background(Pixels p, Rectangle rect)
        {
            var pixels = new List<(double L, int R, int G, int B)>();
            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                for (int x = rect.Left; x < rect.Right; x++)
                {
                    var (r, g, b) = p.At(x, y);
                    pixels.Add((Lum(r, g, b), r, g, b));
                }
            }
            var dark = pixels.OrderBy(c => c.L).Take(Math.Max(1, pixels.Count * 4 / 10)).ToList();
            return Color.FromArgb((int)dark.Average(c => c.R), (int)dark.Average(c => c.G), (int)dark.Average(c => c.B));
        }
    }
}
