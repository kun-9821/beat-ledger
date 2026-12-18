using static BeatLedger.LampBars;

namespace BeatLedger
{
    /// <summary>
    /// 統計 → 帯グラフ: one stacked bar per row (a group's folders, or a folder's chart types), colored by clear lamp or by DJ LEVEL
    /// (LampBars, as 曲スコア一覧's breakdown), and the shares of two lamps / levels "or better" at the right. The bars are as long
    /// (shares) or as long as their numbers of charts. Hovering a segment tells its count, a click lists its charts; a click on a
    /// folder's name shows that folder by chart type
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
        readonly ComboBox share1 = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
        readonly ComboBox share2 = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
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
            options.Controls.Add(Group(Text("右の割合:"), share1, share2, Text("以上")));
            var tip = new ToolTip();
            tip.SetToolTip(chkReverse, "行を下から並べます（難易度表の段を難しい順に、など。合計の行は最後のまま）");
            tip.SetToolTip(rbCount, "棒の長さを譜面数に合わせます（合計の行は出しません）");
            tip.SetToolTip(share1, "棒の右に「この区分以上」の割合を出す区分");
            tip.SetToolTip(share2, "棒の右に「この区分以上」の割合を出す区分");
            Disposed += (_, _) => tip.Dispose();

            rbLamp.CheckedChanged += (_, _) => { if (rbLamp.Checked) { OnColorChanged(); } };
            rbDj.CheckedChanged += (_, _) => { if (rbDj.Checked) { OnColorChanged(); } };
            rbRate.CheckedChanged += (_, _) => { if (rbRate.Checked) { OnWidthChanged(); } };
            rbCount.CheckedChanged += (_, _) => { if (rbCount.Checked) { OnWidthChanged(); } };
            chkReverse.CheckedChanged += (_, _) => { Save(s => s.StatsBarsReverse = chkReverse.Checked); canvas.Refresh2(); };
            share1.SelectedIndexChanged += (_, _) => OnSharesChanged();
            share2.SelectedIndexChanged += (_, _) => OnSharesChanged();
            FillShares();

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
            FillShares();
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
            loading = true;
            FillShares();
            loading = false;
            Save(s => s.StatsBarsDjLevel = rbDj.Checked);
            canvas.Refresh2();
        }

        void OnWidthChanged()
        {
            Save(s => s.StatsBarsByCount = rbCount.Checked);
            canvas.Refresh2();
        }

        void OnSharesChanged()
        {
            if (loading) { return; }
            var picked = new[] { (share1.SelectedItem as Part)?.Name, (share2.SelectedItem as Part)?.Name };
            Save(s => { if (rbDj.Checked) { s.StatsBarsDjShares = picked; } else { s.StatsBarsLampShares = picked; } });
            canvas.Refresh2();
        }

        /// <summary>The two share choices of the bar kind (the ranked parts but the first, whose share is just its own), as saved</summary>
        void FillShares()
        {
            var parts = PartsOf(Bar).Where(p => p.Ranked).Skip(1).ToList();
            var saved = rbDj.Checked ? settings?.StatsBarsDjShares ?? new[] { "AA", "AAA" } : settings?.StatsBarsLampShares ?? new[] { "EASY CLEAR", "HARD CLEAR" };
            foreach (var (box, i) in new[] { (share1, 0), (share2, 1) })
            {
                box.BeginUpdate();
                box.Items.Clear();
                box.Items.AddRange(parts.ToArray());
                box.DisplayMember = nameof(Part.Short);
                box.EndUpdate();
                var want = saved != null && saved.Length > i ? saved[i] : null;
                box.SelectedItem = parts.FirstOrDefault(p => p.Name == want) ?? parts[Math.Min(i == 0 ? 3 : 1, parts.Count - 1)];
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

        /// <summary>The rows as a table, for Excel: the counts of each part and the two shares</summary>
        public ExcelSheet ExportSheet(string name, string at)
        {
            var parts = PartsOf(Bar).Where(p => includeLocked || p.Name != LockedName).ToList();
            var shares = Shares();
            var headers = new[] { "分類", "譜面数" }.Concat(parts.Select(p => p.Name)).Concat(shares.Select(p => $"{p.Name} 以上")).ToList();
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

        List<Part> Shares() => new[] { share1.SelectedItem as Part, share2.SelectedItem as Part }.Where(p => p != null).ToList();

        string SharePercent(List<ChartRow> counted, Part p) => counted.Count == 0 ? "-" : Percent(AtLeast(counted, Bar, p), counted.Count);

        /// <summary>The rows, drawn and hit-tested by hand (as tall as its rows; the panel around it scrolls)</summary>
        sealed class BarsCanvas : Control
        {
            readonly StatsBars owner;
            readonly ToolTip tip = new() { AutoPopDelay = 30000 };
            readonly List<Segment> segments = new();
            /* Where each row's name is (for the click on a folder's name) and the row */
            readonly List<(Rectangle rect, Item item)> names = new();
            Segment hover;
            Item hoverName;

            public BarsCanvas(StatsBars owner)
            {
                this.owner = owner;
                DoubleBuffered = true;
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
                BackColor = SystemColors.Window;
                Disposed += (_, _) => tip.Dispose();
            }

            int Px(float v) => (int)Math.Round(v * DeviceDpi / 96f);
            int RowHeight => Math.Max(Px(26), Font.Height + Px(10));
            int BarHeight => Px(18);
            int HeadHeight => Font.Height + Px(10);

            /// <summary>The rows shown: no total when the bars are by count (it would dwarf the others)</summary>
            List<Item> Shown => owner.Ordered().Where(i => !(owner.rbCount.Checked && i.IsTotal)).ToList();

            public void Refresh2()
            {
                hover = null;
                hoverName = null;
                tip.Hide(this);
                var shown = Shown;
                Height = shown.Count == 0 ? Px(40) : HeadHeight + RowHeight * shown.Count + Px(8);
                Invalidate();
            }

            protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Refresh2(); }
            protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Refresh2(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(BackColor);
                segments.Clear();
                names.Clear();
                var shown = Shown;
                var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                if (shown.Count == 0)
                {
                    TextRenderer.DrawText(g, owner.emptyText ?? "譜面がありません", Font, new Rectangle(Px(8), 0, Width, Px(32)), SystemColors.GrayText, flags);
                    return;
                }
                string bar = owner.Bar;
                var shares = owner.Shares();
                using var bold = new Font(Font, FontStyle.Bold);
                /* Columns: name, count, bar, the two shares */
                int pad = Px(8);
                int nameW = Math.Clamp(shown.Max(i => TextRenderer.MeasureText(g, i.Label, i.IsTotal ? bold : Font).Width) + Px(6), Px(60), Px(260));
                int countW = TextRenderer.MeasureText(g, "00,000 譜面", Font).Width;
                int shareW = Math.Max(TextRenderer.MeasureText(g, "ASSIST 以上", Font).Width, TextRenderer.MeasureText(g, "100%", bold).Width) + Px(8);
                int barL = pad + nameW + Px(6) + countW + Px(10);
                int barR = Width - pad - shareW * shares.Count - Px(10);
                if (barR < barL + Px(40)) { barR = barL + Px(40); }
                int maxN = Math.Max(1, shown.Max(i => Counted(i.Rows, owner.includeLocked).Count));

                /* The header: the share columns' names */
                var gray = SystemColors.GrayText;
                TextRenderer.DrawText(g, "譜面数", Font, new Rectangle(pad + nameW + Px(6), 0, countW, HeadHeight), gray, flags | TextFormatFlags.Right);
                for (int k = 0; k < shares.Count; k++)
                {
                    TextRenderer.DrawText(g, $"{shares[k].Short} 以上", Font, new Rectangle(barR + Px(10) + shareW * k, 0, shareW, HeadHeight), gray,
                        flags | TextFormatFlags.Right);
                }

                using var rule = new Pen(Color.FromArgb(225, 228, 233));
                using var totalRule = new Pen(Color.FromArgb(150, 156, 166));
                int y = HeadHeight;
                foreach (var item in shown)
                {
                    var font = item.IsTotal ? bold : Font;
                    g.DrawLine(item.IsTotal ? totalRule : rule, pad, y, Width - pad, y);
                    var nameRect = new Rectangle(pad, y, nameW, RowHeight);
                    bool link = item.Folder != null;
                    using (var under = link && item == hoverName ? new Font(font, FontStyle.Underline) : null)
                    {
                        TextRenderer.DrawText(g, item.Label, under ?? font, nameRect, link ? Color.FromArgb(11, 92, 173) : ForeColor, flags);
                    }
                    names.Add((nameRect, item));
                    var counted = Counted(item.Rows, owner.includeLocked);
                    TextRenderer.DrawText(g, $"{counted.Count:N0} 譜面", Font, new Rectangle(pad + nameW + Px(6), y, countW, RowHeight), gray,
                        flags | TextFormatFlags.Right);
                    int top = y + (RowHeight - BarHeight) / 2;
                    if (counted.Count == 0)
                    {
                        TextRenderer.DrawText(g, "解禁済みの譜面がありません", Font, new Rectangle(barL, y, barR - barL, RowHeight), gray, flags);
                    }
                    else
                    {
                        int right = owner.rbCount.Checked ? barL + (int)Math.Round((double)(barR - barL) * counted.Count / maxN) : barR;
                        var segs = LayOutBar(bar, counted, barL, Math.Max(right, barL + 1), top, BarHeight);
                        PaintBars(g, segs, hover != null && segs.Contains(hover) ? hover : null, Font, BackColor, Px(4));
                        segments.AddRange(segs);
                        for (int k = 0; k < shares.Count; k++)
                        {
                            TextRenderer.DrawText(g, owner.SharePercent(counted, shares[k]), font, new Rectangle(barR + Px(10) + shareW * k, y, shareW, RowHeight),
                                ForeColor, flags | TextFormatFlags.Right);
                        }
                    }
                    y += RowHeight;
                }
            }

            Segment At(Point p) => segments.FirstOrDefault(s => s.Rect.Contains(p));
            Item NameAt(Point p) => names.FirstOrDefault(n => n.rect.Contains(p) && n.item.Folder != null).item;

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                var s = At(e.Location);
                var n = s == null ? NameAt(e.Location) : null;
                Cursor = s != null || n != null ? Cursors.Hand : Cursors.Default;
                if (s == hover && n == hoverName) { return; }
                hover = s;
                hoverName = n;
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
                else
                {
                    tip.Hide(this);
                }
            }

            /// <summary>The row a segment is on</summary>
            Item ItemOf(Segment s) => names.FirstOrDefault(n => n.rect.Top <= s.Rect.Top && s.Rect.Bottom <= n.rect.Bottom).item;

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (hover != null || hoverName != null) { hover = null; hoverName = null; Invalidate(); }
                tip.Hide(this);
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                if (e.Button != MouseButtons.Left) { return; }
                tip.Hide(this);
                if (At(e.Location) is Segment s)
                {
                    var item = ItemOf(s);
                    using var dialog = new ChartListDialog($"{owner.title} / {item?.Label} / {s.Bar}: {NameOf(s)}", s.Rows, owner.rival);
                    dialog.ShowDialog(FindForm());
                }
                else if (NameAt(e.Location) is Item n)
                {
                    owner.FolderClicked?.Invoke(n.Folder);
                }
            }
        }
    }
}
