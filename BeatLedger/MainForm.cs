namespace BeatLedger
{
    public class MainForm : Form
    {
        readonly ClientSettings settings = ColumnLayout.Attach(ClientSettings.Load());
        readonly ScoreDatabase db;
        readonly System.Windows.Forms.Timer pollTimer = new();
        ApiClient api;
        bool polling;
        /// <summary>
        /// One user of the database at a time where a sync writes it on the thread pool: the sync's writes, and the exports that read
        /// it (a command on the UI thread while a write's transaction is open fails: "Execute requires the command to have a transaction")
        /// </summary>
        SemaphoreSlim dbLock => db.Gate;

        async Task<T> WithDb<T>(Func<Task<T>> work)
        {
            await dbLock.WaitAsync();
            try { return await work(); }
            finally { dbLock.Release(); }
        }

        Task<T> WriteDb<T>(Func<T> write) => WithDb(() => Task.Run(write));
        Task WriteDb(Action write) => WriteDb(() => { write(); return 0; });

        /* Last synced revisions, revisions are only comparable within the same core instance */
        string syncedInstance;
        int syncedSongsRevision = -1;
        int syncedScoresRevision = -1;
        int syncedClearRatesRevision = -1;
        int syncedRivalsRevision = -1;
        int syncedFavoritesRevision = -1;

        readonly TextBox txtHost = new() { Width = 160 };
        readonly NumericUpDown numPort = new() { Minimum = 1, Maximum = 65535, Width = 70 };
        readonly TextBox txtKey = new() { Width = 120, UseSystemPasswordChar = true };
        readonly Button btnConnect = new() { Text = "API接続", AutoSize = true, Margin = new Padding(3, 3, 12, 3) };
        /* The menu bar (hidden with 表示 > メニューバーを表示; then Alt or ≡ shows it for one use) */
        readonly MenuStrip menuBar = new();
        readonly Button btnMenu = new() { Text = "≡", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 3, 6, 3), Visible = false };
        bool menuShownOnce;
        bool altAlone;
        /* ヘルプ > データフォルダを変更...: applied after the window closed (DataFolderChange) */
        DataFolderChange.Plan dataFolderPlan;
        /* The host, port and key: shown only while disconnected (they can't be changed while connected) */
        readonly FlowLayoutPanel connInputs = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        readonly ToolTip connTip = new();
        readonly ToolStripMenuItem miConnect = new("Reflux API に接続(&C)");
        readonly ToolStripMenuItem miRetry = new("INFINITAS再アタッチ(&A)") { Enabled = false };
        readonly ToolStripMenuItem miResync = new("全データ再取得(&R)") { Enabled = false };
        readonly ToolStripMenuItem miExportTab = new("このタブをExcelに書き出し(&E)...");
        readonly ToolStripMenuItem miExportAll = new("全タブをExcelに書き出し(&A)...");
        readonly ToolStripMenuItem miExportHtml = new("HTMLエクスポート(&H)...");
        readonly ToolStripMenuItem miCsv = new("INFINITAS の公式CSV(&O)");
        readonly ToolStripMenuItem miAcCsv = new("AC のスコアCSV(&C)");
        readonly ToolStripMenuItem miDoubleBattle = new("DOUBLE BATTLE を表示(&D)") { CheckOnClick = true };
        readonly ToolStripMenuItem miMasters = new("マスタータブを表示(&T)") { CheckOnClick = true };
        readonly ToolStripMenuItem miMenuBar = new("メニューバーを表示(&M)") { CheckOnClick = true };
        TabControl mainTabs;
        TabPage mastersPage, historyPage;
        InfCsvUi csvUi;

        readonly Label lblApi = ValueLabel();
        /// <summary>A red "!" beside 接続できません: the error on hover, a click shows it and copies it</summary>
        readonly HelpMark apiError = new("") { BackColor = Color.FromArgb(215, 45, 45), Visible = false, Margin = new Padding(0, 8, 18, 4) };
        string apiErrorText;
        readonly Label lblAttach = ValueLabel();
        readonly Label lblGame = ValueLabel();
        readonly Label lblVersion = ValueLabel();
        readonly Label lblCurrent = ValueLabel();
        readonly Label lblMessage = ValueLabel();
        readonly Label lblSynced = ValueLabel();
        readonly ToolStripStatusLabel stLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        /* While views are read: what is being read and a moving bar */
        readonly ToolStripStatusLabel busyLabel = new() { Visible = false, ForeColor = SystemColors.GrayText };
        readonly ToolStripProgressBar busyBar = new() { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Visible = false, Width = 120 };
        StatusStrip strip;

        readonly ScoreListView spView = new("SP") { Dock = DockStyle.Fill };
        readonly ScoreListView dpView = new("DP") { Dock = DockStyle.Fill };
        readonly StatsView spStats = new("SP") { Dock = DockStyle.Fill };
        readonly StatsView dpStats = new("DP") { Dock = DockStyle.Fill };
        /* DOUBLE BATTLE: one score list and statistics per category (DoubleBattle), shown with the check */
        readonly ScoreListView[] dbViews = DoubleBattle.Categories.Select(c => new ScoreListView(c.code) { Dock = DockStyle.Fill }).ToArray();
        readonly StatsView[] dbStats = DoubleBattle.Categories.Select(c => new StatsView(c.code) { Dock = DockStyle.Fill }).ToArray();
        readonly List<(TabControl tabs, TabPage[] pages)> dbPages = new();
        readonly ScoreListView spCompare = new("SP", compare: true) { Dock = DockStyle.Fill };
        readonly ScoreListView dpCompare = new("DP", compare: true) { Dock = DockStyle.Fill };
        readonly PlayHistoryView history = new();
        PbHistoryView pbHistory; /* created with the settings when the tabs are built */
        AcCompareTab acCompare;
        TargetTab targets;
        MastersView mastersView;
        StatusDto lastStatus;
        readonly PlayerBadge playerBadge = new();
        bool exporting;
        DateTime screenshotsCheckedAt = DateTime.MinValue;
        int syncedSessionPlays = -1;
        string syncedPlaysInstance;

        public MainForm()
        {
            Text = $"Beat Ledger {Application.ProductVersion.Split('+')[0]}";
            Width = 1700;
            Height = 850;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            StartupTiming.Mark("設定");
            db = new ScoreDatabase(AppPaths.DatabasePath);
            StartupTiming.Mark("DBを開く");
            Plugins.PluginHost.Database = db;
            PlayComments.Database = db;
            Plugins.PluginHost.Client = () => api;
            Plugins.PluginHost.DatabaseLock = WithDb;
            Plugins.PluginHost.Status = SetStatus;
            Plugins.PluginHost.ReloadViews = ReloadViews;
            DifficultyTables.Settings = settings;
            Plugins.PluginHost.DatabaseOpened(db.Connection);
            /* The player of the scores kept, so the first sync of the same player doesn't count as a change */
            CurrentPlayer.InfinitasId ??= db.ScorePlayer();
            StartupTiming.Mark("プラグインのDB");

            txtHost.Text = settings.Host;
            numPort.Value = settings.Port;
            txtKey.Text = settings.ApiKey;

            BuildLayout();
            ShowPlayer();
            BuildViewList();
            StartupTiming.Mark("画面の部品");
            /* Window position and size, splitters and column widths as when last closed (DOUBLE BATTLE pages may not be in the window yet) */
            UiLayout.Attach(this, settings, dbPages.SelectMany(p => p.pages));
            UpdateSyncedLabel();
            var startMessage = AppPaths.TakenOverFrom != null ? $"旧 Score Manager のデータを {AppPaths.TakenOverFrom} から引き継ぎました（元のフォルダはそのまま）。データの保存先: {AppPaths.DataDirectory}"
                : AppPaths.TakeOverError != null ? $"旧 Score Manager のデータを引き継げませんでした: {AppPaths.TakeOverError}"
                : $"データの保存先: {AppPaths.DataDirectory}";
            SetStatus(Plugins.PluginHost.Messages.Count > 0 ? string.Join("　", Plugins.PluginHost.Messages) : startMessage);

            btnConnect.Click += (_, _) => { if (api == null) Connect(); else Disconnect(); };
            miConnect.Click += (_, _) => { if (api == null) Connect(); else Disconnect(); };
            miRetry.Click += async (_, _) => await RequestRetry();
            miResync.Click += async (_, _) =>
            {
                syncedInstance = null;
                syncedPlaysInstance = null;
                await WriteDb(() => db.ClearSyncHashes()); /* saved again even when the same */
                SetStatus("全データを再取得します");
            };

            pollTimer.Interval = Math.Max(500, settings.PollIntervalMs);
            pollTimer.Tick += async (_, _) => await Poll();

            Shown += async (_, _) =>
            {
                StartupTiming.Mark("配置・表示まで");
                Refresh(); /* the window's frame first, the contents of the shown tab after */
                MarkViewsStale();
                await RefreshViewsAsync();
                StartupTiming.Mark("手元のDBで表示");
                Connect();
            };
            FormClosed += (_, _) =>
            {
                pollTimer.Stop();
                Plugins.PluginHost.Closing();
                api?.Dispose();
                db.Dispose();
                if (dataFolderPlan != null) { DataFolderChange.Apply(dataFolderPlan); }
                /* Everything is saved (the layout at FormClosing, the database just now): end here, without disposing the controls.
                   With a UI Automation client attached, .NET 9 releases a provider per ListView item when the handles are
                   destroyed, which kept the process running for tens of seconds after the window was gone (thousands of rows) */
                Environment.Exit(0);
            };
        }

        /// <summary>
        /// The player of the kept scores (the core's, or the last one) in the badge at the right of the status row and in the title:
        /// DJ NAME, SP / DP dan and prefecture as remembered in client.json
        /// </summary>
        void ShowPlayer()
        {
            var id = CurrentPlayer.InfinitasId;
            var name = id == null ? null : settings.DjNames.GetValueOrDefault(id);
            var p = id == null ? null : settings.Profiles.GetValueOrDefault(id);
            playerBadge.Set(name, id, p);
            var title = $"Beat Ledger {Application.ProductVersion.Split('+')[0]}";
            if (!string.IsNullOrEmpty(name))
            {
                var dans = new[] { Dan.Label("SP", p?.GradeSp), Dan.Label("DP", p?.GradeDp) }.Where(x => x != null).ToList();
                title += $" ― DJ {name}" + (dans.Count > 0 ? $"（{string.Join(" / ", dans)}）" : "");
            }
            if (Text != title) { Text = title; }
        }

        static Label ValueLabel() => new() { AutoSize = true, Margin = new Padding(3, 8, 18, 4) };
        static Label NameLabel(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 8, 3, 4), ForeColor = SystemColors.GrayText };

        void BuildLayout()
        {
            /* One row: (≡ while the menu bar is hidden) (the host, port and key while disconnected) API接続 and the state */
            connInputs.Controls.AddRange(new Control[] { NameLabel("接続先"), txtHost, NameLabel(":"), numPort, NameLabel("APIキー"), txtKey });
            csvUi = new InfCsvUi(this, db, settings, run => WithDb(run), SetStatus, ReloadViews);
            BuildMenu();

            var statusPanel = new FlowLayoutPanel { Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, AutoSize = true, Padding = new Padding(6, 3, 6, 3), WrapContents = true, Margin = new Padding(0) };
            statusPanel.Controls.AddRange(new Control[]
            {
                btnMenu, connInputs, btnConnect,
                NameLabel("Reflux API"), lblApi, apiError,
                NameLabel("INFアタッチ"), lblAttach,
                NameLabel("ゲーム"), lblGame,
                NameLabel("プレー中"), lblCurrent,
                NameLabel("バージョン"), lblVersion,
                NameLabel("最終取得"), lblSynced,
                lblMessage,
            });
            lblMessage.ForeColor = Color.Firebrick;
            apiError.MouseDown += (_, e) =>
            {
                if (e.Button != MouseButtons.Left || apiErrorText == null) { return; }
                try { Clipboard.SetText(apiErrorText); } catch (System.Runtime.InteropServices.ExternalException) { }
            };

            mainTabs = new TabControl { Dock = DockStyle.Fill };
            mainTabs.TabPages.Add(SidePage("曲スコア一覧", spView, dpView, dbViews));
            spView.UseSettings(settings);
            dpView.UseSettings(settings);
            foreach (var v in dbViews) { v.UseSettings(settings); }
            spCompare.UseSettings(settings);
            dpCompare.UseSettings(settings);
            spStats.UseSettings(settings);
            dpStats.UseSettings(settings);
            foreach (var v in dbStats) { v.UseSettings(settings); }
            pbHistory = new PbHistoryView(settings);
            ScreenshotStore.Settings = settings;
            var pbPage = new TabPage("自己ベスト更新");
            pbPage.Controls.Add(pbHistory);
            mainTabs.TabPages.Add(pbPage);
            mainTabs.TabPages.Add(SidePage("統計", spStats, dpStats, dbStats));
            ApplyDoubleBattle();
            targets = new TargetTab(settings) { Dock = DockStyle.Fill };
            var targetPage = new TabPage("狙い目");
            targetPage.Controls.Add(targets);
            mainTabs.TabPages.Add(targetPage);
            mainTabs.TabPages.Add(SidePage("ライバル比較", spCompare, dpCompare));
            acCompare = new AcCompareTab(settings) { Dock = DockStyle.Fill };
            /* The ファイル menu is made before the tabs: its AC のスコアCSV items here */
            acCompare.FillMenu(miAcCsv);
            acCompare.Status += SetStatus;
            var acPage = new TabPage("AC比較");
            acPage.Controls.Add(acCompare);
            mainTabs.TabPages.Add(acPage);
            historyPage = new TabPage("プレー履歴");
            historyPage.Controls.Add(history);
            mainTabs.TabPages.Add(historyPage);
            mastersView = new MastersView(() => api);
            mastersView.SetDatabase(db);
            mastersPage = new TabPage("マスター");
            mastersPage.Controls.Add(mastersView);
            /* For checking the game's tables, not for score keeping: shown only with 表示 > マスタータブを表示 */
            if (settings.ShowMastersTab) { mainTabs.TabPages.Add(mastersPage); }
            foreach (var (title, create) in Plugins.PluginHost.Tabs)
            {
                Control content;
                try { content = create(); }
                catch (Exception e) { Plugins.PluginHost.Fail($"タブ「{title}」", e); continue; }
                if (content == null) { continue; }
                content.Dock = DockStyle.Fill;
                var page = new TabPage(title);
                page.Controls.Add(content);
                mainTabs.TabPages.Add(page);
            }
            var settingsView = new CoreSettingsView(() => api);
            var settingsPage = new TabPage("Reflux設定");
            settingsPage.Controls.Add(settingsView);
            mainTabs.TabPages.Add(settingsPage);
            mainTabs.SelectedIndexChanged += async (_, _) =>
            {
                if (mainTabs.SelectedTab == settingsPage && api != null) { await settingsView.LoadFromCore(); }
                if (mainTabs.SelectedTab == mastersPage) { await mastersView.LoadFromCore(); }
            };

            strip = new StatusStrip();
            strip.Items.Add(stLabel);
            strip.Items.Add(busyLabel);
            strip.Items.Add(busyBar);

            /* The status row, and the player's badge at its right end */
            var statusRow = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statusRow.Controls.Add(statusPanel, 0, 0);
            playerBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            playerBadge.Margin = new Padding(12, 5, 8, 3);
            statusRow.Controls.Add(playerBadge, 1, 0);
            Controls.Add(mainTabs);
            Controls.Add(statusRow);
            Controls.Add(menuBar);
            Controls.Add(strip);
            UpdateStatusLabels(null, null);
        }

        #region Menu bar
        /// <summary>The menu bar: ファイル (exports and imports), 表示, Reflux (the connection), ツール (the plugins' commands), ヘルプ</summary>
        void BuildMenu()
        {
            miExportHtml.ToolTipText =
                "1人分の曲スコア一覧・自己ベスト更新・統計・AC比較（と、選べばプレー履歴）を、ブラウザで見られる HTML に書き出します。\n" +
                "書き出す前に、フォルダ・プレー履歴タブ・画像の大きさを選びます（容量の目安と、同じ内容のコマンドラインも出ます）。";
            miExportHtml.Click += async (_, _) =>
            {
                miExportHtml.Enabled = false;
                try
                {
                    /* No view is built for it: the export reads the database itself */
                    var path = await pbHistory.ExportHtml(db, m => SetStatus($"HTMLエクスポート中: {m}"), run => WithDb(run));
                    SetStatus(path != null ? $"HTMLエクスポートしました: {path}" : "");
                }
                finally { miExportHtml.Enabled = true; }
            };
            miExportTab.Click += async (_, _) => { if (ExportTabOf(mainTabs.SelectedTab) is string tab) { await ExportOne(tab); } };
            miExportAll.ToolTipText = "全タブ（Reflux設定を除く）を、1タブ1ブックで ドキュメント\\BeatLedger\\export\\<日時> に書き出します";
            miExportAll.Click += async (_, _) => await ExportAll();
            csvUi.FillMenu(miCsv);
            /* No tooltip on the item itself: it covered the submenu (the items have their own) */
            var file = new ToolStripMenuItem("ファイル(&F)");
            file.DropDownItems.AddRange(new ToolStripItem[]
            {
                miExportHtml, new ToolStripSeparator(), miExportTab, miExportAll, new ToolStripSeparator(), miCsv, miAcCsv, new ToolStripSeparator(),
                new ToolStripMenuItem("終了(&X)", null, (_, _) => Close()),
            });
            /* このタブ: the shown tab, named in the item (none for Reflux設定 and the plugins' tabs) */
            file.DropDownOpening += (_, _) =>
            {
                var tab = ExportTabOf(mainTabs.SelectedTab);
                miExportTab.Enabled = tab != null && miExportAll.Enabled;
                miExportTab.Text = tab != null ? $"「{tab}」タブをExcelに書き出し(&E)..." : "このタブをExcelに書き出し(&E)...";
                miExportTab.ToolTipText = tab != null ? ExportNote(tab) : "このタブは Excel に書き出せません";
            };

            miDoubleBattle.Checked = DoubleBattle.Show = settings.ShowDoubleBattle;
            miDoubleBattle.ToolTipText =
                "DOUBLE BATTLE の部門ごとのタブ（曲スコア一覧・統計）と、プレー履歴・自己ベスト更新の DB のプレーを出します。\n" +
                "HTML エクスポートにも DB を入れます。自己ベストはプレー履歴から作ります（ゲームは DB のスコアを保存しません）";
            miDoubleBattle.CheckedChanged += (_, _) =>
            {
                settings.ShowDoubleBattle = DoubleBattle.Show = miDoubleBattle.Checked;
                SaveSettings();
                ApplyDoubleBattle();
                ReloadViews();
            };
            miMasters.Checked = settings.ShowMastersTab;
            miMasters.ToolTipText = "ゲームの定数表（譜面の種類・ランプ・段位・フォルダなど）と、曲・譜面・シリーズ・楽曲パックの表を見るタブです";
            miMasters.CheckedChanged += (_, _) =>
            {
                settings.ShowMastersTab = miMasters.Checked;
                SaveSettings();
                if (!miMasters.Checked) { mainTabs.TabPages.Remove(mastersPage); }
                else if (!mainTabs.TabPages.Contains(mastersPage))
                {
                    mainTabs.TabPages.Insert(mainTabs.TabPages.IndexOf(historyPage) + 1, mastersPage);
                    mainTabs.SelectedTab = mastersPage;
                }
            };
            miMenuBar.Checked = settings.MenuBarVisible;
            miMenuBar.ToolTipText = "外すとメニューバーを隠します。隠しているあいだは Alt キーか、上の行の左端の「≡」で出せます";
            miMenuBar.CheckedChanged += (_, _) =>
            {
                settings.MenuBarVisible = miMenuBar.Checked;
                SaveSettings();
                menuShownOnce = false;
                ApplyMenuBar();
                if (!miMenuBar.Checked) { SetStatus("メニューバーを隠しました。Alt キーか、左上の「≡」で出せます"); }
            };
            var view = new ToolStripMenuItem("表示(&V)");
            view.DropDownItems.AddRange(new ToolStripItem[]
            {
                miDoubleBattle,
                new ToolStripMenuItem("DB部門の表(&B)...", null, (_, _) => { using var d = new DoubleBattleRulesDialog(); d.ShowDialog(this); }),
                new ToolStripSeparator(), miMasters, new ToolStripSeparator(), miMenuBar,
            });

            var reflux = new ToolStripMenuItem("Reflux API(&R)");
            reflux.DropDownItems.AddRange(new ToolStripItem[] { miConnect, new ToolStripSeparator(), miRetry, miResync });
            miRetry.ToolTipText = "Reflux API Server に、INFINITAS へのつなぎ直し（曲データの読み直し）を頼みます";
            miResync.ToolTipText = "次の取得で、曲・スコアなどを変化の有無にかかわらず全部取り直します";

            var tools = new ToolStripMenuItem("ツール(&T)");
            foreach (var (text, toolTip, onClick) in Plugins.PluginHost.Buttons)
            {
                var item = new ToolStripMenuItem(text) { ToolTipText = string.IsNullOrEmpty(toolTip) ? null : toolTip };
                item.Click += async (_, _) =>
                {
                    item.Enabled = false;
                    try { await onClick(this); }
                    catch (Exception e) { SetStatus($"{text.TrimEnd('.')}: {e.Message}"); }
                    finally { item.Enabled = true; }
                };
                tools.DropDownItems.Add(item);
            }
            /* The items kept their size from before the window moved to its monitor's DPI (cut off at 150%): measured again when opened */
            tools.DropDownOpening += (_, _) =>
            {
                foreach (ToolStripItem i in tools.DropDownItems) { i.AutoSize = false; i.AutoSize = true; }
                tools.DropDown.PerformLayout();
            };

            var help = new ToolStripMenuItem("ヘルプ(&H)");
            help.DropDownItems.AddRange(new ToolStripItem[]
            {
                new ToolStripMenuItem("データフォルダを開く(&D)", null, (_, _) => System.Diagnostics.Process.Start("explorer.exe", $"\"{AppPaths.DataDirectory}\"")),
                new ToolStripMenuItem("データフォルダを変更(&C)...", null, (_, _) =>
                {
                    var plan = DataFolderChange.Ask(this);
                    if (plan != null) { dataFolderPlan = plan; Close(); }
                }),
                new ToolStripSeparator(),
                new ToolStripMenuItem("更新履歴（GitHub）(&U)", null, (_, _) => AboutDialog.Open(AboutDialog.ChangelogUrl)),
                new ToolStripMenuItem("Beat Ledger について(&A)...", null, (_, _) => { using var d = new AboutDialog(Text); d.ShowDialog(this); }),
            });

            menuBar.Items.AddRange(new ToolStripItem[] { file, view, reflux });
            if (tools.DropDownItems.Count > 0) { menuBar.Items.Add(tools); }
            menuBar.Items.Add(help);
            MainMenuStrip = menuBar;

            /* Hidden: Alt alone or ≡ shows it until its menus close */
            btnMenu.Click += (_, _) => ShowMenuOnce();
            new ToolTip().SetToolTip(btnMenu, "メニュー（Alt キーでも出せます。表示 > メニューバーを表示 で常に出せます）");
            KeyPreview = true;
            KeyDown += (_, e) => altAlone = e.KeyCode == Keys.Menu;
            KeyUp += (_, e) =>
            {
                if (e.KeyCode == Keys.Menu && altAlone && !menuBar.Visible) { e.Handled = true; ShowMenuOnce(); }
                altAlone = false;
            };
            var closeCheck = new System.Windows.Forms.Timer { Interval = 300 };
            closeCheck.Tick += (_, _) =>
            {
                if (!menuShownOnce) { closeCheck.Stop(); return; }
                if (menuBar.Items.OfType<ToolStripMenuItem>().Any(i => i.DropDown.Visible) || menuBar.Focused || menuBar.ContainsFocus) { return; }
                closeCheck.Stop();
                menuShownOnce = false;
                ApplyMenuBar();
            };
            menuBar.ItemClicked += (_, _) => { if (menuShownOnce) { closeCheck.Start(); } };
            foreach (var top in menuBar.Items.OfType<ToolStripMenuItem>())
            {
                top.DropDownClosed += (_, _) => { if (menuShownOnce) { closeCheck.Start(); } };
            }
            ApplyMenuBar();
        }

        void ShowMenuOnce()
        {
            menuShownOnce = true;
            ApplyMenuBar();
            ((ToolStripMenuItem)menuBar.Items[0]).ShowDropDown();
        }

        /// <summary>The menu bar shown as set (or for one use), ≡ while it is hidden</summary>
        void ApplyMenuBar()
        {
            menuBar.Visible = settings.MenuBarVisible || menuShownOnce;
            btnMenu.Visible = !settings.MenuBarVisible;
        }

        void SaveSettings()
        {
            try { settings.Save(); } catch (Exception e) { SetStatus($"設定の保存に失敗: {e.Message}"); }
        }
        #endregion

        #region Excel export
        static readonly string[] ExportTabs = { "曲スコア一覧", "自己ベスト更新", "統計", "狙い目", "ライバル比較", "AC比較", "プレー履歴", "マスター" };

        /// <summary>The tab ファイル > このタブをExcelに書き出し exports: the main tab's name, null when it can't be exported</summary>
        static string ExportTabOf(TabPage page) => page != null && ExportTabs.Contains(page.Text) ? page.Text : null;

        /// <summary>What ファイル > このタブをExcelに書き出し writes for a tab (the item's tooltip)</summary>
        static string ExportNote(string tab) => tab switch
        {
            "曲スコア一覧" or "ライバル比較" => "SP・DP を1シートずつ、「譜面」で選んでいる範囲の全譜面（フォルダの選択に関係なく）。表の一部だけなら、選択して Ctrl+C / Ctrl+Shift+C",
            "統計" => "SP・DP の4つの表を、今の表示（プレイヤー・分母・縦横・選択中のフォルダ）のまま",
            "プレー履歴" => "全プレイヤー・全期間のプレー（絞り込みに関係なく）",
            "自己ベスト更新" => "全プレイヤー・全期間の、ランプ・スコア・ミスの更新すべて（初記録を含む。絞り込みに関係なく）",
            "AC比較" => "SP・DP の全譜面（フォルダ・絞り込みに関係なく）と、全譜面のランプ対照表",
            "狙い目" => "SP・DP を1シートずつ、すべての狙い（今の閾値・AC のバージョンで）",
            _ => "すべての表を1シートずつ",
        };

        /// <summary>What a tab's export writes, in one short line (the export window)</summary>
        static string ExportShort(string tab) => tab switch
        {
            "曲スコア一覧" or "ライバル比較" => "SP・DP の全譜面（「譜面」で選んでいる範囲）",
            "統計" => "SP・DP の表（今の表示のまま）",
            "プレー履歴" => "全プレイヤー・全期間のプレー",
            "自己ベスト更新" => "全プレイヤー・全期間の更新（初記録を含む）",
            "AC比較" => "SP・DP の全譜面とランプ対照表",
            "狙い目" => "SP・DP のすべての狙い",
            _ => "すべての表",
        };

        /// <summary>Collects one tab's tables (on the UI thread: the views and the database are not thread safe)</summary>
        async Task<ExcelBook> BuildBook(string tab, bool allColumns)
        {
            var book = new ExcelBook { Name = tab };
            book.Info.Add(("書き出した日時", DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss")));
            book.Info.Add(("アプリ", Text));
            if (lastStatus != null) { book.Info.Add(("Reflux（ゲームPC）", $"{lastStatus.RefluxVersion} / ゲーム {lastStatus.GameVersion ?? "-"}")); }
            if (CurrentPlayer.InfinitasId != null) { book.Info.Add(("INFINITAS ID", Names.FormatInfinitasId(CurrentPlayer.InfinitasId))); }
            var synced = db.GetSynced("all");
            if (synced.HasValue) { book.Info.Add(("データの最終取得", synced.Value.ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss"))); }
            if (tab is not ("統計" or "マスター")) { book.Info.Add(("一覧の列", allColumns ? "すべての列" : "表示している列（表示設定のとおり）")); }
            switch (tab)
            {
                case "曲スコア一覧":
                    book.Info.Add(("対象", "全譜面（フォルダの選択に関係なく）"));
                    book.Info.Add(("SP の表示", spView.PlayerLabel));
                    book.Info.Add(("DP の表示", dpView.PlayerLabel));
                    book.Sheets.Add(spView.ExportSheet("SP", allColumns));
                    book.Sheets.Add(dpView.ExportSheet("DP", allColumns));
                    break;
                case "統計":
                    book.Info.Add(("SP の表示", spStats.PlayerLabel + (spStats.IncludeLocked ? "（分母に未解禁を含む）" : "（分母は解禁済みのみ）")));
                    book.Info.Add(("DP の表示", dpStats.PlayerLabel + (dpStats.IncludeLocked ? "（分母に未解禁を含む）" : "（分母は解禁済みのみ）")));
                    book.Sheets.AddRange(spStats.ExportSheets("SP_"));
                    book.Sheets.AddRange(dpStats.ExportSheets("DP_"));
                    break;
                case "ライバル比較":
                    book.Info.Add(("対象", "全フォルダ（フォルダの選択・絞り込みに関係なく）"));
                    book.Info.Add(("SP の譜面", spCompare.ScopeLabel));
                    book.Info.Add(("DP の譜面", dpCompare.ScopeLabel));
                    book.Sheets.Add(spCompare.ExportSheet("SP", allColumns));
                    book.Sheets.Add(dpCompare.ExportSheet("DP", allColumns));
                    break;
                case "AC比較":
                    book.Info.Add(("対象", "全譜面（フォルダ・絞り込みに関係なく）"));
                    book.Info.AddRange(acCompare.ExportInfo());
                    book.Sheets.AddRange(acCompare.ExportSheets(allColumns));
                    break;
                case "狙い目":
                    book.Info.AddRange(targets.ExportInfo());
                    book.Sheets.AddRange(targets.ExportSheets(allColumns));
                    break;
                case "プレー履歴":
                    book.Info.Add(("対象", "全プレイヤー・全期間"));
                    book.Sheets.Add(history.ExportSheet("全プレー", allColumns));
                    break;
                case "自己ベスト更新":
                    book.Info.Add(("対象", "全プレイヤー・全期間（初記録を含む）"));
                    book.Sheets.Add(pbHistory.ExportSheet("自己ベスト更新", allColumns));
                    break;
                case "マスター":
                    book.Sheets.AddRange(await mastersView.ExportSheets());
                    break;
            }
            return book;
        }

        async Task ExportOne(string tab)
        {
            if (exporting || AskExcelColumns(new[] { $"「{tab}」タブを書き出します。", "・" + ExportShort(tab) }) is not bool all) { return; }
            using var dialog = new SaveFileDialog
            {
                Filter = "Excel ブック (*.xlsx)|*.xlsx",
                FileName = $"{ExcelExport.FileName(tab).Replace(".xlsx", "")}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
                InitialDirectory = ExportRoot(),
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) { return; }
            await Export(new[] { tab }, _ => dialog.FileName, dialog.FileName, all);
        }

        async Task ExportAll()
        {
            if (exporting || AskExcelColumns(new[] { "全タブを書き出します（Reflux設定を除く）。", "・1タブ1ブック", @"・ドキュメント\BeatLedger\export\<日時> へ" }) is not bool all) { return; }
            var folder = Path.Combine(ExportRoot(), DateTime.Now.ToString("yyyyMMdd_HHmm"));
            await Export(ExportTabs.Where(t => t != "マスター" || settings.ShowMastersTab).ToArray(), tab => Path.Combine(folder, ExcelExport.FileName(tab)), folder, all);
        }

        /// <summary>The export's options (before anything is collected): every column or those shown; null when canceled</summary>
        bool? AskExcelColumns(string[] lines)
        {
            using var dialog = new ExcelExportDialog(lines, settings.ExcelAllColumns);
            if (dialog.ShowDialog(this) != DialogResult.OK) { return null; }
            if (settings.ExcelAllColumns != dialog.AllColumns)
            {
                settings.ExcelAllColumns = dialog.AllColumns;
                try { settings.Save(); } catch { /* kept until the client is closed */ }
            }
            return dialog.AllColumns;
        }

        static string ExportRoot()
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BeatLedger", "export");
            Directory.CreateDirectory(root);
            return root;
        }

        async Task Export(IEnumerable<string> tabs, Func<string, string> pathOf, string show, bool allColumns)
        {
            exporting = true;
            miExportAll.Enabled = false;
            try
            {
                await RefreshViewsAsync(all: true); /* the tabs not opened yet */
                foreach (var tab in tabs)
                {
                    SetStatus($"Excel に書き出し中: {tab}...");
                    var book = await WithDb(() => BuildBook(tab, allColumns));
                    var path = pathOf(tab);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    await Task.Run(() => ExcelExport.Write(book, path));
                }
                SetStatus($"Excel に書き出しました: {show}");
                /* Show the result: the folder, or the file selected in its folder */
                System.Diagnostics.Process.Start("explorer.exe", Directory.Exists(show) ? $"\"{show}\"" : $"/select,\"{show}\"");
            }
            catch (Exception e)
            {
                SetStatus($"Excel に書き出せませんでした: {e.Message}");
                MessageBox.Show(this, e.Message, "Excel に書き出せませんでした", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                exporting = false;
                miExportAll.Enabled = true;
            }
        }
        #endregion

        /// <summary>Main tab page holding SP / DP sub tabs, and the DOUBLE BATTLE category tabs (shown by ApplyDoubleBattle)</summary>
        TabPage SidePage(string title, Control sp, Control dp, Control[] db = null)
        {
            var sideTabs = new TabControl { Dock = DockStyle.Fill };
            if (db != null)
            {
                dbPages.Add((sideTabs, db.Select((v, i) =>
                {
                    var p = new TabPage(DoubleBattle.Categories[i].name);
                    p.Controls.Add(v);
                    return p;
                }).ToArray()));
            }
            var spPage = new TabPage("SP");
            spPage.Controls.Add(sp);
            var dpPage = new TabPage("DP");
            dpPage.Controls.Add(dp);
            sideTabs.TabPages.Add(spPage);
            sideTabs.TabPages.Add(dpPage);
            var page = new TabPage(title);
            page.Controls.Add(sideTabs);
            return page;
        }

        #region Connection
        void Connect()
        {
            settings.Host = txtHost.Text.Trim();
            settings.Port = (int)numPort.Value;
            settings.ApiKey = txtKey.Text;
            try { settings.Save(); } catch (Exception e) { SetStatus($"設定の保存に失敗: {e.Message}"); }

            api?.Dispose();
            api = new ApiClient(settings.Host, settings.Port, settings.ApiKey);
            ScreenshotStore.Client = () => api;
            syncedInstance = null;
            syncedPlaysInstance = null;
            connInputs.Visible = false;
            btnConnect.Text = "切断";
            miRetry.Enabled = miResync.Enabled = true;
            miConnect.Text = "切断(&C)";
            connTip.SetToolTip(btnConnect, $"接続先: {api.BaseAddress}（切断すると接続先を変えられます）");
            SetStatus($"{api.BaseAddress} に接続します");
            pollTimer.Start();
            Plugins.PluginHost.ConnectionChanged(true);
            _ = Poll();
        }

        void Disconnect()
        {
            pollTimer.Stop();
            api?.Dispose();
            api = null;
            connInputs.Visible = true;
            btnConnect.Text = "API接続";
            miRetry.Enabled = miResync.Enabled = false;
            miConnect.Text = "Reflux API に接続(&C)";
            connTip.SetToolTip(btnConnect, null);
            UpdateStatusLabels(null, null);
            SetStatus("切断しました");
            Plugins.PluginHost.ConnectionChanged(false);
        }

        async Task RequestRetry()
        {
            if (api == null) { return; }
            try
            {
                await api.RequestRetryAsync();
                SetStatus("INFINITAS への再アタッチを要求しました");
            }
            catch (Exception e)
            {
                SetStatus($"INFINITAS への再アタッチ要求に失敗: {e.Message}");
            }
        }
        #endregion

        #region Polling and sync
        async Task Poll()
        {
            if (polling || api == null) { return; }
            polling = true;
            var client = api;
            try
            {
                var status = await client.GetStatusAsync();
                if (client != api) { return; } /* Disconnected meanwhile */
                StartupTiming.Mark("接続・状態の取得");
                UpdateStatusLabels(status, null);
                await SyncIfNeeded(client, status);
                StartupTiming.Finish("同期後の表示");
            }
            catch (Exception e)
            {
                if (client == api) { UpdateStatusLabels(null, e.Message); }
                StartupTiming.Finish("接続できず");
            }
            finally
            {
                polling = false;
            }
        }

        async Task SyncIfNeeded(ApiClient client, StatusDto status)
        {
            bool newInstance = status.InstanceId != syncedInstance;
            bool changed = false;
            var changedBy = new List<string>(); /* for the log of the start */
            bool playsAdded = false;
            IReadOnlyList<PlayDto> newPlays = Array.Empty<PlayDto>();

            if (status.SongsRevision > 0 && (newInstance || status.SongsRevision != syncedSongsRevision))
            {
                SetStatus("曲・譜面データを取得中...");
                var songs = await client.GetSongsAsync();
                var charts = await client.GetChartsAsync();
                StartupTiming.Mark("同期:曲・譜面の取得");
                if (await SaveIfNew("songs", new { songs, charts, status.GameVersion, packs = PackNames }, () => db.SaveSongsAndCharts(songs, charts, status.GameVersion))) { changed = true; changedBy.Add("songs"); }
                StartupTiming.Mark("同期:曲・譜面の保存");
                syncedSongsRevision = status.SongsRevision;
                await WriteDb(() => db.SetSynced("songs", DateTime.UtcNow));
                SetStatus($"曲 {songs.Count} / 譜面 {charts.Count} 件を同期しました");
            }
            if (status.ScoresRevision > 0 && (newInstance || changed || status.ScoresRevision != syncedScoresRevision))
            {
                var scores = await client.GetScoresAsync();
                StartupTiming.Mark("同期:スコアの取得");
                if (await SaveIfNew("scores", new { scores, status.InfinitasId }, () => db.SaveScores(scores, status.InfinitasId))) { changed = true; changedBy.Add("scores"); }
                StartupTiming.Mark("同期:スコアの保存");
                syncedScoresRevision = status.ScoresRevision;
                await WriteDb(() => db.SetSynced("scores", DateTime.UtcNow));
                SetStatus($"スコア {scores.Count} 件を同期しました（{DateTime.Now:HH:mm:ss}）");
            }
            if (status.ClearRatesRevision > 0 && (newInstance || changed || status.ClearRatesRevision != syncedClearRatesRevision))
            {
                var rates = await client.GetClearRatesAsync();
                if (await SaveIfNew("clearRates", rates, () => db.SaveClearRates(rates))) { changed = true; changedBy.Add("clearRates"); }
                StartupTiming.Mark("同期:クリアレート");
                syncedClearRatesRevision = status.ClearRatesRevision;
                await WriteDb(() => db.SetSynced("clearRates", DateTime.UtcNow));
            }
            if (status.RivalsRevision > 0 && (newInstance || changed || status.RivalsRevision != syncedRivalsRevision))
            {
                var rivals = await client.GetRivalsAsync();
                var rivalScores = await client.GetRivalScoresAsync();
                if (await SaveIfNew("rivals", new { rivals, rivalScores }, () => db.SaveRivals(rivals, rivalScores))) { changed = true; changedBy.Add("rivals"); }
                StartupTiming.Mark("同期:ライバル");
                syncedRivalsRevision = status.RivalsRevision;
                await WriteDb(() => db.SetSynced("rivals", DateTime.UtcNow));
            }
            if (status.FavoritesRevision > 0 && (newInstance || status.FavoritesRevision != syncedFavoritesRevision))
            {
                var favorites = await client.GetFavoritesAsync();
                if (await SaveIfNew("favorites", favorites, () => db.SaveFavorites(favorites))) { changed = true; changedBy.Add("favorites"); }
                StartupTiming.Mark("同期:お気に入り");
                syncedFavoritesRevision = status.FavoritesRevision;
                await WriteDb(() => db.SetSynced("favorites", DateTime.UtcNow));
            }
            if (settings.RememberDjName(status.InfinitasId, status.DjName) | settings.RememberProfile(status))
            {
                try { settings.Save(); } catch { /* remembered until the client is closed */ }
            }
            if (status.InfinitasId != null && status.InfinitasId != CurrentPlayer.InfinitasId) /* null while INFINITAS is not running: the player of the kept scores stays */
            {
                CurrentPlayer.InfinitasId = status.InfinitasId;
                changed = true; changedBy.Add("player");
            }
            ShowPlayer();
            if (status.AttachState != null && (status.InstanceId != syncedPlaysInstance || status.SessionPlays != syncedSessionPlays))
            {
                /* Plays are only added; fetch what is newer than the newest stored one. The core serves them from plays.jsonl,
                   so this also works while INFINITAS isn't running (look at the evening's plays after closing the game) */
                var plays = await client.GetPlaysAsync(await db.ReadAsync(db.LastPlayTime));
                var added = await WriteDb(() => db.SavePlays(plays));
                playsAdded = added > 0;
                newPlays = plays;
                syncedSessionPlays = status.SessionPlays;
                syncedPlaysInstance = status.InstanceId;
                await WriteDb(() => db.SetSynced("plays", DateTime.UtcNow));
                if (added > 0) { changed = true; changedBy.Add("plays"); }
                StartupTiming.Mark("同期:プレー");
            }
            if (await Plugins.PluginHost.SyncAsync(new Plugins.SyncContext { Status = status, NewInstance = newInstance, PlaysAdded = playsAdded, NewPlays = newPlays })) { changed = true; changedBy.Add("plugins"); }
            /* Screenshots are saved a few seconds after the play is recorded: refresh the list every 10 seconds */
            if (status.AttachState != null && DateTime.UtcNow - screenshotsCheckedAt > TimeSpan.FromSeconds(10))
            {
                screenshotsCheckedAt = DateTime.UtcNow;
                try
                {
                    if (ScreenshotStore.SetAvailable(await client.GetScreenshotsAsync()) && !changed)
                    {
                        await WithDb(() => { history.RefreshScreenshots(); pbHistory.RefreshScreenshots(); return Task.FromResult(0); });
                    }
                }
                catch (HttpRequestException) { /* Core without screenshot support */ }
            }
            if (status.SongsRevision > 0 && status.ScoresRevision > 0)
            {
                /* Everything was fetched again (new core instance, or 全データ再取得) */
                if (newInstance) { await WriteDb(() => db.SetSynced("all", DateTime.UtcNow)); }
                syncedInstance = status.InstanceId;
            }
            StartupTiming.Mark("同期:プラグイン・画像の一覧");
            await WithDb(() => { UpdateSyncedLabel(); return Task.FromResult(0); });
            if (changed)
            {
                StartupTiming.Add($"変更あり（{string.Join("・", changedBy)}）", 0);
                MarkViewsStale();
                await RefreshViewsAsync();
            }
        }

        /// <summary>
        /// Saves data of a sync unless it is the same as the data last saved (by a fingerprint kept in the database): after every start
        /// the core's data are fetched again, mostly unchanged. True when saved (the views are to be read again)
        /// </summary>
        /// <summary>The song pack names of this build: in the fingerprint of the songs, so the pack folders get a name added to Names.Packs</summary>
        static readonly string[] PackNames = Names.Packs.Select(p => $"{p.itemId}\t{p.name}\t{p.image}").ToArray();

        Task<bool> SaveIfNew(string name, object data, Action save)
        {
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(data, ApiClient.JsonOptions)));
            return WriteDb(() =>
            {
                if (db.GetSyncHash(name) == hash) { return false; }
                save();
                db.SetSyncHash(name, hash);
                return true;
            });
        }

        /// <summary>Add or remove the DOUBLE BATTLE category tabs after the SP / DP ones</summary>
        void ApplyDoubleBattle()
        {
            foreach (var (tabs, pages) in dbPages)
            {
                foreach (var p in pages)
                {
                    bool shown = tabs.TabPages.Contains(p);
                    if (DoubleBattle.Show && !shown) { tabs.TabPages.Add(p); }
                    else if (!DoubleBattle.Show && shown) { tabs.TabPages.Remove(p); }
                }
            }
        }

        /* The views and how each is read again. Only the shown views are read; the others are marked stale and read when their tab
           is opened (reading every tab took most of the start) */
        readonly List<(string name, Control view, Func<Task> reload)> views = new();
        readonly HashSet<Control> staleViews = new();
        bool pluginsStale;
        bool refreshing;
        bool refreshAgain;

        void BuildViewList()
        {
            /* A view reading on the UI thread: in turn with the reads of the other views on the thread pool */
            Func<Task> OnUi(Action reload) => async () =>
            {
                await db.Gate.WaitAsync();
                try { reload(); }
                finally { db.Gate.Release(); }
            };
            views.Add(("曲スコア一覧SP", spView, () => spView.ReloadAsync(db)));
            views.Add(("曲スコア一覧DP", dpView, () => dpView.ReloadAsync(db)));
            foreach (var (v, c) in dbViews.Zip(DoubleBattle.Categories)) { views.Add(($"曲スコア一覧{c.code}", v, () => v.ReloadAsync(db))); }
            views.Add(("統計SP", spStats, () => spStats.ReloadAsync(db)));
            views.Add(("統計DP", dpStats, () => dpStats.ReloadAsync(db)));
            foreach (var (v, c) in dbStats.Zip(DoubleBattle.Categories)) { views.Add(($"統計{c.code}", v, () => v.ReloadAsync(db))); }
            views.Add(("ライバル比較SP", spCompare, () => spCompare.ReloadAsync(db)));
            views.Add(("ライバル比較DP", dpCompare, () => dpCompare.ReloadAsync(db)));
            views.Add(("プレー履歴", history, OnUi(() => history.Reload(db))));
            views.Add(("自己ベスト更新", pbHistory, () => pbHistory.ReloadAsync(db)));
            views.Add(("AC比較", acCompare, () => acCompare.ReloadAsync(db)));
            views.Add(("狙い目", targets, () => targets.ReloadAsync(db)));
            foreach (var (_, view, _) in views)
            {
                view.VisibleChanged += (_, _) =>
                {
                    if (view.Visible && staleViews.Contains(view)) { _ = RefreshViewsAsync(); }
                };
            }
        }

        /// <summary>The data changed: the shown views are read again now, the others when they are shown</summary>
        void ReloadViews()
        {
            MarkViewsStale();
            if (IsHandleCreated) { _ = RefreshViewsAsync(); }
        }

        void MarkViewsStale()
        {
            pluginsStale = true;
            foreach (var (_, view, _) in views) { staleViews.Add(view); }
        }

        /// <summary>Reads the stale views that are shown (every stale view with all: before the exports, which use them all)</summary>
        async Task RefreshViewsAsync(bool all = false)
        {
            while (refreshing)
            {
                if (!all) { refreshAgain = true; return; }
                await Task.Delay(50);
            }
            refreshing = true;
            try
            {
                do
                {
                    refreshAgain = false;
                    if (pluginsStale)
                    {
                        pluginsStale = false;
                        await WithDb(() =>
                        {
                            ResultMask.RivalSides = new[] { "SP", "DP" }.Where(side => db.GetRivals(side).Any(r => !r.Csv)).ToHashSet();
                            StartupTiming.Measure(" プラグイン", () => Plugins.PluginHost.Reload(db));
                            return Task.FromResult(0);
                        });
                    }
                    foreach (var (name, view, reload) in views)
                    {
                        if (!staleViews.Contains(view) || !(all || view.Visible)) { continue; }
                        staleViews.Remove(view);
                        busyLabel.Text = $"表示を作成中: {name}...";
                        busyLabel.Visible = busyBar.Visible = true;
                        strip.Refresh(); /* painted before a view reading on the UI thread holds it */
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        try { await reload(); }
                        catch (Exception e) { SetStatus($"表示の更新に失敗（{name}）: {e.Message}"); }
                        StartupTiming.Add(" " + name, watch.ElapsedMilliseconds);
                    }
                }
                while (refreshAgain);
            }
            finally
            {
                refreshing = false;
                busyLabel.Visible = busyBar.Visible = false;
            }
        }
        #endregion

        void UpdateStatusLabels(StatusDto s, string error)
        {
            if (s != null) { lastStatus = s; }
            if (s == null)
            {
                /* The error itself behind the red "!" (a long message wrapped the status row) */
                lblApi.Text = api == null ? "未接続" : "接続できません";
                lblApi.ForeColor = api == null ? SystemColors.ControlText : Color.Firebrick;
                lblApi.Margin = new Padding(3, 8, api == null ? 18 : 4, 4);
                apiErrorText = api == null ? null : $"Reflux API Server（{txtHost.Text}:{numPort.Value}）に接続できません\n{error}";
                apiError.HelpText = apiErrorText == null ? "" : apiErrorText + "\n\n（クリックで表示したままにし、この内容をクリップボードにコピーします）";
                apiError.Visible = apiErrorText != null;
                lblAttach.Text = lblGame.Text = lblCurrent.Text = lblVersion.Text = "-";
                lblAttach.ForeColor = SystemColors.ControlText;
                lblMessage.Text = "";
                return;
            }
            lblApi.Text = $"接続中（Reflux {s.RefluxVersion}）";
            lblApi.ForeColor = Color.ForestGreen;
            lblApi.Margin = new Padding(3, 8, 18, 4);
            apiError.Visible = false;
            apiErrorText = null;
            lblAttach.Text = Names.AttachStateJa(s.AttachState) + (s.ProcessId.HasValue ? $"（PID {s.ProcessId}）" : "");
            lblAttach.ForeColor = s.AttachState switch
            {
                "ready" => Color.ForestGreen,
                "offsetSearch" or "offsetMismatch" or "layoutMismatch" => Color.Firebrick,
                _ => Color.DarkOrange,
            };
            lblGame.Text = Names.GameStateJa(s.GameState);
            lblCurrent.Text = s.GameState == "playing" && s.CurrentChart != null ? $"{s.CurrentChart.Title} [{s.CurrentChart.Difficulty}]" : "-";
            lblVersion.Text = s.GameVersion == null ? $"オフセット {s.OffsetsVersion ?? "-"}" : $"ゲーム {s.GameVersion} / オフセット {s.OffsetsVersion}";
            var old = s.CoreRevision < StatusDto.RequiredCoreRevision
                ? $"Reflux API Server が古い版です（この Beat Ledger には custom.{StatusDto.RequiredCoreRevision} 以降が必要）" : null;
            lblMessage.Text = string.Join("　", new[] { old, Names.DataWarningsJa(s.DataWarnings), s.Message }.Where(t => !string.IsNullOrEmpty(t)));
        }

        /// <summary>Last full fetch and the newest fetch of any kind, from sync_info (kept across client restarts)</summary>
        void UpdateSyncedLabel()
        {
            var all = db.GetSynced("all");
            var latest = new[] { "songs", "scores", "clearRates", "rivals", "plays" }.Select(db.GetSynced).Where(t => t.HasValue).DefaultIfEmpty().Max();
            static string F(DateTime? t) => t?.ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss") ?? "なし";
            lblSynced.Text = $"全データ {F(all)}" + (latest.HasValue && latest > all ? $"（差分 {F(latest)}）" : "");
        }

        void SetStatus(string text) => stLabel.Text = text;
    }
}
