using static BeatLedger.PbUpdates;

namespace BeatLedger
{
    /// <summary>
    /// Personal best updates picked from the play table: plays that raised the clear lamp, raised the EX score or lowered the miss count.
    /// Each play is compared with, in this order: the game's best just before the play recorded by the core (prev_*), the player's
    /// baseline (score_baseline, an older copy of the scores) for plays after it, the earlier plays of the same chart. A play with none
    /// of them is the chart's first record. A year / month tree on the left, the updates of the selected period on the right grouped
    /// by day, with the changed values colored.
    /// </summary>
    public sealed class PbHistoryView : UserControl
    {
        record Column(string Header, int Width, HorizontalAlignment Align, Func<PbUpdate, string> Text, Func<PbUpdate, IComparable> Key,
            Func<PbUpdate, Color?> Back = null, Func<PbUpdate, bool> Dim = null)
        {
            /// <summary>The text in the Excel sheet when it differs from the list's (日時: the list groups the rows by day)</summary>
            public Func<PbUpdate, string> SheetText { get; init; }
        }

        static string N(int? v) => v?.ToString() ?? "";

        /// <summary>Background of a raised lamp, by the new lamp</summary>
        static readonly Dictionary<string, Color> LampColors = new()
        {
            ["F"] = Color.FromArgb(0xE0, 0xE0, 0xE0),
            ["DAN"] = Color.FromArgb(0xF2, 0xD9, 0xC4),
            ["AC"] = Color.FromArgb(0xE4, 0xD7, 0xFA),
            ["EC"] = Color.FromArgb(0xCD, 0xF0, 0xC0),
            ["NC"] = Color.FromArgb(0xC9, 0xDF, 0xFF),
            ["HC"] = Color.FromArgb(0xFF, 0xC4, 0xC4),
            ["EX"] = Color.FromArgb(0xFF, 0xEE, 0x99),
            ["FC"] = Color.FromArgb(0xB8, 0xF0, 0xF0),
            ["PFC"] = Color.FromArgb(0xB8, 0xF0, 0xF0),
        };
        static readonly Color ExColor = Color.FromArgb(0xFF, 0xDB, 0xA8);
        static readonly Color MissColor = Color.FromArgb(0xF7, 0xD0, 0xE6);
        static readonly Color GradeColor = Color.FromArgb(0xC8, 0xE6, 0xC9);

        const string CommentHeader = "コメント";

