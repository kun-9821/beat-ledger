namespace BeatLedger
{
    /// <summary>ヘルプ > Beat Ledger について: the version, the license, the GitHub link and the data folder (as the HTML export's ⓘ)</summary>
    sealed class AboutDialog : Form
    {
        const string RepositoryUrl = "https://github.com/kun-9821/beat-ledger";

        public AboutDialog(string appTitle)
        {
            Text = "Beat Ledger について";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(16, 12, 16, 12);

            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
            Label Text2(string text, Padding margin, Font font = null, bool gray = false) =>
                new() { Text = text, AutoSize = true, Margin = margin, Font = font ?? Font, ForeColor = gray ? SystemColors.GrayText : SystemColors.ControlText, MaximumSize = new Size(560, 0) };

            flow.Controls.Add(Text2(appTitle, new Padding(0, 0, 0, 6), new Font(Font.FontFamily, Font.Size * 1.4f, FontStyle.Bold)));
            flow.Controls.Add(Text2("beatmania IIDX INFINITAS の記録（Reflux API Server から取得）を集めて見るためのツールです。", new Padding(0, 0, 0, 8)));
            flow.Controls.Add(Text2("MIT License", new Padding(0, 0, 0, 2)));
            var link = new LinkLabel { Text = RepositoryUrl, AutoSize = true, Margin = new Padding(0, 0, 0, 2) };
            link.LinkClicked += (_, _) => Open(RepositoryUrl);
            flow.Controls.Add(link);
            var license = Path.Combine(AppContext.BaseDirectory, "LICENSE");
            if (File.Exists(license))
            {
                var licenseLink = new LinkLabel { Text = "ライセンス全文（LICENSE）", AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
                licenseLink.LinkClicked += (_, _) => Open("notepad.exe", $"\"{license}\"");
                flow.Controls.Add(licenseLink);
            }
            flow.Controls.Add(Text2($"データの保存先: {AppPaths.DataDirectory}", new Padding(0, 4, 0, 8)));
            flow.Controls.Add(Text2("beatmania IIDX INFINITAS の記録を扱う非公式のツールで、KONAMI とは関係ありません。", new Padding(0, 0, 0, 12), gray: true));

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(88, 0), Anchor = AnchorStyles.Right };
            flow.Controls.Add(ok);
            AcceptButton = CancelButton = ok;
            Controls.Add(flow);
        }

        static void Open(string file, string args = null)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, args ?? "") { UseShellExecute = true }); }
            catch { /* no browser or editor: nothing to do */ }
        }
    }
}
