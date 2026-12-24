using static BeatLedger.RivalCompare;

namespace BeatLedger
{
    /// <summary>
    /// ライバル比較's folder tree: a small win | draw | lose bar right of each folder against the rival compared with (the EX score,
    /// the clear lamp or the songs' DJ POINT), at the same place on every row so they line up (pushed right of a long name). The charts only the rival
    /// played and the others are in the bar unless only the charts both played are compared. The tree draws the nodes' text
    /// itself (OwnerDrawText); nodes without a tally are drawn as usual
    /// </summary>
    sealed class RivalTreeBars
    {
        readonly TreeView tree;
        readonly Func<TreeNode, Tally> tallyOf;

        /// <summary>Which charts the bars count (Target.Both: only those both played)</summary>
        public Target Target { get; set; }

        public RivalTreeBars(TreeView tree, Func<TreeNode, Tally> tallyOf)
        {
            this.tree = tree;
            this.tallyOf = tallyOf;
            tree.DrawMode = TreeViewDrawMode.OwnerDrawText;
            tree.DrawNode += DrawNode;
        }

        int Px(float v) => (int)Math.Round(v * tree.DeviceDpi / 96f);
        public int BarWidth => Px(64);

        void DrawNode(object sender, DrawTreeNodeEventArgs e)
        {
            var t = e.Bounds.IsEmpty ? null : tallyOf(e.Node);
            if (t == null)
            {
                e.DrawDefault = true;
                return;
            }
            var b = e.Bounds;
            bool selected = (e.State & TreeNodeStates.Selected) != 0;
            bool focused = tree.Focused;
            var back = selected ? (focused ? SystemColors.Highlight : SystemColors.Control) : tree.BackColor;
            var fore = selected && focused ? SystemColors.HighlightText : e.Node.ForeColor.IsEmpty ? tree.ForeColor : e.Node.ForeColor;
            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int textWidth = TextRenderer.MeasureText(e.Graphics, e.Node.Text, tree.Font, Size.Empty, flags).Width;
            var text = new Rectangle(b.Left, b.Top, Math.Max(b.Width, textWidth), b.Height);
            using (var brush = new SolidBrush(back)) { e.Graphics.FillRectangle(brush, text); }
            TextRenderer.DrawText(e.Graphics, e.Node.Text, tree.Font, text, fore, flags);

            int total = t.Counted(Target);
            if (total == 0) { return; }
            int left = Math.Max(text.Right + Px(6), tree.ClientSize.Width - BarWidth - Px(6));
            var bar = new Rectangle(left, b.Top + Px(4), BarWidth, Math.Max(Px(6), b.Height - Px(8)));
            int done = 0;
            foreach (var vs in AllVs)
            {
                if (Target == Target.Both && vs is Vs.TheirsOnly or Vs.Other) { continue; }
                int n = t[vs];
                if (n == 0) { continue; }
                int x0 = bar.Left + (int)Math.Round((double)bar.Width * done / total);
                done += n;
                int x1 = bar.Left + (int)Math.Round((double)bar.Width * done / total);
                if (x1 <= x0) { x1 = x0 + 1; }
                using var fill = new SolidBrush(Fill(vs));
                e.Graphics.FillRectangle(fill, x0, bar.Top, x1 - x0, bar.Height);
            }
        }

        /// <summary>The tooltip of a folder: "RIVAL と比べて クリア: 12勝 8敗 2分（相手だけプレー済み 3・比較外 40）"</summary>
        public static string TipText(string rival, Axis axis, Tally t) =>
            $"{rival} と比べて {AxisName(axis)}: {t.Text}（相手だけプレー済み {t[Vs.TheirsOnly]}・比較外 {t[Vs.Other]}{(axis == Axis.Djp ? "。曲の数" : "")}）";
    }
}
