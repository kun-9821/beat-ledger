using static BeatLedger.LampBars;

namespace BeatLedger
{
    /// <summary>
    /// 統計 → 帯グラフ: one stacked bar per row (a group's folders, or a folder's chart types), colored by clear lamp or by DJ LEVEL
    /// (LampBars, as 曲スコア一覧's breakdown), and the shares "or better" at the right (ASSIST .. EXHARD, or A .. MAX-). The bars
    /// are as long (shares) or as long as their numbers of charts. Hovering a segment or a share tells its count, a click lists its
    /// charts; a click on a folder's name shows that folder by chart type. The columns' dividers can be dragged (a double click
    /// fits the column again)
    /// </summary>
    sealed class StatsBars : UserControl
    {
        /// <summary>One row: its name, its charts, whether it is the total of the others, and the folder it is (for a click on the name)</summary>
        public record Item(string Label, List<ChartRow> Rows, bool IsTotal = false, object Folder = null);

        readonly RadioButton rbLamp = new() { Text = "クリアランプ", AutoSize = true, Checked = true };
        readonly RadioButton rbDj = new() { Text = "DJ LEVEL", AutoSize = true };
        readonly RadioButton rbRate = new() { Text = "割合（同じ長さ）", AutoSize = true, Checked = true };
        readonly RadioButton rbCount = new() { Text = "譜面数", AutoSize = true };
        readonly CheckBox chkReverse = new() { Text = "逆順", AutoSize = true, Margin = new Padding(0, 3, 14, 0) };
        readonly Button btnColumns = new() { Text = "右の割合 ▼", AutoSize = true };
        readonly ContextMenuStrip columnsMenu = new();
        readonly Label caption = new() { Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
        readonly Panel scroll = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = SystemColors.Window };
        readonly BarsCanvas canvas;
        ClientSettings settings;
        bool loading;

        string title = "";
        List<Item> items = new();
        bool rival;
        bool includeLocked;
        string emptyText;

        /// <summary>A folder's name was clicked (the folder of the item)</summary>
        public event Action<object> FolderClicked;

        string Bar => rbDj.Checked ? DjBar : LampBar;

