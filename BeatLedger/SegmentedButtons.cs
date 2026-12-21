namespace BeatLedger
{
    /// <summary>
    /// A row of radio buttons drawn as buttons (one pressed): a choice in one click. Its own container, so its buttons are
    /// exclusive among themselves only. SelectedIndex set in code raises no Changed
    /// </summary>
    sealed class SegmentedButtons : FlowLayoutPanel
    {
        readonly List<RadioButton> buttons = new();
        bool setting;

        /// <summary>The user chose another button</summary>
        public event Action Changed;

        public SegmentedButtons(ToolTip tip, params (string text, string tip)[] items)
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            WrapContents = false;
            Margin = new Padding(0, 0, 0, 0);
            Padding = new Padding(0);
            foreach (var (text, note) in items)
            {
                var b = new RadioButton
                {
                    Text = text, Appearance = Appearance.Button, AutoSize = true, TextAlign = ContentAlignment.MiddleCenter,
                    Margin = new Padding(0, 2, 0, 2), MinimumSize = new Size(36, 0),
                };
                if (note != null) { tip.SetToolTip(b, note); }
                b.CheckedChanged += (_, _) => { if (b.Checked && !setting) { Changed?.Invoke(); } };
                buttons.Add(b);
                Controls.Add(b);
            }
            buttons[0].Checked = true;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int SelectedIndex
        {
            get => buttons.FindIndex(b => b.Checked);
            set
            {
                setting = true;
                try { buttons[value].Checked = true; }
                finally { setting = false; }
            }
        }
    }
}
