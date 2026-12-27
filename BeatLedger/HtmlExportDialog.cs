namespace BeatLedger
{
    /// <summary>
    /// Folder and options of the HTML export (the プレー履歴 tab and its images, the size and quality of the images), with a rough size of
    /// what it writes (HtmlExport.EstimateSize), worked out again when an option or the folder changes, and the same export as a command
    /// line, and the analytics code put into index.html when checked. Short labels; the explanations are in the "!" marks (HelpMark: on the mouse, or a click)
    /// </summary>
    sealed class HtmlExportDialog : Form
    {
        readonly TextBox folder = new() { Width = 460 };
        /// <summary>The parts exported: SP, DP, DB (HtmlExport.PartCodes), at least one</summary>
        readonly CheckBox[] parts = HtmlExport.PartCodes.Select(p => new CheckBox { Text = p, AutoSize = true, Tag = p }).ToArray();
        readonly CheckBox plays = new() { Text = "プレー履歴タブ", AutoSize = true };
        readonly CheckBox playImages = new() { Text = "自己ベスト更新以外のプレーの画像も", AutoSize = true };
        /// <summary>The size and JPEG quality of the images: the presets, and the client.json values when they are none of them</summary>
        readonly ComboBox imageFormat = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330 };
        readonly List<ImageSettings> formats = new();
        readonly CheckBox refresh = new() { Text = "書き出し済みの画像も作り直す", AutoSize = true };
        /// <summary>The analytics code (HtmlExport.AnalyticsPath) goes into index.html: only when checked and the code is filled in</summary>
        readonly CheckBox analytics = new() { Text = "閲覧数の計測のコードを入れる", AutoSize = true };
        readonly TextBox analyticsCode = new()
        {
            Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, Width = 460,
            Font = new Font(FontFamily.GenericMonospace, 9f),
        };
        /// <summary>The estimate: one row per item (name, value); a row is hidden when it doesn't apply</summary>
        readonly TableLayoutPanel estimate = new() { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
        readonly Label eData = new(), ePlays = new(), eImages = new(), eMore = new(), eTotal = new(), eFolder = new();
        /// <summary>The name label of each value label of the estimate</summary>
        readonly Dictionary<Label, Label> eNames = new();
        readonly System.Windows.Forms.Timer delay = new() { Interval = 400 };
        /// <summary>The same export from the command line (for the task scheduler), with every option written out</summary>
        readonly TextBox command = new() { ReadOnly = true, Multiline = true, WordWrap = true, Width = 520, BackColor = SystemColors.Window };
        readonly ScoreDatabase db;
        readonly string playerId;

        public string Folder => folder.Text.Trim();
        /// <summary>The parts checked, in HtmlExport.PartCodes order</summary>
        public List<string> Parts => parts.Where(c => c.Checked).Select(c => (string)c.Tag).ToList();
        public bool Plays => plays.Checked;
        public bool PlayImages => playImages.Checked;
        public ImageSettings ImageFormat => formats[Math.Max(0, imageFormat.SelectedIndex)];
        /// <summary>Write the images already exported again with the settings (this export only, as --refresh-images)</summary>
        public bool Refresh => refresh.Checked;
        public bool Analytics => analytics.Checked;
        /// <summary>The code put into index.html (null when the check is off or the code is empty)</summary>
        public string AnalyticsCode => analytics.Checked ? HtmlExport.NormalizeAnalytics(analyticsCode.Text) : null;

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
            var chosen = HtmlExport.PartSet(settings.HtmlExportSides);
            var counts = HtmlExport.PlayCounts(db, playerId);
            foreach (var c in parts)
            {
                var p = (string)c.Tag;
                c.Checked = chosen.Contains(p);
                if (counts.GetValueOrDefault(p) == 0) { c.Text = $"{p}（プレーデータなし）"; }
            }
            plays.Checked = settings.HtmlExportPlays;
            playImages.Checked = settings.HtmlExportPlayImages;
            playImages.Enabled = plays.Checked;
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
            analytics.Checked = settings.HtmlAnalytics;
            try { analyticsCode.Text = File.Exists(HtmlExport.AnalyticsPath) ? File.ReadAllText(HtmlExport.AnalyticsPath).Replace("\r\n", "\n").Replace("\n", "\r\n") : ""; }
            catch (IOException) { /* left empty */ }
            catch (UnauthorizedAccessException) { /* left empty */ }
            analyticsCode.Enabled = analytics.Checked;

            var browse = new Button { Text = "参照...", AutoSize = true };
            browse.Click += (_, _) =>
            {
                using var d = new FolderBrowserDialog
                {
                    SelectedPath = Folder, UseDescriptionForTitle = true,
                    Description = "HTML を書き出すフォルダ（index.html と assets・data・images フォルダを置きます）",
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
                else if (Parts.Count == 0)
                {
                    MessageBox.Show(this, "書き出す部門（SP・DP・DB）を1つ以上選んでください。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.None;
                }
                else if (!CheckAnalytics() || !SaveAnalytics())
                {
                    DialogResult = DialogResult.None;
                }
            };
            var copy = new Button { Text = "コピー", AutoSize = true };
            var schedule = new Button { Text = "タスクに登録...", AutoSize = true };
            schedule.Click += (_, _) =>
            {
                if (!CheckAnalytics() || !SaveAnalytics()) { return; }
                using var d = new ScheduledExportDialog(Exe, Arguments);
                d.ShowDialog(this);
            };
            copy.Click += (_, _) =>
            {
                if (!CheckAnalytics() || !SaveAnalytics()) { return; }
                try { Clipboard.SetText(command.Text); copy.Text = "コピーしました"; }
                catch (System.Runtime.InteropServices.ExternalException) { command.SelectAll(); command.Focus(); }
            };

            /* A line of controls, each followed by its "!" when it has one; indent for the ones under another */
            static FlowLayoutPanel Line(int indent, params Control[] controls)
            {
                var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(indent, 2, 0, 2) };
                foreach (var c in controls)
                {
                    c.Margin = c is HelpMark ? new Padding(2, 6, 3, 0) : c is Label ? new Padding(3, 6, 3, 0) : new Padding(3, 3, 3, 3);
                    row.Controls.Add(c);
                }
                return row;
            }
            static Label Caption(string text) => new() { Text = text, AutoSize = true };

            var djName = settings.DjNames.GetValueOrDefault(playerId);
            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
            layout.Controls.Add(Line(0, Caption("プレイヤー:"), Caption(Names.FormatInfinitasId(playerId) + (djName != null ? $"（DJ {djName}）" : "")),
                new HelpMark("このプレイヤー1人分の曲スコア一覧・自己ベスト更新・統計・AC比較（と、選べばプレー履歴）を、1つのページの HTML にします。\n" +
                             "ライバルの情報は入れません。\n" +
                             "プレイヤーは「自己ベスト更新」タブで選んでいる人（選んでいなければ今のプレイヤー）です。")));
            layout.Controls.Add(Line(0, Caption("フォルダ:"), folder, browse,
                new HelpMark("index.html と assets・data・images フォルダを置きます。")));
            layout.Controls.Add(Line(0, Caption("部門:"), parts[0], parts[1],
                new HelpMark("書き出す部門を選びます（1つ以上）。\n" +
                             "外した部門は、スコア・自己ベスト更新・プレー履歴・AC比較のデータを書き出しません。\n" +
                             "曲と譜面の一覧（スコアを含まない）は、いつも全部入ります。"),
                parts[2],
                new HelpMark("DB = DOUBLE BATTLE の部門ごとの自己ベストとプレー。\n" +
                             "メニューの「DOUBLE BATTLE を表示」とは別の設定です。\n" +
                             "あちらがオフでも、ここにチェックがあれば書き出します。")));
            layout.Controls.Add(Line(0, plays,
                new HelpMark("このプレイヤーの全プレーを日ごとに並べるタブ。\n時刻は出さず、日付と1日の中の順番だけです。")));
            layout.Controls.Add(Line(20, playImages,
                new HelpMark("自己ベスト更新のプレーの画像は、いつも載せます。\nオンにすると、それ以外のプレーのリザルト画像も載せます。")));
            layout.Controls.Add(Line(0, Caption("画像:"), imageFormat,
                new HelpMark("リザルト画像の大きさと画質（JPEG）。\n" +
                             "オリジナルのまま = 撮ったままの大きさ・形式（PNG は PNG のまま。容量は大きい）。\n" +
                             "変えても書き出し済みの画像はそのままで、これから書く画像から変わります。")));
            layout.Controls.Add(Line(20, refresh,
                new HelpMark("この回だけ、書き出し済みの画像も今の大きさ・画質で全部作り直します（時間がかかります）。")));
            layout.Controls.Add(Line(0, analytics,
                new HelpMark("ページを見た回数を、外部の計測サービスで数えるためのコードです。\n" +
                             "サービスが示す HTML（<script ...>）を、下の欄にそのまま貼ります。\n" +
                             "index.html の <head> に入ります。\n" +
                             "見る人の閲覧の情報が、そのサービスに送られます。\n" +
                             "Cookie を使わないサービス（Cloudflare Web Analytics など）がおすすめです。\n" +
                             "タブの切り替えはページの読み直しではないので、数えないサービスもあります。")));
            layout.Controls.Add(Line(20, analyticsCode));

            var box = new GroupBox { Text = "容量の目安（概算）", AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 6), Margin = new Padding(0, 8, 0, 0) };
            foreach (var (name, value) in new[] { ("データ", eData), ("プレー履歴", ePlays), ("画像", eImages), ("", eMore), ("合計", eTotal), ("今のフォルダ", eFolder) })
            {
                value.AutoSize = true;
                value.Margin = new Padding(3, 2, 3, 2);
                var caption = new Label { Text = name, AutoSize = true, Margin = new Padding(3, 2, 12, 2) };
                eNames[value] = caption;
                estimate.Controls.Add(caption);
                estimate.Controls.Add(value);
            }
            box.Controls.Add(estimate);
            layout.Controls.Add(box);

            layout.Controls.Add(Line(0, Caption("同じ内容のコマンドライン:"),
                new HelpMark("タスク スケジューラーなどで、画面を出さずに同じ内容を書き出すコマンドです（先に Reflux API Server から取得します）。\n" +
                             "タスク スケジューラーでは「プログラム/スクリプト」に exe のパス、「引数の追加」に --export-html 以降を入れます。\n" +
                             "ここでの選択は client.json に残り、コマンドラインでオプションを省いたときの初期値にもなります。\n" +
                             "ただし部門（--sides）は別で、省くと全部門を書き出します。\n" +
                             "「タスクに登録...」で、このコマンドを毎日決まった時刻に動くよう登録できます。")));
            var commandButtons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
            commandButtons.Controls.AddRange(new Control[] { copy, schedule });
            layout.Controls.Add(Line(0, command, commandButtons));
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            layout.Controls.Add(buttons);
            Controls.Add(layout);

            void Changed() { ShowEstimate(); ShowCommand(); copy.Text = "コピー"; }
            foreach (var c in parts) { c.CheckedChanged += (_, _) => Changed(); }
            plays.CheckedChanged += (_, _) => { playImages.Enabled = plays.Checked; Changed(); };
            playImages.CheckedChanged += (_, _) => Changed();
            imageFormat.SelectedIndexChanged += (_, _) => Changed();
            refresh.CheckedChanged += (_, _) => ShowEstimate();
            analytics.CheckedChanged += (_, _) => { analyticsCode.Enabled = analytics.Checked; ShowCommand(); copy.Text = "コピー"; };
            analyticsCode.TextChanged += (_, _) => { ShowCommand(); copy.Text = "コピー"; };
            folder.TextChanged += (_, _) => { delay.Stop(); delay.Start(); ShowCommand(); copy.Text = "コピー"; };
            ShowCommand();
            delay.Tick += (_, _) => { delay.Stop(); ShowEstimate(); };
            /* Four lines of the font as scaled (the whole command of a long path shows) */
            Load += (_, _) =>
            {
                command.Height = command.Font.Height * 4 + 8;
                analyticsCode.Height = analyticsCode.Font.Height * 4 + 8;
            };
            Shown += (_, _) => ShowEstimate();
            FormClosed += (_, _) => delay.Dispose();
        }

        static string Quote(string s) => $"\"{s}\"";

        static string Exe => Environment.ProcessPath ?? Application.ExecutablePath;

        /// <summary>The command line's arguments: every option written out</summary>
        string Arguments => $"--export-html {Quote(Folder)} --player {Names.FormatInfinitasId(playerId)} " +
            (Parts.Count > 0 ? $"--sides {string.Join(",", Parts).ToLowerInvariant()} " : "") +
            (Plays ? "--plays " + (PlayImages ? "--play-images" : "--no-play-images") : "--no-plays") +
            (ImageFormat.Original ? " --image-original" : $" --image-width {ImageFormat.Width} --image-quality {ImageFormat.Quality}") +
            (AnalyticsCode != null ? $" --analytics-file {Quote(HtmlExport.AnalyticsPath)}" : "");

        /// <summary>With the check on, the code must be there and be HTML (says so and returns false otherwise)</summary>
        bool CheckAnalytics()
        {
            if (!analytics.Checked) { return true; }
            if (HtmlExport.AnalyticsError(analyticsCode.Text) is not string error) { return true; }
            MessageBox.Show(this, error + "\n入れないときは「閲覧数の計測のコードを入れる」のチェックを外してください。", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            analyticsCode.Focus();
            return false;
        }

        /// <summary>
        /// Writes the code to HtmlExport.AnalyticsPath (the file the command line names), when the check is on and the file differs.
        /// With the check off the file is kept (the code is there when it is checked again)
        /// </summary>
        bool SaveAnalytics()
        {
            var code = AnalyticsCode;
            if (code == null) { return true; }
            try
            {
                var path = HtmlExport.AnalyticsPath;
                var content = code + "\n";
                if (!File.Exists(path) || File.ReadAllText(path) != content) { File.WriteAllText(path, content); }
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"計測のコードを保存できませんでした: {e.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        void ShowCommand() => command.Text = $"{Quote(Exe)} {Arguments}";

        void ShowEstimate()
        {
            HtmlExport.Estimate e;
            try
            {
                UseWaitCursor = true;
                e = HtmlExport.EstimateSize(db, playerId, Folder, Parts, Plays, PlayImages, ImageFormat, Refresh);
            }
            catch (Exception ex)
            {
                eData.Text = $"見積もれませんでした: {ex.Message}";
                return;
            }
            finally { UseWaitCursor = false; }
            string B(long bytes) => "約 " + HtmlExport.FormatBytes(bytes);
            void Row(Label value, string text)
            {
                value.Text = text ?? "";
                bool shown = text != null;
                value.Visible = shown;
                eNames[value].Visible = shown;
            }
            Row(eData, B(e.DataBytes));
            Row(ePlays, Plays ? $"{e.Plays:N0} プレー・{B(e.PlaysDataBytes)}" : null);
            Row(eImages, $"{e.Images:N0} 枚・{B(e.ImageBytes)}（新しい画像は1枚 {B(e.NewImageBytes)}）");
            Row(eMore, !e.WithPlayImages && e.PlayImages > 0 ? $"プレー履歴の画像も載せると +{e.PlayImages:N0} 枚・{B(e.PlayImageBytes)}" : null);
            Row(eTotal, B(e.Total));
            Row(eFolder, e.FolderBytes > 0 ? $"{B(e.FolderBytes)}・{(Refresh ? "画像はすべて作り直し" : $"新しく書く画像 {e.NewImages:N0} 枚")}" : null);
        }
    }
}
