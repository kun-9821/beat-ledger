using static BeatLedger.LampBars;

namespace BeatLedger
{
    /// <summary>
    /// 統計 → 帯グラフ: one stacked bar per row (a group's folders, or a folder's chart types), colored by clear lamp or by DJ LEVEL
    /// (LampBars, as 曲スコア一覧's breakdown), and the shares "or better" at the right (ASSIST .. EXHARD, or B .. MAX-). 両方（行ごと）
    /// gives each row both bars (クリア above DJ LV), 両方（上下） the table of clear lamps and below it the one of DJ LEVELs. The bars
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
        readonly RadioButton rbPair = new() { Text = "両方（行ごと）", AutoSize = true };
        readonly RadioButton rbSplit = new() { Text = "両方（上下）", AutoSize = true };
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

        /// <summary>The bars of each row (両方（行ごと）), or of the tables one after the other (両方（上下）)</summary>
        string[] Bars => rbDj.Checked ? new[] { DjBar } : rbPair.Checked || rbSplit.Checked ? new[] { LampBar, DjBar } : new[] { LampBar };
        /// <summary>The value of client.json's StatsBarsColor</summary>
        string ColorValue => rbDj.Checked ? "dj" : rbPair.Checked ? "pair" : rbSplit.Checked ? "split" : "lamp";
        /// <summary>The short name of a bar beside it or above its table: クリア / DJ LV</summary>
        static string TagOf(string bar) => bar == DjBar ? "DJ LV" : "クリア";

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
            options.Controls.Add(Group(Text("色:"), rbLamp, rbDj, rbPair, rbSplit));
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
            tip.SetToolTip(rbPair, "1行にクリアランプと DJ LEVEL の棒を上下に並べます");
            tip.SetToolTip(rbSplit, "クリアランプの表の下に DJ LEVEL の表を出します");
            tip.SetToolTip(rbCount, "棒の長さを譜面数に合わせます（合計の行は出しません）");
            Disposed += (_, _) => tip.Dispose();

