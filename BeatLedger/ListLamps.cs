namespace BeatLedger
{
    /// <summary>
    /// The mark column of a chart list (column 0, left of the title, as the game's song select): each chart's clear lamp and
    /// DJ LEVEL drawn like the folder lamps (LampPainter). The list is owner drawn only for that column, the other cells are drawn
    /// as usual. The animation repaints only the marks of the visible animated rows.
    /// </summary>
    sealed class ListLamps : IDisposable
    {
        /// <summary>Header of the mark column (none: the marks explain themselves)</summary>
        public const string Header = "";

        /// <summary>The column's Tag: left out of the copies (TableCopy) and the Excel sheets</summary>
        public const string NoCopy = "nocopy";

        readonly ListView list;
        readonly LampPainter painter;
        readonly System.Windows.Forms.Timer timer = new() { Interval = LampPainter.FrameMs };
        bool animate = true;
        int shownFrame;

        public ListLamps(ListView list)
        {
            this.list = list;
            painter = new LampPainter(list);
            list.OwnerDraw = true;
            list.DrawColumnHeader += (_, e) => e.DrawDefault = true;
            list.DrawItem += (_, _) => { /* the cells are drawn by DrawSubItem */ };
            list.DrawSubItem += DrawSubItem;
            timer.Tick += (_, _) => Tick();
            timer.Enabled = true;
            /* Moved to a monitor of another DPI the marks grow but the column doesn't (only the DJ LEVEL was left): widened
               after the list has scaled its columns */
            list.DpiChangedAfterParent += (_, _) =>
            {
                if (list.IsHandleCreated) { list.BeginInvoke(FitWidth); }
            };
            /* The columns made before the window was shown were measured at the DPI of the primary monitor */
            list.HandleCreated += (_, _) => list.BeginInvoke(FitWidth);
        }

        /// <summary>Widens the mark column to show the whole mark at the list's DPI (never narrows it)</summary>
        public void FitWidth()
        {
            if (list.IsDisposed || !HasColumn) { return; }
            if (list.Columns[0].Width < MinWidth) { list.Columns[0].Width = MinWidth; }
        }

        /// <summary>Default width of the column (at 96 dpi)</summary>
        public static int ColumnWidth => 42;

        /// <summary>The narrowest width showing the whole mark at the list's DPI</summary>
        public int MinWidth => painter.Width(true) + painter.Px(5);

        /// <summary>The width a DJP mode cell needs whole: the chart's letter, the mark with the DJ LEVEL, the DJ POINT and (gap) the gap</summary>
        public int DjpCellWidth(bool gap)
        {
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            gapFont ??= new Font(list.Font.FontFamily, list.Font.Size * 0.85f);
            int w = painter.Px(3) + TextRenderer.MeasureText("N", gapFont, Size.Empty, flags).Width + painter.Px(4) + painter.Width(true) + painter.Px(4)
                + TextRenderer.MeasureText("00.00", list.Font, Size.Empty, flags).Width + painter.Px(3);
            if (gap) { w += TextRenderer.MeasureText("(+00.00)", gapFont, Size.Empty, flags).Width + painter.Px(3); }
            return w + painter.Px(6);
        }

        /// <summary>Flash FAILED / EXHARD / FULL COMBO (the folder lamps' check)</summary>
        public bool Animate
        {
            get => animate;
            set
            {
                if (animate == value) { return; }
                animate = value;
                timer.Enabled = animate;
                shownFrame = -1;
                if (list.IsHandleCreated) { list.Invalidate(); }
            }
        }

        bool HasColumn => list.Columns.Count > 0 && list.Columns[0].Tag as string == NoCopy && list.Columns[0].Width > 0;

        /// <summary>Lamp (0 none, 1 FAILED .. 7 FULL COMBO and PERFECT) and DJ LEVEL (0 none, 1 F .. 8 AAA, 9 AAA past MAX-, 10 MAX) of a chart</summary>
        public static (int lamp, int dj) Of(ChartRow r)
        {
            int mark = Array.IndexOf(Names.ClearMarks, r.ClearMark); /* NOT DISPLAYED, LOCKED, NO PLAY, FAILED .. PERFECT CLEAR */
            if (mark < 3) { return (0, 0); }
            int lamp = Math.Min(mark - 2, 7);
            int dj = r.DjLevel == "MAX" ? 10
                : DjLevelBorder.IsMaxMinus(r) ? 9
                : Math.Max(0, Array.IndexOf(Names.DjLevels, r.DjLevel) - 2); /* F at 3 */
            return (lamp, dj);
        }

        /// <summary>Sort key of the mark column: the lamp, then the DJ LEVEL</summary>
        public static int Key(ChartRow r)
        {
            var (lamp, dj) = Of(r);
            return lamp * 100 + dj;
        }

        /// <summary>Columns whose "MAX" is drawn in rainbow letters</summary>
        static readonly HashSet<string> MaxColumns = new() { ColumnLayout.DjShort, DjLevelBorder.Header };

        Font boldFont;

        /// <summary>"MAX" of the DJ LEVEL columns in rainbow letters (white on the selection's color)</summary>
        bool DrawMax(DrawListViewSubItemEventArgs e)
        {
            if (e.SubItem?.Text != "MAX" || e.ColumnIndex >= list.Columns.Count || !MaxColumns.Contains(list.Columns[e.ColumnIndex].Text)) { return false; }
            var b = e.Bounds;
            bool selected = e.Item.Selected;
            bool highlighted = selected && list.Focused;
            var back = selected ? (list.Focused ? SystemColors.Highlight : SystemColors.Control) : e.SubItem.BackColor;
            using (var brush = new SolidBrush(back)) { e.Graphics.FillRectangle(brush, b); }
            boldFont ??= new Font(list.Font, FontStyle.Bold);
            var size = e.Graphics.MeasureString("MAX", boldFont);
            var align = list.Columns[e.ColumnIndex].TextAlign;
            float x = align == HorizontalAlignment.Right ? b.Right - size.Width - painter.Px(2)
                : align == HorizontalAlignment.Center ? b.Left + (b.Width - size.Width) / 2
                : b.Left + painter.Px(2);
            var at = new RectangleF(x, b.Top + (b.Height - size.Height) / 2, size.Width, size.Height);
            var clip = e.Graphics.Clip;
            e.Graphics.SetClip(b);
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (Brush text = highlighted ? new SolidBrush(SystemColors.HighlightText) : LampPainter.RainbowBrush(at))
            {
                e.Graphics.DrawString("MAX", boldFont, text, at.Location);
            }
            e.Graphics.Clip = clip;
            return true;
        }

        /// <summary>Draws another cell of the list itself (true: drawn), e.g. ライバル比較's bars of the score gaps</summary>
        public Func<DrawListViewSubItemEventArgs, bool> DrawCell { get; set; }

        /// <summary>A cell drawn as a player's mark and EX score: the chart as that player has it, and the gap to show beside the score</summary>
        /// <param name="Prefix">ライバル比較's DJP mode: the chart (its label, "SPA"), shown as its letter in its color before the mark</param>
        /// <param name="Value">The number in place of the EX score (the DJP mode: the DJ POINT)</param>
        /// <param name="DjpGap">The DJP mode: the gap as a DJ POINT ("(+1.20)") in place of Gap</param>
        public readonly record struct ScoreCell(ChartRow Shown, int? Gap, bool GapSlot, string Prefix = null, string Value = null, double? DjpGap = null);

        /// <summary>
        /// Other cells drawn as the mark (DJ LEVEL and lamp, as the mark column) at the left and the EX score right aligned, with the
        /// gap "(+12)" at the right when GapSlot (ライバル比較's 自分 and rivals' columns). Null when the column isn't such a column
        /// </summary>
        public Func<ChartRow, int, ScoreCell?> MarkCell { get; set; }

        /// <summary>Whether such a cell's mark moves (checked every frame, so cheaply): the cell is redrawn then</summary>
        public Func<ChartRow, int, bool> MarkCellAnimated { get; set; }

        /// <summary>MarkCell for a list whose items are not ChartRow (AC比較: INF and AC side by side): the cell by the item and column</summary>
        public Func<ListViewItem, int, ScoreCell?> ItemCell { get; set; }

        /// <summary>Whether such a cell's mark moves</summary>
        public Func<ListViewItem, int, bool> ItemCellAnimated { get; set; }

        Font gapFont;

        bool DrawMarkCell(DrawListViewSubItemEventArgs e, ChartRow r) =>
            MarkCell?.Invoke(r, e.ColumnIndex) is ScoreCell cell && DrawScoreCell(e, cell);

        /// <summary>Draws a ScoreCell (false: not drawn, the text is drawn as usual)</summary>
        bool DrawScoreCell(DrawListViewSubItemEventArgs e, ScoreCell cell)
        {
            var combo = Of(cell.Shown);
            if (combo.lamp <= 0 && combo.dj <= 0) { return false; } /* NO PLAY, 未解禁, 非表示: the text as it is */
            var b = e.Bounds;
            bool selected = e.Item.Selected;
            bool highlighted = selected && list.Focused;
            var back = selected ? (list.Focused ? SystemColors.Highlight : SystemColors.Control) : e.Item.BackColor;
            using (var brush = new SolidBrush(back)) { e.Graphics.FillRectangle(brush, b); }
            int frame = animate ? (shownFrame < 0 ? LampPainter.CurrentFrame : shownFrame) : LampPainter.Static;
            const TextFormatFlags flags = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            gapFont ??= new Font(list.Font.FontFamily, list.Font.Size * 0.85f);
            var text = cell.Value ?? cell.Shown.ExScore?.ToString() ?? "";
            int textWidth = text.Length == 0 ? 0 : TextRenderer.MeasureText(e.Graphics, text, list.Font, Size.Empty, flags).Width;
            /* The gap's place is kept in every row, so the scores line up */
            int gapWidth = cell.GapSlot ? TextRenderer.MeasureText(e.Graphics, cell.Value != null ? "(+00.00)" : "(+0000)", gapFont, Size.Empty, flags).Width + painter.Px(3) : 0;
            /* The chart's letter in a place of the same width on every row (the widest letter) */
            int prefixWidth = cell.Prefix == null ? 0 : TextRenderer.MeasureText(e.Graphics, "N", gapFont, Size.Empty, flags).Width + painter.Px(4);
            /* A narrow column keeps the score: the lamp without the DJ LEVEL, then no mark, then no gap */
            int room = b.Width - painter.Px(3) - painter.Px(4) - painter.Px(3) - textWidth - gapWidth - prefixWidth;
            if (room < painter.Width(false) && gapWidth > 0 && room + gapWidth >= 0) { gapWidth = 0; room = b.Width - painter.Px(10) - textWidth; }
            bool? showDj = room >= painter.Width(true) ? true : room >= painter.Width(false) ? false : null;
            var clip = e.Graphics.Clip;
            e.Graphics.SetClip(b);
            int left = b.Left + painter.Px(3);
            if (prefixWidth > 0)
            {
                var letter = cell.Prefix.Length > 2 ? cell.Prefix[2].ToString() : cell.Prefix;
                var color = highlighted ? SystemColors.HighlightText : ChartColors.Of(cell.Prefix) ?? list.ForeColor;
                using var bold = new Font(gapFont, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics, letter, bold, new Rectangle(left, b.Top, prefixWidth, b.Height), color,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                left += prefixWidth;
            }
            if (showDj is bool dj)
            {
                var image = painter.Image(combo, frame, dj);
                /* The mark's whole place (an image without the DJ LEVEL is narrower: its lamp right aligned), so the lamps and scores line up */
                int place = Math.Max(image.Width, painter.Width(dj));
                e.Graphics.DrawImage(image, left + place - image.Width, b.Top + (b.Height - image.Height) / 2);
                left += place + painter.Px(4);
            }
            int right = b.Right - painter.Px(3);
            /* Packed next to the mark: the score right aligned in a place as wide as the widest score, the gap right after it, the
               rest of the column left empty. A column too narrow for that: the score and the gap at the right end as before */
            int scoreSlot = Math.Max(textWidth, TextRenderer.MeasureText(e.Graphics, cell.Value != null ? "00.00" : "0000", list.Font, Size.Empty, flags).Width);
            if (left + scoreSlot + gapWidth <= right) { right = left + scoreSlot + gapWidth; }
            if (gapWidth > 0)
            {
                double? shownGap = cell.DjpGap ?? cell.Gap;
                if (shownGap is double gap)
                {
                    var color = highlighted ? SystemColors.HighlightText
                        : gap > 0 ? RivalCompare.WinFill : gap < 0 ? RivalCompare.LoseFill : SystemColors.GrayText;
                    var gapText = cell.Value != null ? gap.ToString("+0.00;-0.00;±0.00") : gap.ToString("+0;-0;±0");
                    /* Left aligned after the score (its place is kept for the widest gap) */
                    TextRenderer.DrawText(e.Graphics, "(" + gapText + ")", gapFont, new Rectangle(right - gapWidth + painter.Px(3), b.Top, gapWidth, b.Height), color,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                }
                right -= gapWidth;
            }
            if (text.Length > 0)
            {
                TextRenderer.DrawText(e.Graphics, text, list.Font, new Rectangle(left, b.Top, Math.Max(0, right - left), b.Height),
                    highlighted ? SystemColors.HighlightText : list.ForeColor, flags);
            }
            e.Graphics.Clip = clip;
            return true;
        }

        void DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            if (e.ColumnIndex != 0 || !HasColumn || e.Item?.Tag is not ChartRow r)
            {
                if (DrawCell?.Invoke(e) == true) { return; }
                if (e.ColumnIndex != 0 && e.Item?.Tag is ChartRow cr && DrawMarkCell(e, cr)) { return; }
                /* Lists of other rows (AC比較): the cell from the item */
                if (e.Item != null && e.Item.Tag is not ChartRow && ItemCell?.Invoke(e.Item, e.ColumnIndex) is ScoreCell ic && DrawScoreCell(e, ic)) { return; }
                if (!DrawMax(e)) { e.DrawDefault = true; }
                return;
            }
            var b = e.Bounds;
            bool selected = e.Item.Selected;
            var back = selected ? (list.Focused ? SystemColors.Highlight : SystemColors.Control) : e.Item.BackColor;
            using (var brush = new SolidBrush(back)) { e.Graphics.FillRectangle(brush, b); }
            var combo = Of(r);
            if (combo.lamp <= 0 && combo.dj <= 0) { return; }
            int frame = animate ? (shownFrame < 0 ? LampPainter.CurrentFrame : shownFrame) : LampPainter.Static;
            var image = painter.Image(combo, frame, showDj: true);
            var clip = e.Graphics.Clip;
            e.Graphics.SetClip(b);
            e.Graphics.DrawImage(image, b.Left + painter.Px(2), b.Top + (b.Height - image.Height) / 2);
            e.Graphics.Clip = clip;
        }

        void Tick()
        {
            if (!list.IsHandleCreated || !list.Visible || (!HasColumn && MarkCellAnimated == null && ItemCellAnimated == null) || (list.VirtualMode ? list.VirtualListSize : list.Items.Count) == 0) { return; }
            int frame = LampPainter.CurrentFrame;
            if (frame == shownFrame) { return; }
            shownFrame = frame;
            var top = list.TopItem;
            if (top == null) { return; }
            int width = HasColumn ? list.Columns[0].Width : 0;
            int height = list.ClientSize.Height;
            for (int i = top.Index; i < list.Items.Count; i++)
            {
                var item = list.Items[i];
                var b = item.Bounds;
                if (b.Top > height) { break; }
                if (item.Tag is not ChartRow r)
                {
                    if (ItemCellAnimated == null) { continue; }
                    for (int c = 0; c < list.Columns.Count && c < item.SubItems.Count; c++)
                    {
                        if (list.Columns[c].Width > 0 && ItemCellAnimated(item, c)) { list.Invalidate(item.SubItems[c].Bounds); }
                    }
                    continue;
                }
                if (width > 0 && LampPainter.Animated(Of(r).lamp))
                {
                    list.Invalidate(new Rectangle(b.Left, b.Top, width, b.Height));
                }
                if (MarkCellAnimated == null) { continue; }
                for (int c = 1; c < list.Columns.Count && c < item.SubItems.Count; c++)
                {
                    if (list.Columns[c].Width > 0 && MarkCellAnimated(r, c)) { list.Invalidate(item.SubItems[c].Bounds); }
                }
            }
        }

        public void Dispose()
        {
            timer.Dispose();
            painter.Dispose();
            boldFont?.Dispose();
            gapFont?.Dispose();
        }
    }
}