        static readonly Column[] Columns =
        {
            /* The day is the group's heading: the time only (the Excel sheet has no groups: the date too) */
            new("日時", 60, HorizontalAlignment.Left, u => u.Local.ToString("HH:mm"), u => u.Local) { SheetText = u => u.Local.ToString("yyyy/MM/dd HH:mm") },
            new("画像", 40, HorizontalAlignment.Center, u => ScreenshotStore.Has(u.Play) ? "○" : "", u => ScreenshotStore.Has(u.Play)),
            new("曲名", 230, HorizontalAlignment.Left, u => u.Play.Title, u => u.Play.Title),
            new("アーティスト", 120, HorizontalAlignment.Left, u => u.Play.Chart?.Artist ?? "", u => u.Play.Chart?.Artist ?? ""),
            new("BPM", 70, HorizontalAlignment.Right, u => u.Play.Chart?.Bpm ?? "", u => u.Play.Chart?.BpmMax ?? -1),
            new("登場作品", 120, HorizontalAlignment.Left, u => u.Play.Chart?.SeriesName ?? "", u => u.Play.Chart?.SeriesNo ?? -1),
            new("譜面", 50, HorizontalAlignment.Left, u => u.Play.DifficultyLabel, u => u.Play.DifficultyLabel),
            new("DB部門", 60, HorizontalAlignment.Left, u => u.Play.DbCategory == null ? "" : DoubleBattle.Name(u.Play.DbCategory),
                u => u.Play.DbCategory == null ? -1 : Array.FindIndex(DoubleBattle.Categories, c => c.code == u.Play.DbCategory)),
            new("Lv", 35, HorizontalAlignment.Right, u => u.Play.Level?.ToString() ?? "", u => u.Play.Level ?? -1),
            new("クリアランプ", 230, HorizontalAlignment.Left, LampText, u => LampRank(u.NewLamp),
                u => u.Lamp && LampColors.TryGetValue(u.NewLamp ?? "", out var c) ? c : null, LampHasBest),
            new(ColumnLayout.DjShort, 120, HorizontalAlignment.Left, GradeText, u => Array.IndexOf(GradeOrder, u.NewGrade ?? u.Play.Grade),
                u => u.Grade ? GradeColor : null, GradeHasBest),
            new("EXスコア", 160, HorizontalAlignment.Right, ExText, u => u.Play.ExScore ?? -1, u => u.Ex ? ExColor : null, ExHasBest),
            new("ミス", 130, HorizontalAlignment.Right, MissText, u => u.Play.MissCount ?? int.MaxValue, u => u.Miss ? MissColor : null, MissHasBest),
            new("更新内容", 150, HorizontalAlignment.Left, Kinds, Kinds),
            new("比較元", 55, HorizontalAlignment.Left, u => u.Basis, u => u.Basis),
            /* The player's comment on the play (PlayComments), on one line */
            new(CommentHeader, 180, HorizontalAlignment.Left, u => u.Play.CommentLine, u => u.Play.CommentLine),
            new("オプション", 230, HorizontalAlignment.Left, u => u.Play.Options, u => u.Play.Options),
            /* The play's details, as in プレー履歴 */
            new("PG", 45, HorizontalAlignment.Right, u => N(u.Play.PGreat), u => u.Play.PGreat ?? -1),
            new("GR", 45, HorizontalAlignment.Right, u => N(u.Play.Great), u => u.Play.Great ?? -1),
            new("GD", 40, HorizontalAlignment.Right, u => N(u.Play.Good), u => u.Play.Good ?? -1),
            new("BD", 40, HorizontalAlignment.Right, u => N(u.Play.Bad), u => u.Play.Bad ?? -1),
            new("PR", 40, HorizontalAlignment.Right, u => N(u.Play.Poor), u => u.Play.Poor ?? -1),
            new("CB", 40, HorizontalAlignment.Right, u => N(u.Play.ComboBreak), u => u.Play.ComboBreak ?? -1),
            new("FAST", 45, HorizontalAlignment.Right, u => N(u.Play.Fast), u => u.Play.Fast ?? -1),
            new("SLOW", 45, HorizontalAlignment.Right, u => N(u.Play.Slow), u => u.Play.Slow ?? -1),
            new("ゲージ", 50, HorizontalAlignment.Right, u => u.Play.GaugePercent.HasValue ? u.Play.GaugePercent + "%" : "", u => u.Play.GaugePercent ?? -1),
            new("途中終了", 60, HorizontalAlignment.Left, u => PlayEnd.Label(u.Play), u => PlayEnd.Label(u.Play)),
            new("終了位置", 120, HorizontalAlignment.Left, u => u.Play.EndText,
                u => u.Play.EndNote is int n && u.Play.Notes is int all ? all - n : int.MinValue),
            new("ノーツ", 50, HorizontalAlignment.Right, u => N(u.Play.Notes), u => u.Play.Notes ?? -1),
            new("アシスト除外", 130, HorizontalAlignment.Left, u => u.Play.Assisted?.Label ?? "", u => u.Play.Assisted?.Removed ?? -1),
            new("正味ノーツ", 70, HorizontalAlignment.Right, u => u.Play.Assisted is { } a ? (a.Estimated ? "≈" : "") + a.Net : "", u => u.Play.Assisted?.Net ?? -1),
            new("プレイヤー", 130, HorizontalAlignment.Left, u => Names.FormatInfinitasId(u.Play.InfinitasId), u => u.Play.InfinitasId ?? ""),
            /* Not play data */
            new("クリアレート", 80, HorizontalAlignment.Right, u => u.Play.Chart?.ClearRate is double r ? r.ToString("F2") + "%" : "", u => u.Play.Chart?.ClearRate ?? -1),
            new("追加日", 80, HorizontalAlignment.Left, u => Names.AddedDate(u.Play.Chart?.AddedVersion), u => u.Play.Chart?.AddedVersion ?? ""),
        };

