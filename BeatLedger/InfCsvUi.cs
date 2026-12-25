using System.Text;

namespace BeatLedger
{
    /// <summary>
    /// The window's commands for the INFINITAS score CSV of the KONAMI site: import my own (fills the score history before it started and adds the score updates as plays),
    /// import other players' as CSV rivals (ライバル比較 and the other rival views), delete CSV rivals, export in the same format
    /// </summary>
    public sealed class InfCsvUi
    {
        readonly Form owner;
        readonly ScoreDatabase db;
        readonly ClientSettings settings;
        readonly Func<Func<Task<object>>, Task<object>> withDb;
        readonly Action<string> status;
        readonly Action reload;

        public InfCsvUi(Form owner, ScoreDatabase db, ClientSettings settings, Func<Func<Task<object>>, Task<object>> withDb, Action<string> status, Action reload)
        {
            this.owner = owner;
            this.db = db;
            this.settings = settings;
            this.withDb = withDb;
            this.status = status;
            this.reload = reload;
        }

        Task Db(Action work) => withDb(() => Task.Run<object>(() => { work(); return null; }));

        /// <summary>
        /// The 公式CSV submenu of the ファイル menu: my own CSV, other players' as CSV rivals (the delete items list the CSV rivals,
        /// rebuilt when opened), the export
        /// </summary>
        public void FillMenu(ToolStripMenuItem parent)
        {
            var menu = parent.DropDownItems;
            if (parent.DropDown is ToolStripDropDownMenu dd) { dd.ShowItemToolTips = true; }
            menu.Add(new ToolStripMenuItem("自分の公式CSVを取り込む（過去のプレー履歴と統計の「時点」を埋める）...", null, async (_, _) => await ImportOwn())
            {
                ToolTipText = "・KONAMI の公式サイトの INFINITAS のスコア CSV です\n・統計の「時点」で、履歴の始まりより前の日付も見られます（最終スコア更新時刻から）",
            });
            menu.Add("公式CSVで埋めた履歴・プレーを消す...", null, async (_, _) => await DeleteOwn());
            menu.Add(new ToolStripSeparator());
            var import = new ToolStripMenuItem("他の人の公式CSVを取り込む（CSVライバル）...", null, async (_, _) => await ImportRivals())
            {
                ToolTipText = "他の人の公式サイトの INFINITAS のスコア CSV を、ゲームのライバル（最大5人）とは別のライバルとして取り込みます。\n" +
                              "ライバル比較に並び、ミスカウント・プレー回数も入ります。曲スコア一覧・統計の「表示」でも選べます。ゲームからの同期では消えません",
            };
            menu.Add(import);
            var delete = new ToolStripMenuItem("CSVライバルを削除");
            delete.DropDownItems.Add("..."); /* filled when opened */
            menu.Add(delete);
            parent.DropDownOpening += (_, _) =>
            {
                delete.DropDownItems.Clear();
                var csvRivals = new[] { "SP", "DP" }.SelectMany(side => db.GetRivals(side).Where(r => r.Csv).Select(r => (side, r))).ToList();
                delete.Enabled = csvRivals.Count > 0;
                if (csvRivals.Count == 0) { delete.DropDownItems.Add("..."); return; }
                foreach (var (side, r) in csvRivals)
                {
                    delete.DropDownItems.Add($"{side} {r}...", null, async (_, _) =>
                    {
                        if (MessageBox.Show(owner, $"CSVライバル「{r.Name}」（{side}）を消しますか？\n取り込んだファイルはそのまま残ります。", "CSVライバルの削除",
                                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) { return; }
                        await Db(() => db.DeleteCsvRival(side, r.Index));
                        status($"CSVライバル「{r.Name}」（{side}）を消しました");
                        reload();
                    });
                }
            };
            menu.Add(new ToolStripSeparator());
            menu.Add(new ToolStripMenuItem("公式風CSVを書き出す...", null, async (_, _) => await Export())
            {
                ToolTipText = "・自分とゲームのライバルのスコアを、公式に似せた形式で書き出します\n・コマンドライン: BeatLedger.exe --export-csv",
            });
        }

        static string[] PickFiles(IWin32Window owner, string title)
        {
            using var dialog = new OpenFileDialog
            {
                Title = title, Filter = "INFINITAS のスコア CSV (*_score.csv)|*_score.csv|CSV ファイル (*.csv)|*.csv", Multiselect = true,
            };
            return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileNames : null;
        }

        /// <summary>Reads one file; null (and a message shown) when it can't be read</summary>
        InfCsvFile Read(string path, InfCsvMatcher matcher)
        {
            var side = AcScoreCsv.SideFromFileName(path);
            try
            {
                if (side == null) { throw new InvalidDataException("ファイル名から SP / DP が分かりません（公式サイトのファイル名 C-xxxx-xxxx-xxxx_sp_score.csv のままにしてください）"); }
                return InfScoreCsv.Read(path, side, matcher);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                MessageBox.Show(owner, $"{Path.GetFileName(path)}: {e.Message}", "公式CSVを読めませんでした", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        InfCsvMatcher Matcher(StringBuilder report)
        {
            var matcher = new InfCsvMatcher(db.GetSongsForMatch());
            foreach (var w in matcher.Warnings) { report.AppendLine(w); }
            return matcher;
        }

        static void ReportFile(StringBuilder sb, InfCsvFile f)
        {
            var unmatched = f.Unmatched.ToList();
            if (unmatched.Count > 0)
            {
                sb.AppendLine($"  INFINITAS の曲と照合できなかった曲 {unmatched.Count}: " + string.Join("、", unmatched.Take(10).Select(s => $"「{s.Title}」")) + (unmatched.Count > 10 ? " …" : ""));
            }
            foreach (var w in f.Warnings.Take(5)) { sb.AppendLine($"  {w}"); }
        }

        const string AliasHint = "照合できない曲は、データフォルダの music-alias.user.tsv に「曲ID<TAB>CSV の曲名」の行を足すと照合できます（AC比較と共通）。";

        #region CSV rivals
        async Task ImportRivals()
        {
            var paths = PickFiles(owner, "CSVライバルとして取り込む公式CSV（SP・DP をまとめて選べます）");
            if (paths == null) { return; }
            var report = new StringBuilder();
            var matcher = Matcher(report);
            var names = new Dictionary<string, string>();
            var me = new HashSet<string>(db.GetHistoryPlayers()) { CurrentPlayer.InfinitasId };
            bool anyUnmatched = false;
            foreach (var path in paths)
            {
                var f = Read(path, matcher);
                if (f == null) { continue; }
                var id = f.InfinitasId;
                if (id == null)
                {
                    MessageBox.Show(owner, $"{Path.GetFileName(path)}: ファイル名に INFINITAS ID（C-xxxx-xxxx-xxxx）がありません。公式サイトのファイル名のままにしてください。",
                        "公式CSVを取り込めませんでした", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    continue;
                }
                if (me.Contains(id) && MessageBox.Show(owner,
                        $"{Path.GetFileName(path)} は自分（{Names.FormatInfinitasId(id)}）の CSV です。CSVライバルとして取り込みますか？\n" +
                        "（自分の過去の履歴を埋めるなら、メニューの「ファイル」→「INFINITAS の公式CSV」の「自分の公式CSVを取り込む」です）",
                        "公式CSVの取り込み", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { continue; }
                if (!names.TryGetValue(id, out var name))
                {
                    var known = db.KnownDjName(id) ?? settings.DjNames.GetValueOrDefault(id);
                    name = InputDialog.Ask(owner, "CSVライバルの名前",
                        $"{Names.FormatInfinitasId(id)} の名前（DJ NAME など）。ライバル比較の列の見出しになります（後ろに［CSV］が付きます）。", known ?? Names.FormatInfinitasId(id));
                    if (string.IsNullOrWhiteSpace(name)) { continue; }
                    names[id] = name = name.Trim();
                }
                var replaced = db.FindCsvRival(f.Side, id) != null;
                int stored = 0;
                await Db(() => stored = db.ImportCsvRival(f, id, name));
                report.AppendLine($"{name}［CSV］ {f.Side}（{Path.GetFileName(path)}、{f.Newest:yyyy/MM/dd HH:mm} 時点）: {f.Songs.Count} 曲のうち {f.Songs.Count(s => s.SongId != null)} 曲、{stored} 譜面を" +
                    (replaced ? "入れ替えました" : "取り込みました"));
                ReportFile(report, f);
                anyUnmatched |= f.Unmatched.Any();
            }
            if (report.Length == 0) { return; }
            if (anyUnmatched) { report.AppendLine().AppendLine(AliasHint); }
            reload();
            status("CSVライバルを取り込みました");
            MessageBox.Show(owner, report.ToString().TrimEnd(), "CSVライバルの取り込み", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        #endregion

        #region My own CSV
        async Task ImportOwn()
        {
            var paths = PickFiles(owner, "自分の公式CSV（SP・DP をまとめて選べます）");
            if (paths == null) { return; }
            var report = new StringBuilder();
            var matcher = Matcher(report);
            var players = db.GetHistoryPlayers();
            if (players.Count == 0)
            {
                MessageBox.Show(owner, "スコアの履歴がまだありません。Reflux API Server からスコアを一度取得してから取り込んでください。", "公式CSVの取り込み",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool anyUnmatched = false;
            foreach (var path in paths)
            {
                var f = Read(path, matcher);
                if (f == null) { continue; }
                var id = f.InfinitasId;
                if (id == null || !players.Contains(id))
                {
                    var guess = players.Contains(CurrentPlayer.InfinitasId ?? "") ? CurrentPlayer.InfinitasId : db.ScorePlayer() ?? players[0];
                    var what = id == null ? "ファイル名に INFINITAS ID がありません" : $"ファイル名の INFINITAS ID {Names.FormatInfinitasId(id)} の履歴がありません";
                    if (MessageBox.Show(owner, $"{Path.GetFileName(path)}: {what}。\n{Names.FormatInfinitasId(guess)} の CSV として取り込みますか？",
                            "公式CSVの取り込み", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { continue; }
                    id = guess;
                }
                ScoreDatabase.OwnCsvResult r = null;
                await Db(() => r = db.ImportOwnCsv(f, id));
                static string D(DateTime? utc) => utc?.ToLocalTime().ToString("yyyy/MM/dd") ?? "なし";
                report.AppendLine($"{Names.FormatInfinitasId(id)} {f.Side}（{Path.GetFileName(path)}、{f.Newest:yyyy/MM/dd HH:mm} 時点）: " +
                    $"履歴に {r.Added} 譜面を足しました（履歴の始まり {D(r.HistoryStartBefore)} → {D(r.HistoryStartAfter)}）");
                report.AppendLine($"  足さなかった譜面: 履歴が始まってから更新したもの・取り込み済み {r.Covered}、履歴の無い譜面 {r.NoHistory}" +
                    (r.Inconsistent > 0 ? $"、履歴と合わないもの {r.Inconsistent}" : "") + (r.NoDate > 0 ? $"、日付の無いもの {r.NoDate}" : ""));
                report.AppendLine($"  プレー履歴に {r.PlaysAdded} プレーを足しました（記録済み・取り込み済みのプレー {r.PlaysKnown}" +
                    (r.PlaysInconsistent > 0 ? $"、その後の自己ベストと合わないもの {r.PlaysInconsistent}" : "") + "）");
                ReportFile(report, f);
                anyUnmatched |= f.Unmatched.Any();
            }
            if (report.Length == 0) { return; }
            report.AppendLine().AppendLine("各譜面の最終スコア更新時刻に1プレーずつ足しました（プレー履歴・自己ベスト更新では、オプション欄が「" + ScoreDatabase.CsvPlayOptions + "」。判定の内訳やオプションは公式CSVに無いため空欄）。" +
                "統計タブの「時点」で、その日付からの自己ベストが見られます。それより前の自己ベストは公式サイトにも無いため NO PLAY 扱いです。" +
                "ランプとミスカウントは公式CSVに日付が無いため、スコアの更新の時点でその後分かっている値だったことにしています。");
            if (anyUnmatched) { report.AppendLine(AliasHint); }
            reload();
            status("自分の公式CSVを取り込みました");
            MessageBox.Show(owner, report.ToString().TrimEnd(), "自分の公式CSVの取り込み", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        async Task DeleteOwn()
        {
            var players = db.GetHistoryPlayers();
            if (players.Count == 0) { return; }
            var id = players.Contains(CurrentPlayer.InfinitasId ?? "") ? CurrentPlayer.InfinitasId : db.ScorePlayer() ?? players[0];
            if (MessageBox.Show(owner, $"{Names.FormatInfinitasId(id)} の自己ベストの履歴とプレー履歴から、公式CSVで足した行をすべて消しますか？", "公式CSVで埋めた履歴・プレーを消す",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) { return; }
            int n = 0;
            await Db(() => n = db.DeleteOwnCsvHistory(id));
            reload();
            status($"公式CSVで足した履歴・プレー {n} 行を消しました");
        }
        #endregion

        #region Export
        async Task Export()
        {
            using var dialog = new CsvExportDialog(settings.CsvExportDir ?? InfCsvExport.DefaultDir, settings.CsvExportRivals);
            if (dialog.ShowDialog(owner) != DialogResult.OK) { return; }
            settings.CsvExportDir = dialog.Folder;
            settings.CsvExportRivals = dialog.Rivals;
            try { settings.Save(); } catch (Exception e) { status($"設定の保存に失敗: {e.Message}"); }
            var self = CurrentPlayer.InfinitasId ?? db.ScorePlayer();
            List<InfCsvExport.FileResult> results = null;
            try
            {
                await withDb(() => Task.FromResult<object>(results = InfCsvExport.Run(db, dialog.Folder, self, dialog.Rivals)));
            }
            catch (Exception e)
            {
                MessageBox.Show(owner, e.Message, "公式風CSVを書き出せませんでした", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var text = InfCsvExport.Describe(results, dialog.Folder);
            status(text.Split('\n')[0]);
            if (self == null) { text += "\n\n自分のスコアのプレイヤーが分からないため、自分の分は書き出していません（Reflux API Server から一度取得してください）。"; }
            MessageBox.Show(owner, text, "公式風CSVの書き出し", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        #endregion
    }

    /// <summary>Folder and options of the score CSV export</summary>
    sealed class CsvExportDialog : Form
    {
        readonly TextBox folder = new() { Width = 420 };
        readonly CheckBox rivals = new() { Text = "ゲームのライバルの分も書き出す（SP・DP 各5人まで、1人1ファイル）", AutoSize = true };

        public string Folder => folder.Text.Trim();
        public bool Rivals => rivals.Checked;

        public CsvExportDialog(string dir, bool withRivals)
        {
            Text = "公式風CSVの書き出し";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(10);
            folder.Text = dir;
            rivals.Checked = withRivals;

            var browse = new Button { Text = "参照...", AutoSize = true };
            browse.Click += (_, _) =>
            {
                using var d = new FolderBrowserDialog { SelectedPath = Folder, UseDescriptionForTitle = true, Description = "書き出すフォルダ" };
                if (d.ShowDialog(this) == DialogResult.OK) { folder.Text = d.SelectedPath; }
            };
            var ok = new Button { Text = "書き出す", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
            AcceptButton = ok;
            CancelButton = cancel;

            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
            layout.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(560, 0),
                Text = "KONAMI の公式サイトの INFINITAS のスコア CSV に似せた形式（公式風CSV。ファイル名・列・並びは公式と同じ C-xxxx-xxxx-xxxx_sp_score.csv / _dp_score.csv）で書き出します。" +
                       "同じ名前のファイルを上書きし、中身が変わらなければ書きません（同期フォルダに置けば共有リンクがそのまま使えます）。\n" +
                       "日付の列は「---」（ゲームは日付を持っていません）。ライバルはミスカウントが「---」、プレー回数が 0 です。\n" +
                       "コマンドラインからも書き出せます（タスク スケジューラーで毎日など）: BeatLedger.exe --export-csv [フォルダ]",
            });
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
            row.Controls.AddRange(new Control[] { new Label { Text = "フォルダ:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, folder, browse });
            layout.Controls.Add(row);
            layout.Controls.Add(rivals);
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            layout.Controls.Add(buttons);
            Controls.Add(layout);
        }
    }

    /// <summary>One line of text</summary>
    sealed class InputDialog : Form
    {
        readonly TextBox box = new() { Width = 360 };

        InputDialog(string title, string prompt, string value)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(10);
            box.Text = value;
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
            AcceptButton = ok;
            CancelButton = cancel;
            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1 };
            layout.Controls.Add(new Label { Text = prompt, AutoSize = true, MaximumSize = new Size(400, 0) });
            layout.Controls.Add(box);
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            layout.Controls.Add(buttons);
            Controls.Add(layout);
        }

        public static string Ask(IWin32Window owner, string title, string prompt, string value)
        {
            using var d = new InputDialog(title, prompt, value);
            return d.ShowDialog(owner) == DialogResult.OK ? d.box.Text : null;
        }
    }
}
