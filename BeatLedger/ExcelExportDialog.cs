namespace BeatLedger
{
    /// <summary>
    /// Asked before an Excel export (one tab or all tabs): the columns shown (as chosen in 表示設定) or every column.
    /// Shown at once; the data is collected after OK. The choice is kept in client.json (ExcelAllColumns)
    /// </summary>
    public sealed class ExcelExportDialog : Form
    {
        readonly RadioButton shown = new() { Text = "表示している列（表示設定のとおり）", AutoSize = true };
        readonly RadioButton every = new() { Text = "すべての列（隠している列も）", AutoSize = true };

        /// <summary>Every column was chosen</summary>
        public bool AllColumns => every.Checked;

        /// <param name="lines">What is written: a short line each</param>
        public ExcelExportDialog(IEnumerable<string> lines, bool allColumns)
        {
            Text = "Excel に書き出し";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            (allColumns ? every : shown).Checked = true;

            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(12), WrapContents = false };
            foreach (var line in lines) { flow.Controls.Add(new Label { Text = line, AutoSize = true, Margin = new Padding(3, 0, 3, 2) }); }
            flow.Controls.Add(new Label { Text = "一覧の列:", AutoSize = true, Margin = new Padding(3, 10, 3, 0) });
            shown.Margin = new Padding(16, 4, 3, 0);
            every.Margin = new Padding(16, 2, 3, 0);
            flow.Controls.Add(shown);
            flow.Controls.Add(every);
            foreach (var note in new[]
            {
                "・並びは表示設定のとおり（隠している列もその位置に）",
                "・統計・マスターは、この選択に関係なく同じです",
            })
            {
                flow.Controls.Add(new Label { Text = note, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(16, 4, 3, 0) });
            }
            var ok = new Button { Text = "書き出す", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            flow.Controls.Add(buttons);
            Controls.Add(flow);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}