        readonly TreeView tree = new() { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true };
        readonly ListView list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        readonly ComboBox player = DropDownFit.Attach(new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 });
        readonly ComboBox side = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
        readonly TextBox search = new() { Width = 200, PlaceholderText = "曲名で絞り込み" };
        readonly CheckBox chkLamp = new() { Text = "クリアランプ", AutoSize = true, Checked = true, Padding = new Padding(6, 4, 0, 0) };
        readonly CheckBox chkGrade = new() { Text = "DJレベル", AutoSize = true, Checked = true, BackColor = GradeColor, Padding = new Padding(6, 4, 4, 0) };
        readonly CheckBox chkEx = new() { Text = "EXスコア", AutoSize = true, Checked = true, BackColor = ExColor, Padding = new Padding(6, 4, 4, 0) };
        readonly CheckBox chkMiss = new() { Text = "ミスカウント", AutoSize = true, Checked = true, BackColor = MissColor, Padding = new Padding(6, 4, 4, 0) };
        readonly CheckBox chkFirst = new() { Text = "初記録も含める", AutoSize = true, Checked = false, Padding = new Padding(12, 4, 0, 0) };
        readonly CheckBox chkDanAssist = new() { Text = "ASSIST → 段位Gクリアも更新", AutoSize = true, Padding = new Padding(12, 4, 0, 0) };
        readonly Label summary = new() { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
        readonly Button btnBaseline = new() { Text = "基準を取り込む...", AutoSize = true, Margin = new Padding(16, 2, 3, 2) };
        readonly Label baselineInfo = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(2, 7, 0, 0) };
        readonly ClientSettings settings;
        readonly Font boldFont;
        ScoreDatabase db;
        /// <summary>Every update of the selected player, before the side / title / kind filters</summary>
        List<PbUpdate> updates = new();
        /* The sort column by header (日時 is required, so always there) */
        string sortHeader = "日時";
        /* The columns shown, as chosen in the 表示設定 window */
        Column[] columns;

        static readonly ColumnSet<Column> PbSet = new("pb", "自己ベスト更新", c => c.Header)
        {
            Required = new HashSet<string> { "日時", "曲名", "譜面", "Lv", "クリアランプ", ColumnLayout.DjShort, "EXスコア" },
            Off = new HashSet<string>
            {
                "アーティスト", "BPM", "登場作品", "比較元", "プレイヤー", "PG", "GR", "GD", "BD", "PR", "CB", "FAST", "SLOW", "ゲージ", "途中終了", "終了位置",
                "ノーツ", "アシスト除外", "正味ノーツ", "クリアレート", "追加日",
            },
            Columns = () => Columns,
        };

        Column SortColumn => columns.FirstOrDefault(c => c.Header == sortHeader) ?? columns.First(c => c.Header == "日時");

        void SetColumns()
        {
            columns = PbSet.Shown(Columns);
            list.BeginUpdate();
            list.Items.Clear();
            list.Columns.Clear();
            foreach (var c in columns) { ColumnLayout.AddColumn(list, c.Header, c.Width, c.Align); }
            list.EndUpdate();
        }

        void OpenDisplaySettings() =>
            ColumnLayout.Open(FindForm(), "自己ベスト更新", new[] { PbSet }, 0,
                new DisplayOption("自己ベストを併記",
                    "・更新しなかった欄に、比べた自己ベストを灰色で並べます\n" +
                    "・例: 2244（ベスト 2489）\n" +
                    "・更新した欄は今までどおり「前 → 後」です",
                    settings.PbShowBest, on => settings.PbShowBest = on),
                ColumnLayout.ClearMarkOption);

        void LayoutChanged()
        {
            PbUpdates.ShowBest = settings.PbShowBest;
            SetColumns();
            FillList();
        }
        bool sortDescending = true;

