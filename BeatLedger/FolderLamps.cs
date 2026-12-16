using System.Runtime.InteropServices;

namespace BeatLedger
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

        readonly TreeView tree;
        readonly System.Windows.Forms.Timer timer = new() { Interval = LampPainter.FrameMs };
        readonly LampPainter painter;
        /* Folder nodes: lamp / DJ LEVEL (0, 0 for none) and the text without the leading spaces */
        readonly Dictionary<TreeNode, ((int lamp, int dj) combo, string label)> nodes = new();
        bool showDj = true;
        bool animate = true;
        int shownFrame;

        public FolderLamps(TreeView tree)
        {
            this.tree = tree;
            painter = new LampPainter(tree);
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

        int Height => painter.Height;
        int Width => painter.Width(showDj);
        int Gap => painter.Px(2);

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

        static bool Animated(int lamp) => LampPainter.Animated(lamp);

        int CurrentFrame => animate ? LampPainter.CurrentFrame : LampPainter.Static;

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
            var fore = selected && focused ? SystemColors.HighlightText : e.Node.ForeColor.IsEmpty ? tree.ForeColor : e.Node.ForeColor;
            using (var brush = new SolidBrush(back)) { e.Graphics.FillRectangle(brush, b); }
            if (n.combo.lamp > 0 || n.combo.dj > 0)
            {
                e.Graphics.DrawImage(painter.Image(n.combo, shownFrame < 0 ? CurrentFrame : shownFrame, showDj), b.Left, b.Top + (b.Height - Height) / 2);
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
            painter.Dispose();
        }
    }
}