            rbLamp.CheckedChanged += (_, _) => { if (rbLamp.Checked) { OnColorChanged(); } };
            rbDj.CheckedChanged += (_, _) => { if (rbDj.Checked) { OnColorChanged(); } };
            rbPair.CheckedChanged += (_, _) => { if (rbPair.Checked) { OnColorChanged(); } };
            rbSplit.CheckedChanged += (_, _) => { if (rbSplit.Checked) { OnColorChanged(); } };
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
            (value.StatsBarsColor switch { "dj" => rbDj, "pair" => rbPair, "split" => rbSplit, "lamp" => rbLamp, _ => value.StatsBarsDjLevel ? rbDj : rbLamp }).Checked = true;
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
            Save(s => { s.StatsBarsColor = ColorValue; s.StatsBarsDjLevel = rbDj.Checked; });
            canvas.Refresh2();
        }

        void OnWidthChanged()
        {
            Save(s => s.StatsBarsByCount = rbCount.Checked);
            canvas.Refresh2();
        }

        /// <summary>The shares shown right of a bar: those checked in 右の割合 (ASSIST .. EXH / B .. MAX- by default), in the fixed order</summary>
        Share[] Columns(string bar)
        {
            var picked = bar == DjBar ? settings?.StatsBarsDjColumns : settings?.StatsBarsLampColumns;
            var all = SharesOf(bar);
            return picked == null ? all.Where(x => x.Default).ToArray() : all.Where(x => picked.Contains(x.Name)).ToArray();
        }

        /// <summary>The shares of the bars shown (both, under their names, when both bars are shown)</summary>
        void FillColumnsMenu()
        {
            columnsMenu.Items.Clear();
            foreach (var bar in Bars)
            {
                if (Bars.Length > 1)
                {
                    if (columnsMenu.Items.Count > 0) { columnsMenu.Items.Add(new ToolStripSeparator()); }
                    columnsMenu.Items.Add(new ToolStripMenuItem(TagOf(bar)) { Enabled = false });
                }
                var shown = Columns(bar);
                foreach (var share in SharesOf(bar))
                {
                    var item = new ToolStripMenuItem(share.Text) { Checked = shown.Contains(share), CheckOnClick = true };
                    item.CheckedChanged += (_, _) =>
                    {
                        var now = SharesOf(bar).Where(x => x == share ? item.Checked : Columns(bar).Contains(x)).Select(x => x.Name).ToArray();
                        Save(st => { if (bar == DjBar) { st.StatsBarsDjColumns = now; } else { st.StatsBarsLampColumns = now; } });
                        canvas.Refresh2();
                    };
                    columnsMenu.Items.Add(item);
                }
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
            /* The charts counted: without LOCKED / NOT DISPLAYED unless 未解禁を含める (a rival has none) */
            int count = total == null ? 0 : locked || isRival ? total.Rows.Count : total.Rows.Count(r => r.ClearMark != "LOCKED" && r.ClearMark != "NOT DISPLAYED");
            caption.Text = items.Count == 0 ? emptyText ?? "" : total != null ? $"{title}: {count:N0} 譜面" : title;
            scroll.AutoScrollPosition = Point.Empty;
            canvas.Refresh2();
        }

        /// <summary>The rows as tables, for Excel: one per bar shown (帯グラフ, or 帯グラフ_クリア and 帯グラフ_DJ LV)</summary>
        public IEnumerable<ExcelSheet> ExportSheets(string name, string at) =>
            Bars.Select(bar => ExportSheet(Bars.Length > 1 ? $"{name}_{TagOf(bar)}" : name, at, bar)).ToList();

        /// <summary>A bar's rows as a table, for Excel: the counts of each part and the shares</summary>
        ExcelSheet ExportSheet(string name, string at, string bar)
        {
            var parts = PartsOf(bar).Where(p => includeLocked || p.Name != LockedName).ToList();
            var shares = Columns(bar);
            var headers = new[] { "分類", "譜面数" }.Concat(parts.Select(p => p.Name)).Concat(shares.Select(p => p.Text)).ToList();
            var mark = MarkOf(bar);
            var rows = Ordered().Select(i =>
            {
                var counted = Counted(i.Rows, includeLocked);
                var noPlay = parts.First(p => p.Name == "NO PLAY");
                var counts = parts.ToDictionary(p => p, _ => 0);
                foreach (var r in counted) { counts[parts.FirstOrDefault(p => p.Marks.Contains(mark(r))) ?? noPlay]++; }
                return new[] { i.Label, counted.Count.ToString() }.Concat(parts.Select(p => counts[p].ToString()))
                    .Concat(shares.Select(p => SharePercent(counted, p))).ToArray();
            });
            var cap = $"{title}（色: {bar}、{(includeLocked ? "分母に未解禁を含む" : "解禁済みの譜面のみ")}）";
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
            /// <summary>A share's cell: its row, the bar, the share, the counted charts of the row and where it is</summary>
            record ShareCell(Item Item, string Bar, Share Share, List<ChartRow> Counted, Rectangle Rect);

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
            /// <summary>両方（行ごと）: two thinner bars in each row</summary>
            bool Pair => owner.rbPair.Checked;
            /// <summary>One bar's line: a whole row, or one of the two lines of a 両方（行ごと） row</summary>
            int LineHeight => Pair ? Math.Max(Px(19), Font.Height + Px(3)) : Math.Max(Px(26), Font.Height + Px(10));
            int BarHeight => Pair ? Px(15) : Px(18);
            /// <summary>The space above and below the two lines of a 両方（行ごと） row</summary>
            int PairPad => Px(3);
            int HeadHeight => Font.Height + Px(10);
            /// <summary>A line of 両方（行ごと）'s header (the shares of クリア, then of DJ LV)</summary>
            int HeadLine => Font.Height + Px(4);
            /// <summary>The space between the two tables of 両方（上下）</summary>
            int BlockGap => Px(18);
            int Pad => Px(8);
            int ColumnGap => Px(8);

            /// <summary>The tables: one (with one or, 両方（行ごと）, two bars in each row) or, 両方（上下）, one per bar</summary>
            string[][] Blocks => owner.rbSplit.Checked ? owner.Bars.Select(b => new[] { b }).ToArray() : new[] { owner.Bars };
            int ItemHeight(string[] bars) => bars.Length == 1 ? LineHeight : LineHeight * bars.Length + PairPad * 2;
            int HeaderHeight(string[] bars) => bars.Length == 1 ? HeadHeight : HeadLine * bars.Length + Px(6);

            /// <summary>The rows shown: no total when the bars are by count (it would dwarf the others)</summary>
            List<Item> Shown => owner.Ordered().Where(i => !(owner.rbCount.Checked && i.IsTotal)).ToList();

            public void Refresh2()
            {
                hover = null;
                hoverName = null;
                hoverCell = null;
                tip.Hide(this);
                var shown = Shown;
                var blocks = Blocks;
                Height = shown.Count == 0 ? Px(40)
                    : blocks.Sum(b => HeaderHeight(b) + ItemHeight(b) * shown.Count) + BlockGap * (blocks.Length - 1) + Px(8);
                Invalidate();
            }

            protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Refresh2(); }
            protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Refresh2(); }

            /// <summary>A column's width: the one set by dragging (saved at 96 dpi), else what fits its texts</summary>
            int ColumnWidth(int saved, int fit, int min) => Math.Max(saved > 0 ? Px(saved) : fit, min);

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
                var blocks = Blocks;
                var shareSets = owner.Bars.ToDictionary(b => b, b => owner.Columns(b));
                var allShares = shareSets.Values.SelectMany(x => x).ToList();
                var counted = shown.ToDictionary(i => i, i => Counted(i.Rows, owner.includeLocked));
                var s = owner.settings;
                using var bold = new Font(Font, FontStyle.Bold);
                /* The texts in the thinner bars of 両方（行ごと） */
                using var barFont = Pair ? new Font(Font.FontFamily, Font.SizeInPoints * 0.86f) : null;
                /* Columns: name, count, (両方（行ごと）: クリア / DJ LV,) bar, the shares; each fits its texts unless dragged */
                var nameTexts = shown.Select(i => TextRenderer.MeasureText(g, i.Label, i.IsTotal ? bold : Font).Width);
                if (blocks.Length > 1) { nameTexts = nameTexts.Concat(owner.Bars.Select(b => TextRenderer.MeasureText(g, TagOf(b), bold).Width)); }
                int nameW = ColumnWidth(s?.StatsBarsNameWidth ?? 0, nameTexts.Max() + Px(4), Px(30));
                int countW = ColumnWidth(s?.StatsBarsCountWidth ?? 0, Math.Max(TextRenderer.MeasureText(g, "譜面数", Font).Width,
                    shown.Max(i => TextRenderer.MeasureText(g, $"{counted[i].Count:N0}", Font).Width)) + Px(4), Px(20));
                int tagW = Pair ? owner.Bars.Max(b => TextRenderer.MeasureText(g, TagOf(b), Font).Width) + Px(2) : 0;
                int shareW = ColumnWidth(s?.StatsBarsShareWidth ?? 0, Math.Max(allShares.Count == 0 ? 0 : allShares.Max(x => TextRenderer.MeasureText(g, x.Head, Font).Width),
                    TextRenderer.MeasureText(g, "100%", bold).Width) + Px(10), Px(30));
                shareCount = shareSets.Values.Max(x => x.Length);
                nameRight = Pad + nameW;
                countRight = nameRight + ColumnGap + countW;
                int tagL = countRight + ColumnGap;
                int barL = Pair ? tagL + tagW + ColumnGap : tagL;
                sharesLeft = Math.Max(base.Width - Pad - shareW * shareCount, barL + Px(40));
                laidOut = true;
                int barR = sharesLeft - ColumnGap;
                int maxN = Math.Max(1, shown.Max(i => counted[i].Count));

                var gray = SystemColors.GrayText;
                using var faint = new Pen(Color.FromArgb(215, 218, 224));
                using var rule = new Pen(Color.FromArgb(225, 228, 233));
                using var totalRule = new Pen(Color.FromArgb(150, 156, 166));
                int y = 0;
                for (int bi = 0; bi < blocks.Length; bi++)
                {
                    var bars = blocks[bi];
                    if (bi > 0) { y += BlockGap; }

                    /* The header: the table's name (両方（上下）), the count's and the shares' names, and faint dividers to drag. 両方（行ごと）
                       has a line of share names per bar, beside its クリア / DJ LV */
                    int hh = HeaderHeight(bars);
                    if (blocks.Length > 1) { TextRenderer.DrawText(g, TagOf(bars[0]), bold, new Rectangle(Pad, y, nameW, hh), ForeColor, flags); }
                    TextRenderer.DrawText(g, "譜面数", Font, new Rectangle(nameRight + ColumnGap, y, countW, hh), gray, flags | TextFormatFlags.Right);
                    for (int k = 0; k < bars.Length; k++)
                    {
                        var line = bars.Length == 1 ? new Rectangle(0, y, 0, hh) : new Rectangle(0, y + Px(3) + HeadLine * k, 0, HeadLine);
                        if (bars.Length > 1) { TextRenderer.DrawText(g, TagOf(bars[k]), Font, new Rectangle(tagL, line.Y, tagW, line.Height), gray, flags); }
                        var heads = shareSets[bars[k]];
                        /* A bar with fewer shares than the other: its columns at the right */
                        int skip = shareCount - heads.Length;
                        for (int j = 0; j < heads.Length; j++)
                        {
                            TextRenderer.DrawText(g, heads[j].Head, Font, new Rectangle(sharesLeft + shareW * (j + skip), line.Y, shareW, line.Height), gray, flags | TextFormatFlags.Right);
                        }
                    }
                    foreach (var x in new[] { nameRight + ColumnGap / 2, countRight + ColumnGap / 2 }.Concat(shareCount > 0 ? new[] { sharesLeft - ColumnGap / 2 } : Array.Empty<int>()))
                    {
                        g.DrawLine(faint, x, y + Px(4), x, y + hh - Px(4));
                    }
                    y += hh;

                    int ih = ItemHeight(bars);
                    int inner = bars.Length == 1 ? 0 : PairPad;
                    foreach (var item in shown)
                    {
                        var font = item.IsTotal ? bold : Font;
                        g.DrawLine(item.IsTotal ? totalRule : rule, Pad, y, base.Width - Pad, y);
                        /* The name and the count on the first line; the whole row is the name's (for a segment's row and the click) */
                        var nameRect = new Rectangle(Pad, y, nameW, ih);
                        var firstLine = new Rectangle(Pad, y + inner, nameW, LineHeight);
                        bool link = item.Folder != null;
                        using (var under = link && item == hoverName ? new Font(font, FontStyle.Underline) : null)
                        {
                            TextRenderer.DrawText(g, item.Label, under ?? font, firstLine, link ? Color.FromArgb(11, 92, 173) : ForeColor, flags);
                        }
                        names.Add((nameRect, item));
                        var c = counted[item];
                        TextRenderer.DrawText(g, $"{c.Count:N0}", Font, new Rectangle(nameRight + ColumnGap, y + inner, countW, LineHeight), gray, flags | TextFormatFlags.Right);
                        for (int k = 0; k < bars.Length; k++)
                        {
                            string bar = bars[k];
                            int ly = y + inner + LineHeight * k;
                            if (Pair) { TextRenderer.DrawText(g, TagOf(bar), Font, new Rectangle(tagL, ly, tagW, LineHeight), gray, flags); }
                            if (c.Count == 0)
                            {
                                if (k == 0) { TextRenderer.DrawText(g, "解禁済みの譜面がありません", Font, new Rectangle(barL, ly, Math.Max(barR - barL, 0), LineHeight), gray, flags); }
                                continue;
                            }
                            int top = ly + (LineHeight - BarHeight) / 2;
                            int right = owner.rbCount.Checked ? barL + (int)Math.Round((double)(barR - barL) * c.Count / maxN) : barR;
                            var segs = LayOutBar(bar, c, barL, Math.Max(right, barL + 1), top, BarHeight);
                            PaintBars(g, segs, hover != null && segs.Contains(hover) ? hover : null, barFont ?? Font, BackColor, Px(4));
                            segments.AddRange(segs);
                            var shares = shareSets[bar];
                            int skip = shareCount - shares.Length;
                            for (int j = 0; j < shares.Length; j++)
                            {
                                var rect = new Rectangle(sharesLeft + shareW * (j + skip), ly + 1, shareW, LineHeight - 1);
                                if (hoverCell != null && hoverCell.Item == item && hoverCell.Share == shares[j])
                                {
                                    using var back = new SolidBrush(Color.FromArgb(207, 226, 255));
                                    g.FillRectangle(back, rect);
                                }
                                TextRenderer.DrawText(g, SharePercent(c, shares[j]), font, rect, ForeColor, flags | TextFormatFlags.Right);
                                cells.Add(new ShareCell(item, bar, shares[j], c, rect));
                            }
                        }
                        y += ih;
                    }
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
                if (c.Share.Name != "MAX" && Detail(rows, c.Bar) is string d) { lines.Add($"うち {d}"); }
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
                    var detail = c.Share.Name != "MAX" && Detail(rows, c.Bar) is string d ? $"（{d}）" : "";
                    using var dialog = new ChartListDialog($"{owner.title} / {c.Item.Label} / {c.Bar}: {c.Share.Text}{detail}", rows, owner.rival);
                    dialog.ShowDialog(FindForm());
                }
            }
        }
    }
}
