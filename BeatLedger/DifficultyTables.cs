using System.Globalization;
using System.Text;

using BeatLedger.Plugins;
using Microsoft.Data.Sqlite;

namespace BeatLedger
{
    /// <summary>
    /// Difficulty tables of other sites as folders of the trees: the 難易度表... item of the ツール menu lists them (the client's
    /// SP ☆12参考表 and CPI, then the plugins' ones) with their state; each import replaces that table. Built on the plugin host
    /// (folder groups after the client's own, not in the HTML export: the ratings are the sites' work)
    /// </summary>
    public static class DifficultyTables
    {
        /// <summary>The window's settings (HtmlExcludedTables), set by MainForm</summary>
        internal static ClientSettings Settings { get; set; }

        internal static void Initialize(IClientHost host)
        {
            Sp12Table.Initialize(host);
            CpiTable.Initialize(host);
            host.AddButton("難易度表...", "ほかのサイトの難易度表（SP の ☆12参考表・CPI など）を取り込み、分類ツリーにフォルダとして出します",
                owner =>
                {
                    using var dialog = new TablesDialog(host, PluginHost.DifficultyTables.ToList());
                    dialog.ShowDialog(owner);
                    return Task.CompletedTask;
                });
        }

        /// <summary>"688 譜面（2026-12-06 10:00）" or "まだ取り込んでいません"</summary>
        public static string State(int rows, string importedAt) =>
            rows > 0 && importedAt != null
                ? $"{rows} 譜面（{DateTime.Parse(importedAt, null, DateTimeStyles.RoundtripKind).ToLocalTime():yyyy-MM-dd HH:mm}）"
                : "まだ取り込んでいません";

        /// <summary>
        /// The 難易度表... window: one row per table (難易度表, 対象, URL, 内容, 状態, 最終取込) and 取り込む... (also the double click),
        /// 削除, サイトを開く for the selected row. Stays open: the rows are read again after an import or a deletion
        /// </summary>
        sealed class TablesDialog : Form
        {
            readonly IClientHost host;
            readonly List<DifficultyTable> tables;
            readonly ListView list = new()
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, GridLines = true,
                CheckBoxes = true,
            };
            bool filling;
            readonly Button import = new() { Text = "取り込む...", AutoSize = true };
            readonly Button delete = new() { Text = "削除", AutoSize = true };
            readonly Button open = new() { Text = "サイトを開く", AutoSize = true };

            public TablesDialog(IClientHost host, List<DifficultyTable> tables)
            {
                this.host = host;
                this.tables = tables;
                Text = "難易度表の取り込み";
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                
                foreach (var (header, width) in new[] { ("難易度表", 240), ("対象", 60), ("URL", 280), ("内容", 260), ("状態", 75), ("最終取込", 120) })
                {
                    list.Columns.Add(header, LogicalToDeviceUnits(width));
                }
                var top = new Label
                {
                    Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4, 6, 4, 6),
                    Text = "表を選んで「取り込む...」（ダブルクリックでも）。取り込むとその表の前回の内容は全部置き換わります。サイトを読むのはそのときの1回だけです。\r\n" +
                        "チェックした表は HTML 書き出しにも入れます（Lv の右の列・フォルダ・出典）。",
                };
                var close = new Button { Text = "閉じる", AutoSize = true, DialogResult = DialogResult.Cancel };
                CancelButton = close;
                var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(2, 4, 2, 2) };
                buttons.Controls.AddRange(new Control[] { import, delete, open, close });
                /* Acknowledgement: the ratings are the sites' work */
                var thanks = new Label
                {
                    Dock = DockStyle.Bottom, Height = LogicalToDeviceUnits(44), ForeColor = SystemColors.GrayText, Padding = new Padding(4, 4, 4, 4),
                    Text = "難易度表を作成・公開し、評価を続けてくださっている各サイトの運営者の皆様と、評価にご協力いただいている皆様に、" +
                        "心より感謝申し上げます。評価の内容はそれぞれのサイトに帰属します（HTML 書き出しでは「難易度表について」に出典を記載します）。",
                };
                Controls.Add(list);
                Controls.Add(top);
                Controls.Add(buttons);
                Controls.Add(thanks);

