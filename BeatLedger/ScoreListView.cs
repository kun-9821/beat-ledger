namespace BeatLedger
{
    /// <summary>
    /// Folder tree (2 levels: folder group → folder) on the left, chart list of the selected folder on the right.
    /// One instance per play side (SP / DP).
    /// Normal mode has a player selector: my own scores, or one rival's (folders, counts and values follow the selection).
    /// Compare mode lists my score next to every rival of the play side.
    /// </summary>
    public class ScoreListView : UserControl
    {
        readonly string playSide;
        readonly bool compare;
        readonly TreeView tree;
        readonly ListView list;
        readonly Label summary;
        readonly ComboBox player = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
        /* Compare mode: the rival the filter compares with, the filter, and the win / lose / draw table */
        readonly ComboBox rivalBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        readonly ComboBox outcomeBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
        readonly ListView standings;
        Dictionary<int, (Tally clear, Tally score)> sideTally = new();
        ScoreDatabase db;
        int sortColumn = -1;
        bool sortDescending;
        List<RivalInfo> rivals = new();
        /* The view's columns, and those shown for the folder (ShownFor) */
        Column[] allColumns;
        Column[] columns;
        /* Normal mode: which charts are shown (all, each song's highest, one difficulty) and the folder lamps of the tree */
        string scope = "all";
        readonly FolderLamps lamps;
        readonly ListLamps listLamps;
        /* Normal mode: the clear lamp / DJ LEVEL bars of the shown charts above the list */
        readonly FolderBreakdown breakdown;
        readonly CheckBox chkDjLevel = new() { Text = "DJ LEVEL", AutoSize = true, Checked = true, Padding = new Padding(8, 4, 0, 0) };
        readonly CheckBox chkAnimate = new() { Text = "光らせる", AutoSize = true, Checked = true, Padding = new Padding(0, 4, 0, 0) };
        /* Normal mode: list (and count in the folders) LOCKED / NOT DISPLAYED charts too */
        readonly CheckBox chkLocked = new() { Text = "未解禁を含める", AutoSize = true, Padding = new Padding(16, 4, 0, 0) };
        ClientSettings settings;

        /// <summary>Settings of the folder lamps (the checks are saved to client.json)</summary>
        public void UseSettings(ClientSettings value)
        {
            settings = value;
            chkDjLevel.Checked = value.FolderDjLevelLamp;
            chkAnimate.Checked = value.FolderLampAnimation;
            chkLocked.Checked = value.ScoreBreakdownIncludeLocked;
            breakdown?.Apply(value.ScoreBreakdownOpen, value.ScoreBreakdownOneRow);
        }

        /// <summary>Chart scopes of the buttons: key for ScoreDatabase.ChartScopeCondition, caption, tooltip</summary>
        IEnumerable<(string key, string text, string tip)> Scopes()
        {
            yield return ("all", "全譜面", "すべての譜面");
            yield return ("top", "最上位譜面", "曲ごとにいちばん上の譜面だけ（LEGGENDARIA があれば LEGGENDARIA、無ければ ANOTHER …）。ゲームのフォルダランプの「全曲」に当たります");
            if (!DoubleBattle.IsDb(playSide)) yield return ("djp", "DJP対象譜面", "曲ごとに、今いちばん DJ POINT が高い譜面だけ（その曲の DJ POINT になっている譜面。DJ POINT の列の * の譜面）。プレーしていない曲は出ません");
            foreach (var t in "BNHAL")
            {
                if (playSide == "DP" && t == 'B') { continue; } /* DP has no BEGINNER */
                /* DOUBLE BATTLE charts are the SP charts (shown as DBA ...) */
                if (DoubleBattle.IsDb(playSide)) { yield return ($"SP{t}", $"DB{t}", $"{Names.ChartTypes[t]} だけ"); continue; }
                yield return ($"{playSide}{t}", $"{playSide}{t}", $"{Names.ChartTypes[t]} だけ");
            }
        }

        string ScopeText => Scopes().First(s => s.key == scope).text;

        /// <summary>Condition of the chart scope on the player's view (compare mode: on my v_chart), null for every chart</summary>
        string ScopeCondition => ScoreDatabase.ChartScopeCondition(scope, SelectedRival, playSide);

        /// <summary>Normal mode without 未解禁を含める: leaves out LOCKED / NOT DISPLAYED charts (from the list and the folders' counts)</summary>
        string LockedCondition => compare || chkLocked.Checked ? null : "clear_mark NOT IN ('LOCKED', 'NOT DISPLAYED')";

        /// <summary>Chart scope buttons in the same row as the other options (no third level of tabs)</summary>
        void AddScopeButtons(FlowLayoutPanel top, ToolTip tip, Padding labelPadding)
        {
            top.Controls.Add(new Label { Text = "譜面:", AutoSize = true, Padding = labelPadding });
            foreach (var (key, text, scopeTip) in Scopes())
            {
                var button = new RadioButton
                {
                    Text = text, Tag = key, Appearance = Appearance.Button, AutoSize = true, Checked = key == scope,
                    TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 2, 0, 2), MinimumSize = new Size(44, 0),
                };
                tip.SetToolTip(button, scopeTip);
                button.CheckedChanged += (_, _) =>
                {
                    if (!button.Checked) { return; }
                    scope = (string)button.Tag;
                    if (db == null) { return; }
                    _ = ScopeChangedAsync();
                };
                top.Controls.Add(button);
            }
        }

        /* Column definition: header, width, value for display, key for sorting */
        record Column(string Header, int Width, HorizontalAlignment Align, Func<ChartRow, string> Text, Func<ChartRow, IComparable> Key)
        {
            /// <summary>Shown only when true for the charts listed (the difficulty tables: in the folders of ☆12 charts), null: always</summary>
            public Func<IReadOnlyList<ChartRow>, bool> ShownFor { get; init; }
            /// <summary>The mark column (ListLamps): drawn, not in the copies nor the Excel sheets</summary>
            public bool Mark { get; init; }
        }

        static Column FromPlugin(Plugins.ScoreColumn p) =>
            C(p.Header, p.Width, p.Align, p.Text, p.SortKey ?? (r => p.Text(r) ?? "")) with { ShownFor = p.ShownFor };

        static Column C(string header, int width, HorizontalAlignment align, Func<ChartRow, string> text, Func<ChartRow, IComparable> key) =>
            new(header, width, align, text, key);

        static readonly Column[] ChartColumns = new[]
        {
            C(ListLamps.Header, ListLamps.ColumnWidth, HorizontalAlignment.Left, r => "", r => ListLamps.Key(r)) with { Mark = true },
            C("曲名", 220, HorizontalAlignment.Left, r => r.Title, r => r.Title),
            C("アーティスト", 120, HorizontalAlignment.Left, r => r.Artist, r => r.Artist),
            C("BPM", 70, HorizontalAlignment.Right, r => r.Bpm, r => r.BpmMax),
            C("登場作品", 120, HorizontalAlignment.Left, r => r.SeriesName, r => r.SeriesNo),
            C("譜面", 100, HorizontalAlignment.Left, r => r.ChartType, r => Array.IndexOf(Names.ChartTypeOrder, r.ChartType)),
            C("Lv", 40, HorizontalAlignment.Right, r => r.Level.ToString(), r => r.Level),
        }.Concat(Plugins.PluginHost.ScoreColumns.Where(p => p.NextToLevel).Select(FromPlugin)).ToArray();

        /* Not play data: at the right end of every view */
        static readonly Column[] InfoColumns = new[]
        {
            C("クリアレート", 80, HorizontalAlignment.Right, r => r.ClearRate.HasValue ? r.ClearRate.Value.ToString("F2") + "%" : "", r => r.ClearRate ?? -1),
            C("追加日", 80, HorizontalAlignment.Left, r => Names.AddedDate(r.AddedVersion), r => r.AddedVersion ?? ""),
        }.Concat(Plugins.PluginHost.ScoreColumns.Where(p => !p.NextToLevel).Select(FromPlugin)).ToArray();

        /// <summary>Plugin columns not shown in the DOUBLE BATTLE lists</summary>
        static readonly HashSet<string> NotForDoubleBattle = Plugins.PluginHost.ScoreColumns.Where(p => !p.DoubleBattle).Select(p => p.Header).ToHashSet();

        static readonly Column[] SelfColumns = ChartColumns.Concat(new[]
        {
            C("クリアマーク", 120, HorizontalAlignment.Left, r => r.Shown(r.ClearMark), r => Array.IndexOf(Names.ClearMarks, r.ClearMark)),
            C("DJ LEVEL", 75, HorizontalAlignment.Left, r => r.Shown(r.DjLevel), r => Array.IndexOf(Names.DjLevels, r.DjLevel)),
            C("EXスコア", 70, HorizontalAlignment.Right, r => Played(r) ? r.ExScore?.ToString() : "", r => r.ExScore ?? -1),
            C(DjLevelBorder.Header, 80, HorizontalAlignment.Left, DjLevelBorder.Text, r => DjLevelBorder.Key(r)),
            C("クリア/プレー", 85, HorizontalAlignment.Right, r => r.PlayCount > 0 ? $"{r.ClearCount}/{r.PlayCount}" : "", r => r.PlayCount ?? -1),
            C("PG", 50, HorizontalAlignment.Right, r => Dash(r, r.PGreat), r => r.PGreat ?? -1),
            C("GR", 50, HorizontalAlignment.Right, r => Dash(r, r.Great), r => r.Great ?? -1),
            C("ミスカウント", 80, HorizontalAlignment.Right, r => Played(r) ? (r.MissCount?.ToString() ?? "-") : "", r => r.MissCount ?? int.MaxValue),
            C("BAD", 50, HorizontalAlignment.Right, r => Dash(r, r.Bad), r => r.Bad ?? -1),
            C("POOR", 50, HorizontalAlignment.Right, r => Dash(r, r.Poor), r => r.Poor ?? -1),
            C("DJ POINT", 75, HorizontalAlignment.Right, r => Djp(r.DjPoint, r.IsSongBest), r => r.DjPoint ?? -1),
            C("曲DJP", 70, HorizontalAlignment.Right, r => Djp(r.SongDjPoint, false), r => r.SongDjPoint ?? -1),
        }).Concat(InfoColumns).ToArray();

        /* DOUBLE BATTLE: no clear rate, DJ POINT, nor the plugin columns about the SP chart */
        static readonly Column[] DbColumns = SelfColumns
            .Where(c => c.Header is not ("クリアレート" or "DJ POINT" or "曲DJP") && !NotForDoubleBattle.Contains(c.Header)).ToArray();

        Column[] OwnColumns => DoubleBattle.IsDb(playSide) ? DbColumns : SelfColumns;

        /* Rival scores have no judge breakdown (nor a miss count, but for the CSV rivals); show the gap to my score instead */
        static readonly Column[] RivalColumns = ChartColumns.Concat(new[]
        {
            C("クリアマーク", 120, HorizontalAlignment.Left, r => r.Shown(r.ClearMark), r => Array.IndexOf(Names.ClearMarks, r.ClearMark)),
            C("DJ LEVEL", 75, HorizontalAlignment.Left, r => r.Shown(r.DjLevel), r => Array.IndexOf(Names.DjLevels, r.DjLevel)),
            C("EXスコア", 70, HorizontalAlignment.Right, r => Played(r) ? r.ExScore?.ToString() : "", r => r.ExScore ?? -1),
            /* Only CSV rivals have these (the game sends no miss / play counts for its rivals) */
            C("ミスカウント", 80, HorizontalAlignment.Right, r => Played(r) ? r.MissCount?.ToString() ?? "" : "", r => r.MissCount ?? int.MaxValue),
            C("プレー回数", 70, HorizontalAlignment.Right, r => r.PlayCount > 0 ? r.PlayCount.ToString() : "", r => r.PlayCount ?? -1),
            C("自分との差", 75, HorizontalAlignment.Right, r => Gap(r) is int g ? g.ToString("+0;-0;0") : "", r => Gap(r) ?? int.MinValue),
            C("自分のEX", 70, HorizontalAlignment.Right, r => r.MyExScore > 0 ? r.MyExScore.ToString() : "", r => r.MyExScore ?? -1),
            C("自分のクリアマーク", 120, HorizontalAlignment.Left, r => r.Shown(r.MyClearMark), r => Array.IndexOf(Names.ClearMarks, r.MyClearMark)),
            C("DJ POINT", 75, HorizontalAlignment.Right, r => Djp(r.DjPoint, r.IsSongBest), r => r.DjPoint ?? -1),
            C("曲DJP", 70, HorizontalAlignment.Right, r => Djp(r.SongDjPoint, false), r => r.SongDjPoint ?? -1),
        }).Concat(InfoColumns).ToArray();

        /// <summary>Rival EX minus my EX, null unless both played</summary>
        static int? Gap(ChartRow r) => r.ExScore > 0 && r.MyExScore > 0 ? r.ExScore - r.MyExScore : (int?)null;

        /// <summary>2 decimals, "*" marks the chart that counts as the song's DJ POINT</summary>
        static string Djp(double? v, bool songBest) => v.HasValue ? v.Value.ToString("F2") + (songBest ? "*" : "") : "";

        static bool Played(ChartRow r) => r.ClearMark != "NO PLAY" && r.ClearMark != "LOCKED" && r.ClearMark != "NOT DISPLAYED";
        static string Dash(ChartRow r, int? v) => Played(r) ? (v?.ToString() ?? "-") : "";

        static readonly Dictionary<string, string> ShortLamp = new()
        {
            ["NP"] = "", ["F"] = "F", ["AC"] = "AC", ["EC"] = "EC", ["NC"] = "CL", ["HC"] = "HC", ["EX"] = "EX", ["FC"] = "FC", ["PFC"] = "PFC",
        };
        static readonly Dictionary<string, string> ShortMark = new()
        {
            ["NO PLAY"] = "", ["LOCKED"] = "未解禁", ["NOT DISPLAYED"] = "非表示", ["FAILED"] = "F", ["ASSIST CLEAR"] = "AC", ["EASY CLEAR"] = "EC", ["CLEAR"] = "CL",
            ["HARD CLEAR"] = "HC", ["EXHARD CLEAR"] = "EX", ["FULLCOMBO CLEAR"] = "FC", ["PERFECT CLEAR"] = "PFC",
        };

        /// <summary>Compare mode: my score, then one column per rival, then my rank among everyone who played</summary>
        Column[] CompareColumns()
        {
            var cols = ChartColumns.ToList();
            cols.Add(C("自分", 85, HorizontalAlignment.Right,
                r => Played(r) ? $"{r.ExScore} {ShortMark.GetValueOrDefault(r.ClearMark, "")}".Trim() : r.PackNotPurchased && r.ClearMark == "LOCKED" ? ChartRow.NotPurchasedMark : ShortMark.GetValueOrDefault(r.ClearMark, ""),
                r => Played(r) ? r.ExScore ?? -1 : -1));
            foreach (var rv in rivals)
            {
                int idx = rv.Index;
                cols.Add(C(rv.Name, 85, HorizontalAlignment.Right,
                    r => r.Rivals != null && r.Rivals.TryGetValue(idx, out var s) ? $"{s.ex} {ShortLamp.GetValueOrDefault(s.lamp, s.lamp)}".Trim() : "",
                    r => r.Rivals != null && r.Rivals.TryGetValue(idx, out var s) ? s.ex : -1));
            }
            cols.Add(C("自分の順位", 75, HorizontalAlignment.Right, r => Rank(r) is int k ? $"{k}/{Players(r)}" : "", r => Rank(r) ?? int.MaxValue));
            cols.AddRange(InfoColumns);
            return cols.ToArray();
        }

        /// <summary>CSV rivals who are also the game's rivals of the side: counted once in the rank (as the game's rival)</summary>
        HashSet<int> sameAsGameRival = new();

        int Players(ChartRow r) => 1 + (r.Rivals?.Count(kv => kv.Value.ex > 0 && !sameAsGameRival.Contains(kv.Key)) ?? 0);

        int? Rank(ChartRow r)
        {
            if (!Played(r) || !(r.ExScore > 0)) { return null; }
            return 1 + (r.Rivals?.Count(kv => kv.Value.ex > r.ExScore && !sameAsGameRival.Contains(kv.Key)) ?? 0);
        }

        int? SelectedRival => !compare && player.SelectedItem is RivalInfo rv ? rv.Index : (int?)null;

        #region Win / lose against a rival (compare mode)
        /// <summary>Filter of the compare mode: Score = null for no filter, else clear lamp (false) / EX score (true) with the outcome (Sign null: compared at all)</summary>
        record Outcome(string Name, bool? Score, int? Sign)
        {
            public override string ToString() => Name;
        }

        static readonly Outcome[] Outcomes =
        {
            new("すべての譜面", null, null),
            new("比較対象（両方プレー済み）", false, null),
            new("クリア: 勝ち", false, 1),
            new("クリア: 負け", false, -1),
            new("クリア: 引き分け", false, 0),
            new("スコア: 勝ち", true, 1),
            new("スコア: 負け", true, -1),
            new("スコア: 引き分け", true, 0),
        };

        /// <summary>Wins, losses and draws</summary>
        readonly record struct Tally(int Win, int Lose, int Draw)
        {
            public Tally Add(int sign) => sign > 0 ? this with { Win = Win + 1 } : sign < 0 ? this with { Lose = Lose + 1 } : this with { Draw = Draw + 1 };
            public string Text => $"{Win}勝 {Lose}敗 {Draw}分";
        }

        /// <summary>My lamp rank 0 (NO PLAY, LOCKED, NOT DISPLAYED) .. 7 (FULL COMBO, PERFECT), same as ScoreDatabase.LampRank</summary>
        static int MyRank(ChartRow r)
        {
            int i = Array.IndexOf(Names.ClearMarks, r.ClearMark); /* NOT DISPLAYED, LOCKED, NO PLAY, FAILED .. PERFECT CLEAR */
            return i < 3 ? 0 : Math.Min(i - 2, 7);
        }

        static int RivalRank(string lamp) => lamp switch
        {
            "F" => 1, "AC" => 2, "EC" => 3, "NC" => 4, "HC" => 5, "EX" => 6, "FC" => 7, "PFC" => 7, _ => 0,
        };

        /// <summary>Signs of my clear lamp and EX score against a rival (1 win, -1 lose, 0 draw), null when either side has not played</summary>
        static (int clear, int score)? Versus(ChartRow r, int rival)
        {
            int mine = MyRank(r);
            if (mine == 0 || r.Rivals == null || !r.Rivals.TryGetValue(rival, out var s)) { return null; }
            int theirs = RivalRank(s.lamp);
            if (theirs == 0) { return null; }
            return (Math.Sign(mine - theirs), Math.Sign((r.ExScore ?? 0) - s.ex));
        }

        Dictionary<int, (Tally clear, Tally score)> Count(IEnumerable<ChartRow> rows)
        {
            var map = rivals.ToDictionary(rv => rv.Index, _ => (clear: new Tally(), score: new Tally()));
            foreach (var r in rows)
            {
                foreach (var rv in rivals)
                {
                    if (Versus(r, rv.Index) is not var (c, sc)) { continue; }
                    var t = map[rv.Index];
                    map[rv.Index] = (t.clear.Add(c), t.score.Add(sc));
                }
            }
            return map;
        }

        Outcome SelectedOutcome => outcomeBox.SelectedItem as Outcome ?? Outcomes[0];

        /// <summary>SQL condition of the filter on v_chart, null for none</summary>
        string OutcomeFilter =>
            compare && rivalBox.SelectedItem is RivalInfo rv && SelectedOutcome.Score is bool score
                ? ScoreDatabase.RivalOutcomeCondition(rv.Index, score, SelectedOutcome.Sign)
                : null;

        string OutcomeLabel => OutcomeFilter == null ? "" : $"{((RivalInfo)rivalBox.SelectedItem).Name} と比べて {SelectedOutcome.Name}";

        static string And(string a, string b) => a == null ? b : b == null ? a : $"({a}) AND ({b})";

        void AttachRivals(List<ChartRow> rows)
        {
            var scores = db.GetRivalScores(playSide);
            foreach (var r in rows) { r.Rivals = scores.GetValueOrDefault((r.SongId, r.Difficulty)); }
        }

        /// <summary>Wins / losses of every chart of the side in the chart scope (regardless of the outcome filter)</summary>
        async Task CountSideAsync()
        {
            var condition = ScopeCondition;
            sideTally = await db.ReadAsync(() =>
            {
                var all = db.GetCharts(playSide, condition);
                AttachRivals(all);
                return Count(all);
            });
            FillStandings(null);
        }

        async Task ScopeChangedAsync()
        {
            try
            {
                if (compare) { await CountSideAsync(); }
                await RebuildTreeAsync();
            }
            catch (Exception e) { summary.Text = $"読み込みに失敗しました: {e.Message}"; }
        }

        /* The latest tree / list asked for: an older read finishing later is dropped */
        int treeGeneration;
        int listGeneration;
        Task listTask = Task.CompletedTask;

        /// <summary>Win / lose table: every chart of the side, and the selected folder (both in the chart scope, regardless of the filter)</summary>
        void FillStandings(Dictionary<int, (Tally clear, Tally score)> folder)
        {
            standings.BeginUpdate();
            standings.Items.Clear();
            foreach (var rv in rivals)
            {
                var item = new ListViewItem(rv.Name) { Tag = rv };
                var all = sideTally.GetValueOrDefault(rv.Index);
                item.SubItems.Add(all.clear.Text);
                item.SubItems.Add(all.score.Text);
                (Tally clear, Tally score)? f = folder != null && folder.TryGetValue(rv.Index, out var v) ? v : null;
                item.SubItems.Add(f?.clear.Text ?? "");
                item.SubItems.Add(f?.score.Text ?? "");
                standings.Items.Add(item);
                item.Selected = rivalBox.SelectedItem == rv;
            }
            standings.EndUpdate();
            FitStandings();
        }

        void FitStandings()
        {
            int height = 110;
            if (standings.IsHandleCreated && standings.Items.Count > 0)
            {
                /* Right after the handle is created the native control may not have the items yet */
                try { height = standings.GetItemRect(standings.Items.Count - 1).Bottom + 6; }
                catch (ArgumentException) { }
            }
            standings.Height = height;
        }
        #endregion

        public ScoreListView(string playSide, bool compare = false)
        {
            this.playSide = playSide;
            this.compare = compare;

            tree = new TreeView { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true, ShowNodeToolTips = !compare };
            tree.AfterSelect += (_, _) => listTask = ShowSelectedFolderAsync();
            if (!compare)
            {
                lamps = new FolderLamps(tree);
                Disposed += (_, _) => lamps.Dispose();
            }

            list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,
            };
            list.ColumnClick += OnColumnClick;
            list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { OpenHistory(); e.Handled = true; } };
            list.DoubleClick += (_, _) => OpenHistory();
            void OpenHistory()
            {
                if (db == null || list.SelectedItems.Count == 0 || !(list.SelectedItems[0].Tag is ChartRow r)) { return; }
                using var dialog = new PlayHistoryDialog(db, r.SongId, r.Difficulty, r.Title, DoubleBattle.IsDb(playSide) ? playSide : null);
                dialog.ShowDialog(FindForm());
            }
            EnableDoubleBuffer(list);
            listLamps = new ListLamps(list);
            Disposed += (_, _) => listLamps.Dispose();
            TableCopy.Attach(list, new ToolStripMenuItem("この譜面のプレー履歴", null, (_, _) => OpenHistory()) { ShortcutKeyDisplayString = "Enter" });
            Plugins.PluginHost.AddRowMenu(list.ContextMenuStrip, Plugins.PluginHost.ChartMenuItems,
                () => list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as ChartRow : null, FindForm);
            SetColumns(compare ? CompareColumns() : OwnColumns);

            standings = new ListView
            {
                Dock = DockStyle.Top, View = View.Details, FullRowSelect = true, GridLines = true, HideSelection = false,
                MultiSelect = false, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            };
            standings.Columns.Add("ライバル", 160);
            standings.Columns.Add("全体: クリア", 140, HorizontalAlignment.Right);
            standings.Columns.Add("全体: スコア", 140, HorizontalAlignment.Right);
            standings.Columns.Add("フォルダ: クリア", 140, HorizontalAlignment.Right);
            standings.Columns.Add("フォルダ: スコア", 140, HorizontalAlignment.Right);
            standings.HandleCreated += (_, _) => standings.BeginInvoke(FitStandings);
            standings.ItemSelectionChanged += (_, e) =>
            {
                if (e.IsSelected && e.Item.Tag is RivalInfo rv && rivalBox.SelectedItem != rv) { rivalBox.SelectedItem = rv; }
            };
            TableCopy.Attach(standings);

            summary = new Label { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(list);
            right.Controls.Add(summary);
            if (!compare)
            {
                breakdown = new FolderBreakdown();
                breakdown.OpenChanged += v => SaveSettings(s => s.ScoreBreakdownOpen = v);
                breakdown.OneRowChanged += v => SaveSettings(s => s.ScoreBreakdownOneRow = v);
                right.Controls.Add(breakdown);
            }

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(right);
            Controls.Add(split);
            HandleCreated += (_, _) => split.SplitterDistance = 230;

            var top = topBar;
            if (compare)
            {
                /* Everything in one row (wraps only when the window is narrow), the notes in a tooltip, like AC比較 */
                var tip = new ToolTip { AutoPopDelay = 30000 };
                AddScopeButtons(top, tip, new Padding(0, 6, 0, 0));
                rivalBox.Width = 180;
                outcomeBox.Width = 170;
                top.Controls.Add(new Label { Text = "比べる相手:", AutoSize = true, Padding = new Padding(12, 6, 0, 0) });
                top.Controls.Add(rivalBox);
                top.Controls.Add(new Label { Text = "絞り込み:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) });
                top.Controls.Add(outcomeBox);
                tip.SetToolTip(outcomeBox, "比べる相手との勝ち・負け・引き分けで絞り込みます。フォルダの件数も絞り込みのとおりに数えます");
                var help = new Label { Text = "ⓘ 表の見かた", AutoSize = true, ForeColor = SystemColors.HotTrack, Padding = new Padding(12, 6, 0, 0), Cursor = Cursors.Help };
                tip.SetToolTip(help,
                    "自分と、この画面（SP/DP）のライバル全員の EX スコア・ランプを1譜面1行で並べます。フォルダの件数・抽出・譜面のボタン（最上位・DJP対象）は自分のデータで決めます。\n" +
                    "ライバルのランプはゲームの保存どおりで、PERFECT は FULLCOMBO（FC）になります。\n" +
                    "勝敗表は、全体（譜面のボタンの範囲）と選んだフォルダの、全ライバルとのクリア・スコアの勝敗です（絞り込みには関係なく、譜面のボタンには従う）。\n" +
                    "どちらかが NO PLAY（自分の未解禁・非表示を含む）の譜面は勝敗に数えません。PERFECT は FC と同じに比べます。\n" +
                    "勝敗表の行をクリックすると、その人が比べる相手になります。");
                top.Controls.Add(help);
                outcomeBox.Items.AddRange(Outcomes);
                outcomeBox.SelectedIndex = 0;
                outcomeBox.SelectedIndexChanged += (_, _) => { if (db != null) { _ = RebuildTreeAsync(); } };
                rivalBox.SelectedIndexChanged += (_, _) =>
                {
                    foreach (ListViewItem item in standings.Items) { item.Selected = item.Tag == rivalBox.SelectedItem; }
                    if (db != null && SelectedOutcome.Score != null) { _ = RebuildTreeAsync(); }
                };
                Controls.Add(standings);
            }
            else
            {
                var tip = new ToolTip();
                top.Controls.Add(new Label { Text = "表示:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
                player.Width = 220;
                top.Controls.Add(player);
                tip.SetToolTip(player, "ライバルを選ぶと、フォルダの件数・ランプ・一覧がライバルの値になります（ライバルはミスカウント・判定の内訳なし）");

                AddScopeButtons(top, tip, new Padding(16, 6, 0, 0));

                top.Controls.Add(new Label { Text = "フォルダランプ:", AutoSize = true, Padding = new Padding(16, 6, 0, 0) });
                top.Controls.Add(chkDjLevel);
                top.Controls.Add(chkAnimate);
                tip.SetToolTip(chkDjLevel, "フォルダのクリアランプの横に、フォルダの DJ LEVEL（いちばん低い譜面のもの）を出します");
                top.Controls.Add(chkLocked);
                tip.SetToolTip(chkLocked, "未解禁（LOCKED・未購入）の譜面と、選曲画面に出ない曲（NOT DISPLAYED）の譜面も一覧に出し、フォルダの件数・内訳のグラフにも数えます");
                chkLocked.CheckedChanged += (_, _) =>
                {
                    if (settings == null || settings.ScoreBreakdownIncludeLocked == chkLocked.Checked) { return; } /* loading the settings */
                    SaveSettings(s => s.ScoreBreakdownIncludeLocked = chkLocked.Checked);
                    if (db != null) { _ = RebuildTreeAsync(); }
                };
                tip.SetToolTip(chkAnimate, "FAILED・EXHARD・FULLCOMBO のランプを点滅・虹色に光らせます（フォルダと、一覧の曲名の左のマーク）");
                chkDjLevel.CheckedChanged += (_, _) =>
                {
                    lamps.ShowDjLevel = chkDjLevel.Checked;
                    SaveSettings(s => s.FolderDjLevelLamp = chkDjLevel.Checked);
                    if (db != null) { _ = RebuildTreeAsync(); }
                };
                chkAnimate.CheckedChanged += (_, _) =>
                {
                    lamps.Animate = chkAnimate.Checked;
                    listLamps.Animate = chkAnimate.Checked;
                    SaveSettings(s => s.FolderLampAnimation = chkAnimate.Checked);
                };
                player.Items.Add("自分");
                player.SelectedIndex = 0;
                player.SelectedIndexChanged += (_, _) =>
                {
                    SetColumns(SelectedRival == null ? OwnColumns : RivalColumns);
                    if (db != null) { _ = RebuildTreeAsync(); }
                };
            }
            Controls.Add(top);
        }

        readonly FlowLayoutPanel topBar = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };

        /// <summary>Adds a control at the end of the options row (the CSVライバル button of ライバル比較)</summary>
        public void AddOption(Control c) => topBar.Controls.Add(c);

        void SaveSettings(Action<ClientSettings> change)
        {
            if (settings == null) { return; }
            change(settings);
            try { settings.Save(); } catch { /* kept until the client is closed */ }
        }

        void SetColumns(Column[] cols)
        {
            allColumns = cols;
            columns = cols.Where(c => c.ShownFor == null).ToArray();
            sortColumn = -1;
            list.ListViewItemSorter = null;
            list.BeginUpdate();
            list.Items.Clear();
            list.Columns.Clear();
            foreach (var c in columns) { AddColumn(c, UiLayout.Width(list, c.Header, c.Width)); }
            list.EndUpdate();
        }

        /// <summary>Reload rivals and the folder tree from the database, keeping the current selections</summary>
        /// <summary>Reads the database again (on the thread pool; the tree and the list are filled when the reads are done)</summary>
        public async Task ReloadAsync(ScoreDatabase database)
        {
            db = database;
            var newRivals = await db.ReadAsync(() => db.GetRivals(playSide));
            bool rivalsChanged = !newRivals.Select(r => r.ToString()).SequenceEqual(rivals.Select(r => r.ToString()));
            rivals = newRivals;
            var gameIds = rivals.Where(r => !r.Csv).Select(r => r.InfinitasId).ToHashSet();
            sameAsGameRival = rivals.Where(r => r.Csv && gameIds.Contains(r.InfinitasId)).Select(r => r.Index).ToHashSet();
            if (compare)
            {
                if (rivalsChanged)
                {
                    SetColumns(CompareColumns());
                    var keep = (rivalBox.SelectedItem as RivalInfo)?.Index;
                    rivalBox.BeginUpdate();
                    rivalBox.Items.Clear();
                    foreach (var r in rivals) { rivalBox.Items.Add(r); }
                    rivalBox.EndUpdate();
                    rivalBox.SelectedItem = rivals.FirstOrDefault(r => r.Index == keep) ?? rivals.FirstOrDefault();
                }
                await CountSideAsync();
            }
            else if (rivalsChanged)
            {
                var keep = SelectedRival;
                player.BeginUpdate();
                while (player.Items.Count > 1) { player.Items.RemoveAt(1); }
                foreach (var r in rivals) { player.Items.Add(r); }
                player.EndUpdate();
                var again = rivals.FirstOrDefault(r => r.Index == keep);
                player.SelectedItem = again != null ? again : player.Items[0]; /* Rebuilds the tree through SelectedIndexChanged when it changes */
            }
            await RebuildTreeAsync();
        }

        async Task RebuildTreeAsync()
        {
            int generation = ++treeGeneration;
            var rival = SelectedRival;
            var condition = And(And(OutcomeFilter, ScopeCondition), LockedCondition);
            bool withLamps = lamps != null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            if (tree.Nodes.Count == 0)
            {
                /* The folder names first (counting the charts and the lamps takes seconds): the frame of the tree while they are counted */
                summary.Text = "フォルダの件数を集計中...";
                try
                {
                    var names = await db.ReadAsync(() => db.GetFolderTree(playSide, rival, condition, counted: false));
                    if (generation != treeGeneration || IsDisposed) { return; }
                    if (tree.Nodes.Count == 0)
                    {
                        FillTree(withLamps ? new FolderInfo { FolderId = 0, Name = "全曲", Condition = "1 = 1" } : null, names, counted: false, new HashSet<string>());
                    }
                }
                catch (Exception) { /* the counting below reports it */ }
            }
            List<FolderGroupInfo> groups;
            FolderInfo all;
            try
            {
                (all, groups) = await db.ReadAsync(() => (
                    withLamps ? db.GetAllFolder("全曲", playSide, rival, condition, lamps: true) : null,
                    db.GetFolderTree(playSide, rival, condition, lamps: withLamps)));
            }
            catch (Exception e)
            {
                if (generation == treeGeneration) { summary.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != treeGeneration || IsDisposed) { return; }
            StartupTiming.Add($"  {playSide}:フォルダの集計", watch.ElapsedMilliseconds);
            watch.Restart();

            /* What is selected and open now (the folders may have been opened while they were counted) */
            var selectedKey = tree.SelectedNode?.Name;
            var expanded = new HashSet<string>(tree.Nodes.Cast<TreeNode>().Where(n => n.IsExpanded).Select(n => n.Name));
            FillTree(all, groups, counted: true, expanded);

            var toSelect = selectedKey == null ? null : tree.Nodes.Find(selectedKey, true).FirstOrDefault();
            StartupTiming.Add($"  {playSide}:ツリー", watch.ElapsedMilliseconds);
            if (toSelect != null)
            {
                tree.SelectedNode = toSelect; /* triggers ShowSelectedFolderAsync via AfterSelect */
                await listTask;
            }
            else
            {
                listGeneration++;
                list.Items.Clear();
                breakdown?.SetRows(null, null, false);
                summary.Text = "左のフォルダを選択してください";
                if (compare) { FillStandings(null); }
            }
        }

        /// <summary>The tree of the folders: with the counts and lamps, or (!counted) the names while they are counted</summary>
        void FillTree(FolderInfo all, List<FolderGroupInfo> groups, bool counted, HashSet<string> expanded)
        {
            string Text(FolderInfo f) => !counted ? $"{f.Name} (…)" : f.Count < 0 ? $"{f.Name} (条件エラー)" : $"{f.Name} ({f.Count})";
            tree.BeginUpdate();
            tree.Nodes.Clear();
            lamps?.Begin();
            var top = new List<TreeNode>();
            if (all != null)
            {
                /* 全曲 at the top: every chart of the scope, the lamp space only when it has a lamp (the group nodes have none) */
                var allNode = new TreeNode(Text(all)) { Name = "all", Tag = all };
                SetLamp(allNode, all, onlyLit: true);
                top.Add(allNode);
            }
            TreeSections.AddGroups(tree, groups, g =>
            {
                var groupNode = new TreeNode(g.Name) { Name = $"g{g.GroupId}", Tag = null };
                foreach (var f in g.Folders)
                {
                    var node = new TreeNode(Text(f)) { Name = $"f{f.FolderId}", Tag = f };
                    TreeSections.MarkNotPurchased(node, f);
                    SetLamp(node, f);
                    groupNode.Nodes.Add(node);
                }
                return groupNode;
            }, top.ToArray());
            foreach (TreeNode n in tree.Nodes) { if (expanded.Contains(n.Name)) { n.Expand(); } }
            lamps?.End();
            tree.EndUpdate();
        }

        void SetLamp(TreeNode node, FolderInfo f, bool onlyLit = false)
        {
            if (lamps == null) { return; }
            lamps.Set(node, f.Lamp, f.DjRank, onlyLit);
            if (f.NotPurchased) { return; }
            node.ToolTipText = f.Lamp == null
                ? "フォルダランプ: なし（解禁済みの譜面が無い）"
                : $"フォルダランプ: {FolderLamps.LampNames[f.Lamp.Value]}　DJ LEVEL: {FolderLamps.DjLevelTip(f.DjRank ?? 0)}（未解禁・非表示の譜面を除く）";
        }

        async Task ShowSelectedFolderAsync()
        {
            if (db == null) { return; }
            int generation = ++listGeneration;
            var node = tree.SelectedNode;
            List<ChartRow> rows;
            string title;
            var rival = SelectedRival;
            var filter = OutcomeFilter;
            string folderCondition;
            if (node?.Tag is FolderInfo f)
            {
                if (f.Count < 0) { list.Items.Clear(); breakdown?.SetRows(null, null, false); summary.Text = $"条件式エラー: {f.Condition}"; return; }
                folderCondition = f.Condition;
                title = node.Parent == null ? f.Name : $"{node.Parent.Text} / {f.Name}";
            }
            else if (TreeSections.IsHeading(node))
            {
                list.Items.Clear();
                breakdown?.SetRows(null, null, false);
                summary.Text = "左のフォルダを選択してください";
                if (compare) { FillStandings(null); }
                return;
            }
            else if (node != null)
            {
                folderCondition = TreeSections.GroupCondition(node);
                title = TreeSections.GroupTitle(node);
            }
            else
            {
                return;
            }
            var scopeCondition = And(ScopeCondition, LockedCondition);
            Dictionary<int, (Tally clear, Tally score)> folderTally = null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                (rows, folderTally) = await db.ReadAsync(() =>
                {
                    var found = db.GetCharts(playSide, And(And(folderCondition, filter), scopeCondition), rival);
                    if (!compare) { return (found, null); }
                    AttachRivals(found);
                    var folderAll = found;
                    if (filter != null)
                    {
                        folderAll = db.GetCharts(playSide, And(folderCondition, scopeCondition));
                        AttachRivals(folderAll);
                    }
                    return (found, Count(folderAll));
                });
            }
            catch (Exception e)
            {
                if (generation == listGeneration) { summary.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != listGeneration || IsDisposed) { return; }
            StartupTiming.Add($"  {playSide}:一覧の読み込み", watch.ElapsedMilliseconds);
            watch.Restart();
            if (compare) { FillStandings(folderTally); }

            var scroll = list.TopItem?.Index ?? 0;
            list.BeginUpdate();
            list.Items.Clear();
            ShowColumnsFor(rows);
            list.Items.AddRange(rows.Select(ToItem).ToArray());
            if (sortColumn >= 0) { list.ListViewItemSorter = new RowComparer(columns, sortColumn, sortDescending); }
            list.EndUpdate();
            if (scroll > 0 && scroll < list.Items.Count) { list.TopItem = list.Items[scroll]; }
            var who = player.SelectedItem is RivalInfo rv ? $"［{rv.Name}］" : "";
            var scopeText = scope == "all" ? "" : $"［{ScopeText}］";
            breakdown?.SetRows(rows, $"{who}{title}{scopeText}", rival != null);
            StartupTiming.Add($"  {playSide}:一覧の表示 {rows.Count}件", watch.ElapsedMilliseconds);
            summary.Text = $"{who}{title}{scopeText}: {rows.Count} 譜面" + DjPointText(rows) + (filter != null ? $"（{OutcomeLabel}）" : "") + (DoubleBattle.IsDb(playSide) ? "" : Plugins.PluginHost.Summary(rows));
        }

        /// <summary>
        /// The DJ POINT total of the listed charts after the count, and of those that count for their songs' DJ POINT
        /// (DJP対象: the * charts) when that differs; empty for DOUBLE BATTLE and charts without a DJ POINT
        /// </summary>
        static string DjPointText(List<ChartRow> rows)
        {
            if (!rows.Any(r => r.DjPoint.HasValue)) { return ""; }
            double all = rows.Sum(r => r.DjPoint ?? 0), best = rows.Where(r => r.IsSongBest).Sum(r => r.DjPoint ?? 0);
            return $"　DJ POINT 合計 {all:N2}" + (rows.All(r => r.IsSongBest || !r.DjPoint.HasValue) ? "" : $"（DJP対象譜面 {best:N2}）");
        }

        /// <summary>The columns with something to show for the rows (keeping the widths and the sort of the columns kept); in BeginUpdate</summary>
        void ShowColumnsFor(List<ChartRow> rows)
        {
            var shown = Shown(rows);
            if (shown.SequenceEqual(columns)) { return; }
            var widths = new Dictionary<string, int>();
            for (int i = 0; i < columns.Length && i < list.Columns.Count; i++) { widths[columns[i].Header] = list.Columns[i].Width; }
            var sortHeader = sortColumn >= 0 && sortColumn < columns.Length ? columns[sortColumn].Header : null;
            columns = shown;
            list.Columns.Clear();
            foreach (var c in shown)
            {
                AddColumn(c, widths.TryGetValue(c.Header, out var w) ? w : UiLayout.Width(list, c.Header, c.Width));
            }
            sortColumn = sortHeader == null ? -1 : Array.FindIndex(shown, c => c.Header == sortHeader);
            list.ListViewItemSorter = null; /* set again with the new columns after the items are added */
        }

        void AddColumn(Column c, int width) =>
            list.Columns.Add(c.Header, c.Mark ? Math.Max(width, listLamps.MinWidth) : width, c.Align).Tag = c.Mark ? ListLamps.NoCopy : null;

        Column[] Shown(List<ChartRow> rows) =>
            allColumns.Where(c =>
            {
                if (c.ShownFor == null) { return true; }
                try { return c.ShownFor(rows); }
                catch (Exception) { return false; }
            }).ToArray();

        /// <summary>Who is shown (self or the selected rival), for the export information</summary>
        public string PlayerLabel => (player.SelectedItem?.ToString() ?? "") + (compare || scope == "all" ? "" : $"（{ScopeText}）");

        /// <summary>Chart scope shown, for the export information</summary>
        public string ScopeLabel => ScopeText;

        /// <summary>Every chart of this side in the chart scope (whatever folder is selected) with the columns shown, for Excel</summary>
        public ExcelSheet ExportSheet(string name)
        {
            if (db == null)
            {
                var none = columns.Where(c => !c.Mark).ToList();
                return new ExcelSheet(name, none.Select(c => c.Header), none.Select(c => c.Align == HorizontalAlignment.Right), Array.Empty<string[]>());
            }
            var rows = db.GetCharts(playSide, ScopeCondition, SelectedRival);
            if (compare) { AttachRivals(rows); }
            var cols = Shown(rows).Where(c => !c.Mark).ToArray();
            return new ExcelSheet(name, cols.Select(c => c.Header), cols.Select(c => c.Align == HorizontalAlignment.Right),
                rows.Select(r => cols.Select(c => c.Text(r) ?? "").ToArray()));
        }

        ListViewItem ToItem(ChartRow r)
        {
            var item = new ListViewItem(columns[0].Text(r)) { Tag = r };
            for (int i = 1; i < columns.Length; i++)
            {
                var sub = item.SubItems.Add(columns[i].Text(r) ?? "");
                ChartColors.Paint(item, sub, columns[i].Header, r.ChartType);
                if (columns[i].Header == "DJ LEVEL" && DjLevelBorder.IsMaxMinus(r))
                {
                    /* AAA past the half way to MAX ("MAX-") */
                    item.UseItemStyleForSubItems = false;
                    sub.ForeColor = DjLevelBorder.MaxMinusColor;
                }
            }
            return item;
        }

        void OnColumnClick(object sender, ColumnClickEventArgs e)
        {
            sortDescending = sortColumn == e.Column && !sortDescending;
            sortColumn = e.Column;
            list.ListViewItemSorter = new RowComparer(columns, sortColumn, sortDescending);
        }

        class RowComparer : System.Collections.IComparer
        {
            readonly Column[] columns;
            readonly int column;
            readonly bool descending;
            public RowComparer(Column[] columns, int column, bool descending) { this.columns = columns; this.column = column; this.descending = descending; }
            public int Compare(object x, object y)
            {
                var a = (ChartRow)((ListViewItem)x).Tag;
                var b = (ChartRow)((ListViewItem)y).Tag;
                int c = Comparer<IComparable>.Default.Compare(columns[column].Key(a), columns[column].Key(b));
                if (c == 0) { c = string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase); }
                if (c == 0) { c = Array.IndexOf(Names.ChartTypeOrder, a.ChartType).CompareTo(Array.IndexOf(Names.ChartTypeOrder, b.ChartType)); }
                return descending ? -c : c;
            }
        }

        static void EnableDoubleBuffer(Control c)
        {
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(c, true);
        }
    }
}
