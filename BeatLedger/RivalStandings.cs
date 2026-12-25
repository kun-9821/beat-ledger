using static BeatLedger.RivalCompare;

namespace BeatLedger
{
    /// <summary>
    /// ライバル比較's win / lose table, drawn in code: one row per rival, the EX score and the clear lamp of every chart of the
    /// chart scope and the songs' DJ POINT (DJP, every song regardless of the difficulty buttons), of the whole side (全体) and of
    /// the selected folder, each as "120勝 80敗 30分" and a stacked bar (win | draw | lose, then the
    /// charts only the rival played and the others unless only the charts both played are compared). A count or a segment is a
    /// filter: clicking it makes the row's rival the one compared with and filters the list (again: the filter is cleared).
    /// The row of the rival compared with is highlighted and the count of the filter is bold
    /// </summary>
    sealed class RivalStandings : Control
    {
        /// <summary>A place the mouse can click: a rival's name, a count or a bar's segment</summary>
        sealed record Hit(Rectangle Rect, RivalInfo Rival, bool Folder, Axis Axis, Vs? Vs, bool Segment, int Count, int Total);

        readonly ToolTip tip = new() { AutoPopDelay = 30000 };
        readonly List<Hit> hits = new();
        List<RivalInfo> rivals = new();
        Dictionary<int, Tallies> all = new();
        Dictionary<int, Tallies> folder;
        RivalInfo selected;
        Filter filter = Filter.None;
        /* The DJP mode (the chart scope DJP対象譜面): the filter is on DJP, not on the EX score and the clear lamp */
        bool djpMode;
        string folderTitle;
        Hit hover;

        /// <summary>A rival's name was clicked</summary>
        public event Action<RivalInfo> RivalClicked;
        /// <summary>A count or a segment was clicked: the rival, 全体 (false) or the folder, the axis and the outcome</summary>
        public event Action<RivalInfo, bool, Axis, Vs> OutcomeClicked;
        /// <summary>The table was opened or closed by the user (saved to client.json)</summary>
        public event Action<bool> OpenChanged;

        /* Closed: the heading row only, with the counts of the rival compared with */
        bool open = true;
        bool overHeading;

        /// <summary>The saved state (no event)</summary>
        public void SetOpen(bool value)
        {
            open = value;
            FitHeight();
            Relayout();
        }

        public RivalStandings()
        {
            Dock = DockStyle.Top;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            var menu = new ContextMenuStrip();
            menu.Items.Add("表をコピー（見出し付き）", null, (_, _) => Copy());
            ContextMenuStrip = menu;
            Disposed += (_, _) => tip.Dispose();
            FitHeight();
        }

        public void SetData(List<RivalInfo> value, Dictionary<int, Tallies> side, Dictionary<int, Tallies> folderTallies, string title)
        {
            rivals = value ?? new List<RivalInfo>();
            all = side ?? new Dictionary<int, Tallies>();
            folder = folderTallies;
            folderTitle = title;
            FitHeight();
            Relayout();
        }

        public void SetState(RivalInfo rival, Filter value, bool djp)
        {
            selected = rival;
            filter = value ?? Filter.None;
            djpMode = djp;
            Relayout();
        }

        int Px(float v) => (int)Math.Round(v * DeviceDpi / 96f);
        int RowHeight => Font.Height + Px(10);
        int HeaderHeight => Font.Height + Px(8);