                list.SelectedIndexChanged += (_, _) => EnableButtons();
                list.ItemChecked += (_, e) =>
                {
                    if (filling || Settings == null) { return; }
                    var key = tables[e.Item.Index].Key;
                    if (key == null) { return; }
                    Settings.HtmlExcludedTables.Remove(key);
                    if (!e.Item.Checked) { Settings.HtmlExcludedTables.Add(key); }
                    try { Settings.Save(); } catch (Exception) { /* kept until the client is closed */ }
                };
                list.DoubleClick += async (_, _) => await ImportSelected();
                list.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.Handled = true; await ImportSelected(); } };
                import.Click += async (_, _) => await ImportSelected();
                delete.Click += async (_, _) => await DeleteSelected();
                open.Click += (_, _) => OpenSite();
                ClientSize = LogicalToDeviceUnits(new Size(1080, 300));
                Shown += async (_, _) => await Fill(0);
                EnableButtons();
            }

            DifficultyTable Selected => list.SelectedIndices.Count > 0 ? tables[list.SelectedIndices[0]] : null;

            void EnableButtons()
            {
                var t = Selected;
                import.Enabled = t != null;
                delete.Enabled = t?.Delete != null && list.SelectedItems[0].SubItems[4].Text != NotImported;
                open.Enabled = !string.IsNullOrEmpty(t?.Url);
            }

            const string NotImported = "未取込";

            /// <summary>Reads every table's state and fills the rows, selecting the row given</summary>
            async Task Fill(int select)
            {
                var current = await host.WithDatabaseAsync(c => tables.Select(t =>
                {
                    try { return t.Current(c); }
                    catch (Exception) { return (0, (string)null); }
                }).ToList());
                filling = true;
                list.BeginUpdate();
                list.Items.Clear();
                for (int i = 0; i < tables.Count; i++)
                {
                    var t = tables[i];
                    var (rows, at) = current[i];
                    bool imported = rows > 0 && at != null;
                    list.Items.Add(new ListViewItem(new[]
                    {
                        t.Title, t.PlaySide ?? "", t.Url ?? "", t.Description ?? "",
                        imported ? $"{rows} 譜面" : NotImported,
                        imported ? DateTime.Parse(at, null, DateTimeStyles.RoundtripKind).ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "",
                    })
                    { Checked = t.Key != null && Settings?.HtmlExcludedTables.Contains(t.Key) != true });
                }
                list.EndUpdate();
                filling = false;
                if (select >= 0 && select < list.Items.Count) { list.Items[select].Selected = true; list.Items[select].Focused = true; }
                EnableButtons();
            }

            async Task ImportSelected()
            {
                var t = Selected;
                if (t == null) { return; }
                int index = tables.IndexOf(t);
                await t.Import(this);
                await Fill(index);
            }

            async Task DeleteSelected()
            {
                var t = Selected;
                if (t?.Delete == null) { return; }
                if (MessageBox.Show(this, $"「{t.Title}」の取り込んだ内容を削除します。分類ツリーのフォルダと Lv の右の列も消えます（取り込み直せば戻ります）。",
                    "難易度表の削除", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) { return; }
                int index = tables.IndexOf(t);
                await host.WithDatabaseAsync(c => { t.Delete(c); return true; });
                host.Log($"{t.Title} の取り込んだ内容を削除");
                host.ReloadViews();
                host.SetStatus($"{t.Title}を削除しました");
                await Fill(index);
            }

            void OpenSite()
            {
                var url = Selected?.Url;
                if (string.IsNullOrEmpty(url)) { return; }
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
                catch (Exception e) { MessageBox.Show(this, $"開けませんでした: {e.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        static Form NewDialog(string title)
        {
            var form = new Form
            {
                Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterParent, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            };
            form.Controls.Add(new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Padding = new Padding(10) });
            return form;
        }

        /// <summary>Where to read a table from: Yes the site, No a saved file, Cancel</summary>
        public static DialogResult AskSource(IWin32Window owner, string title, string text, int count, string importedAt, string fileButton)
        {
            using var form = NewDialog(title);
            var panel = (FlowLayoutPanel)form.Controls[0];
            panel.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(600, 0), Text = $"{text}\r\n今の取り込み: {State(count, importedAt)}" });
            var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
            var web = new Button { Text = "サイトから読む", DialogResult = DialogResult.Yes, AutoSize = true };
            var file = new Button { Text = fileButton, DialogResult = DialogResult.No, AutoSize = true };
            var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
            buttons.Controls.AddRange(new Control[] { web, file, cancel });
            panel.Controls.Add(buttons);
            form.AcceptButton = web;
            form.CancelButton = cancel;
            return form.ShowDialog(owner);
        }

        /// <summary>One GET of the page (only when the player presses the button); null, after a message, when it fails</summary>
        public static async Task<string> DownloadAsync(IClientHost host, IWin32Window owner, string url, string title)
        {
            host.SetStatus($"{title}を読んでいます...");
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; BeatLedger)");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var text = await http.GetStringAsync(url);
                host.Log($"GET {url}: {text.Length} 文字, {watch.ElapsedMilliseconds} ms");
                return text;
            }
            catch (Exception e)
            {
                host.Log($"GET {url}: 失敗 ({watch.ElapsedMilliseconds} ms): {e.Message}");
                MessageBox.Show(owner, $"読めませんでした: {e.Message}", title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                host.SetStatus("");
                return null;
            }
        }

        /// <summary>Rows read, rows matched to an INFINITAS chart, and the rows left out (no such song / no such chart)</summary>
        public sealed record ImportResult(int Rows, int Matched, List<string> NoSong, List<string> NoChart);

        /// <summary>The import report shown after an import</summary>
        public static string Report(ImportResult result, string noChartLabel)
        {
            var report = new StringBuilder($"{result.Rows} 譜面を読み、{result.Matched} 譜面を INFINITAS の譜面に結びつけました。\r\n");
            if (result.NoSong.Count > 0)
            {
                report.Append($"\r\n曲が見つからない（AC だけの曲か、曲名の書き方の違い）: {result.NoSong.Count}\r\n").Append(string.Join("\r\n", result.NoSong)).Append("\r\n");
            }
            if (result.NoChart.Count > 0)
            {
                report.Append($"\r\n{noChartLabel}: {result.NoChart.Count}\r\n").Append(string.Join("\r\n", result.NoChart)).Append("\r\n");
            }
            if (result.NoSong.Count > 0)
            {
                report.Append("\r\n曲名の違いは、AC比較と同じ別名の表（music-alias.user.tsv）に足すと次の取り込みから結びつきます。");
            }
            return report.ToString();
        }

        /// <summary>Shows the report of an import</summary>
        public static void ShowReport(IWin32Window owner, string title, string text)
        {
            using var form = new Form { Text = title, Width = 700, Height = 500, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false };
            var box = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Text = text };
            var ok = new Button { Text = "閉じる", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom };
            form.Controls.Add(box);
            form.Controls.Add(ok);
            form.AcceptButton = ok;
            form.Shown += (_, _) => { box.SelectionStart = 0; box.SelectionLength = 0; };
            form.ShowDialog(owner);
        }

        /// <summary>ScoreColumn.ShownNote of the SP ☆12 tables' columns</summary>
        public const string Sp12Note = "☆12 だけのフォルダのみ";

        /// <summary>
        /// ScoreColumn.ShownFor of a table's columns: when every chart listed is of a level the table rates (SP ☆12: the ☆12 folders,
        /// the table's folders; not 全曲 nor the folders mixing levels) and some has a value
        /// </summary>
        public static Func<IReadOnlyList<ChartRow>, bool> ShownForRatedLevels(Func<ISet<int>> levels, Func<ChartRow, bool> rated) => rows =>
        {
            var set = levels();
            return rows.Count > 0 && rows.All(r => set.Contains(r.Level)) && rows.Any(rated);
        };

        /// <summary>The levels of the INFINITAS charts a table rates</summary>
        public static HashSet<int> RatedLevels(SqliteConnection c, string table) =>
            Rows(c, $"SELECT DISTINCT c.level FROM {table} t JOIN chart c ON c.song_id = t.song_id AND c.difficulty = t.difficulty")
                .Select(r => Convert.ToInt32(r[0])).ToHashSet();

        /* Small SQL helpers for the tables */

        internal static int Exec(SqliteConnection c, string sql, SqliteTransaction tx = null, params (string name, object value)[] args)
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = sql;
            cmd.Transaction = tx;
            foreach (var (name, value) in args) { cmd.Parameters.AddWithValue(name, value ?? DBNull.Value); }
            return cmd.ExecuteNonQuery();
        }

        internal static List<object[]> Rows(SqliteConnection c, string sql, params (string name, object value)[] args)
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (name, value) in args) { cmd.Parameters.AddWithValue(name, value ?? DBNull.Value); }
            using var r = cmd.ExecuteReader();
            var rows = new List<object[]>();
            while (r.Read())
            {
                var row = new object[r.FieldCount];
                for (int i = 0; i < r.FieldCount; i++) { row[i] = r.IsDBNull(i) ? null : r.GetValue(i); }
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>Charts and the latest import time of a table</summary>
        internal static (int rows, string importedAt) Current(SqliteConnection c, string table)
        {
            var r = Rows(c, $"SELECT COUNT(*), MAX(imported_at) FROM {table}")[0];
            return (Convert.ToInt32(r[0]), (string)r[1]);
        }
    }

    /// <summary>
    /// Title → INFINITAS song for the difficulty tables: the AC comparison's resolver (title, bundled / user aliases, normalized title),
    /// then the title in NFKC without white space (the sites write spaces and full / half width differently), when only one song has it
    /// </summary>
    public sealed class SongMatcher
    {
        readonly MusicAliasResolver resolver;
        readonly Dictionary<string, string> loose = new();

        public SongMatcher(SqliteConnection c)
        {
            var songs = DifficultyTables.Rows(c, "SELECT song_id, title FROM song").Select(r => ((string)r[0], (string)r[1])).ToList();
            resolver = new MusicAliasResolver(songs, normalize: true);
            foreach (var g in songs.GroupBy(s => Loose(s.Item2)).Where(g => g.Select(s => s.Item1).Distinct().Count() == 1))
            {
                loose[g.Key] = g.First().Item1;
            }
        }

        static string Loose(string title) =>
            new string(title.Normalize(NormalizationForm.FormKC).Where(ch => !char.IsWhiteSpace(ch)).ToArray()).ToLowerInvariant();

        /// <summary>The song id, null when no song (or more than one) has the title</summary>
        public string Resolve(string title)
        {
            var (id, _) = resolver.Resolve(title.Trim());
            return id ?? (loose.TryGetValue(Loose(title), out var l) ? l : null);
        }
    }
}
