namespace Reflux.ScoreManager
{
    public class MainForm : Form
    {
        readonly ClientSettings settings = ClientSettings.Load();
        readonly ScoreDatabase db;
        readonly System.Windows.Forms.Timer pollTimer = new();
        ApiClient api;
        bool polling;

        /* Last synced revisions, revisions are only comparable within the same core instance */
        string syncedInstance;
        int syncedSongsRevision = -1;
        int syncedScoresRevision = -1;
        int syncedClearRatesRevision = -1;
        int syncedRivalsRevision = -1;

        readonly TextBox txtHost = new() { Width = 160 };
        readonly NumericUpDown numPort = new() { Minimum = 1, Maximum = 65535, Width = 70 };
        readonly TextBox txtKey = new() { Width = 120, UseSystemPasswordChar = true };
        readonly Button btnConnect = new() { Text = "Reflux接続", AutoSize = true };
        readonly Button btnRetry = new() { Text = "INF再アタッチ", AutoSize = true, Enabled = false };
        readonly Button btnResync = new() { Text = "全データ再取得", AutoSize = true, Enabled = false };

        readonly Label lblApi = ValueLabel();
        readonly Label lblAttach = ValueLabel();
        readonly Label lblGame = ValueLabel();
        readonly Label lblVersion = ValueLabel();
        readonly Label lblCurrent = ValueLabel();
        readonly Label lblMessage = ValueLabel();
        readonly Label lblSynced = ValueLabel();
        readonly ToolStripStatusLabel stLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };

        readonly ScoreListView spView = new("SP") { Dock = DockStyle.Fill };
        readonly ScoreListView dpView = new("DP") { Dock = DockStyle.Fill };
        readonly StatsView spStats = new("SP") { Dock = DockStyle.Fill };
        readonly StatsView dpStats = new("DP") { Dock = DockStyle.Fill };
        readonly ScoreListView spCompare = new("SP", compare: true) { Dock = DockStyle.Fill };
        readonly ScoreListView dpCompare = new("DP", compare: true) { Dock = DockStyle.Fill };
        readonly PlayHistoryView history = new();
        int syncedSessionPlays = -1;

        public MainForm()
        {
            Text = $"Reflux INFINITAS Score Manager {Application.ProductVersion.Split('+')[0]}";
            Width = 1700;
            Height = 850;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            db = new ScoreDatabase(AppPaths.Data("reflux-client.db"));

            txtHost.Text = settings.Host;
            numPort.Value = settings.Port;
            txtKey.Text = settings.ApiKey;

            BuildLayout();
            UpdateSyncedLabel();
            SetStatus($"データの保存先: {AppPaths.DataDirectory}");

            btnConnect.Click += (_, _) => { if (api == null) Connect(); else Disconnect(); };
            btnRetry.Click += async (_, _) => await RequestRetry();
            btnResync.Click += (_, _) => { syncedInstance = null; SetStatus("全データを再取得します"); };

            pollTimer.Interval = Math.Max(500, settings.PollIntervalMs);
            pollTimer.Tick += async (_, _) => await Poll();

            Shown += (_, _) =>
            {
                ReloadViews();
                Connect();
            };
            FormClosed += (_, _) => { pollTimer.Stop(); api?.Dispose(); db.Dispose(); };
        }