        void FitHeight() => Height = open ? HeaderHeight + RowHeight * Math.Max(1, rivals.Count) + Px(3) : HeaderHeight + Px(1);

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); FitHeight(); Relayout(); }
        protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); FitHeight(); Relayout(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); FitHeight(); Relayout(); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Relayout(); }

        /* Score before clear: rivals are compared by the EX score first in IIDX */
        /// <summary>Room between the 全体 pair and the 選択中フォルダ pair (the line between them in its middle)</summary>
        int GroupGap => Px(12);

        const int Columns = 6;
        int ColumnLeft(int col, int cellWidth) => NameWidth() + col * cellWidth + (col >= 3 ? GroupGap : 0);
        int CellWidth(int nameWidth) => Math.Max(Px(110), (Width - nameWidth - Px(4) - GroupGap) / Columns);
        static bool InFolder(int col) => col >= 3;
        static Axis AxisOf(int col) => Axes[col % 3];

        static readonly string[] Heads =
        {
            "全体: スコア", "全体: クリア", "全体: DJP", "選択中フォルダ: スコア", "選択中フォルダ: クリア", "選択中フォルダ: DJP",
        };

        Font bold;
        Font Bold => bold != null && bold.Size == Font.Size ? bold : bold = new Font(Font, FontStyle.Bold);

        const TextFormatFlags Flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

        /// <summary>The counts of a cell as they are drawn: 勝・敗・分</summary>
        static (Vs vs, string text)[] Pieces(Tally t) =>
            new[] { (Vs.Win, $"{t[Vs.Win]}勝"), (Vs.Lose, $"{t[Vs.Lose]}敗"), (Vs.Draw, $"{t[Vs.Draw]}分") };

        int NameWidth()
        {
            int w = TextRenderer.MeasureText("ライバル", Font).Width;
            foreach (var rv in rivals) { w = Math.Max(w, TextRenderer.MeasureText(rv.Name, Bold).Width + DanWidth(rv)); }
            return Math.Min(Math.Max(w + Px(16), Px(110)), Px(260));
        }

        /// <summary>The rival's dan chip (the play side's), null when unknown or none</summary>
        static string DanText(RivalInfo rv) => rv.Grade is int g && g >= 0 ? Dan.Name(g) : null;
        int DanWidth(RivalInfo rv) => DanText(rv) is string d ? TextRenderer.MeasureText(d, Font, Size.Empty, TextFormatFlags.NoPadding).Width + Px(8) + Px(6) : 0;

        /// <summary>The places of the names, the counts and the segments</summary>
        void Relayout()
        {
            hits.Clear();
            hover = null;
            Invalidate();
            if (rivals.Count == 0 || !open) { return; }
            int nameWidth = NameWidth();
            int cellWidth = CellWidth(nameWidth);
            int space = TextRenderer.MeasureText(" ", Font, Size.Empty, Flags).Width + Px(2);
            for (int col = 0; col < Columns; col++)
            {
                bool inFolder = InFolder(col);
                var axis = AxisOf(col);
                int left = ColumnLeft(col, cellWidth);
                /* The bars of a column start at the same place: after the widest counts */
                int textWidth = 0;
                foreach (var rv in rivals)
                {
                    if (TallyOf(rv, inFolder) is not Tallies ts) { continue; }
                    textWidth = Math.Max(textWidth, Pieces(ts.Of(axis)).Sum(p => TextRenderer.MeasureText(p.text, Bold, Size.Empty, Flags).Width + space));
                }
                for (int row = 0; row < rivals.Count; row++)
                {
                    var rv = rivals[row];
                    int top = HeaderHeight + row * RowHeight;
                    if (col == 0) { hits.Add(new Hit(new Rectangle(0, top, nameWidth, RowHeight), rv, false, Axis.Score, null, false, 0, 0)); }
                    if (TallyOf(rv, inFolder) is not Tallies ts) { continue; }
                    var t = ts.Of(axis);
                    int x = left + Px(8);
                    foreach (var (vs, text) in Pieces(t))
                    {
                        int w = TextRenderer.MeasureText(text, Active(rv, inFolder, axis, vs) ? Bold : Font, Size.Empty, Flags).Width;
                        hits.Add(new Hit(new Rectangle(x, top, w, RowHeight), rv, inFolder, axis, vs, false, t[vs], t.Counted(filter.Target)));
                        x += w + space;
                    }
                    int barLeft = left + Px(8) + textWidth + Px(4), barRight = left + cellWidth - Px(8);
                    if (barRight - barLeft < Px(24)) { continue; }
                    int total = t.Counted(filter.Target), done = 0;
                    if (total == 0) { continue; }
                    foreach (var vs in AllVs)
                    {
                        if (filter.Target == Target.Both && vs is Vs.TheirsOnly or Vs.Other) { continue; }
                        int n = t[vs];
                        if (n == 0) { continue; }
                        int x0 = barLeft + (int)Math.Round((double)(barRight - barLeft) * done / total);
                        done += n;
                        int x1 = barLeft + (int)Math.Round((double)(barRight - barLeft) * done / total);
                        if (x1 <= x0) { x1 = x0 + 1; }
                        hits.Add(new Hit(new Rectangle(x0, top + Px(4), x1 - x0, RowHeight - Px(8)), rv, inFolder, axis, vs, true, n, total));
                    }
                }
            }
        }

        Tallies TallyOf(RivalInfo rv, bool inFolder) =>
            (inFolder ? folder : all) is { } map && map.TryGetValue(rv.Index, out var t) ? t : null;

        /// <summary>The count is the filter now (shown bold): DJP's in the DJP mode, the EX score's and the clear lamp's otherwise</summary>
        bool Active(RivalInfo rv, bool inFolder, Axis axis, Vs vs)
        {
            if (rv != selected || filter.IsNone(djpMode) || (axis == Axis.Djp) != djpMode) { return false; }
            if (vs == Vs.TheirsOnly) { return filter.Target == Target.TheirsOnly; }
            return filter.Target != Target.TheirsOnly && filter.Of(axis) == vs;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            int nameWidth = NameWidth();
            int cellWidth = CellWidth(nameWidth);
            using (var head = new SolidBrush(Color.FromArgb(240, 242, 246))) { g.FillRectangle(head, 0, 0, Width, HeaderHeight); }
            using var line = new Pen(Color.FromArgb(215, 218, 224));
            if (!open)
            {
                /* Closed: "▶ 勝敗表" and the whole side's counts against the rival compared with */
                var heading = "▶ 勝敗表";
                TextRenderer.DrawText(g, heading, Font, new Rectangle(Px(6), 0, Width, HeaderHeight), ForeColor, Flags);
                int x = Px(6) + TextRenderer.MeasureText(g, heading, Font, Size.Empty, Flags).Width + Px(12);
                if (selected != null && TallyOf(selected, false) is Tallies ts)
                {
                    var note = $"{selected.Name} と比べて 全体: スコア {ts.Score.Text}　クリア {ts.Clear.Text}　DJP {ts.Djp.Text}";
                    TextRenderer.DrawText(g, note, Font, new Rectangle(x, 0, Width - x, HeaderHeight), SystemColors.GrayText, Flags | TextFormatFlags.EndEllipsis);
                }
                g.DrawLine(line, 0, Height - 1, Width, Height - 1);
                return;
            }
            TextRenderer.DrawText(g, "▼ ライバル", Font, new Rectangle(Px(6), 0, nameWidth, HeaderHeight), SystemColors.GrayText, Flags);
            for (int col = 0; col < Columns; col++)
            {
                var text = Heads[col] + (InFolder(col) && !string.IsNullOrEmpty(folderTitle) ? $"（{folderTitle}）" : "");
                TextRenderer.DrawText(g, text, Font, new Rectangle(ColumnLeft(col, cellWidth) + Px(8), 0, cellWidth - Px(10), HeaderHeight),
                    SystemColors.GrayText, Flags | TextFormatFlags.EndEllipsis);
            }
            if (rivals.Count == 0)
            {
                TextRenderer.DrawText(g, "ライバルがいません（ゲームのライバルは同期で入ります。他の人の公式CSVは「ファイル」→「INFINITAS の公式CSV」から取り込めます）",
                    Font, new Rectangle(Px(8), HeaderHeight, Width, RowHeight), SystemColors.GrayText, Flags);
                g.DrawLine(line, 0, Height - 1, Width, Height - 1);
                return;
            }
            for (int row = 0; row < rivals.Count; row++)
            {
                var rv = rivals[row];
                int top = HeaderHeight + row * RowHeight;
                if (rv == selected)
                {
                    using var sel = new SolidBrush(Color.FromArgb(226, 237, 252));
                    g.FillRectangle(sel, 0, top, Width, RowHeight);
                    using var accent = new SolidBrush(SystemColors.Highlight);
                    g.FillRectangle(accent, 0, top, Px(3), RowHeight);
                }
                int danWidth = DanWidth(rv);
                TextRenderer.DrawText(g, rv.Name, rv == selected ? Bold : Font, new Rectangle(Px(8), top, nameWidth - Px(10) - danWidth, RowHeight),
                    ForeColor, Flags | TextFormatFlags.EndEllipsis);
                if (DanText(rv) is string dan)
                {
                    int chipH = Math.Min(RowHeight - Px(6), Font.Height + Px(2));
                    Dan.DrawChip(g, Font, dan, rv.Grade, nameWidth - Px(4) - (danWidth - Px(6)), top + (RowHeight - chipH) / 2, chipH, Px(4));
                }
                g.DrawLine(line, 0, top, Width, top);
            }
            foreach (int col in new[] { 1, 2, 4, 5 })
            {
                int x = ColumnLeft(col, cellWidth);
                g.DrawLine(line, x, HeaderHeight + Px(3), x, Height - Px(3));
            }
            /* 全体 | 選択中フォルダ: a darker, thicker line in the middle of the gap between the two pairs, from the top */
            using (var group = new Pen(Color.FromArgb(160, 165, 175), Math.Max(2, Px(2))))
            {
                int x = ColumnLeft(3, cellWidth) - GroupGap / 2;
                g.DrawLine(group, x, Px(3), x, Height - Px(3));
            }
            g.DrawLine(line, nameWidth, 0, nameWidth, Height);
            g.DrawLine(line, 0, Height - 1, Width, Height - 1);

            using var small = new Font(Font.FontFamily, Font.SizeInPoints * 0.85f, FontStyle.Bold);
            foreach (var h in hits.Where(h => h.Vs != null))
            {
                var vs = h.Vs.Value;
                if (h.Segment)
                {
                    var fill = Fill(vs);
                    if (h == hover) { fill = Color.FromArgb(fill.R + (255 - fill.R) / 3, fill.G + (255 - fill.G) / 3, fill.B + (255 - fill.B) / 3); }
                    using (var b = new SolidBrush(fill)) { g.FillRectangle(b, h.Rect); }
                    if (Active(h.Rival, h.Folder, h.Axis, vs))
                    {
                        using var edge = new Pen(Color.FromArgb(30, 30, 30), Px(2));
                        g.DrawRectangle(edge, h.Rect.X + Px(1), h.Rect.Y + Px(1), h.Rect.Width - Px(2), h.Rect.Height - Px(2));
                    }
                    var percent = LampBars.Percent(h.Count, h.Total);
                    if (TextRenderer.MeasureText(g, percent, small, Size.Empty, Flags).Width <= h.Rect.Width - Px(4))
                    {
                        var dark = fill.R * 0.299 + fill.G * 0.587 + fill.B * 0.114 > 160;
                        TextRenderer.DrawText(g, percent, small, h.Rect, dark ? Color.FromArgb(40, 40, 40) : Color.White,
                            Flags | TextFormatFlags.HorizontalCenter);
                    }
                    continue;
                }
                bool active = Active(h.Rival, h.Folder, h.Axis, vs);
                var color = vs switch { Vs.Win => Color.FromArgb(25, 90, 190), Vs.Lose => Color.FromArgb(190, 40, 40), _ => Color.FromArgb(90, 95, 105) };
                var text = Pieces(TallyOf(h.Rival, h.Folder).Of(h.Axis)).First(p => p.vs == vs).text;
                var font = active ? Bold : Font;
                TextRenderer.DrawText(g, text, font, h.Rect, color, Flags);
                if (h == hover || active)
                {
                    using var under = new Pen(color);
                    int y = h.Rect.Top + (h.Rect.Height + font.Height) / 2 - Px(1);
                    g.DrawLine(under, h.Rect.Left, y, h.Rect.Right - Px(1), y);
                }
            }
        }

        Hit At(Point p) => hits.LastOrDefault(h => h.Rect.Contains(p));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool heading = e.Y < HeaderHeight;
            if (heading != overHeading)
            {
                overHeading = heading;
                if (heading) { tip.Show(open ? "クリックで勝敗表を閉じます" : "クリックで勝敗表を開きます", this, e.X + Px(12), HeaderHeight + Px(2)); }
                else { tip.Hide(this); }
            }
            var h = heading ? null : At(e.Location);
            Cursor = h != null || heading ? Cursors.Hand : Cursors.Default;
            if (h == hover) { return; }
            hover = h;
            Invalidate();
            if (h == null) { tip.Hide(this); return; }
            tip.Show(TipText(h), this, e.X + Px(12), h.Rect.Bottom + Px(4));
        }

        string TipText(Hit h)
        {
            if (h.Vs is not Vs vs) { return $"{h.Rival.Name}: クリックで比べる相手にします"; }
            var where = h.Folder ? $"選択中のフォルダ{(string.IsNullOrEmpty(folderTitle) ? "" : $"「{folderTitle}」")}" : "全体";
            var axis = AxisName(h.Axis);
            var unit = Unit(h.Axis);
            var lines = new List<string> { $"{h.Rival.Name} と比べて（{where}・{axis}）", $"{Name(vs)}: {h.Count:N0} {unit}（{LampBars.Percent(h.Count, h.Total)}）" };
            if (TallyOf(h.Rival, h.Folder)?.Of(h.Axis) is Tally t)
            {
                if (filter.Target != Target.Both) { lines.Add($"相手だけプレー済み {t[Vs.TheirsOnly]:N0}・比較外 {t[Vs.Other]:N0}（全 {t.Total:N0} {unit}）"); }
                else { lines.Add($"両方プレー済み {t.Both:N0} {unit}"); }
            }
            if (h.Axis == Axis.Djp) { lines.Add("曲ごとの DJ POINT（その面でいちばん高い譜面）で比べます。難易度のボタンには関係なく、フォルダの中の曲で数えます"); }
            if (vs != Vs.Other)
            {
                lines.Add(Active(h.Rival, h.Folder, h.Axis, vs) ? "クリックで絞り込みを解除"
                    : (h.Axis == Axis.Djp ? "クリックで DJP対象譜面にして、この曲に絞り込み" : "クリックでこの譜面に絞り込み") + (h.Folder ? "" : "（全曲のフォルダへ）"));
            }
            return string.Join("\n", lines);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != null) { hover = null; Invalidate(); }
            overHeading = false;
            tip.Hide(this);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && e.Y < HeaderHeight)
            {
                tip.Hide(this);
                overHeading = false;
                SetOpen(!open);
                OpenChanged?.Invoke(open);
                return;
            }
            if (e.Button != MouseButtons.Left || At(e.Location) is not Hit h) { return; }
            tip.Hide(this);
            if (h.Vs is Vs vs)
            {
                if (vs != Vs.Other) { OutcomeClicked?.Invoke(h.Rival, h.Folder, h.Axis, vs); }
                return;
            }
            RivalClicked?.Invoke(h.Rival);
        }

        protected override bool IsInputKey(Keys keyData) => keyData == (Keys.Control | Keys.C) || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyData == (Keys.Control | Keys.C) || e.KeyData == (Keys.Control | Keys.Shift | Keys.C)) { Copy(); e.Handled = true; }
        }

        /// <summary>The table as TSV with the headings (the counts of the charts only the rival played too)</summary>
        void Copy()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(string.Join("\t", new[] { "ライバル", "段位" }.Concat(Heads)));
            foreach (var rv in rivals)
            {
                var cells = new List<string> { rv.Name, DanText(rv) ?? "" };
                foreach (var inFolder in new[] { false, true })
                {
                    foreach (var axis in Axes)
                    {
                        var t = TallyOf(rv, inFolder)?.Of(axis);
                        cells.Add(t == null ? "" : t.Text);
                    }
                }
                sb.AppendLine(string.Join("\t", cells));
            }
            try { Clipboard.SetText(sb.ToString()); } catch (System.Runtime.InteropServices.ExternalException) { }
        }
    }
}
