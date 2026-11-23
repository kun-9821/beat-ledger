namespace BeatLedger
{
    /// <summary>
    /// Editor for the core's runtime settings (GET|PUT /api/settings, coresettings.json on the game PC).
    /// Values are applied by the core immediately when saved.
    /// </summary>
    public sealed class CoreSettingsView : UserControl
    {
        readonly Func<ApiClient> getClient;
        readonly ComboBox cbPoll = Combo();
        readonly ComboBox cbPlayPoll = Combo();
        readonly ComboBox cbResultPoll = Combo();
        readonly ComboBox cbUnlock = Combo();
        readonly ComboBox cbTracker = Combo();
        readonly ComboBox cbPriority = Combo();
        readonly ComboBox cbSession = Combo();
        readonly Button btnLoad = new() { Text = "Reflux API Server から読み込む", AutoSize = true };
        readonly Button btnSave = new() { Text = "保存して Reflux API Server に反映", AutoSize = true };
        readonly Button btnDefaults = new() { Text = "初期値に戻す", AutoSize = true };
        readonly Label lblResult = new() { AutoSize = true, Padding = new Padding(0, 8, 0, 0) };
        CoreSettingsValues defaults;

        record Choice(object Value, string Text)
        {
            public override string ToString() => Text;
        }

        static ComboBox Combo() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };

        public CoreSettingsView(Func<ApiClient> getClient)
        {
            this.getClient = getClient;
            Dock = DockStyle.Fill;
            Padding = new Padding(12);

            cbPoll.Items.AddRange(new object[]
            {
                new Choice(500, "0.5秒"), new Choice(1000, "1秒"), new Choice(2000, "2秒（初期値・Reflux本家と同じ）"),
                new Choice(3000, "3秒"), new Choice(5000, "5秒"),
            });
            cbPlayPoll.Items.AddRange(new object[]
            {
                new Choice(250, "0.25秒"), new Choice(500, "0.5秒"), new Choice(1000, "1秒"),
                new Choice(2000, "2秒（初期値・Reflux本家と同じ）"), new Choice(3000, "3秒"), new Choice(5000, "5秒"),
            });
            cbResultPoll.Items.AddRange(new object[]
            {
                new Choice(100, "0.1秒"), new Choice(250, "0.25秒"), new Choice(500, "0.5秒（初期値）"), new Choice(1000, "1秒"),
                new Choice(2000, "2秒（Reflux本家と同じ）"), new Choice(3000, "3秒"), new Choice(5000, "5秒"),
            });
            cbUnlock.Items.AddRange(new object[]
            {
                new Choice(0, "毎回（初期値・Reflux本家と同じ）"), new Choice(10, "10秒ごと"), new Choice(30, "30秒ごと"),
                new Choice(60, "60秒ごと"), new Choice(-1, "選曲画面に戻ったときだけ"),
            });
            cbTracker.Items.AddRange(new object[]
            {
                new Choice("always", "毎回書き直す（Reflux本家と同じ）"), new Choice("onChange", "変化があったときだけ"),
                new Choice("never", "書き出さない（初期値）"),
            });
            cbPriority.Items.AddRange(new object[]
            {
                new Choice("normal", "通常（初期値・Reflux本家と同じ）"), new Choice("belowNormal", "通常以下"), new Choice("idle", "低"),
            });
            cbSession.Items.AddRange(new object[]
            {
                new Choice("perStart", "Reflux の起動ごと（Reflux本家と同じ）"), new Choice("daily", "日ごと"),
                new Choice("monthly", "月ごと（初期値）"), new Choice("single", "1つのファイル"), new Choice("none", "出力しない"),
            });

            var grid = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Top };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            void Row(string name, ComboBox cb, string note)
            {
                grid.Controls.Add(new Label { Text = name, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 6, 12, 6) });
                grid.Controls.Add(cb);
                grid.Controls.Add(new Label { Text = note, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText, Padding = new Padding(12, 6, 0, 6) });
            }
            Row("監視間隔（選曲画面）", cbPoll, "選曲画面などでゲームの状態を見る間隔。解禁データの確認もこの間隔で動く");
            Row("監視間隔（プレー中）", cbPlayPoll, "プレー中の間隔。リザルト画面になったことに気づくまでの遅れ（リザルトの前に2〜3秒の読み込み画面があるので、2秒でも撮り逃さない）");
            Row("監視間隔（リザルト画面）", cbResultPoll, "リザルト画面での間隔。読むのは状態の目印の数バイトだけ。短くすると、画面を抜けたことに早く気づく（スクリーンショットの連写を早く止める）");
            Row("解禁データの確認", cbUnlock, "選曲画面で解禁状態（約 60KB）を読み直す頻度。新しく解禁された譜面の反映がこの間隔だけ遅れる");
            Row("tracker.tsv の書き出し", cbTracker, "選曲画面で tracker.tsv（約 480KB）を書き直す頻度。「変化があったとき」はプレー後・解禁時・アタッチ時だけ書く");
            Row("Reflux の優先度", cbPriority, "CPU を INFINITAS と取り合ったときに、ゲームを優先させる");
            Row("セッションTSVの単位", cbSession, "sessions フォルダのプレー記録（Session_*.tsv）の分け方。プレー履歴タブは plays.jsonl から取るので、これには左右されない");

            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 12, 0, 0) };
            buttons.Controls.AddRange(new Control[] { btnLoad, btnSave, btnDefaults });
            var note = new Label
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 12, 0, 0),
                Text = "設定はゲームPCの Reflux の実行フォルダにある coresettings.json に保存され、保存した時点で反映されます（再起動は不要）。\n" +
                       "config.ini は Reflux本家の形式のままで、ここでは変わりません。",
            };

            Controls.Add(lblResult);
            lblResult.Dock = DockStyle.Top;
            Controls.Add(note);
            Controls.Add(buttons);
            Controls.Add(grid);

            btnLoad.Click += async (_, _) => await LoadFromCore();
            btnSave.Click += async (_, _) => await Save();
            btnDefaults.Click += (_, _) =>
            {
                if (defaults == null) { Show("先に Reflux API Server から読み込んでください", true); return; }
                SetValues(defaults);
                Show("初期値にしました。「保存して Reflux API Server に反映」で反映されます", false);
            };
        }

        void Show(string text, bool error)
        {
            lblResult.Text = text;
            lblResult.ForeColor = error ? Color.Firebrick : SystemColors.ControlText;
        }

        static void Select(ComboBox cb, object value, Func<object, string> textForUnknown)
        {
            var item = cb.Items.Cast<Choice>().FirstOrDefault(c => Equals(c.Value, value));
            if (item == null)
            {
                item = new Choice(value, textForUnknown(value));
                cb.Items.Add(item);
            }
            cb.SelectedItem = item;
        }

        void SetValues(CoreSettingsValues v)
        {
            Select(cbPoll, v.PollIntervalMs, x => $"{(int)x / 1000.0}秒");
            cbPlayPoll.Enabled = v.PlayPollIntervalMs.HasValue; /* Older cores don't have it */
            if (v.PlayPollIntervalMs.HasValue) { Select(cbPlayPoll, v.PlayPollIntervalMs.Value, x => $"{(int)x / 1000.0}秒"); }
            else { cbPlayPoll.SelectedItem = null; }
            cbResultPoll.Enabled = v.ResultPollIntervalMs.HasValue;
            if (v.ResultPollIntervalMs.HasValue) { Select(cbResultPoll, v.ResultPollIntervalMs.Value, x => $"{(int)x / 1000.0}秒"); }
            else { cbResultPoll.SelectedItem = null; }
            Select(cbUnlock, v.UnlockCheckSeconds, x => $"{x}秒ごと");
            Select(cbTracker, v.TrackerTsv, x => x.ToString());
            Select(cbPriority, v.ProcessPriority, x => x.ToString());
            Select(cbSession, v.SessionFile ?? "perStart", x => x.ToString()); /* Older cores don't have it */
        }

        /// <summary>Load the current settings when the tab is shown and the core is connected</summary>
        public async Task LoadFromCore()
        {
            var client = getClient();
            if (client == null) { Show("Reflux API Server に接続していません", true); return; }
            try
            {
                var res = await client.GetSettingsAsync();
                defaults = res.Defaults;
                SetValues(res.Values);
                Show($"Reflux API Server から読み込みました（{DateTime.Now:HH:mm:ss}）", false);
            }
            catch (Exception e)
            {
                Show($"読み込めませんでした: {e.Message}（Reflux API Server が古い版だと、この機能はありません）", true);
            }
        }

        async Task Save()
        {
            var client = getClient();
            if (client == null) { Show("Reflux API Server に接続していません", true); return; }
            if (cbPoll.SelectedItem == null) { Show("先に Reflux API Server から読み込んでください", true); return; }
            var v = new CoreSettingsValues
            {
                PollIntervalMs = (int)((Choice)cbPoll.SelectedItem).Value,
                PlayPollIntervalMs = cbPlayPoll.Enabled && cbPlayPoll.SelectedItem != null ? (int)((Choice)cbPlayPoll.SelectedItem).Value : null,
                ResultPollIntervalMs = cbResultPoll.Enabled && cbResultPoll.SelectedItem != null ? (int)((Choice)cbResultPoll.SelectedItem).Value : null,
                UnlockCheckSeconds = (int)((Choice)cbUnlock.SelectedItem).Value,
                TrackerTsv = (string)((Choice)cbTracker.SelectedItem).Value,
                ProcessPriority = (string)((Choice)cbPriority.SelectedItem).Value,
                SessionFile = (string)((Choice)cbSession.SelectedItem).Value,
            };
            try
            {
                var res = await client.PutSettingsAsync(v);
                SetValues(res.Values);
                Show($"保存して Reflux API Server に反映しました（{DateTime.Now:HH:mm:ss}）", false);
            }
            catch (Exception e)
            {
                Show($"保存できませんでした: {e.Message}", true);
            }
        }
    }
}
