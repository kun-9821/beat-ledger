using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace BeatLedger
{
    /// <summary>
    /// Images of a clear lamp (a colored bar, like the game's song select) and a DJ LEVEL, drawn in code and cached per frame of
    /// the animation (FAILED blinks, EXHARD pulses, FULL COMBO's rainbow flows). Used by the folder lamps of the trees and the
    /// mark column of the chart lists. Lamps: 0 none, 1 FAILED, 2 ASSIST .. 7 FULL COMBO; DJ LEVEL: 0 none, 1 F .. 8 AAA,
    /// 9 AAA past MAX-, 10 MAX
    /// </summary>
    sealed class LampPainter : IDisposable
    {
        public const int Frames = 30;
        public const int FrameMs = 66; /* one cycle 2 s */

        /// <summary>The frame of a lamp not animated (the folder lamps' check off): EXHARD is the orange between its red and yellow</summary>
        public const int Static = Frames;

        readonly Control control;
        readonly Dictionary<(int lamp, int dj, int frame, bool showDj, float scale), Bitmap> cache = new();

        public LampPainter(Control control) => this.control = control;

        public static bool Animated(int lamp) => lamp == 1 || lamp == 6 || lamp == 7;

        /// <summary>The animation frame now (all lamps move together)</summary>
        public static int CurrentFrame => (int)(Environment.TickCount64 / FrameMs % Frames);

        float Scale => control.DeviceDpi / 96f;
        public int Px(float v) => (int)Math.Round(v * Scale);
        public int Height => Px(16);
        int BarWidth => Px(10);
        public int Width(bool showDj) => BarWidth + (showDj ? Px(26) : 0);

        Bitmap Blank(bool showDj) => new(Width(showDj), Height, PixelFormat.Format32bppArgb);

        /// <summary>
        /// The image of a lamp / DJ LEVEL at an animation frame (cached): the DJ LEVEL on the left (right aligned) and the lamp on
        /// the right, as the arcade's song select (the lamp alone when !showDj)
        /// </summary>
        public Bitmap Image((int lamp, int dj) c, int frame, bool showDj)
        {
            if (!Animated(c.lamp)) { frame = 0; }
            var key = (c.lamp, c.dj, frame, showDj, Scale);
            if (cache.TryGetValue(key, out var cached)) { return cached; }
            var bmp = Blank(showDj);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                if (c.lamp > 0)
                {
                    var state = g.Save();
                    g.TranslateTransform(Width(showDj) - BarWidth, 0);
                    DrawLamp(g, c.lamp, frame);
                    g.Restore(state);
                }
                if (showDj && c.dj > 0) { DrawDjLevel(g, c.dj, Width(showDj)); }
            }
            cache[key] = bmp;
            return bmp;
        }

        void DrawLamp(Graphics g, int lamp, int frame)
        {
            var rect = new RectangleF(Px(2), Px(1), Px(6), Height - Px(2));
            using var path = Rounded(rect, Px(2));
            bool still = frame >= Frames;
            double phase = still ? 0 : frame / (double)Frames; /* 0 .. 1 */
            Color border;
            if (lamp == 7)
            {
                /* FULL COMBO: a rainbow flowing upward, painted row by row
                   (a LinearGradientBrush's TranslateTransform didn't move the colors) */
                float period = rect.Height * 1.5f;
                var clip = g.Clip;
                g.SetClip(path);
                g.SmoothingMode = SmoothingMode.None; /* anti-aliased 1 px rows are half transparent: the colors turn pale */
                for (int y = (int)rect.Top; y < (int)Math.Ceiling(rect.Bottom); y++)
                {
                    double t = (y - rect.Top) / period + phase;
                    using var row = new SolidBrush(Rainbow(t - Math.Floor(t)));
                    g.FillRectangle(row, rect.Left, y, rect.Width, 1);
                }
                g.Clip = clip;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                border = Color.FromArgb(110, 110, 110);
            }
            else
            {
                var (fill, edge) = LampColors(lamp);
                if (lamp == 1)
                {
                    /* FAILED: blinks */
                    if (phase >= 0.5) { fill = Mix(fill, Color.FromArgb(70, 20, 20), 0.75); }
                }
                else if (lamp == 6)
                {
                    /* EXHARD: yellow and red by turns, as in the game, through orange (every frame a shade between them) at the
                       pace of FULL COMBO's rainbow (one round a cycle); still, the orange between them */
                    double t = still ? 0.5 : (1 - Math.Cos(phase * 2 * Math.PI)) / 2;
                    fill = Mix(fill, ExHardRed, t);
                    edge = Mix(edge, Color.FromArgb(140, 20, 20), t);
                }
                using var brush = new SolidBrush(fill);
                g.FillPath(brush, path);
                border = edge;
            }
            using var pen = new Pen(border, Math.Max(1, Scale));
            g.DrawPath(pen, path);
        }

        static readonly Color ExHardRed = Color.FromArgb(230, 35, 35);

        static (Color fill, Color edge) LampColors(int lamp) => lamp switch
        {
            1 => (Color.FromArgb(220, 30, 45), Color.FromArgb(130, 15, 25)),    /* FAILED */
            2 => (Color.FromArgb(160, 80, 210), Color.FromArgb(95, 40, 135)),   /* ASSIST */
            3 => (Color.FromArgb(70, 185, 60), Color.FromArgb(35, 115, 30)),    /* EASY */
            4 => (Color.FromArgb(40, 130, 240), Color.FromArgb(20, 75, 150)),   /* CLEAR */
            5 => (Color.White, Color.FromArgb(120, 120, 120)),                  /* HARD */
            6 => (Color.FromArgb(255, 210, 0), Color.FromArgb(160, 125, 0)),    /* EXHARD */
            _ => (Color.Transparent, Color.Transparent),
        };

        void DrawDjLevel(Graphics g, int rank, int width)
        {
            var text = FolderLamps.DjLevelName(rank);
            var color = rank switch
            {
                10 => Color.FromArgb(225, 50, 120), /* MAX: reddish pink */
                9 => DjLevelBorder.MaxMinusColor,   /* AAA past MAX-: orange, as in the chart lists */
                8 => Color.FromArgb(200, 150, 0),   /* AAA: gold */
                7 => Color.FromArgb(110, 120, 140), /* AA: silver */
                6 => Color.FromArgb(40, 140, 80),   /* A */
                _ => Color.FromArgb(130, 130, 130),
            };
            using var font = new Font("Segoe UI", Px(10f), FontStyle.Bold, GraphicsUnit.Pixel);
            /* Measured without padding; squeezed horizontally when wider than the area (AAA / MAX were cut to 2 letters) */
            var format = StringFormat.GenericTypographic;
            var size = g.MeasureString(text, font, PointF.Empty, format);
            /* MAX in rainbow letters */
            using Brush brush = rank == 10 ? RainbowBrush(new RectangleF(0, 0, size.Width, size.Height)) : new SolidBrush(color);
            float room = width - BarWidth - Px(1);
            float squeeze = Math.Min(1f, room / size.Width);
            var state = g.Save();
            /* Right aligned, before the lamp */
            g.TranslateTransform(Math.Max(0, room - size.Width * squeeze) + Px(1), (Height - size.Height) / 2);
            g.ScaleTransform(squeeze, 1);
            g.DrawString(text, font, brush, 0, 0, format);
            g.Restore(state);
        }

        static readonly Color[] RainbowColors =
        {
            Color.FromArgb(255, 60, 60), Color.FromArgb(255, 170, 40), Color.FromArgb(250, 230, 40), Color.FromArgb(60, 210, 90),
            Color.FromArgb(40, 200, 230), Color.FromArgb(70, 110, 255), Color.FromArgb(200, 80, 240),
        };

        /// <summary>The rainbow of text on white (deeper than the FULL COMBO lamp's: yellow and cyan are hard to read on white)</summary>
        static readonly Color[] TextRainbowColors =
        {
            Color.FromArgb(225, 40, 40), Color.FromArgb(240, 130, 0), Color.FromArgb(200, 165, 0), Color.FromArgb(40, 160, 60),
            Color.FromArgb(0, 150, 200), Color.FromArgb(50, 90, 230), Color.FromArgb(165, 60, 220),
        };

        /// <summary>A brush painting a rainbow from left to right over the rectangle (the letters of MAX)</summary>
        public static Brush RainbowBrush(RectangleF r)
        {
            if (r.Width < 1 || r.Height < 1) { return new SolidBrush(TextRainbowColors[0]); }
            var brush = new LinearGradientBrush(r, TextRainbowColors[0], TextRainbowColors[^1], LinearGradientMode.Horizontal);
            brush.InterpolationColors = new ColorBlend
            {
                Colors = TextRainbowColors,
                Positions = Enumerable.Range(0, TextRainbowColors.Length).Select(i => i / (float)(TextRainbowColors.Length - 1)).ToArray(),
            };
            return brush;
        }

        /// <summary>Color of the rainbow at t (0 .. 1, wraps around to red)</summary>
        static Color Rainbow(double t)
        {
            double x = t * RainbowColors.Length;
            int i = (int)x % RainbowColors.Length;
            return Mix(RainbowColors[i], RainbowColors[(i + 1) % RainbowColors.Length], x - Math.Floor(x));
        }

        static Color Mix(Color a, Color b, double t) => Color.FromArgb(
            (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2;
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public void Dispose()
        {
            foreach (var b in cache.Values) { b.Dispose(); }
            cache.Clear();
        }
    }
}