        public StatsBars()
        {
            canvas = new BarsCanvas(this) { Dock = DockStyle.Top };
            scroll.Controls.Add(canvas);

            FlowLayoutPanel Group(params Control[] cs)
            {
                var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 14, 0) };
                p.Controls.AddRange(cs);
                return p;
            }
            Label Text(string t) => new() { Text = t, AutoSize = true, Padding = new Padding(0, 5, 0, 0) };
            var options = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
            options.Controls.Add(Group(Text("色:"), rbLamp, rbDj));
            options.Controls.Add(Group(Text("長さ:"), rbRate, rbCount));
            options.Controls.Add(chkReverse);
            options.Controls.Add(btnColumns);
            btnColumns.Click += (_, _) => { FillColumnsMenu(); columnsMenu.Show(btnColumns, new Point(0, btnColumns.Height)); };
            /* The menu stays open while the shares are checked */
            columnsMenu.Closing += (_, e) => { if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) { e.Cancel = true; } };
            Disposed += (_, _) => columnsMenu.Dispose();
            var tip = new ToolTip();
            tip.SetToolTip(chkReverse, "行を下から並べます（難易度表の段を難しい順に、など。合計の行は最後のまま）");
            tip.SetToolTip(btnColumns, "棒の右に出す割合（PLAYED・「〜以上」・MAX）を選びます（幅が足りないときは減らす）");
            tip.SetToolTip(rbCount, "棒の長さを譜面数に合わせます（合計の行は出しません）");
            Disposed += (_, _) => tip.Dispose();

            rbLamp.CheckedChanged += (_, _) => { if (rbLamp.Checked) { OnColorChanged(); } };
            rbDj.CheckedChanged += (_, _) => { if (rbDj.Checked) { OnColorChanged(); } };
            rbRate.CheckedChanged += (_, _) => { if (rbRate.Checked) { OnWidthChanged(); } };
            rbCount.CheckedChanged += (_, _) => { if (rbCount.Checked) { OnWidthChanged(); } };
            chkReverse.CheckedChanged += (_, _) => { Save(s => s.StatsBarsReverse = chkReverse.Checked); canvas.Refresh2(); };

            Controls.Add(scroll);
            Controls.Add(caption);
            Controls.Add(options);
        }

        /// <summary>The saved options (client.json)</summary>
        public void UseSettings(ClientSettings value)
        {
            settings = value;
            loading = true;
            (value.StatsBarsDjLevel ? rbDj : rbLamp).Checked = true;
            (value.StatsBarsByCount ? rbCount : rbRate).Checked = true;
            chkReverse.Checked = value.StatsBarsReverse;
            loading = false;
            canvas.Refresh2();
        }

        void Save(Action<ClientSettings> change)
        {
            if (settings == null || loading) { return; }
            change(settings);
            try { settings.Save(); } catch { /* kept until the client is closed */ }
        }

        void OnColorChanged()
        {
            Save(s => s.StatsBarsDjLevel = rbDj.Checked);
            canvas.Refresh2();
        }

        void OnWidthChanged()
        {
            Save(s => s.StatsBarsByCount = rbCount.Checked);
            canvas.Refresh2();
        }

        /// <summary>The shares shown right of the bars: those checked in 右の割合 (ASSIST .. EXH / A .. MAX- by default), in the fixed order</summary>
        Share[] Columns()
        {
            var picked = rbDj.Checked ? settings?.StatsBarsDjColumns : settings?.StatsBarsLampColumns;
            var all = SharesOf(Bar);
            return picked == null ? all.Where(x => x.Default).ToArray() : all.Where(x => picked.Contains(x.Name)).ToArray();
        }

        void FillColumnsMenu()
        {
            columnsMenu.Items.Clear();
            var shown = Columns();
            foreach (var share in SharesOf(Bar))
            {
                var item = new ToolStripMenuItem(share.Text) { Checked = shown.Contains(share), CheckOnClick = true };
                item.CheckedChanged += (_, _) =>
                {
                    var now = SharesOf(Bar).Where(x => x == share ? item.Checked : Columns().Contains(x)).Select(x => x.Name).ToArray();
                    Save(st => { if (rbDj.Checked) { st.StatsBarsDjColumns = now; } else { st.StatsBarsLampColumns = now; } });
                    canvas.Refresh2();
                };
                columnsMenu.Items.Add(item);
            }
        }

        /// <summary>The rows to show. emptyText: what to say when there are none</summary>
        public void SetItems(string newTitle, List<Item> newItems, bool isRival, bool locked, string empty = null)
        {
            title = newTitle ?? "";
            items = (newItems ?? new List<Item>()).Where(i => i.Rows.Count > 0).ToList();
            rival = isRival;
            includeLocked = locked;
            emptyText = empty;
            var total = items.FirstOrDefault(i => i.IsTotal);
            caption.Text = items.Count == 0 ? emptyText ?? "" : total != null ? $"{title}: {total.Rows.Count:N0} 譜面" : title;
            scroll.AutoScrollPosition = Point.Empty;
            canvas.Refresh2();
        }

        /// <summary>The rows as a table, for Excel: the counts of each part and the shares</summary>
        public ExcelSheet ExportSheet(string name, string at)
        {
            var parts = PartsOf(Bar).Where(p => includeLocked || p.Name != LockedName).ToList();
            var shares = Columns();
            var headers = new[] { "分類", "譜面数" }.Concat(parts.Select(p => p.Name)).Concat(shares.Select(p => p.Text)).ToList();
            var mark = MarkOf(Bar);
            var rows = Ordered().Select(i =>
            {
                var counted = Counted(i.Rows, includeLocked);
                var noPlay = parts.First(p => p.Name == "NO PLAY");
                var counts = parts.ToDictionary(p => p, _ => 0);
                foreach (var r in counted) { counts[parts.FirstOrDefault(p => p.Marks.Contains(mark(r))) ?? noPlay]++; }
                return new[] { i.Label, counted.Count.ToString() }.Concat(parts.Select(p => counts[p].ToString()))
                    .Concat(shares.Select(p => SharePercent(counted, p))).ToArray();
            });
            var cap = $"{title}（色: {Bar}、{(includeLocked ? "分母に未解禁を含む" : "解禁済みの譜面のみ")}）";
            return new ExcelSheet(name, headers, headers.Select((_, k) => k > 0), rows) { Caption = at == null ? cap : $"{cap}（{at}）" };
        }

        /// <summary>The rows in the order shown: the folders (reversed by 逆順), then the total</summary>
        List<Item> Ordered()
        {
            var rows = items.Where(i => !i.IsTotal).ToList();
            if (chkReverse.Checked) { rows.Reverse(); }
            return rows.Concat(items.Where(i => i.IsTotal)).ToList();
        }

        static string SharePercent(List<ChartRow> counted, Share s) => counted.Count == 0 ? "-" : Percent(counted.Count(s.Test), counted.Count);

        /// <summary>The rows, drawn and hit-tested by hand (as tall as its rows; the panel around it scrolls)</summary>
        sealed class BarsCanvas : Control
        {
            /// <summary>A share's cell: its row, the share, the counted charts of the row and where it is</summary>
            record ShareCell(Item Item, Share Share, List<ChartRow> Counted, Rectangle Rect);

            /// <summary>The columns' dividers that can be dragged: after the name, after the count, before the shares</summary>
            enum Divider { None, Name, Count, Shares }

            readonly StatsBars owner;
            readonly ToolTip tip = new() { AutoPopDelay = 30000 };
            readonly List<Segment> segments = new();
            /* Where each row's name is (for the click on a folder's name) and the row */
            readonly List<(Rectangle rect, Item item)> names = new();
            readonly List<ShareCell> cells = new();
            Segment hover;
            Item hoverName;
            ShareCell hoverCell;
            /* The columns as last laid out (x of the dividers) and the one being dragged */
            int nameRight, countRight, sharesLeft, shareCount;
            bool laidOut;
            Divider dragging;

            public BarsCanvas(StatsBars owner)
            {
                this.owner = owner;
                DoubleBuffered = true;
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
                BackColor = SystemColors.Window;
                Disposed += (_, _) => tip.Dispose();
            }

            int Px(float v) => (int)Math.Round(v * DeviceDpi / 96f);
            int Dip(int px) => (int)Math.Round(px * 96f / DeviceDpi);
            int RowHeight => Math.Max(Px(26), Font.Height + Px(10));
            int BarHeight => Px(18);
            int HeadHeight => Font.Height + Px(10);
            int Pad => Px(8);
            int ColumnGap => Px(8);

            /// <summary>The rows shown: no total when the bars are by count (it would dwarf the others)</summary>
            List<Item> Shown => owner.Ordered().Where(i => !(owner.rbCount.Checked && i.IsTotal)).ToList();

            public void Refresh2()
            {
                hover = null;
                hoverName = null;
                hoverCell = null;
                tip.Hide(this);
                var shown = Shown;
                Height = shown.Count == 0 ? Px(40) : HeadHeight + RowHeight * shown.Count + Px(8);
                Invalidate();
            }

            protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Refresh2(); }
            protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Refresh2(); }

            /// <summary>A column's width: the one set by dragging (saved at 96 dpi), else what fits its texts</summary>
            int Width(int saved, int fit, int min) => Math.Max(saved > 0 ? Px(saved) : fit, min);

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(BackColor);
                segments.Clear();
                names.Clear();
                cells.Clear();
                var shown = Shown;
                var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                if (shown.Count == 0)
                {
                    laidOut = false;
                    TextRenderer.DrawText(g, owner.emptyText ?? "譜面がありません", Font, new Rectangle(Pad, 0, base.Width, Px(32)), SystemColors.GrayText, flags);
                    return;
                }
                string bar = owner.Bar;
                var shares = owner.Columns();
                var counted = shown.ToDictionary(i => i, i => Counted(i.Rows, owner.includeLocked));
                var s = owner.settings;
                using var bold = new Font(Font, FontStyle.Bold);
                /* Columns: name, count, bar, the shares; each fits its texts unless dragged */
                int nameW = Width(s?.StatsBarsNameWidth ?? 0, shown.Max(i => TextRenderer.MeasureText(g, i.Label, i.IsTotal ? bold : Font).Width) + Px(4), Px(30));
                int countW = Width(s?.StatsBarsCountWidth ?? 0, Math.Max(TextRenderer.MeasureText(g, "譜面数", Font).Width,
                    shown.Max(i => TextRenderer.MeasureText(g, $"{counted[i].Count:N0}", Font).Width)) + Px(4), Px(20));
                int shareW = Width(s?.StatsBarsShareWidth ?? 0, Math.Max(shares.Length == 0 ? 0 : shares.Max(x => TextRenderer.MeasureText(g, x.Head, Font).Width),
                    TextRenderer.MeasureText(g, "100%", bold).Width) + Px(10), Px(30));
                nameRight = Pad + nameW;
                countRight = nameRight + ColumnGap + countW;
                int barL = countRight + ColumnGap;
                sharesLeft = Math.Max(base.Width - Pad - shareW * shares.Length, barL + Px(40));
                shareCount = shares.Length;
                laidOut = true;
                int barR = sharesLeft - ColumnGap;
                int maxN = Math.Max(1, shown.Max(i => counted[i].Count));

                /* The header: the count's and the shares' names, and faint dividers to drag */
                var gray = SystemColors.GrayText;
                TextRenderer.DrawText(g, "譜面数", Font, new Rectangle(nameRight + ColumnGap, 0, countW, HeadHeight), gray, flags | TextFormatFlags.Right);
                for (int k = 0; k < shares.Length; k++)
                {
                    TextRenderer.DrawText(g, shares[k].Head, Font, new Rectangle(sharesLeft + shareW * k, 0, shareW, HeadHeight), gray,
                        flags | TextFormatFlags.Right);
                }
                using (var faint = new Pen(Color.FromArgb(215, 218, 224)))
                {
                    foreach (var x in new[] { nameRight + ColumnGap / 2, countRight + ColumnGap / 2 }.Concat(shares.Length > 0 ? new[] { sharesLeft - ColumnGap / 2 } : Array.Empty<int>()))
                    {
                        g.DrawLine(faint, x, Px(4), x, HeadHeight - Px(4));
                    }
                }

                using var rule = new Pen(Color.FromArgb(225, 228, 233));
                using var totalRule = new Pen(Color.FromArgb(150, 156, 166));
                int y = HeadHeight;
                foreach (var item in shown)
                {
                    var font = item.IsTotal ? bold : Font;
                    g.DrawLine(item.IsTotal ? totalRule : rule, Pad, y, base.Width - Pad, y);
                    var nameRect = new Rectangle(Pad, y, nameW, RowHeight);
                    bool link = item.Folder != null;
                    using (var under = link && item == hoverName ? new Font(font, FontStyle.Underline) : null)
                    {
                        TextRenderer.DrawText(g, item.Label, under ?? font, nameRect, link ? Color.FromArgb(11, 92, 173) : ForeColor, flags);
                    }
                    names.Add((nameRect, item));
                    var c = counted[item];
                    TextRenderer.DrawText(g, $"{c.Count:N0}", Font, new Rectangle(nameRight + ColumnGap, y, countW, RowHeight), gray, flags | TextFormatFlags.Right);
                    int top = y + (RowHeight - BarHeight) / 2;
                    if (c.Count == 0)
                    {
                        TextRenderer.DrawText(g, "解禁済みの譜面がありません", Font, new Rectangle(barL, y, Math.Max(barR - barL, 0), RowHeight), gray, flags);
                    }
                    else
                    {
                        int right = owner.rbCount.Checked ? barL + (int)Math.Round((double)(barR - barL) * c.Count / maxN) : barR;
                        var segs = LayOutBar(bar, c, barL, Math.Max(right, barL + 1), top, BarHeight);
                        PaintBars(g, segs, hover != null && segs.Contains(hover) ? hover : null, Font, BackColor, Px(4));
                        segments.AddRange(segs);
                        for (int k = 0; k < shares.Length; k++)
                        {
                            var rect = new Rectangle(sharesLeft + shareW * k, y + 1, shareW, RowHeight - 1);
                            var cell = new ShareCell(item, shares[k], c, rect);
                            if (hoverCell != null && hoverCell.Item == item && hoverCell.Share == shares[k])
                            {
                                using var back = new SolidBrush(Color.FromArgb(207, 226, 255));
                                g.FillRectangle(back, rect);
                            }
                            TextRenderer.DrawText(g, SharePercent(c, shares[k]), font, rect, ForeColor, flags | TextFormatFlags.Right);
                            cells.Add(cell);
                        }
                    }
                    y += RowHeight;
                }
            }

            Segment At(Point p) => segments.FirstOrDefault(s => s.Rect.Contains(p));
            Item NameAt(Point p) => names.FirstOrDefault(n => n.rect.Contains(p) && n.item.Folder != null).item;
            ShareCell CellAt(Point p) => cells.FirstOrDefault(c => c.Rect.Contains(p));

            /// <summary>The divider near x (within a few pixels)</summary>
            Divider DividerAt(int x)
            {
                if (!laidOut) { return Divider.None; }
                int near = Px(4);
                if (Math.Abs(x - (nameRight + ColumnGap / 2)) <= near) { return Divider.Name; }
                if (Math.Abs(x - (countRight + ColumnGap / 2)) <= near) { return Divider.Count; }
                if (shareCount > 0 && Math.Abs(x - (sharesLeft - ColumnGap / 2)) <= near) { return Divider.Shares; }
                return Divider.None;
            }

            /// <summary>Sets a column's width from the dragged divider's x (0 = fit again), saved at 96 dpi</summary>
            void SetWidth(Divider d, int x)
            {
                var s = owner.settings;
                if (s == null) { return; }
                switch (d)
                {
                    case Divider.Name: s.StatsBarsNameWidth = x < 0 ? 0 : Dip(Math.Max(x - ColumnGap / 2 - Pad, Px(30))); break;
                    case Divider.Count: s.StatsBarsCountWidth = x < 0 ? 0 : Dip(Math.Max(x - ColumnGap / 2 - ColumnGap - nameRight, Px(20))); break;
                    case Divider.Shares: s.StatsBarsShareWidth = x < 0 ? 0 : Dip(Math.Max((base.Width - Pad - x - ColumnGap / 2) / Math.Max(shareCount, 1), Px(30))); break;
                }
                Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) { return; }
                var d = DividerAt(e.X);
                if (d == Divider.None) { return; }
                dragging = d;
                Capture = true;
                tip.Hide(this);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (dragging == Divider.None) { return; }
                dragging = Divider.None;
                Capture = false;
                owner.Save(_ => { });
            }

            protected override void OnMouseDoubleClick(MouseEventArgs e)
            {
                base.OnMouseDoubleClick(e);
                var d = DividerAt(e.X);
                if (d == Divider.None) { return; }
                SetWidth(d, -1);
                owner.Save(_ => { });
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (dragging != Divider.None) { SetWidth(dragging, e.X); return; }
                if (DividerAt(e.X) != Divider.None)
                {
                    Cursor = Cursors.VSplit;
                    if (hover != null || hoverName != null || hoverCell != null) { hover = null; hoverName = null; hoverCell = null; Invalidate(); }
                    tip.Show("ドラッグで列の幅を変えます（ダブルクリックで元の幅）", this, e.X + Px(12), e.Y + Px(18));
                    return;
                }
                var s = At(e.Location);
                var n = s == null ? NameAt(e.Location) : null;
                var c = s == null && n == null ? CellAt(e.Location) : null;
                Cursor = s != null || n != null || c != null ? Cursors.Hand : Cursors.Default;
                if (s == hover && n == hoverName && c == hoverCell) { return; }
                hover = s;
                hoverName = n;
                hoverCell = c;
                Invalidate();
                if (s != null)
                {
                    var item = ItemOf(s);
                    var lines = TipLines(s);
                    if (item != null) { lines.Insert(0, item.Label); }
                    lines.Add("クリックで譜面の一覧");
                    tip.Show(string.Join("\n", lines), this, e.X + Px(12), s.Rect.Bottom + Px(4));
                }
                else if (n != null)
                {
                    tip.Show("クリックでこのフォルダを譜面の種類ごとに表示", this, e.X + Px(12), e.Y + Px(18));
                }
                else if (c != null)
                {
                    tip.Show(string.Join("\n", CellLines(c).Append("クリックで譜面の一覧")), this, e.X + Px(12), c.Rect.Bottom + Px(4));
                }
                else
                {
                    tip.Hide(this);
                }
            }

            /// <summary>A share cell's charts, and its tooltip: "☆12.5\nAAA 以上: 40 / 73 譜面（55%）\nうち MAX- 12・AAA+ 28"</summary>
            static List<ChartRow> CellRows(ShareCell c) => c.Counted.Where(c.Share.Test).ToList();
            List<string> CellLines(ShareCell c)
            {
                var rows = CellRows(c);
                var lines = new List<string> { c.Item.Label, $"{c.Share.Text}: {rows.Count:N0} / {c.Counted.Count:N0} 譜面（{Percent(rows.Count, c.Counted.Count)}）" };
                if (c.Share.Name != "MAX" && Detail(rows, owner.Bar) is string d) { lines.Add($"うち {d}"); }
                return lines;
            }

            /// <summary>The row a segment is on</summary>
            Item ItemOf(Segment s) => names.FirstOrDefault(n => n.rect.Top <= s.Rect.Top && s.Rect.Bottom <= n.rect.Bottom).item;

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (hover != null || hoverName != null || hoverCell != null) { hover = null; hoverName = null; hoverCell = null; Invalidate(); }
                tip.Hide(this);
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                if (e.Button != MouseButtons.Left || DividerAt(e.X) != Divider.None) { return; }
                tip.Hide(this);
                if (At(e.Location) is Segment s)
                {
                    using var dialog = new ChartListDialog($"{owner.title} / {ItemOf(s)?.Label} / {TitleOf(s)}", s.Rows, owner.rival);
                    dialog.ShowDialog(FindForm());
                }
                else if (NameAt(e.Location) is Item n)
                {
                    owner.FolderClicked?.Invoke(n.Folder);
                }
                else if (CellAt(e.Location) is ShareCell c)
                {
                    var rows = CellRows(c);
                    var detail = c.Share.Name != "MAX" && Detail(rows, owner.Bar) is string d ? $"（{d}）" : "";
                    using var dialog = new ChartListDialog($"{owner.title} / {c.Item.Label} / {owner.Bar}: {c.Share.Text}{detail}", rows, owner.rival);
                    dialog.ShowDialog(FindForm());
                }
            }
        }
    }
}
