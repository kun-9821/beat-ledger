namespace BeatLedger
{
    /// <summary>
    /// Statistics of one play side (SP / DP): sub tabs for overall (by chart type), by level, by series,
    /// and folder × chart type (folder chosen from the same folder tree as the score list).
    /// </summary>
    public class StatsView : UserControl
    {
        readonly string playSide;
        readonly StatsGrid overall = new(false);
        readonly StatsGrid byLevel = new(false);
        readonly StatsGrid bySeries = new(true);
        readonly StatsGrid byFolder = new(false);
        readonly TreeView tree = new() { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true };
        /* 帯グラフ: its own tree (a group shows its folders as rows, a folder its chart types) */
        readonly StatsBars bars = new() { Dock = DockStyle.Fill };
        readonly TreeView barsTree = new() { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true };
        readonly Label folderTitle = new() { Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.MiddleLeft };
        ScoreDatabase db;
        string[] chartTypes = Array.Empty<string>();
        bool firstLoad = true;
        List<ChartRow> allRows = new();
        List<RivalInfo> rivals = new();
        readonly ComboBox player = DropDownFit.Attach(new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 });
        int? SelectedRival => player.SelectedItem is RivalInfo rv ? rv.Index : (int?)null;
        /* As of a past day: the day (null = now) and the player whose history it is */
        readonly DateTimePicker asOfPicker = new() { Format = DateTimePickerFormat.Short, Width = 135 };
        readonly Button asOfNow = new() { Text = "現在", AutoSize = true };
        /// <summary>What 時点 does and what is counted now (orange while a past day is counted)</summary>
        readonly HelpMark asOfNote = new("", info: true);
        DateTime? asOfDay;
        string historyPlayer;
        ClientSettings settings;
        /* SP / DP: 段位Gクリア between ASSIST CLEAR and FAILED (ClientSettings.ShowDanClear, shared with 曲スコア一覧 and 狙い目) */
        readonly CheckBox chkDan = new() { Text = "段位Gクリア", AutoSize = true, Margin = new Padding(3, 5, 0, 0) };
        /// <summary>段位Gクリア counted now: on, my scores, not DOUBLE BATTLE</summary>
        bool DanShown => settings?.ShowDanClear == true && SelectedRival == null && !DoubleBattle.IsDb(playSide);

        /// <summary>On the reading thread: the rows of my 段位Gクリア get that clear mark (as of the day shown)</summary>
        void MarkDan(IEnumerable<ChartRow> rows, bool dan, string me, AsOf asOf)
        {
            if (dan && db.ScorePlayer(me) is string player) { db.MarkDanClearMarks(rows, player, asOf?.Utc); }
        }
        bool settingPicker;
        /// <summary>The past day shown, null for now (always now for a rival: there is no history of rivals)</summary>
        AsOf CurrentAsOf => asOfDay is DateTime d && SelectedRival == null && historyPlayer != null
            ? new AsOf(historyPlayer, d.AddDays(1).ToUniversalTime(), d) : null;
        /// <summary>"2026/11/04 終了時点" for the window / Excel, null for now</summary>
        public string AsOfLabel => CurrentAsOf is AsOf a ? $"{a.Day:yyyy/MM/dd} 終了時点" : null;
        public string PlayerLabel => player.SelectedItem?.ToString() ?? "";
        public bool IncludeLocked => chkIncludeLocked.Checked;

        /// <summary>The four tables of this side as shown, for Excel (sheet names start with prefix)</summary>
        public IEnumerable<ExcelSheet> ExportSheets(string prefix)
        {
            var at = AsOfLabel;
            foreach (var sheet in bars.ExportSheets(prefix + "帯グラフ", at)) { yield return sheet; }
            yield return overall.ExportSheet(prefix + "全体", at);
            yield return byLevel.ExportSheet(prefix + "Lv別", at);
            yield return bySeries.ExportSheet(prefix + "シリーズ別", at);
            yield return byFolder.ExportSheet(prefix + "フォルダ×譜面種別", at == null ? folderTitle.Text : $"{folderTitle.Text}（{at}）");
        }
        /// <summary>The charts counted (tree, titles, the shares' denominator): LOCKED / NOT DISPLAYED only when checked (as the score list's)</summary>
        const string UnlockedCondition = "clear_mark NOT IN ('LOCKED', 'NOT DISPLAYED')";
        readonly CheckBox chkIncludeLocked = new()
        {
            Text = "未解禁を含める",
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(4, 3, 0, 3),
        };

        public StatsView(string playSide)
        {
            this.playSide = playSide;

            var tabs = new TabControl { Dock = DockStyle.Fill };
            barsTree.AfterSelect += (_, _) => barsTask = ShowBarsAsync();
            bars.FolderClicked += f =>
            {
                if (f is not FolderInfo fi) { return; }
                var node = barsTree.Nodes.Find($"f{fi.FolderId}", true).FirstOrDefault();
                if (node == null) { return; }
                node.Parent?.Expand();
                barsTree.SelectedNode = node;
                barsTree.Focus();
            };
            var barsSplit = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            barsSplit.Panel1.Controls.Add(barsTree);
            barsSplit.Panel2.Controls.Add(bars);
            HandleCreated += (_, _) => barsSplit.SplitterDistance = 230;
            var barsPage = new TabPage("帯グラフ");
            barsPage.Controls.Add(barsSplit);
            tabs.TabPages.Add(barsPage);
            tabs.TabPages.Add(Page("全体（譜面種別）", overall));
            tabs.TabPages.Add(Page("Lv別", byLevel));
            tabs.TabPages.Add(Page("シリーズ別", bySeries));

            tree.AfterSelect += (_, _) => folderTask = ShowSelectedFolderAsync();
            var right = new Panel { Dock = DockStyle.Fill };
            byFolder.Dock = DockStyle.Fill;
            right.Controls.Add(byFolder);
            right.Controls.Add(folderTitle);
            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(right);
            HandleCreated += (_, _) => split.SplitterDistance = 230;
            var folderPage = new TabPage("フォルダ×譜面種別");
            folderPage.Controls.Add(split);
            tabs.TabPages.Add(folderPage);

            var note = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                ForeColor = SystemColors.GrayText,
                Padding = new Padding(4, 2, 4, 2),
                Text = "割合の「以上」は上位のマークを含む累計。数値のセルをダブルクリックすると対象の譜面一覧。表はドラッグで選択して Ctrl+C（見出し付きは Ctrl+Shift+C）で Excel に貼り付け可。\n" +
                       "DJ POINT = EXスコア ×（100 + クリアランプ補正 + DJ LEVEL補正）÷ 10000。クリアランプ補正: EASY 5 / CLEAR 10 / HARD 20 / EXHARD 25 / FULLCOMBO・PERFECT 30、DJ LEVEL補正: A 10 / AA 15 / AAA 20\n" +
                       "曲の DJ POINT は同じ曲の譜面のうち最高のもの。「曲ごとの最高譜面のみ」の Total がゲーム内の DJ POINT（SP/DP 別）に相当。",
            };

            /* Also the counts of the tree and of the titles (as 未解禁を含める of the score list) */
            chkIncludeLocked.CheckedChanged += async (_, _) => { await ReloadTreeAsync(); await RenderTablesAsync(); await ShowSelectedFolderAsync(); await ShowBarsAsync(); };

            /* One line: 表示 [i] 時点 [i] 未解禁を含める [i]; the explanations in the "i" marks */
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2), WrapContents = true };
            static Control Mark(HelpMark m) { m.Margin = new Padding(2, 7, 14, 0); return m; }
            top.Controls.Add(new Label { Text = "表示:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            top.Controls.Add(player);
            top.Controls.Add(Mark(new HelpMark("ライバルを選ぶと、ライバルの値で集計します。\nライバルには未解禁が無いので、分母は全譜面と同じです。", info: true)));
            player.Items.Add("自分");
            player.SelectedIndex = 0;
            player.SelectedIndexChanged += (_, _) => { if (db != null) { UpdateAsOfControls(); _ = LoadRowsAsync(); } };

            /* Arrow keys step the day one by one: count once the day has stayed for a moment */
            var asOfDelay = new System.Windows.Forms.Timer { Interval = 350 };
            asOfDelay.Tick += (_, _) =>
            {
                asOfDelay.Stop();
                asOfDay = asOfPicker.Value.Date >= DateTime.Today ? null : asOfPicker.Value.Date;
                UpdateAsOfControls();
                if (db != null) { _ = LoadRowsAsync(); }
            };
            asOfPicker.ValueChanged += (_, _) =>
            {
                if (settingPicker) { return; }
                asOfDelay.Stop();
                asOfDelay.Start();
            };
            asOfNow.Click += (_, _) =>
            {
                if (asOfDay == null) { return; }
                asOfDay = null;
                UpdateAsOfControls();
                if (db != null) { _ = LoadRowsAsync(); }
            };
            top.Controls.Add(new Label { Text = "時点:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            top.Controls.Add(asOfPicker);
            top.Controls.Add(asOfNow);
            top.Controls.Add(Mark(asOfNote));
            chkIncludeLocked.Dock = DockStyle.None;
            chkIncludeLocked.Margin = new Padding(3, 5, 0, 0);
            chkIncludeLocked.Padding = Padding.Empty;
            top.Controls.Add(chkIncludeLocked);
            top.Controls.Add(Mark(new HelpMark("外すと、未解禁（LOCKED・未購入）と選曲画面に出ない曲（NOT DISPLAYED）の譜面を、\n" +
                "左のツリーのフォルダの件数・表の上の譜面数と、割合の分母から除きます（曲スコア一覧の「未解禁を含める」と同じ）。", info: true)));
            if (!DoubleBattle.IsDb(playSide))
            {
                top.Controls.Add(chkDan);
                top.Controls.Add(Mark(new HelpMark("段位ゲージで完走した譜面（ゲームのランプは NO PLAY・FAILED のまま。プレー履歴から決めます）を、\n" +
                    "「段位Gクリア」として ASSIST CLEAR と FAILED の間に数えます（表の行・割合・帯グラフ・「クリアマーク別」のフォルダ）。\n" +
                    "自分の値だけで、過去の時点ではその日までのプレーで決めます。DJ POINT は今までどおりです。\n" +
                    "曲スコア一覧・狙い目の「段位Gクリア」と同じ設定です。", info: true)));
                chkDan.CheckedChanged += (_, _) => DanClearOption.Set(settings, chkDan.Checked);
                DanClearOption.Changed += on =>
                {
                    chkDan.Checked = on;
                    if (db != null) { _ = LoadRowsAsync(); }
                };
            }

            Controls.Add(tabs);
            Controls.Add(top);
            Controls.Add(note);
        }

        /// <summary>The options of 帯グラフ are saved to client.json</summary>
        public void UseSettings(ClientSettings value)
        {
            settings = value;
            chkDan.Checked = value.ShowDanClear;
            bars.UseSettings(value);
        }

        /// <summary>Tell the table whether it shows a rival (the chart list window then shows the gap to my score)</summary>
        StatsTable Mark(StatsTable t)
        {
            t.Rival = SelectedRival != null;
            return t;
        }

        static TabPage Page(string title, Control content)
        {
            var page = new TabPage(title);
            content.Dock = DockStyle.Fill;
            page.Controls.Add(content);
            return page;
        }

        /* The latest rows / tables / tree / folder asked for: an older read finishing later is dropped */
        int rowsGeneration;
        int tablesGeneration;
        int treeGeneration;
        int folderGeneration;
        DateTime? historyStart;

        /// <summary>Reads the database again (on the thread pool; the tables and the tree are filled when the reads are done)</summary>
        public async Task ReloadAsync(ScoreDatabase database)
        {
            db = database;
            var me = CurrentPlayer.InfinitasId;
            var (newRivals, player, start) = await db.ReadAsync(() =>
            {
                var hp = db.HistoryPlayer(me);
                return (db.GetRivals(playSide), hp, hp == null ? null : db.HistoryStart(hp));
            });
            if (!newRivals.Select(r => r.ToString()).SequenceEqual(rivals.Select(r => r.ToString())))
            {
                var keep = SelectedRival;
                rivals = newRivals;
                this.player.BeginUpdate();
                while (this.player.Items.Count > 1) { this.player.Items.RemoveAt(1); }
                foreach (var r in rivals) { this.player.Items.Add(r); }
                this.player.EndUpdate();
                var again = rivals.FirstOrDefault(r => r.Index == keep);
                this.player.SelectedItem = again != null ? again : this.player.Items[0];
            }
            historyPlayer = player;
            historyStart = start;
            UpdateAsOfControls();
            await LoadRowsAsync();
        }

        /// <summary>The day picker: from the first day of the player's history to today; disabled for a rival or without history</summary>
        void UpdateAsOfControls()
        {
            var start = historyPlayer == null ? null : historyStart;
            settingPicker = true;
            try
            {
                asOfPicker.MaxDate = DateTime.Today;
                asOfPicker.MinDate = start?.ToLocalTime().Date ?? DateTime.Today;
                if (asOfDay < asOfPicker.MinDate) { asOfDay = asOfPicker.MinDate; }
                if (asOfDay >= DateTime.Today) { asOfDay = null; }
                asOfPicker.Value = asOfDay ?? DateTime.Today;
            }
            finally
            {
                settingPicker = false;
            }
            bool rival = SelectedRival != null;
            asOfPicker.Enabled = start != null && !rival;
            asOfNow.Enabled = asOfDay != null && !rival;
            asOfNote.BackColor = asOfDay != null && !rival ? Color.FromArgb(192, 80, 0) : HelpMark.InfoColor;
            asOfNote.HelpText = rival ? "ライバルは現在の値だけです（過去の記録はありません）。"
                : start == null ? "自己ベストの履歴がまだありません（Reflux API Server からスコアを同期すると記録が始まります）。"
                : asOfDay is DateTime d ? $"{d:yyyy/MM/dd} 終了時点の自己ベストで集計中です。\nプレー回数は「-」、全国クリアレートは現在の値です。「現在」で今の自己ベストに戻ります。"
                : $"現在の自己ベストで集計しています。\n過去の日付を選ぶと、その日の終了時点の自己ベストで集計します（{start.Value.ToLocalTime():yyyy/MM/dd} から選べます）。";
        }

        async Task LoadRowsAsync()
        {
            int generation = ++rowsGeneration;
            var rival = SelectedRival;
            var asOf = CurrentAsOf;
            List<ChartRow> rows;
            try
            {
                bool dan = DanShown;
                var me = CurrentPlayer.InfinitasId;
                rows = await db.ReadAsync(() =>
                {
                    var found = db.GetCharts(playSide, null, rival, asOf);
                    MarkDan(found, dan, me, asOf);
                    return found;
                });
            }
            catch (Exception e)
            {
                if (generation == rowsGeneration) { folderTitle.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != rowsGeneration || IsDisposed) { return; }
            allRows = rows;
            chartTypes = StatsCalculator.ChartTypesOf(allRows);
            await RenderTablesAsync();
            await ReloadTreeAsync();
        }

        /// <summary>Overall / level / series tables from the cached rows (counted on the thread pool)</summary>
        async Task RenderTablesAsync()
        {
            int generation = ++tablesGeneration;
            var all = allRows;
            var types = chartTypes;
            bool locked = chkIncludeLocked.Checked;
            bool isDb = DoubleBattle.IsDb(playSide);
            bool dan = DanShown;
            var (o, l, s) = await Task.Run(() =>
            {
                var levels = all.GroupBy(r => r.Level).OrderBy(g => g.Key)
                    .Select(g => ($"Lv{g.Key}", g.ToList())).ToList();
                var series = all.GroupBy(r => (r.SeriesNo, r.SeriesName)).OrderBy(g => g.Key.SeriesNo)
                    .Select(g => (g.Key.SeriesName, g.ToList())).ToList();
                return (StatsCalculator.Build(StatsCalculator.ByChartType(all, types), all, locked, isDb, dan),
                    StatsCalculator.Build(levels, all, locked, isDb, dan),
                    StatsCalculator.Build(series, all, locked, isDb, dan));
            });
            if (generation != tablesGeneration || IsDisposed) { return; }
            overall.SetTable(Mark(o));
            byLevel.SetTable(Mark(l));
            bySeries.SetTable(Mark(s));
        }

        async Task ReloadTreeAsync()
        {
            int generation = ++treeGeneration;
            var rival = SelectedRival;
            var asOf = CurrentAsOf;
            List<FolderGroupInfo> groups;
            try
            {
                /* The counts without LOCKED / NOT DISPLAYED unless 未解禁を含める (a rival has none) */
                var condition = rival == null && !chkIncludeLocked.Checked ? UnlockedCondition : null;
                bool dan = DanShown;
                var me = CurrentPlayer.InfinitasId;
                groups = await db.ReadAsync(() => db.GetFolderTree(playSide, rival, condition, asOf: asOf, danPlayer: dan ? db.ScorePlayer(me) : null));
            }
            catch (Exception e)
            {
                if (generation == treeGeneration) { folderTitle.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != treeGeneration || IsDisposed) { return; }

            /* 帯グラフ: first the level group (its folders as rows) */
            var barsSelect = FillTree(barsTree, groups, $"g{ScoreDatabase.GroupLevel}",
                () => barsTree.Nodes.Find($"g{ScoreDatabase.GroupLevel}", false).FirstOrDefault());
            var toSelect = FillTree(tree, groups, $"g{ScoreDatabase.GroupSeries}",
                () => tree.Nodes.Find($"g{ScoreDatabase.GroupSeries}", false).FirstOrDefault()?.Nodes.Cast<TreeNode>().FirstOrDefault());
            firstLoad = false;
            if (barsSelect != null)
            {
                barsTree.SelectedNode = barsSelect; /* ShowBarsAsync via AfterSelect */
                await barsTask;
            }
            else
            {
                barsGeneration++;
                bars.SetItems("", null, false, chkIncludeLocked.Checked, "左のグループかフォルダを選択してください");
            }
            if (toSelect != null)
            {
                tree.SelectedNode = toSelect; /* triggers ShowSelectedFolderAsync via AfterSelect (nodes are new objects) */
                await folderTask;
            }
            else
            {
                folderGeneration++;
                byFolder.SetTable(null);
                folderTitle.Text = "左のフォルダを選択してください";
            }
        }

        /// <summary>
        /// Fills a folder tree from the groups, keeping its expanded groups and the selected node; returns the node to select again
        /// (on the first load: firstNode, and openFirst is expanded)
        /// </summary>
        TreeNode FillTree(TreeView t, List<FolderGroupInfo> groups, string openFirst, Func<TreeNode> firstNode)
        {
            var selectedKey = t.SelectedNode?.Name;
            var expanded = new HashSet<string>(t.Nodes.Cast<TreeNode>().Where(n => n.IsExpanded).Select(n => n.Name));
            t.BeginUpdate();
            t.Nodes.Clear();
            TreeSections.AddGroups(t, groups, g =>
            {
                var groupNode = new TreeNode(g.Name) { Name = $"g{g.GroupId}" };
                foreach (var f in g.Folders)
                {
                    var text = f.Count < 0 ? $"{f.Name} (条件エラー)" : $"{f.Name} ({f.Count})";
                    var node = new TreeNode(text) { Name = $"f{f.FolderId}", Tag = f };
                    TreeSections.MarkNotPurchased(node, f);
                    groupNode.Nodes.Add(node);
                }
                return groupNode;
            });
            foreach (TreeNode n in t.Nodes)
            {
                if (expanded.Contains(n.Name) || (firstLoad && n.Name == openFirst)) { n.Expand(); }
            }
            t.EndUpdate();
            var again = selectedKey == null ? null : t.Nodes.Find(selectedKey, true).FirstOrDefault();
            return again ?? (firstLoad ? firstNode() : null);
        }

        Task folderTask = Task.CompletedTask;
        Task barsTask = Task.CompletedTask;
        int barsGeneration;

        /// <summary>
        /// 帯グラフ: a group's folders as rows (and their total), or a folder's chart types (and the folder), from the player, the day
        /// and 未解禁を含める chosen above
        /// </summary>
        async Task ShowBarsAsync()
        {
            if (db == null) { return; }
            int generation = ++barsGeneration;
            var node = barsTree.SelectedNode;
            bool locked = chkIncludeLocked.Checked;
            if (node == null || TreeSections.IsHeading(node))
            {
                bars.SetItems("", null, false, locked, "左のグループかフォルダを選択してください");
                return;
            }
            var rival = SelectedRival;
            var asOf = CurrentAsOf;
            bool dan = DanShown;
            var me = CurrentPlayer.InfinitasId;
            string title;
            List<StatsBars.Item> items;
            try
            {
                if (node.Tag is FolderInfo f)
                {
                    title = $"{node.Parent.Text} / {f.Name}";
                    if (f.Count < 0) { bars.SetItems(title, null, false, locked, $"条件式エラー: {f.Condition}"); return; }
                    var rows = await db.ReadAsync(() =>
                    {
                        var found = db.GetCharts(playSide, f.Condition, rival, asOf);
                        MarkDan(found, dan, me, asOf);
                        return found;
                    });
                    items = StatsCalculator.ChartTypesOf(rows).Select(t => new StatsBars.Item(t, rows.Where(r => r.ChartType == t).ToList())).ToList();
                    /* As the score list's chart scope: each song's highest chart of the side (of all its charts, as ChartScopeCondition
                       "top"), and the charts its DJ POINT comes from (no DJ POINT in DOUBLE BATTLE) */
                    var top = allRows.GroupBy(r => r.SongId).Select(g => g.OrderByDescending(r => "BNHAL".IndexOf(r.Difficulty.Length > 2 ? r.Difficulty[2] : ' ')).First())
                        .Select(r => (r.SongId, r.Difficulty)).ToHashSet();
                    items.Add(new StatsBars.Item("最上位譜面", rows.Where(r => top.Contains((r.SongId, r.Difficulty))).ToList()));
                    if (!DoubleBattle.IsDb(playSide)) { items.Add(new StatsBars.Item("DJP対象", rows.Where(r => r.IsSongBest).ToList())); }
                    items.Add(new StatsBars.Item("合計", rows, true));
                }
                else
                {
                    title = node.Text;
                    var folders = node.Nodes.Cast<TreeNode>().Select(n => n.Tag).OfType<FolderInfo>().ToList();
                    var lists = folders.Count == 0 ? new List<List<ChartRow>>() : await db.ReadAsync(() =>
                    {
                        var found = db.GetChartsInFolders(playSide, folders, rival, asOf);
                        MarkDan(found.SelectMany(l => l).Distinct(), dan, me, asOf);
                        return found;
                    });
                    items = folders.Zip(lists, (fi, rs) => new StatsBars.Item(fi.Name, rs, false, fi)).ToList();
                    /* The total: every chart in some folder of the group, once (the rows of one read are the same objects) */
                    items.Add(new StatsBars.Item("合計", lists.SelectMany(l => l).Distinct().ToList(), true));
                }
            }
            catch (Exception e)
            {
                if (generation == barsGeneration) { bars.SetItems("", null, false, locked, $"読み込みに失敗しました: {e.Message}"); }
                return;
            }
            if (generation != barsGeneration || IsDisposed) { return; }
            bars.SetItems(title, items, rival != null, locked, "譜面がありません");
        }

        async Task ShowSelectedFolderAsync()
        {
            if (db == null || tree.SelectedNode == null) { return; }
            int generation = ++folderGeneration;
            var node = tree.SelectedNode;
            if (TreeSections.IsHeading(node))
            {
                byFolder.SetTable(null);
                folderTitle.Text = "左のフォルダを選択してください";
                return;
            }
            string condition = null;
            if (node.Tag is FolderInfo f)
            {
                if (f.Count < 0) { byFolder.SetTable(null); folderTitle.Text = $"条件式エラー: {f.Condition}"; return; }
                condition = f.Condition;
            }
            else
            {
                condition = TreeSections.GroupCondition(node);
            }
            var rival = SelectedRival;
            var asOf = CurrentAsOf;
            var types = chartTypes;
            bool locked = chkIncludeLocked.Checked;
            bool isDb = DoubleBattle.IsDb(playSide);
            List<ChartRow> rows;
            StatsTable table;
            try
            {
                bool dan = DanShown;
                var me = CurrentPlayer.InfinitasId;
                rows = await db.ReadAsync(() =>
                {
                    var found = db.GetCharts(playSide, condition, rival, asOf);
                    MarkDan(found, dan, me, asOf);
                    return found;
                });
                table = await Task.Run(() => StatsCalculator.Build(StatsCalculator.ByChartType(rows, types), rows, locked, isDb, dan));
            }
            catch (Exception e)
            {
                if (generation == folderGeneration) { folderTitle.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != folderGeneration || IsDisposed) { return; }
            int count = locked || rival != null ? rows.Count : rows.Count(r => r.ClearMark != "LOCKED" && r.ClearMark != "NOT DISPLAYED");
            folderTitle.Text = node.Tag is FolderInfo fi ? $"{node.Parent.Text} / {fi.Name}: {count} 譜面" : $"{TreeSections.GroupTitle(node)}: {count} 譜面";
            byFolder.SetTable(Mark(table));
        }
    }

    /// <summary>DataGridView rendering of a StatsTable with a "swap rows and columns" option</summary>
    public class StatsGrid : UserControl
    {
        static readonly Color SectionBack = Color.FromArgb(198, 217, 241);
        readonly EnterGrid grid;
        readonly CheckBox chkTranspose;

        /// <summary>DataGridView handles Enter itself (moves to the next row) before KeyDown, so catch it here</summary>
        sealed class EnterGrid : DataGridView
        {
            public event Action EnterPressed;
            protected override bool ProcessDialogKey(Keys keyData)
            {
                if (keyData == Keys.Enter && EnterPressed != null) { EnterPressed(); return true; }
                return base.ProcessDialogKey(keyData);
            }
            protected override bool ProcessDataGridViewKey(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && e.Modifiers == Keys.None && EnterPressed != null) { EnterPressed(); return true; }
                return base.ProcessDataGridViewKey(e);
            }
        }
        StatsTable table;
        /* Transposed view: metric of each grid column (index 0 is the category column) */
        readonly List<StatsRow> metrics = new();

        public StatsGrid(bool transposed)
        {
            grid = new EnterGrid
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.None,
            };
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.RowTemplate.Height = 22;
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(grid, true);

            chkTranspose = new CheckBox { Text = "縦横を入れ替える", AutoSize = true, Checked = transposed, Dock = DockStyle.Top, Padding = new Padding(4, 2, 0, 2) };
            chkTranspose.CheckedChanged += (_, _) => Render();
            grid.CellDoubleClick += (_, e) => ShowCharts(e.RowIndex, e.ColumnIndex);
            grid.EnterPressed += () => { if (grid.CurrentCell != null) { ShowCharts(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex); } };
            grid.ShowCellToolTips = true;
            TableCopy.Attach(grid, new ToolStripMenuItem("このセルの譜面一覧", null, (_, _) =>
            {
                if (grid.CurrentCell != null) { ShowCharts(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex); }
            }) { ShortcutKeyDisplayString = "Enter" });

            Controls.Add(grid);
            Controls.Add(chkTranspose);
        }

        /// <summary>The table as shown (transposed or not), for Excel</summary>
        public ExcelSheet ExportSheet(string name, string caption)
        {
            var cols = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
            var rows = grid.Rows.Cast<DataGridViewRow>().Select(r => cols.Select(c => r.Cells[c.Index].FormattedValue?.ToString() ?? "").ToArray());
            return new ExcelSheet(name, cols.Select(c => c.HeaderText.Replace("\n", " ")),
                cols.Select(c => c.DefaultCellStyle.Alignment == DataGridViewContentAlignment.MiddleRight), rows) { Caption = caption };
        }

        public void SetTable(StatsTable t)
        {
            table = t;
            Render();
        }

        /// <summary>Open a window with the charts behind the double-clicked cell</summary>
        void ShowCharts(int rowIndex, int columnIndex)
        {
            if (table == null || rowIndex < 0 || columnIndex < 1) { return; }
            StatsRow row;
            int column;
            if (chkTranspose.Checked)
            {
                row = columnIndex - 1 < metrics.Count ? metrics[columnIndex - 1] : null;
                column = rowIndex;
            }
            else
            {
                row = rowIndex < table.Rows.Count ? table.Rows[rowIndex] : null;
                column = columnIndex - 1;
            }
            var charts = table.ChartsOf(row, column);
            if (charts == null) { return; }
            var title = $"{table.Columns[column]} / {(string.IsNullOrEmpty(row.Section) ? "" : row.Section + ": ")}{row.Label}";
            using var dialog = new ChartListDialog(title, charts, table.Rival);
            dialog.ShowDialog(FindForm());
        }

        void Render()
        {
            var first = grid.FirstDisplayedScrollingRowIndex;
            grid.SuspendLayout();
            grid.Rows.Clear();
            grid.Columns.Clear();
            if (table != null)
            {
                if (chkTranspose.Checked) { RenderTransposed(); } else { RenderNormal(); }
                if (grid.Columns.Count > 0) { grid.Columns[0].Frozen = true; }
                foreach (DataGridViewColumn c in grid.Columns) { c.SortMode = DataGridViewColumnSortMode.NotSortable; }
            }
            grid.ResumeLayout();
            if (first > 0 && first < grid.Rows.Count) { grid.FirstDisplayedScrollingRowIndex = first; }
        }

        /// <summary>Rows = metrics, columns = categories (like the old Excel sheet)</summary>
        void RenderNormal()
        {
            AddColumn("項目", 260, false);
            for (int i = 0; i < table.Columns.Length; i++)
            {
                AddColumn(table.Columns[i], 95, true, bold: i == table.Columns.Length - 1);
            }
            foreach (var r in table.Rows)
            {
                int idx = grid.Rows.Add(new object[] { r.Label }.Concat(r.Values ?? Array.Empty<string>()).ToArray());
                if (r.IsSection) { StyleSection(grid.Rows[idx]); }
            }
        }

        /// <summary>Rows = categories, columns = metrics (for many categories such as series)</summary>
        void RenderTransposed()
        {
            AddColumn("分類", 170, false);
            metrics.Clear();
            var seen = new HashSet<string>();
            string section = "";
            foreach (var r in table.Rows)
            {
                if (r.IsSection) { section = r.Label; continue; }
                /* NO PLAY / LOCKED appear in both the clear mark and DJ LEVEL sections */
                var header = seen.Add(r.Label) ? r.Label : $"{r.Label}\n（{section}）";
                var col = AddColumn(header, 90, true);
                col.HeaderCell.ToolTipText = $"{section}: {r.Label}";
                metrics.Add(r);
            }
            for (int i = 0; i < table.Columns.Length; i++)
            {
                int idx = grid.Rows.Add(new object[] { table.Columns[i] }.Concat(metrics.Select(m => m.Values[i])).ToArray());
                if (i == table.Columns.Length - 1) { grid.Rows[idx].DefaultCellStyle.Font = new Font(grid.Font, FontStyle.Bold); }
            }
        }

        DataGridViewColumn AddColumn(string header, int width, bool numeric, bool bold = false)
        {
            var col = new DataGridViewTextBoxColumn { HeaderText = header, Width = UiLayout.Width(grid, header, width) };
            if (numeric) { col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; }
            if (bold) { col.DefaultCellStyle.Font = new Font(grid.Font, FontStyle.Bold); }
            grid.Columns.Add(col);
            return col;
        }

        void StyleSection(DataGridViewRow row)
        {
            row.DefaultCellStyle.BackColor = SectionBack;
            row.DefaultCellStyle.SelectionBackColor = SectionBack;
            row.DefaultCellStyle.SelectionForeColor = SystemColors.ControlText;
            row.DefaultCellStyle.Font = new Font(grid.Font, FontStyle.Bold);
        }
    }
}