        static Label ValueLabel() => new() { AutoSize = true, Margin = new Padding(3, 4, 18, 4) };
        static Label NameLabel(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 4, 3, 4), ForeColor = SystemColors.GrayText };

        void BuildLayout()
        {
            var connBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 6, 6, 0), WrapContents = false };
            connBar.Controls.AddRange(new Control[]
            {
                NameLabel("接続先"), txtHost, NameLabel(":"), numPort, NameLabel("APIキー"), txtKey,
                btnConnect, btnRetry, btnResync,
            });

            var statusPanel = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 4, 6, 4), WrapContents = true };
            statusPanel.Controls.AddRange(new Control[]
            {
                NameLabel("Reflux接続"), lblApi,
                NameLabel("INFアタッチ"), lblAttach,
                NameLabel("ゲーム"), lblGame,
                NameLabel("プレー中"), lblCurrent,
                NameLabel("バージョン"), lblVersion,
                NameLabel("最終取得"), lblSynced,
                lblMessage,
            });
            lblMessage.ForeColor = Color.Firebrick;

            var mainTabs = new TabControl { Dock = DockStyle.Fill };
            mainTabs.TabPages.Add(SidePage("曲スコア一覧", spView, dpView));
            mainTabs.TabPages.Add(SidePage("統計", spStats, dpStats));
            mainTabs.TabPages.Add(SidePage("ライバル比較", spCompare, dpCompare));
            var historyPage = new TabPage("プレー履歴");
            historyPage.Controls.Add(history);
            mainTabs.TabPages.Add(historyPage);
            var mastersView = new MastersView(() => api);
            mastersView.SetDatabase(db);
            var mastersPage = new TabPage("マスター");
            mastersPage.Controls.Add(mastersView);
            mainTabs.TabPages.Add(mastersPage);
            var settingsView = new CoreSettingsView(() => api);
            var settingsPage = new TabPage("コア設定");
            settingsPage.Controls.Add(settingsView);
            mainTabs.TabPages.Add(settingsPage);
            mainTabs.SelectedIndexChanged += async (_, _) =>
            {
                if (mainTabs.SelectedTab == settingsPage && api != null) { await settingsView.LoadFromCore(); }
                if (mainTabs.SelectedTab == mastersPage) { await mastersView.LoadFromCore(); }
            };

            var strip = new StatusStrip();
            strip.Items.Add(stLabel);

            Controls.Add(mainTabs);
            Controls.Add(statusPanel);
            Controls.Add(connBar);
            Controls.Add(strip);
            UpdateStatusLabels(null, null);
        }

        /// <summary>Main tab page holding SP / DP sub tabs</summary>
        static TabPage SidePage(string title, Control sp, Control dp)
        {
            var sideTabs = new TabControl { Dock = DockStyle.Fill };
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
            syncedInstance = null;
            txtHost.Enabled = numPort.Enabled = txtKey.Enabled = false;
            btnConnect.Text = "切断";
            btnRetry.Enabled = btnResync.Enabled = true;
            SetStatus($"{api.BaseAddress} に接続します");
            pollTimer.Start();
            _ = Poll();
        }

        void Disconnect()
        {
            pollTimer.Stop();
            api?.Dispose();
            api = null;
            txtHost.Enabled = numPort.Enabled = txtKey.Enabled = true;
            btnConnect.Text = "Reflux接続";
            btnRetry.Enabled = btnResync.Enabled = false;
            UpdateStatusLabels(null, null);
            SetStatus("切断しました");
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
                UpdateStatusLabels(status, null);
                await SyncIfNeeded(client, status);
            }
            catch (Exception e)
            {
                if (client == api) { UpdateStatusLabels(null, e.Message); }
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

            if (status.SongsRevision > 0 && (newInstance || status.SongsRevision != syncedSongsRevision))
            {
                SetStatus("曲・譜面データを取得中...");
                var songs = await client.GetSongsAsync();
                var charts = await client.GetChartsAsync();
                await Task.Run(() => db.SaveSongsAndCharts(songs, charts));
                syncedSongsRevision = status.SongsRevision;
                db.SetSynced("songs", DateTime.UtcNow);
                changed = true;
                SetStatus($"曲 {songs.Count} / 譜面 {charts.Count} 件を同期しました");
            }
            if (status.ScoresRevision > 0 && (newInstance || changed || status.ScoresRevision != syncedScoresRevision))
            {
                var scores = await client.GetScoresAsync();
                await Task.Run(() => db.SaveScores(scores));
                syncedScoresRevision = status.ScoresRevision;
                db.SetSynced("scores", DateTime.UtcNow);
                changed = true;
                SetStatus($"スコア {scores.Count} 件を同期しました（{DateTime.Now:HH:mm:ss}）");
            }
            if (status.ClearRatesRevision > 0 && (newInstance || changed || status.ClearRatesRevision != syncedClearRatesRevision))
            {
                var rates = await client.GetClearRatesAsync();
                await Task.Run(() => db.SaveClearRates(rates));
                syncedClearRatesRevision = status.ClearRatesRevision;
                db.SetSynced("clearRates", DateTime.UtcNow);
                changed = true;
            }
            if (status.RivalsRevision > 0 && (newInstance || changed || status.RivalsRevision != syncedRivalsRevision))
            {
                var rivals = await client.GetRivalsAsync();
                var rivalScores = await client.GetRivalScoresAsync();
                await Task.Run(() => db.SaveRivals(rivals, rivalScores));
                syncedRivalsRevision = status.RivalsRevision;
                db.SetSynced("rivals", DateTime.UtcNow);
                changed = true;
            }
            if (status.InfinitasId != CurrentPlayer.InfinitasId)
            {
                CurrentPlayer.InfinitasId = status.InfinitasId;
                changed = true;
            }
            if (status.AttachState == "ready" && (newInstance || status.SessionPlays != syncedSessionPlays))
            {
                /* Plays are only added; fetch what is newer than the newest stored one */
                var plays = await client.GetPlaysAsync(db.LastPlayTime());
                var added = await Task.Run(() => db.SavePlays(plays));
                syncedSessionPlays = status.SessionPlays;
                db.SetSynced("plays", DateTime.UtcNow);
                if (added > 0) { changed = true; }
            }
            if (status.SongsRevision > 0 && status.ScoresRevision > 0)
            {
                /* Everything was fetched again (new core instance, or 全データ再取得) */
                if (newInstance) { db.SetSynced("all", DateTime.UtcNow); }
                syncedInstance = status.InstanceId;
            }
            UpdateSyncedLabel();
            if (changed) { ReloadViews(); }
        }

        void ReloadViews()
        {
            try
            {
                spView.Reload(db);
                dpView.Reload(db);
                spStats.Reload(db);
                dpStats.Reload(db);
                spCompare.Reload(db);
                dpCompare.Reload(db);
                history.Reload(db);
            }
            catch (Exception e)
            {
                SetStatus($"表示の更新に失敗: {e.Message}");
            }
        }
        #endregion

        void UpdateStatusLabels(StatusDto s, string error)
        {
            if (s == null)
            {
                lblApi.Text = api == null ? "未接続" : $"接続できません（{error}）";
                lblApi.ForeColor = api == null ? SystemColors.ControlText : Color.Firebrick;
                lblAttach.Text = lblGame.Text = lblCurrent.Text = lblVersion.Text = "-";
                lblAttach.ForeColor = SystemColors.ControlText;
                lblMessage.Text = "";
                return;
            }
            lblApi.Text = $"接続中（Reflux {s.RefluxVersion}）";
            lblApi.ForeColor = Color.ForestGreen;
            lblAttach.Text = Names.AttachStateJa(s.AttachState) + (s.ProcessId.HasValue ? $"（PID {s.ProcessId}）" : "");
            lblAttach.ForeColor = s.AttachState switch
            {
                "ready" => Color.ForestGreen,
                "offsetSearch" or "offsetMismatch" => Color.Firebrick,
                _ => Color.DarkOrange,
            };
            lblGame.Text = Names.GameStateJa(s.GameState);
            lblCurrent.Text = s.GameState == "playing" && s.CurrentChart != null ? $"{s.CurrentChart.Title} [{s.CurrentChart.Difficulty}]" : "-";
            lblVersion.Text = s.GameVersion == null ? $"オフセット {s.OffsetsVersion ?? "-"}" : $"ゲーム {s.GameVersion} / オフセット {s.OffsetsVersion}";
            lblMessage.Text = s.Message ?? "";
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
