using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Reflux.ScoreManager
{
    /// <summary>
    /// Folder lamps of a TreeView, like the game's song select: a colored bar for the folder's clear lamp (the lowest of its charts)
    /// and optionally its DJ LEVEL, drawn in code. FAILED blinks, EXHARD pulses and FULL COMBO's rainbow flows when animated.
    /// No ImageList: it would reserve the image width on every node, the group nodes too. Instead the folder nodes' text starts with
    /// spaces as wide as the lamp and the tree draws their text itself (OwnerDrawText) with the lamp in that place; the other nodes
    /// are drawn as usual. The animation repaints only the lamps of the visible animated nodes.
    /// Usage: Begin(), Set() for each folder node (prefixes its text), End().
    /// </summary>
    sealed class FolderLamps : IDisposable
    {
        /* Lamp ranks as ScoreDatabase.FolderInfo.Lamp: 0 NO PLAY, 1 FAILED, 2 ASSIST .. 7 FULL COMBO */
        public static readonly string[] LampNames =
        {
            "NO PLAY", "FAILED", "ASSIST CLEAR", "EASY CLEAR", "CLEAR", "HARD CLEAR", "EXHARD CLEAR", "FULLCOMBO CLEAR",
        };

        /// <summary>DJ LEVEL of a folder rank (0 NO PLAY, 1 F .. 8 AAA, 9 AAA past MAX-, 10 MAX)</summary>
        public static string DjLevelName(int rank) => rank switch
        {
            <= 0 => "NO PLAY",
            9 => "AAA",
            >= 10 => "MAX",
            _ => Names.DjLevels[rank + 2],
        };

        /// <summary>DJ LEVEL of a folder rank for the tooltip (AAA past MAX- told apart)</summary>
        public static string DjLevelTip(int rank) => rank == 9 ? "AAA（MAX-）" : DjLevelName(rank);

        const int Frames = 30;
        const int FrameMs = 66; /* one cycle 2 s */

        readonly TreeView tree;
        readonly System.Windows.Forms.Timer timer = new() { Interval = FrameMs };
        /* Folder nodes: lamp / DJ LEVEL (0, 0 for none) and the text without the leading spaces */
        readonly Dictionary<TreeNode, ((int lamp, int dj) combo, string label)> nodes = new();
        readonly Dictionary<(int lamp, int dj, int frame, bool showDj, float scale), Bitmap> cache = new();
        bool showDj = true;
        bool animate = true;
        int shownFrame;

        public FolderLamps(TreeView tree)
        {
            this.tree = tree;
            tree.DrawMode = TreeViewDrawMode.OwnerDrawText;
            tree.DrawNode += DrawNode;
            timer.Tick += (_, _) => Tick();
            tree.HandleCreated += (_, _) => EnableDoubleBuffer();
            if (tree.IsHandleCreated) { EnableDoubleBuffer(); }
        }

        /// <summary>Show the DJ LEVEL beside the lamp (the lamp area gets wider). Takes effect from the next Begin() .. End()</summary>
        public bool ShowDjLevel
        {
            get => showDj;
            set => showDj = value;
        }

        /// <summary>Flash FAILED / EXHARD / FULL COMBO</summary>
        public bool Animate
        {
            get => animate;
            set
            {
                if (animate == value) { return; }
                animate = value;
                shownFrame = -1;
                Tick();
                timer.Enabled = animate && nodes.Values.Any(n => Animated(n.combo.lamp));
            }
        }

        /// <summary>Start a new tree</summary>
        public void Begin() => nodes.Clear();

        /// <summary>
        /// A folder node and its lamp (null for none): its text gets the leading spaces for the lamp.
        /// onlyLit: no space when there is nothing to show (the top level 全曲 node, aligned with the group nodes then)
        /// </summary>
        public void Set(TreeNode node, int? lamp, int? dj, bool onlyLit = false)
        {
            var combo = (lamp ?? 0, showDj ? dj ?? 0 : 0);
            if (onlyLit && combo.Item1 <= 0 && combo.Item2 <= 0) { return; }
            var label = node.Text;
            nodes[node] = (combo, label);
            node.Text = Pad + label;
        }

        /// <summary>Start or stop the animation for the nodes set since Begin()</summary>
        public void End()
        {
            shownFrame = CurrentFrame;
            timer.Enabled = animate && nodes.Values.Any(n => Animated(n.combo.lamp));
        }

        float Scale => tree.DeviceDpi / 96f;
        int Px(float v) => (int)Math.Round(v * Scale);
        int Height => Px(16);
        int BarWidth => Px(10);
        int Width => BarWidth + (showDj ? Px(26) : 0);
        int Gap => Px(2);

        /// <summary>Ideographic spaces (U+3000) at least as wide as the lamp area</summary>
        string Pad
        {
            get
            {
                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
                int space = Math.Max(1, TextRenderer.MeasureText("　　", tree.Font, Size.Empty, flags).Width
                                        - TextRenderer.MeasureText("　", tree.Font, Size.Empty, flags).Width);
                return new string('　', (Width + Gap + space - 1) / space);
            }
        }

        static bool Animated(int lamp) => lamp == 1 || lamp == 6 || lamp == 7;

        int CurrentFrame => animate ? (int)(Environment.TickCount64 / FrameMs % Frames) : 0;

        void DrawNode(object sender, DrawTreeNodeEventArgs e)
        {
            if (!nodes.TryGetValue(e.Node, out var n) || e.Bounds.IsEmpty)
            {
                e.DrawDefault = true; /* group nodes */
                return;
            }
            var b = e.Bounds;
            bool selected = (e.State & TreeNodeStates.Selected) != 0;
            bool focused = tree.Focused;
            var back = selected ? (focused ? SystemColors.Highlight : SystemColors.Control) : tree.BackColor;
            var fore = selected && focused ? SystemColors.HighlightText : tree.ForeColor;
            using (var brush = new SolidBrush(back)) { e.Graphics.FillRectangle(brush, b); }
            if (n.combo.lamp > 0 || n.combo.dj > 0)
            {
                e.Graphics.DrawImage(Image(n.combo, shownFrame < 0 ? 0 : shownFrame), b.Left, b.Top + (b.Height - Height) / 2);
            }
            var text = new Rectangle(b.Left + Width + Gap, b.Top, Math.Max(0, b.Width - Width - Gap), b.Height);
            TextRenderer.DrawText(e.Graphics, n.label, tree.Font, text, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        void Tick()
        {
            if (!tree.IsHandleCreated || (animate && !tree.Visible)) { return; }
            int frame = CurrentFrame;
            if (frame == shownFrame) { return; }
            shownFrame = frame;
            /* Repaint only the lamps of the visible animated nodes */
            for (var node = tree.TopNode; node != null; node = node.NextVisibleNode)
            {
                var b = node.Bounds;
                if (b.Top > tree.ClientSize.Height) { break; }
                if (nodes.TryGetValue(node, out var n) && Animated(n.combo.lamp))
                {
                    tree.Invalidate(new Rectangle(b.Left, b.Top, Width, b.Height));
                }
            }
        }

        Bitmap Blank() => new(Width, Height, PixelFormat.Format32bppArgb);

        /// <summary>The image of a lamp / DJ LEVEL at an animation frame (cached)</summary>
        Bitmap Image((int lamp, int dj) c, int frame)
        {
            if (!Animated(c.lamp)) { frame = 0; }
            var key = (c.lamp, c.dj, frame, showDj, Scale);
            if (cache.TryGetValue(key, out var cached)) { return cached; }
            var bmp = Blank();
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                if (c.lamp > 0) { DrawLamp(g, c.lamp, frame); }
                if (showDj && c.dj > 0) { DrawDjLevel(g, c.dj); }
            }
            cache[key] = bmp;
            return bmp;
        }

        void DrawLamp(Graphics g, int lamp, int frame)
        {
            var rect = new RectangleF(Px(2), Px(1), Px(6), Height - Px(2));
            using var path = Rounded(rect, Px(2));
            double phase = frame / (double)Frames; /* 0 .. 1 */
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
                    /* EXHARD: pulses between yellow and pale yellow */
                    fill = Mix(fill, Color.FromArgb(255, 252, 215), (1 - Math.Cos(phase * 2 * Math.PI)) / 2 * 0.8);
                }
                using var brush = new SolidBrush(fill);
                g.FillPath(brush, path);
                border = edge;
            }
            using var pen = new Pen(border, Math.Max(1, Scale));
            g.DrawPath(pen, path);
        }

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

        void DrawDjLevel(Graphics g, int rank)
        {
            var text = DjLevelName(rank);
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
            using var brush = new SolidBrush(color);
            /* Measured without padding; squeezed horizontally when wider than the area (AAA / MAX were cut to 2 letters) */
            var format = StringFormat.GenericTypographic;
            var size = g.MeasureString(text, font, PointF.Empty, format);
            float room = Width - BarWidth - Px(1);
            float squeeze = Math.Min(1f, room / size.Width);
            var state = g.Save();
            g.TranslateTransform(BarWidth, (Height - size.Height) / 2);
            g.ScaleTransform(squeeze, 1);
            g.DrawString(text, font, brush, 0, 0, format);
            g.Restore(state);
        }

        static readonly Color[] RainbowColors =
        {
            Color.FromArgb(255, 60, 60), Color.FromArgb(255, 170, 40), Color.FromArgb(250, 230, 40), Color.FromArgb(60, 210, 90),
            Color.FromArgb(40, 200, 230), Color.FromArgb(70, 110, 255), Color.FromArgb(200, 80, 240),
        };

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

        /* TVS_EX_DOUBLEBUFFER: no flicker when the animated lamps are repainted */
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        const int TVM_SETEXTENDEDSTYLE = 0x1100 + 44;
        const int TVS_EX_DOUBLEBUFFER = 0x0004;

        void EnableDoubleBuffer() =>
            SendMessage(tree.Handle, TVM_SETEXTENDEDSTYLE, (IntPtr)TVS_EX_DOUBLEBUFFER, (IntPtr)TVS_EX_DOUBLEBUFFER);

        public void Dispose()
        {
            timer.Dispose();
            foreach (var b in cache.Values) { b.Dispose(); }
            cache.Clear();
        }
    }
}
