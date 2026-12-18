namespace BeatLedger
{
    /// <summary>
    /// 曲スコア一覧: the shown charts (the folder and the chart scope) broken down by clear lamp and by DJ LEVEL, as two stacked
    /// bars above the list, the best on the left. The header opens and closes it. Hovering a segment tells its count and the
    /// share of that lamp / level or better; a click lists its charts. LOCKED / NOT DISPLAYED are left out of the bars unless
    /// 未解禁を含める is checked (the same denominators as the statistics tab)
    /// </summary>
    sealed class FolderBreakdown : Control
    {
        /// <summary>One segment kind: the name, the short text in the bar, the fill and the marks it counts</summary>
        record Part(string Name, string Short, Color Fill, string[] Marks, bool Ranked = true);

        /// <summary>A segment as laid out: the part, its charts, the charts of it and better, the rectangle</summary>
        record Segment(Part Part, List<ChartRow> Rows, int AtLeast, int Total, Rectangle Rect, string Bar);

        const string LockedName = "未解禁";
        static readonly string[] LockedMarks = { "LOCKED", "NOT DISPLAYED" };
        static readonly Color NoPlayFill = Color.FromArgb(222, 226, 232);
        static readonly Color LockedFill = Color.FromArgb(242, 243, 246);

        static readonly Part[] LampParts =
        {
            /* PERFECT counts as FC: the game keeps no PERFECT and lights the folder FC (as the folder lamps and DJ POINT) */
            new("FULLCOMBO CLEAR", "FC", Color.FromArgb(0, 155, 165), new[] { "FULLCOMBO CLEAR", "PERFECT CLEAR" }),
            new("EXHARD CLEAR", "EXH", Color.FromArgb(235, 185, 0), new[] { "EXHARD CLEAR" }),
            new("HARD CLEAR", "HARD", Color.FromArgb(215, 45, 45), new[] { "HARD CLEAR" }),
            new("CLEAR", "CLEAR", Color.FromArgb(30, 110, 230), new[] { "CLEAR" }),
            new("EASY CLEAR", "EASY", Color.FromArgb(65, 165, 50), new[] { "EASY CLEAR" }),
            new("ASSIST CLEAR", "ASSIST", Color.FromArgb(145, 85, 215), new[] { "ASSIST CLEAR" }),
            new("FAILED", "FAILED", Color.FromArgb(110, 115, 125), new[] { "FAILED" }),
            new("NO PLAY", "NO PLAY", NoPlayFill, new[] { "NO PLAY" }, false),
            new(LockedName, LockedName, LockedFill, LockedMarks, false),
        };

        static readonly Part[] DjParts =
        {
            new("MAX", "MAX", Color.FromArgb(225, 50, 120), new[] { "MAX" }),
            new("AAA", "AAA", Color.FromArgb(215, 160, 0), new[] { "AAA" }),
            new("AA", "AA", Color.FromArgb(145, 155, 175), new[] { "AA" }),
            new("A", "A", Color.FromArgb(40, 140, 80), new[] { "A" }),
            new("B", "B", Color.FromArgb(70, 120, 190), new[] { "B" }),
            new("C", "C", Color.FromArgb(110, 150, 205), new[] { "C" }),
            new("D", "D", Color.FromArgb(145, 172, 215), new[] { "D" }),
            new("E", "E", Color.FromArgb(175, 193, 225), new[] { "E" }),
            new("F", "F", Color.FromArgb(200, 210, 232), new[] { "F" }),
            new("NO PLAY", "NO PLAY", NoPlayFill, new[] { "NO PLAY" }, false),
            new(LockedName, LockedName, LockedFill, LockedMarks, false),
        };

        readonly CheckBox chkLocked = new() { Text = "未解禁を含める", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        readonly CheckBox chkOneRow = new() { Text = "1段で表示", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        /* The bar names and where they are drawn (one above the other, or side by side in one row) */
        readonly List<(string text, Rectangle rect)> labels = new();
        readonly ToolTip tip = new() { AutoPopDelay = 30000 };
        readonly List<Segment> segments = new();
        List<ChartRow> rows = new();
        string title = "";
        bool rival;
        bool open = true;
        Segment hover;

        /// <summary>The panel was opened or closed by the user (saved to client.json)</summary>
        public event Action<bool> OpenChanged;
        /// <summary>未解禁を含める was changed by the user (saved to client.json)</summary>
        public event Action<bool> IncludeLockedChanged;
        /// <summary>1段で表示 was changed by the user (saved to client.json)</summary>
        public event Action<bool> OneRowChanged;

        public FolderBreakdown()
        {
            Dock = DockStyle.Top;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Controls.Add(chkLocked);
            Controls.Add(chkOneRow);
            tip.SetToolTip(chkOneRow, "クリアランプと DJ LEVEL を左右に半分ずつ並べて、1段の高さにします");
            chkOneRow.CheckedChanged += (_, _) =>
            {
                FitHeight();
                Layout2();
                Invalidate();
                if (!loading) { OneRowChanged?.Invoke(chkOneRow.Checked); }
            };
            tip.SetToolTip(chkLocked, "未解禁（LOCKED・未購入）と選曲画面に出ない曲（NOT DISPLAYED）の譜面も、グラフと割合の分母に入れます（統計タブの同じ名前のチェックと同じ考え方）");
            chkLocked.CheckedChanged += (_, _) =>
            {
                Layout2();
                Invalidate();
                if (!loading) { IncludeLockedChanged?.Invoke(chkLocked.Checked); }
            };
            Disposed += (_, _) => tip.Dispose();
            FitHeight();
        }

        bool loading;

        /// <summary>The saved settings (no events)</summary>
        public void Apply(bool isOpen, bool includeLocked, bool oneRow)
        {
            loading = true;
            chkLocked.Checked = includeLocked;
            chkOneRow.Checked = oneRow;
            loading = false;
            SetOpen(isOpen, false);
        }

        /// <summary>The charts to break down (the list's rows), the title of the chart list windows, and whether they are a rival's</summary>
        public void SetRows(List<ChartRow> value, string folderTitle, bool isRival)
        {
            rows = value ?? new List<ChartRow>();
            title = folderTitle ?? "";
            rival = isRival;
            Layout2();
            Invalidate();
        }

        int Px(float v) => (int)Math.Round(v * DeviceDpi / 96f);
        int HeaderHeight => Math.Max(Px(22), Font.Height + Px(8));
        int BarHeight => Px(20);
        int Gap => Px(5);
        int LabelWidth => Px(76);

        void FitHeight()
        {
            int bars = chkOneRow.Checked ? 1 : 2;
            Height = open ? HeaderHeight + (Gap + BarHeight) * bars + Px(8) : HeaderHeight;
            chkLocked.Visible = open;
            chkOneRow.Visible = open;
            PlaceChecks();
        }

        /// <summary>The checks at the right of the header: 1段で表示, 未解禁を含める</summary>
        void PlaceChecks()
        {
            /* Sized from the text (AutoSize cut the last letters on a high DPI monitor) */
            foreach (var c in new[] { chkLocked, chkOneRow })
            {
                c.AutoSize = false;
                c.Size = new Size(TextRenderer.MeasureText(c.Text, c.Font).Width + Px(24), Math.Max(c.Font.Height + Px(4), Px(18)));
            }
            int x = Width - chkLocked.Width - Px(8);
            chkLocked.Location = new Point(x, (HeaderHeight - chkLocked.Height) / 2);
            chkOneRow.Location = new Point(x - chkOneRow.Width - Px(12), (HeaderHeight - chkOneRow.Height) / 2);
        }

        void SetOpen(bool value, bool user)
        {
            if (open == value && !user) { FitHeight(); Layout2(); return; }
            open = value;
            hover = null;
            tip.Hide(this);
            FitHeight();
            Layout2();
            Invalidate();
            if (user) { OpenChanged?.Invoke(open); }
        }

        /* The sizes follow the monitor's DPI, known only once the handle is there */
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); FitHeight(); Layout2(); }
        protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); FitHeight(); Layout2(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); FitHeight(); }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PlaceChecks();
            Layout2();
        }

        /// <summary>The charts in the bars: without LOCKED / NOT DISPLAYED unless 未解禁を含める</summary>
        List<ChartRow> Counted => chkLocked.Checked ? rows : rows.Where(r => !LockedMarks.Contains(r.ClearMark)).ToList();

        /// <summary>Lays out the segments of both bars</summary>
        void Layout2()
        {
            segments.Clear();
            labels.Clear();
            if (!open) { return; }
            var counted = Counted;
            int y = HeaderHeight + Gap, left = Px(8), right = Width - Px(8);
            if (chkOneRow.Checked)
            {
                /* Side by side: each half has its name and its bar */
                int middle = (left + right) / 2;
                Bar("クリアランプ", LampParts, r => r.ClearMark, left, middle - Px(8), y);
                Bar("DJ LEVEL", DjParts, r => r.DjLevel, middle + Px(8), right, y);
            }
            else
            {
                Bar("クリアランプ", LampParts, r => r.ClearMark, left, right, y);
                Bar("DJ LEVEL", DjParts, r => r.DjLevel, left, right, y + BarHeight + Gap);
            }

            void Bar(string name, Part[] parts, Func<ChartRow, string> mark, int x0, int x1, int top)
            {
                labels.Add((name, new Rectangle(x0, top, LabelWidth - Px(4), BarHeight)));
                AddBar(name, parts, mark, counted, x0 + LabelWidth, x1, top);
            }
        }

        void AddBar(string bar, Part[] parts, Func<ChartRow, string> mark, List<ChartRow> counted, int left, int right, int y)
        {
            if (counted.Count == 0 || right <= left) { return; }
            /* Every chart in exactly one part: a mark the parts don't know counts as NO PLAY */
            var noPlay = parts.First(p => p.Name == "NO PLAY");
            var groups = parts.ToDictionary(p => p, _ => new List<ChartRow>());
            foreach (var r in counted)
            {
                var m = mark(r);
                groups[parts.FirstOrDefault(p => p.Marks.Contains(m)) ?? noPlay].Add(r);
            }
            int total = counted.Count, atLeast = 0, done = 0;
            foreach (var p in parts)
            {
                var g = groups[p];
                if (g.Count == 0) { continue; }
                if (p.Ranked) { atLeast += g.Count; }
                /* Edges from the running total, so the segments fill the bar without rounding gaps */
                int x0 = left + (int)Math.Round((double)(right - left) * done / total);
                done += g.Count;
                int x1 = left + (int)Math.Round((double)(right - left) * done / total);
                if (x1 <= x0) { x1 = x0 + 1; }
                segments.Add(new Segment(p, g, p.Ranked ? atLeast : 0, total, new Rectangle(x0, y, x1 - x0, BarHeight), bar));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            int head = HeaderHeight;
            var headerText = (open ? "▼" : "▶") + " クリアランプ・DJ LEVEL の内訳";
            TextRenderer.DrawText(g, headerText, Font, new Rectangle(Px(6), 0, Width, head), ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            int textRight = Px(6) + TextRenderer.MeasureText(g, headerText, Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
            var note = NoteText();
            if (note != null)
            {
                TextRenderer.DrawText(g, note, Font, new Rectangle(textRight + Px(8), 0, Width, head), SystemColors.GrayText,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            using (var line = new Pen(Color.FromArgb(215, 218, 224)))
            {
                g.DrawLine(line, 0, Height - 1, Width, Height - 1);
            }
            if (!open) { return; }

            foreach (var (text, rect) in labels)
            {
                TextRenderer.DrawText(g, text, Font, rect, ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            if (segments.Count == 0)
            {
                TextRenderer.DrawText(g, rows.Count == 0 ? "譜面がありません" : "解禁済みの譜面がありません", Font,
                    new Rectangle(Px(8) + LabelWidth, head + Gap, Width, BarHeight), SystemColors.GrayText, TextFormatFlags.VerticalCenter);
                return;
            }
            using var small = new Font(Font.FontFamily, Font.SizeInPoints * 0.92f, FontStyle.Bold);
            foreach (var s in segments)
            {
                using (var fill = new SolidBrush(s == hover ? Lighten(s.Part.Fill) : s.Part.Fill)) { g.FillRectangle(fill, s.Rect); }
                if (s.Part.Fill == LockedFill || s.Part.Fill == NoPlayFill)
                {
                    using var edge = new Pen(Color.FromArgb(200, 204, 212));
                    g.DrawRectangle(edge, s.Rect.X, s.Rect.Y, s.Rect.Width - 1, s.Rect.Height - 1);
                }
                DrawSegmentText(g, s, small);
            }
            /* Thin white lines between the segments */
            using var gap = new Pen(BackColor);
            foreach (var s in segments) { if (segments.Any(o => o.Bar == s.Bar && o.Rect.Left >= s.Rect.Right)) { g.DrawLine(gap, s.Rect.Right - 1, s.Rect.Top, s.Rect.Right - 1, s.Rect.Bottom - 1); } }
        }

        /// <summary>The count and what is left out, beside the header</summary>
        string NoteText()
        {
            if (rows.Count == 0) { return null; }
            int locked = rows.Count(r => LockedMarks.Contains(r.ClearMark));
            if (chkLocked.Checked || locked == 0) { return $"{rows.Count:N0} 譜面"; }
            return $"{rows.Count - locked:N0} 譜面（未解禁 {locked:N0} 譜面を除く）";
        }

        /// <summary>The PERFECT CLEAR charts in the FC segment</summary>
        static int Perfects(Segment s) => s.Bar == "DJ LEVEL" ? 0 : s.Rows.Count(r => r.ClearMark == "PERFECT CLEAR");

        /// <summary>The FC segment is "FC/PFC" when it has a PERFECT, for those who care</summary>
        static string ShortOf(Segment s) => Perfects(s) > 0 ? "FC/PFC" : s.Part.Short;

        static string NameOf(Segment s) => Perfects(s) > 0 ? "FULLCOMBO / PERFECT CLEAR" : s.Part.Name;

        /// <summary>"HARD 52%" when it fits, else "52%", else nothing</summary>
        void DrawSegmentText(Graphics g, Segment s, Font font)
        {
            var percent = Percent(s.Rows.Count, s.Total);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            var room = s.Rect.Width - Px(4);
            string text = null;
            foreach (var t in new[] { $"{ShortOf(s)} {percent}", $"{s.Part.Short} {percent}", percent })
            {
                if (TextRenderer.MeasureText(g, t, font, Size.Empty, flags).Width <= room) { text = t; break; }
            }
            if (text == null) { return; }
            TextRenderer.DrawText(g, text, font, s.Rect, TextColor(s.Part.Fill), flags);
        }

        /// <summary>Whole percents from 10 %, one decimal below; never 100 % unless it is all of them</summary>
        static string Percent(int n, int total)
        {
            if (total == 0) { return "-"; }
            double p = n * 100.0 / total;
            if (p >= 10) { return (n < total ? Math.Min(Math.Round(p), 99) : 100).ToString("0") + "%"; }
            return (n > 0 ? Math.Max(Math.Round(p, 1), 0.1) : 0).ToString("0.#") + "%";
        }

        /// <summary>Black on light fills, white on dark ones</summary>
        static Color TextColor(Color fill) => fill.R * 0.299 + fill.G * 0.587 + fill.B * 0.114 > 160 ? Color.FromArgb(40, 40, 40) : Color.White;

        static Color Lighten(Color c) => Color.FromArgb(c.R + (255 - c.R) / 4, c.G + (255 - c.G) / 4, c.B + (255 - c.B) / 4);

        Segment At(Point p) => segments.FirstOrDefault(s => s.Rect.Contains(p));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var s = open ? At(e.Location) : null;
            Cursor = s != null || e.Y < HeaderHeight ? Cursors.Hand : Cursors.Default;
            if (s == hover) { return; }
            hover = s;
            Invalidate();
            if (s == null) { tip.Hide(this); return; }
            var lines = new List<string> { $"{s.Bar}: {NameOf(s)}  {s.Rows.Count:N0} 譜面（{Percent(s.Rows.Count, s.Total)}）" };
            int perfect = Perfects(s);
            if (perfect > 0) { lines.Add($"うち PERFECT CLEAR: {perfect:N0} 譜面"); }
            if (s.Part.Ranked && s.Part != (s.Bar == "DJ LEVEL" ? DjParts : LampParts)[0])
            {
                lines.Add($"{s.Part.Name} 以上: {s.AtLeast:N0} 譜面（{Percent(s.AtLeast, s.Total)}）");
            }
            lines.Add("クリックで譜面の一覧");
            tip.Show(string.Join("\n", lines), this, e.X + Px(12), s.Rect.Bottom + Px(4));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != null) { hover = null; Invalidate(); }
            tip.Hide(this);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) { return; }
            if (e.Y < HeaderHeight) { SetOpen(!open, true); return; }
            if (At(e.Location) is not Segment s) { return; }
            tip.Hide(this);
            using var dialog = new ChartListDialog($"{title} / {s.Bar}: {NameOf(s)}", s.Rows, rival);
            dialog.ShowDialog(FindForm());
        }
    }
}