        public PbHistoryView(ClientSettings settings)
        {
            Dock = DockStyle.Fill;
            this.settings = settings;
            chkDanAssist.Checked = settings.PbDanAboveAssist;
            PbUpdates.ShowBest = settings.PbShowBest;
            PbUpdates.DanAboveAssist = settings.PbDanAboveAssist;
            boldFont = new Font(list.Font, FontStyle.Bold);
            SetColumns();
            list.ColumnClick += (_, e) =>
            {
                var header = columns[e.Column].Header;
                sortDescending = sortHeader == header ? !sortDescending : header == "日時";
                sortHeader = header;
                list.ListViewItemSorter = new Comparer(SortColumn, sortDescending);
            };
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(list, true);
            var miDelete = new ToolStripMenuItem("リザルト画像を削除...", null, (_, _) => DeleteScreenshot());
            var miKeep = new ToolStripMenuItem("保留中のリザルト画像を残す", null, (_, _) => KeepPendingScreenshots());
            var miComment = new ToolStripMenuItem("コメントを編集...", null, (_, _) => EditComment()) { ShortcutKeyDisplayString = "F2" };
            ColumnLayout.AttachHeaderDrag(list, () => PbSet, i => columns != null && i < columns.Length ? columns[i].Header : null);
            TableCopy.Attach(list,
                new ToolStripMenuItem("リザルト画像を開く", null, (_, _) => OpenScreenshot()) { ShortcutKeyDisplayString = "Enter" },
                miKeep,
                miDelete,
                miComment,
                new ToolStripMenuItem("この譜面のプレー履歴", null, (_, _) => OpenChartHistory()));
            Plugins.PluginHost.AddRowMenu(list.ContextMenuStrip, Plugins.PluginHost.PlayMenuItems, () => Selected?.Play, FindForm);
            ColumnLayout.AddMenu(list, OpenDisplaySettings);
            ColumnLayout.Changed += LayoutChanged;
            Disposed += (_, _) => ColumnLayout.Changed -= LayoutChanged;
            list.ContextMenuStrip.Opening += (_, _) =>
            {
                miDelete.Enabled = list.SelectedItems.Cast<ListViewItem>().Any(i => i.Tag is PbUpdate u && ScreenshotStore.Has(u.Play));
                miKeep.Enabled = ScreenshotStore.AvailableKnown && list.SelectedItems.Cast<ListViewItem>().Any(i => i.Tag is PbUpdate u && !ScreenshotStore.Has(u.Play));
                miComment.Enabled = Selected != null;
            };
            list.DoubleClick += (_, _) => OpenScreenshot();
            list.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter) { OpenScreenshot(); e.Handled = true; }
                else if (e.KeyCode == Keys.F2) { EditComment(); e.Handled = true; }
            };

            side.Items.AddRange(new object[] { "すべて", "SP", "DP", "DB" });
            side.SelectedIndex = 0;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
            void Add(string label, Control c)
            {
                top.Controls.Add(new Label { Text = label, AutoSize = true, Padding = new Padding(6, 6, 0, 0) });
                top.Controls.Add(c);
            }
            Add("プレイヤー:", player);
            Add("種別:", side);
            Add("", search);
            Add("　更新:", chkLamp);
            top.Controls.Add(chkGrade);
            top.Controls.Add(chkEx);
            top.Controls.Add(chkMiss);
            top.Controls.Add(chkFirst);
            top.Controls.Add(chkDanAssist);
            new ToolTip().SetToolTip(chkDanAssist,
                "段位Gクリア（段位ゲージで完走。ゲームのランプは NO PLAY のまま）の扱い。\n" +
                "ON: ASSIST CLEAR と EASY CLEAR の間に置き、ASSIST CLEAR からの段位Gクリアも更新として出します。\n" +
                "OFF: FAILED と ASSIST CLEAR の間に置き、FAILED からの段位Gクリアだけを更新として出します。");
            chkDanAssist.CheckedChanged += (_, _) =>
            {
                settings.PbDanAboveAssist = chkDanAssist.Checked;
                PbUpdates.DanAboveAssist = chkDanAssist.Checked;
                try { settings.Save(); } catch { /* the choice still applies until the client is closed */ }
                Reload();
            };
            top.Controls.Add(ColumnLayout.Button(OpenDisplaySettings, new Padding(12, 2, 3, 2)));
            top.Controls.Add(btnBaseline);
            top.Controls.Add(baselineInfo);
            btnBaseline.Click += (_, _) => ImportBaseline();
            player.SelectedIndexChanged += (_, _) => { if (!filling) { Reload(); } };
            side.SelectedIndexChanged += (_, _) => Refill();
            search.TextChanged += (_, _) => Refill();
            foreach (var chk in new[] { chkLamp, chkGrade, chkEx, chkMiss, chkFirst }) { chk.CheckedChanged += (_, _) => Refill(); }
            tree.AfterSelect += (_, _) => FillList();

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(list);
            Controls.Add(split);
            Controls.Add(summary);
            Controls.Add(top);
            HandleCreated += (_, _) => split.SplitterDistance = 170;
        }

        /// <summary>Refresh the player list and the updates (called after a sync)</summary>
        public async Task ReloadAsync(ScoreDatabase database)
        {
            db = database;
            var ids = await db.ReadAsync(db.GetPlayers);
            filling = true;
            try { PlayerItem.Fill(player, ids); }
            finally { filling = false; }
            await LoadAsync();
        }

        bool filling;
        int loadGeneration;

        void Reload() => _ = LoadAsync();

        /// <summary>The player's plays and their updates, read and computed on the thread pool</summary>
        async Task LoadAsync()
        {
            if (db == null || player.SelectedItem == null) { return; }
            int generation = ++loadGeneration;
            var id = ((PlayerItem)player.SelectedItem).Id;
            var me = CurrentPlayer.InfinitasId;
            List<PbUpdate> computed;
            string info;
            try
            {
                (computed, info) = await db.ReadAsync(() =>
                {
                    var baselines = db.GetBaselines();
                    var found = Compute(db.GetPlays(id, null, null, null, null, null), baselines);
                    AttachCharts(found);
                    var ids = db.GetPlayers();
                    var basePlayer = id ?? me ?? (ids.Count == 1 ? ids[0] : null);
                    return (found, basePlayer != null && baselines.takenAt.TryGetValue(basePlayer, out var at)
                        ? $"基準: {at.ToLocalTime():yyyy/MM/dd HH:mm} 時点のスコア"
                        : "基準なし（記録より前の自己ベストは不明）");
                });
            }
            catch (Exception e)
            {
                if (generation == loadGeneration) { summary.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != loadGeneration || IsDisposed) { return; }
            updates = computed;
            baselineInfo.Text = info;
            Refill();
        }

        /// <summary>The updates after the side / title / kind filters</summary>
        List<PbUpdate> Filtered()
        {
            var s = side.SelectedIndex == 0 ? null : (string)side.SelectedItem;
            var text = search.Text.Trim();
            return updates.Where(u =>
                    (chkFirst.Checked || !u.First)
                    && ((chkLamp.Checked && u.Lamp) || (chkGrade.Checked && u.Grade) || (chkEx.Checked && u.Ex) || (chkMiss.Checked && u.Miss))
                    && (s == null || (s == "DB" ? u.Play.Battle : !u.Play.Battle && u.Play.Difficulty.StartsWith(s)))
                    && (text.Length == 0 || u.Play.Title.Contains(text, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        /// <summary>Rebuild the year / month tree with the counts, keeping the selected node</summary>
        void Refill()
        {
            var rows = Filtered();
            var keep = tree.SelectedNode?.Name ?? "";
            tree.BeginUpdate();
            tree.Nodes.Clear();
            var all = tree.Nodes.Add("", $"すべて（{rows.Count}）");
            foreach (var y in rows.GroupBy(u => u.Local.Year).OrderByDescending(g => g.Key))
            {
                var yn = all.Nodes.Add(y.Key.ToString(), $"{y.Key}年（{y.Count()}）");
                foreach (var m in y.GroupBy(u => u.Local.Month).OrderByDescending(g => g.Key))
                {
                    yn.Nodes.Add($"{y.Key}-{m.Key:D2}", $"{m.Key}月（{m.Count()}）");
                }
            }
            all.Expand();
            if (all.Nodes.Count > 0) { all.Nodes[0].Expand(); }
            var found = keep.Length == 0 ? null : tree.Nodes.Find(keep, true).FirstOrDefault();
            if (found != null) { found.EnsureVisible(); }
            tree.EndUpdate();
            /* Setting the node raises AfterSelect, which fills the list; fill it here when the selection did not change */
            var target = found ?? all;
            if (tree.SelectedNode == target) { FillList(); } else { tree.SelectedNode = target; }
        }

        void FillList()
        {
            var key = tree.SelectedNode?.Name ?? "";
            var rows = Filtered().Where(u => key.Length == 0
                || (key.Length == 4 ? u.Local.Year.ToString() == key : u.Local.ToString("yyyy-MM") == key)).ToList();
            list.BeginUpdate();
            list.Items.Clear();
            list.Groups.Clear();
            var groups = new Dictionary<DateTime, ListViewGroup>();
            foreach (var day in rows.GroupBy(u => u.Local.Date).OrderByDescending(g => g.Key))
            {
                var parts = new List<string>();
                int lamps = day.Count(u => u.Lamp), grades = day.Count(u => u.Grade), exs = day.Count(u => u.Ex), misses = day.Count(u => u.Miss);
                if (lamps > 0) { parts.Add($"ランプ {lamps}"); }
                if (grades > 0) { parts.Add($"DJレベル {grades}"); }
                if (exs > 0) { parts.Add($"スコア {exs}"); }
                if (misses > 0) { parts.Add($"ミス {misses}"); }
                var g = new ListViewGroup($"{day.Key:yyyy/MM/dd（ddd）}　{day.Count()} 譜面　{string.Join(" / ", parts)}");
                list.Groups.Add(g);
                groups[day.Key] = g;
            }
            list.Items.AddRange(rows.Select(u =>
            {
                var item = new ListViewItem(columns[0].Text(u) ?? "") { Tag = u, UseItemStyleForSubItems = false, Group = groups[u.Local.Date] };
                for (int i = 0; i < columns.Length; i++)
                {
                    var c = columns[i];
                    var sub = i == 0 ? item.SubItems[0] : item.SubItems.Add(c.Text(u) ?? "");
                    ChartColors.Paint(item, sub, c.Header, u.Play.DifficultyLabel, lamps: false);
                    /* The best beside a value the play didn't update: gray, so the updated (colored) cells stand out */
                    if (c.Dim?.Invoke(u) == true) { sub.ForeColor = SystemColors.GrayText; }
                    if (c.Back?.Invoke(u) is Color back)
                    {
                        sub.BackColor = back;
                        sub.Font = boldFont;
                    }
                }
                return item;
            }).ToArray());
            list.ListViewItemSorter = new Comparer(SortColumn, sortDescending);
            list.EndUpdate();
            summary.Text = $"{rows.Count} 件（{rows.Select(u => (u.Play.SongId, u.Play.Difficulty)).Distinct().Count()} 譜面・{groups.Count} 日）"
                + $"　ランプ {rows.Count(u => u.Lamp)}・DJレベル {rows.Count(u => u.Grade)}・スコア {rows.Count(u => u.Ex)}・ミス {rows.Count(u => u.Miss)}"
                + "　比較元: ゲーム＝プレー直前のゲームの自己ベスト／基準＝取り込んだ基準のスコア／履歴＝それまでのプレー";
        }

        /// <summary>Every update of every player, newest first, for Excel: the columns shown (all: every column)</summary>
        public ExcelSheet ExportSheet(string name, bool all = false)
        {
            var rows = db == null ? new List<PbUpdate>()
                : Compute(db.GetPlays(null, null, null, null, null, null), db.GetBaselines()).OrderByDescending(u => u.Play.Time).ToList();
            if (db != null) { AttachCharts(rows); }
            var cols = all ? PbSet.All(Columns) : columns;
            return new ExcelSheet(name, cols.Select(c => c.Header), cols.Select(c => c.Align == HorizontalAlignment.Right),
                rows.Select(u => cols.Select(c => (c.SheetText ?? c.Text)(u) ?? "").ToArray()));
        }

        /// <summary>The song information of the extra columns (アーティスト, BPM, ...), on the reading thread</summary>
        void AttachCharts(List<PbUpdate> rows)
        {
            db.AttachCharts(rows.Select(u => u.Play));
        }

        /// <summary>The player a baseline is for: the selected one, else the current player, else the only player of the history</summary>
        string BaselinePlayer()
        {
            if ((player.SelectedItem as PlayerItem)?.Id is string id) { return id; }
            if (CurrentPlayer.InfinitasId != null) { return CurrentPlayer.InfinitasId; }
            var ids = db?.GetPlayers() ?? new List<string>();
            return ids.Count == 1 ? ids[0] : null;
        }

        /// <summary>Take the scores of an older copy of the database (beat-ledger.db, or reflux-client.db of the former Score Manager) as the player's baseline</summary>
        void ImportBaseline()
        {
            if (db == null) { return; }
            var id = BaselinePlayer();
            if (id == null)
            {
                MessageBox.Show(FindForm(), "基準を持たせるプレイヤーを「プレイヤー」で選んでください。", "基準の取り込み", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var dialog = new OpenFileDialog
            {
                Title = "基準にする DB（beat-ledger.db・旧 Score Manager の reflux-client.db の以前のコピー）を選ぶ",
                Filter = "Beat Ledger（旧 Score Manager）の DB (*.db)|*.db|すべてのファイル (*.*)|*.*",
            };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) { return; }
            try
            {
                if (ScoreDatabase.ReadBaselineFile(dialog.FileName) is not var (rows, takenAt))
                {
                    MessageBox.Show(FindForm(), "この DB にはスコアがありません。", "基準の取り込み", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var played = rows.Count(r => !(r.lamp == "NP" && r.ex == 0));
                var msg = $"{takenAt.ToLocalTime():yyyy/MM/dd HH:mm} 時点のスコア（{rows.Count} 譜面、うちプレー済み {played}）を、" +
                    $"{Names.FormatInfinitasId(id)} の基準にします。\n\n" +
                    "この時刻より後のプレーは、Reflux API Server が記録した直前の自己ベストが無ければ、この基準と比べます。" +
                    "DB のスコアがこのプレイヤーのものか確かめてから進めてください（今ある基準は置き換わります）。";
                if (MessageBox.Show(FindForm(), msg, "基準の取り込み", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) { return; }
                db.SaveBaseline(id, rows, takenAt);
                Reload();
            }
            catch (Exception e)
            {
                MessageBox.Show(FindForm(), $"読み込めませんでした: {e.Message}", "基準の取り込み", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// The selected player's updates as a static HTML site with the score list, the statistics and the AC comparison (HtmlExport).
        /// Started by the main window's menu; progress goes to the status. withDb runs the export while no sync writes the database.
        /// Works whether or not this tab was built yet (the player is the one chosen here, else the current player, else the one who
        /// played last). The index.html written, null when not exported
        /// </summary>
        public async Task<string> ExportHtml(ScoreDatabase db, Action<string> progress, Func<Func<Task<HtmlExport.Result>>, Task<HtmlExport.Result>> withDb)
        {
            var id = (player.SelectedItem as PlayerItem)?.Id ?? CurrentPlayer.InfinitasId
                ?? db.GetPlays(null, null, null, null, null, null).FirstOrDefault()?.InfinitasId;
            if (id == null)
            {
                MessageBox.Show(FindForm(), "プレー履歴が無いため、書き出すプレイヤーが分かりません。", "HTMLエクスポート", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }
            using var dialog = new HtmlExportDialog(db, id, settings);
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) { return null; }
            settings.PbHtmlExportDir = dialog.Folder;
            settings.HtmlExportSides = dialog.Parts;
            settings.HtmlExportPlays = dialog.Plays;
            settings.HtmlExportPlayImages = dialog.PlayImages;
            settings.HtmlImageWidth = dialog.ImageFormat.Width;
            settings.HtmlImageQuality = dialog.ImageFormat.Quality;
            settings.HtmlAnalytics = dialog.Analytics;
            try { settings.Save(); } catch { /* only the default of the next export */ }
            try
            {
                progress("同期の書き込みが終わるのを待っています...");
                var r = await withDb(() => HtmlExport.RunAsync(db, id, settings, dialog.Folder, dialog.Parts, dialog.Refresh, progress, dialog.AnalyticsCode));
                if (this.db != null) { FillList(); }
                var msg = CommandLine.Describe(r, id) + "\n\nブラウザで開きますか？";
                if (MessageBox.Show(FindForm(), msg, "HTMLエクスポート", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(r.IndexPath) { UseShellExecute = true });
                }
                return r.IndexPath;
            }
            catch (Exception e)
            {
                MessageBox.Show(FindForm(), $"書き出せませんでした: {e.Message}", "HTMLエクスポート", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null;
            }
        }

        PbUpdate Selected => list.SelectedItems.Count == 0 ? null : list.SelectedItems[0].Tag as PbUpdate;

        void OpenScreenshot()
        {
            if (Selected is not PbUpdate u) { return; }
            using var dialog = new ScreenshotDialog(u.Play);
            dialog.ShowDialog(FindForm());
            if (dialog.Deleted) { RefreshScreenshots(); }
            else
            {
                if (dialog.CommentChanged) { ShowComment(list.SelectedItems[0]); }
                list.Refresh();
            }
        }

        void EditComment()
        {
            if (Selected is not PbUpdate u) { return; }
            if (PlayComments.Edit(FindForm(), u.Play)) { ShowComment(list.SelectedItems[0]); }
        }

        /// <summary>Redraw the comment cell of a row in place</summary>
        void ShowComment(ListViewItem item)
        {
            int i = Array.FindIndex(columns, c => c.Header == CommentHeader);
            if (i >= 0 && item.Tag is PbUpdate u) { item.SubItems[i].Text = u.Play.CommentLine; }
        }

        void KeepPendingScreenshots()
        {
            var plays = list.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).OfType<PbUpdate>().Select(u => u.Play).ToList();
            if (ScreenshotStore.KeepPending(FindForm(), plays)) { RefreshScreenshots(); }
        }

        void DeleteScreenshot()
        {
            var plays = list.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).OfType<PbUpdate>().Select(u => u.Play).ToList();
            if (ScreenshotStore.ConfirmDelete(FindForm(), plays)) { RefreshScreenshots(); }
        }

        void OpenChartHistory()
        {
            if (Selected is not PbUpdate u || db == null) { return; }
            using var dialog = new PlayHistoryDialog(db, u.Play.SongId, u.Play.Difficulty, u.Play.Title, u.Play.DbCategory);
            dialog.ShowDialog(FindForm());
        }

        /// <summary>Redraw the image column after the list of screenshots changed</summary>
        public void RefreshScreenshots()
        {
            if (db != null) { FillList(); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { boldFont.Dispose(); }
            base.Dispose(disposing);
        }

        sealed class Comparer : System.Collections.IComparer
        {
            readonly Column column;
            readonly bool descending;
            public Comparer(Column column, bool descending) { this.column = column; this.descending = descending; }
            public int Compare(object x, object y)
            {
                var a = (PbUpdate)((ListViewItem)x).Tag;
                var b = (PbUpdate)((ListViewItem)y).Tag;
                int c = Comparer<IComparable>.Default.Compare(column.Key(a), column.Key(b));
                if (c == 0) { c = a.Play.Time.CompareTo(b.Play.Time); }
                return descending ? -c : c;
            }
        }
    }
}
