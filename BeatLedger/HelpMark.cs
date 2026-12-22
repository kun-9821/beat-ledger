namespace BeatLedger
{
    /// <summary>
    /// A round orange "!" (or a blue "i" for a plain explanation) that explains something without taking a line: the text shows while the
    /// mouse is on it, and a click keeps it shown until the next click anywhere (the mark too), Esc, leaving the tab or the window
    /// </summary>
    public sealed class HelpMark : Label
    {
        public static readonly Color InfoColor = Color.FromArgb(42, 111, 219);
        string text;
        readonly ToolTip hoverTip = new() { AutoPopDelay = 30000, InitialDelay = 200 };
        readonly ToolTip pinnedTip = new();
        ClickAway filter;
        Form form;

        public HelpMark(string text, bool info = false)
        {
            this.text = text;
            Text = info ? "i" : "!";
            AutoSize = false;
            Size = new Size(18, 18);
            TextAlign = ContentAlignment.MiddleCenter;
            Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            ForeColor = Color.White;
            BackColor = info ? InfoColor : Color.FromArgb(230, 140, 0);
            Cursor = Cursors.Hand;
            Fit();
            hoverTip.SetToolTip(this, text);
            /* Hidden when the tab (or anything above) is hidden */
            VisibleChanged += (_, _) => { if (!Visible) { Unpin(); } };
            HandleCreated += (_, _) =>
            {
                Fit();
                if (form != null) { return; }
                form = FindForm();
                if (form != null) { form.Deactivate += (_, _) => Unpin(); }
                /* A tab change (also with Ctrl+Tab) doesn't always raise VisibleChanged here */
                for (var p = Parent; p != null; p = p.Parent)
                {
                    if (p is TabControl tabs) { tabs.SelectedIndexChanged += (_, _) => Unpin(); }
                }
            };
        }

        /// <summary>The circle at the DPI of the screen (18 px at 96 dpi; the font already follows the DPI)</summary>
        void Fit()
        {
            int d = (int)Math.Round(18 * DeviceDpi / 96f);
            if (Region != null && Width == d) { return; }
            Size = new Size(d, d);
            var circle = new System.Drawing.Drawing2D.GraphicsPath();
            circle.AddEllipse(0, 0, d, d);
            Region = new Region(circle);
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            Fit();
        }

        bool Pinned => filter != null;

        /// <summary>The text shown (changed while shown: shown again)</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string HelpText
        {
            get => text;
            set
            {
                if (value == text) { return; }
                text = value ?? "";
                hoverTip.SetToolTip(this, text);
                if (Pinned) { pinnedTip.Show(text, this, 0, Height + 2); }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) { return; }
            if (Pinned) { Unpin(); return; }
            hoverTip.Hide(this);
            hoverTip.Active = false;
            pinnedTip.Show(text, this, 0, Height + 2);
            filter = new ClickAway(this);
            Application.AddMessageFilter(filter);
        }

        void Unpin()
        {
            if (!Pinned) { return; }
            Application.RemoveMessageFilter(filter);
            filter = null;
            pinnedTip.Hide(this);
            hoverTip.Active = true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Unpin();
                hoverTip.Dispose();
                pinnedTip.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>Hides the pinned text on a mouse button press outside the mark, or Esc</summary>
        sealed class ClickAway : IMessageFilter
        {
            const int WM_KEYDOWN = 0x100, WM_LBUTTONDOWN = 0x201, WM_RBUTTONDOWN = 0x204, WM_MBUTTONDOWN = 0x207,
                WM_NCLBUTTONDOWN = 0xA1, WM_NCRBUTTONDOWN = 0xA4, VK_ESCAPE = 0x1B;
            readonly HelpMark mark;

            public ClickAway(HelpMark mark) => this.mark = mark;

            public bool PreFilterMessage(ref Message m)
            {
                bool press = m.Msg is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_NCLBUTTONDOWN or WM_NCRBUTTONDOWN;
                bool esc = m.Msg == WM_KEYDOWN && (int)m.WParam == VK_ESCAPE;
                /* A press on the mark itself is its own toggle (OnMouseDown) */
                if (press && m.HWnd != mark.Handle || esc)
                {
                    mark.BeginInvoke(mark.Unpin);
                    return esc; /* Esc only closes the text */
                }
                return false;
            }
        }
    }
}
