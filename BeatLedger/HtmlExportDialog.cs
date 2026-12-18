namespace BeatLedger
{
    /// <summary>
    /// Folder and options of the HTML export (the プレー履歴 tab and its images, the size and quality of the images), with a rough size of
    /// what it writes (HtmlExport.EstimateSize), worked out again when an option or the folder changes, and the same export as a command line
    /// </summary>
    sealed class HtmlExportDialog : Form
    {
        readonly TextBox folder = new() { Width = 460 };
        readonly CheckBox plays = new() { AutoSize = true };
        readonly CheckBox playImages = new() { AutoSize = true, Margin = new Padding(22, 0, 3, 3) };
        /// <summary>The size and JPEG quality of the images: the presets, and the client.json values when they are none of them</summary>
        readonly ComboBox imageFormat = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330 };
        readonly List<ImageSettings> formats = new();
        readonly CheckBox refresh = new() { AutoSize = true, Margin = new Padding(22, 0, 3, 3) };
        readonly Label estimate = new() { AutoSize = true, MaximumSize = new Size(600, 0), Margin = new Padding(3, 4, 3, 3) };
        readonly System.Windows.Forms.Timer delay = new() { Interval = 400 };
        /// <summary>The same export from the command line (for the task scheduler), with every option written out</summary>
        readonly TextBox command = new() { ReadOnly = true, Multiline = true, WordWrap = true, Width = 520, BackColor = SystemColors.Window };
        readonly ScoreDatabase db;
        readonly string playerId;

        public string Folder => folder.Text.Trim();
        public bool Plays => plays.Checked;
        public bool PlayImages => playImages.Checked;
        public ImageSettings ImageFormat => formats[Math.Max(0, imageFormat.SelectedIndex)];
        /// <summary>Write the images already exported again with the settings (this export only, as --refresh-images)</summary>
        public bool Refresh => refresh.Checked;

        public HtmlExportDialog(ScoreDatabase db, string playerId, ClientSettings settings)
        {
            this.db = db;
            this.playerId = playerId;
            Text = "HTMLエクスポート";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(10);
            folder.Text = settings.PbHtmlExportDir ?? "";
            plays.Checked = settings.HtmlExportPlays;
            playImages.Checked = settings.HtmlExportPlayImages;
            playImages.Enabled = plays.Checked;
            plays.Text = "プレー履歴タブも書き出す（このプレイヤーの全プレー。時刻は出さず日付と並び順だけ）";
            playImages.Text = "自己ベスト更新でないプレーのリザルト画像も載せる（自己ベスト更新の画像は常に載せます）";
            var current = ImageSettings.Of(settings);
            foreach (var (name, value) in ImageSettings.Presets)
            {
                formats.Add(value);
                imageFormat.Items.Add($"{name}（{value}）");
            }
            if (!formats.Contains(current))
            {
                formats.Add(current);
                imageFormat.Items.Add($"client.json の値（{current}）");
            }
            imageFormat.SelectedIndex = formats.IndexOf(current);
            refresh.Text = "書き出し済みの画像も、この大きさ・画質で作り直す（この回だけ。時間がかかります）";

            var browse = new Button { Text = "参照...", AutoSize = true };
            browse.Click += (_, _) =>
            {
                using var d = new FolderBrowserDialog
                {
                    SelectedPath = Folder, UseDescriptionForTitle = true,
                    Description = $"{Names.FormatInfinitasId(playerId)} の HTML を書き出すフォルダ（index.html と assets・data・images フォルダを置きます）",
                };
                if (d.ShowDialog(this) == DialogResult.OK) { folder.Text = d.SelectedPath; }
            };
            var ok = new Button { Text = "書き出す", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
            AcceptButton = ok;
            CancelButton = cancel;
            ok.Click += (_, _) =>
            {
                if (Folder.Length == 0)
                {
                    MessageBox.Show(this, "書き出すフォルダを選んでください。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.None;
                }
            };

            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
            layout.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(600, 0),
                Text = $"{Names.FormatInfinitasId(playerId)} の曲スコア一覧・自己ベスト更新・統計・AC比較（と、選べばプレー履歴）を、1つのページの静的な HTML として書き出します。" +
                       "フォルダに index.html と assets・data・images フォルダを置きます。",
            });
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 4) };
            row.Controls.AddRange(new Control[] { new Label { Text = "フォルダ:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, folder, browse });
            layout.Controls.Add(row);
            layout.Controls.Add(plays);
            layout.Controls.Add(playImages);
            var imageRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
            imageRow.Controls.AddRange(new Control[] { new Label { Text = "リザルト画像の大きさ・画質:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, imageFormat });
            layout.Controls.Add(imageRow);
            layout.Controls.Add(refresh);
            layout.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(22, 0, 3, 3),
                Text = "大きさ・画質を変えても、書き出し済みの画像はそのままで、これから書く画像から変わります。" +
                       "git で管理しているフォルダで全部作り直すと、新しい画像がまるごと履歴に足されます（容量を減らすには履歴の削除も要ります）。",
            });
            var box = new GroupBox { Text = "書き出す量の目安（ざっくりの概算）", AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 6), Margin = new Padding(0, 8, 0, 0) };
            box.Controls.Add(estimate);
            estimate.Dock = DockStyle.Fill;
            layout.Controls.Add(box);
            layout.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(600, 0), Margin = new Padding(3, 10, 3, 0),
                Text = "タスク スケジューラーなどで同じ内容を書き出すコマンドライン（画面を出さずに Reflux API Server から取得してから書き出します）:",
            });
            var copy = new Button { Text = "コピー", AutoSize = true };
            copy.Click += (_, _) =>
            {
                try { Clipboard.SetText(command.Text); copy.Text = "コピーしました"; }
                catch (System.Runtime.InteropServices.ExternalException) { command.SelectAll(); command.Focus(); }
            };
            var cmdRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 0) };
            cmdRow.Controls.AddRange(new Control[] { command, copy });
            layout.Controls.Add(cmdRow);
            layout.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 4, 3, 0),
                Text = "タスク スケジューラーでは「プログラム/スクリプト」に exe のパス、「引数の追加」に --export-html 以降を入れます。" +
                       "ここでの選択は client.json に残り、コマンドラインで --plays などを省いたときの初期値にもなります。",
            });
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            layout.Controls.Add(buttons);
            Controls.Add(layout);

            plays.CheckedChanged += (_, _) => { playImages.Enabled = plays.Checked; ShowEstimate(); ShowCommand(); copy.Text = "コピー"; };
            playImages.CheckedChanged += (_, _) => { ShowEstimate(); ShowCommand(); copy.Text = "コピー"; };
            imageFormat.SelectedIndexChanged += (_, _) => { ShowEstimate(); ShowCommand(); copy.Text = "コピー"; };
            refresh.CheckedChanged += (_, _) => ShowEstimate();
            folder.TextChanged += (_, _) => { delay.Stop(); delay.Start(); ShowCommand(); copy.Text = "コピー"; };
            ShowCommand();
            delay.Tick += (_, _) => { delay.Stop(); ShowEstimate(); };
            /* Four lines of the font as scaled (the whole command of a long path shows) */
            Load += (_, _) => command.Height = command.Font.Height * 4 + 8;
            Shown += (_, _) => ShowEstimate();
            FormClosed += (_, _) => delay.Dispose();
        }

        static string Quote(string s) => $"\"{s}\"";

        void ShowCommand()
        {
            var exe = Environment.ProcessPath ?? Application.ExecutablePath;
            command.Text = $"{Quote(exe)} --export-html {Quote(Folder)} --player {Names.FormatInfinitasId(playerId)} " +
                (Plays ? "--plays " + (PlayImages ? "--play-images" : "--no-play-images") : "--no-plays") +
                (ImageFormat.Original ? " --image-original" : $" --image-width {ImageFormat.Width} --image-quality {ImageFormat.Quality}");
        }

        void ShowEstimate()
        {
            HtmlExport.Estimate e;
            try
            {
                UseWaitCursor = true;
                e = HtmlExport.EstimateSize(db, playerId, Folder, Plays, PlayImages, ImageFormat, Refresh);
            }
            catch (Exception ex)
            {
                estimate.Text = $"見積もれませんでした: {ex.Message}";
                return;
            }
            finally { UseWaitCursor = false; }
            string B(long bytes) => HtmlExport.FormatBytes(bytes);
            var lines = new List<string>
            {
                $"データ（曲・スコア・自己ベスト更新・AC比較など）: 約 {B(e.DataBytes)}",
            };
            if (Plays) { lines.Add($"プレー履歴のデータ: {e.Plays:N0} プレー 約 {B(e.PlaysDataBytes)}"); }
            lines.Add($"リザルト画像: 自己ベスト更新 {e.PbImages:N0} 枚" + (e.WithPlayImages ? $" + プレー履歴 {e.PlayImages:N0} 枚 = {e.Images:N0} 枚" : "") +
                $" 約 {B(e.ImageBytes)}（新しく書く画像は1枚 約 {B(e.NewImageBytes)}）");
            if (!e.WithPlayImages && e.PlayImages > 0)
            {
                /* What the images of the other plays would add */
                lines.Add($"　（プレー履歴の画像も載せると +{e.PlayImages:N0} 枚 約 {B(e.PlayImageBytes)}）");
            }
            lines.Add($"合計 約 {B(e.Total)}");
            if (e.FolderBytes > 0)
            {
                lines.Add($"このフォルダには今 約 {B(e.FolderBytes)} あります。" + (Refresh ? $"画像は {e.NewImages:N0} 枚すべて作り直します。"
                    : $"画像は書き出し済みのものをそのまま使い、新しく書くのは約 {e.NewImages:N0} 枚の見込みです。"));
            }
            else if (e.Images > 0)
            {
                lines.Add("初めての書き出しでは、画像を Reflux API Server から取って変換するので時間がかかります。");
            }
            estimate.Text = string.Join("\n", lines);
        }
    }
}
