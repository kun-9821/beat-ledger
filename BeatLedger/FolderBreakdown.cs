using static BeatLedger.LampBars;

namespace BeatLedger
{
    /// <summary>
    /// 曲スコア一覧: the shown charts (the folder and the chart scope) broken down by clear lamp and by DJ LEVEL, as two stacked
    /// bars above the list, the best on the left. The header opens and closes it. Hovering a segment tells its count and the
    /// share of that lamp / level or better; a click lists its charts. The bars count the listed charts (LOCKED / NOT DISPLAYED
    /// only when 曲スコア一覧's 未解禁を含める lists them). The kinds, colors and painting are LampBars'
    /// </summary>
    sealed class FolderBreakdown : Control
    {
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
        /// <summary>1段で表示 was changed by the user (saved to client.json)</summary>
        public event Action<bool> OneRowChanged;

        public FolderBreakdown()
        {
            Dock = DockStyle.Top;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Controls.Add(chkOneRow);
            tip.SetToolTip(chkOneRow, "クリアランプと DJ LEVEL を左右に半分ずつ並べて、1段の高さにします");
            chkOneRow.CheckedChanged += (_, _) =>
            {
                FitHeight();
                Layout2();
                Invalidate();
                if (!loading) { OneRowChanged?.Invoke(chkOneRow.Checked); }
            };
            Disposed += (_, _) => tip.Dispose();
            FitHeight();
        }

        bool loading;

        /// <summary>The saved settings (no events)</summary>
        public void Apply(bool isOpen, bool oneRow)
        {
            loading = true;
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
            rivalRows = null;
            FitHeight();
            Layout2();
            Invalidate();
        }

        /// <summary>
        /// ライバル比較: my bars and, under each, the same charts with a rival's scores (RivalCompare.RivalRow); rivalRows null: mine only
        /// </summary>
        public void SetPair(List<ChartRow> mine, List<ChartRow> theirs, string name, string folderTitle)
        {
            rows = mine ?? new List<ChartRow>();
            rivalRows = theirs;
            rivalName = name ?? "";
            title = folderTitle ?? "";
            rival = false;
            FitHeight();
            Layout2();
            Invalidate();
        }

        /* ライバル比較: the rival's rows (null: not a pair), and their segments (their chart lists are a rival's) */
        List<ChartRow> rivalRows;
        string rivalName = "";
        readonly HashSet<Segment> rivalSegments = new();
        bool Pair => rivalRows != null;

        int Px(float v) => (int)Math.Round(v * DeviceDpi / 96f);
        int HeaderHeight => Math.Max(Px(22), Font.Height + Px(8));
        int BarHeight => Px(20);
        int Gap => Px(5);
        int LabelWidth => Px(76);

        void FitHeight()
        {
            int bars = (chkOneRow.Checked ? 1 : 2) * (Pair ? 2 : 1);
            Height = open ? HeaderHeight + (Gap + BarHeight) * bars + Px(8) : HeaderHeight;
            chkOneRow.Visible = open;
            PlaceChecks();
        }

        /// <summary>The check at the right of the header: 1段で表示</summary>
        void PlaceChecks()
        {
            /* Sized from the text (AutoSize cut the last letters on a high DPI monitor) */
            var c = chkOneRow;
            c.AutoSize = false;
            c.Size = new Size(TextRenderer.MeasureText(c.Text, c.Font).Width + Px(24), Math.Max(c.Font.Height + Px(4), Px(18)));
            c.Location = new Point(Width - c.Width - Px(8), (HeaderHeight - c.Height) / 2);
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

        /// <summary>Lays out the segments of both bars</summary>
        void Layout2()
        {
            segments.Clear();
            labels.Clear();
            rivalSegments.Clear();
            if (!open) { return; }
            int y = HeaderHeight + Gap, left = Px(8), right = Width - Px(8), step = BarHeight + Gap;
            if (chkOneRow.Checked)
            {
                /* Side by side: each half has its name and its bar (a pair: mine above the rival's) */
                int middle = (left + right) / 2;
                Bars(LampBar, left, middle - Px(8), y);
                Bars(DjBar, middle + Px(8), right, y);
            }
            else
            {
                Bars(LampBar, left, right, y);
                Bars(DjBar, left, right, y + step * (Pair ? 2 : 1));
            }

            void Bars(string name, int x0, int x1, int top)
            {
                if (!Pair) { Bar(name, name, rows, false, x0, x1, top); return; }
                Bar("自分", name, rows, false, x0, x1, top);
                Bar(rivalName, name, rivalRows, true, x0, x1, top + step);
            }

            void Bar(string label, string name, List<ChartRow> counted, bool ofRival, int x0, int x1, int top)
            {
                labels.Add((label, new Rectangle(x0, top, LabelWidth - Px(4), BarHeight)));
                var laid = LayOutBar(name, counted, x0 + LabelWidth, x1, top, BarHeight);
                segments.AddRange(laid);
                if (ofRival) { rivalSegments.UnionWith(laid); }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            int head = HeaderHeight;
            var headerText = (open ? "▼" : "▶") + " クリアランプ・DJ LEVEL の内訳" + (Pair ? $"（自分と {rivalName}）" : "");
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
                TextRenderer.DrawText(g, "譜面がありません", Font,
                    new Rectangle(Px(8) + LabelWidth, head + Gap, Width, BarHeight), SystemColors.GrayText, TextFormatFlags.VerticalCenter);
                return;
            }
            PaintBars(g, segments, hover, Font, BackColor, Px(4));
        }

        /// <summary>The count beside the header</summary>
        string NoteText() => rows.Count == 0 ? null : $"{rows.Count:N0} 譜面";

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
            var lines = TipLines(s);
            if (Pair) { lines.Insert(0, rivalSegments.Contains(s) ? rivalName : "自分"); }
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
            bool ofRival = rival || rivalSegments.Contains(s);
            var who = rivalSegments.Contains(s) ? $"［{rivalName}］" : Pair ? "［自分］" : "";
            using var dialog = new ChartListDialog($"{who}{title} / {TitleOf(s)}", s.Rows, ofRival);
            dialog.ShowDialog(FindForm());
        }
    }
}
