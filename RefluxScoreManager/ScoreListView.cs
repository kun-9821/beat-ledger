namespace Reflux.ScoreManager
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
        ScoreDatabase db;
        int sortColumn = -1;
        bool sortDescending;
        List<RivalInfo> rivals = new();
        Column[] columns;

        /* Column definition: header, width, value for display, key for sorting */
        record Column(string Header, int Width, HorizontalAlignment Align, Func<ChartRow, string> Text, Func<ChartRow, IComparable> Key);

        static Column C(string header, int width, HorizontalAlignment align, Func<ChartRow, string> text, Func<ChartRow, IComparable> key) =>
            new(header, width, align, text, key);

        static readonly Column[] ChartColumns =
        {
            C("曲名", 220, HorizontalAlignment.Left, r => r.Title, r => r.Title),
            C("アーティスト", 120, HorizontalAlignment.Left, r => r.Artist, r => r.Artist),
            C("BPM", 70, HorizontalAlignment.Right, r => r.Bpm, r => r.BpmMax),
            C("登場作品", 120, HorizontalAlignment.Left, r => r.SeriesName, r => r.SeriesNo),
            C("譜面", 100, HorizontalAlignment.Left, r => r.ChartType, r => Array.IndexOf(Names.ChartTypeOrder, r.ChartType)),
            C("Lv", 40, HorizontalAlignment.Right, r => r.Level.ToString(), r => r.Level),
            C("クリアレート", 80, HorizontalAlignment.Right, r => r.ClearRate.HasValue ? r.ClearRate.Value.ToString("F2") + "%" : "", r => r.ClearRate ?? -1),
        };

        static readonly Column[] SelfColumns = ChartColumns.Concat(new[]
        {
            C("クリアマーク", 120, HorizontalAlignment.Left, r => r.ClearMark, r => Array.IndexOf(Names.ClearMarks, r.ClearMark)),
            C("DJ LEVEL", 75, HorizontalAlignment.Left, r => r.DjLevel, r => Array.IndexOf(Names.DjLevels, r.DjLevel)),
            C("EXスコア", 70, HorizontalAlignment.Right, r => Played(r) ? r.ExScore?.ToString() : "", r => r.ExScore ?? -1),
            C("クリア/プレー", 85, HorizontalAlignment.Right, r => r.PlayCount > 0 ? $"{r.ClearCount}/{r.PlayCount}" : "", r => r.PlayCount ?? -1),
            C("PG", 50, HorizontalAlignment.Right, r => Dash(r, r.PGreat), r => r.PGreat ?? -1),
            C("GR", 50, HorizontalAlignment.Right, r => Dash(r, r.Great), r => r.Great ?? -1),
            C("ミスカウント", 80, HorizontalAlignment.Right, r => Played(r) ? (r.MissCount?.ToString() ?? "-") : "", r => r.MissCount ?? int.MaxValue),
            C("BAD", 50, HorizontalAlignment.Right, r => Dash(r, r.Bad), r => r.Bad ?? -1),
            C("POOR", 50, HorizontalAlignment.Right, r => Dash(r, r.Poor), r => r.Poor ?? -1),
            C("DJ POINT", 75, HorizontalAlignment.Right, r => Djp(r.DjPoint, r.IsSongBest), r => r.DjPoint ?? -1),
            C("曲DJP", 70, HorizontalAlignment.Right, r => Djp(r.SongDjPoint, false), r => r.SongDjPoint ?? -1),
        }).ToArray();

        /* Rival scores have no miss count or judge breakdown; show the gap to my score instead */
        static readonly Column[] RivalColumns = ChartColumns.Concat(new[]
        {
            C("クリアマーク", 120, HorizontalAlignment.Left, r => r.ClearMark, r => Array.IndexOf(Names.ClearMarks, r.ClearMark)),
            C("DJ LEVEL", 75, HorizontalAlignment.Left, r => r.DjLevel, r => Array.IndexOf(Names.DjLevels, r.DjLevel)),
            C("EXスコア", 70, HorizontalAlignment.Right, r => Played(r) ? r.ExScore?.ToString() : "", r => r.ExScore ?? -1),
            C("自分との差", 75, HorizontalAlignment.Right, r => Gap(r) is int g ? g.ToString("+0;-0;0") : "", r => Gap(r) ?? int.MinValue),
            C("自分のEX", 70, HorizontalAlignment.Right, r => r.MyExScore > 0 ? r.MyExScore.ToString() : "", r => r.MyExScore ?? -1),
            C("自分のクリアマーク", 120, HorizontalAlignment.Left, r => r.MyClearMark, r => Array.IndexOf(Names.ClearMarks, r.MyClearMark)),
            C("DJ POINT", 75, HorizontalAlignment.Right, r => Djp(r.DjPoint, r.IsSongBest), r => r.DjPoint ?? -1),
            C("曲DJP", 70, HorizontalAlignment.Right, r => Djp(r.SongDjPoint, false), r => r.SongDjPoint ?? -1),
        }).ToArray();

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
                r => Played(r) ? $"{r.ExScore} {ShortMark.GetValueOrDefault(r.ClearMark, "")}".Trim() : ShortMark.GetValueOrDefault(r.ClearMark, ""),
                r => Played(r) ? r.ExScore ?? -1 : -1));
            foreach (var rv in rivals)
            {
                int idx = rv.Index;
                cols.Add(C(rv.DjName, 85, HorizontalAlignment.Right,
                    r => r.Rivals != null && r.Rivals.TryGetValue(idx, out var s) ? $"{s.ex} {ShortLamp.GetValueOrDefault(s.lamp, s.lamp)}".Trim() : "",
                    r => r.Rivals != null && r.Rivals.TryGetValue(idx, out var s) ? s.ex : -1));
            }
            cols.Add(C("自分の順位", 75, HorizontalAlignment.Right, r => Rank(r) is int k ? $"{k}/{Players(r)}" : "", r => Rank(r) ?? int.MaxValue));
            return cols.ToArray();
        }

        static int Players(ChartRow r) => 1 + (r.Rivals?.Count(kv => kv.Value.ex > 0) ?? 0);

        static int? Rank(ChartRow r)
        {
            if (!Played(r) || !(r.ExScore > 0)) { return null; }
            return 1 + (r.Rivals?.Count(kv => kv.Value.ex > r.ExScore) ?? 0);
        }

        int? SelectedRival => !compare && player.SelectedItem is RivalInfo rv ? rv.Index : (int?)null;

        public ScoreListView(string playSide, bool compare = false)
        {
            this.playSide = playSide;
            this.compare = compare;

            tree = new TreeView { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true };
            tree.AfterSelect += (_, _) => ShowSelectedFolder();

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
                using var dialog = new PlayHistoryDialog(db, r.SongId, r.Difficulty, r.Title);
                dialog.ShowDialog(FindForm());
            }
            EnableDoubleBuffer(list);
            TableCopy.Attach(list, new ToolStripMenuItem("この譜面のプレー履歴", null, (_, _) => OpenHistory()) { ShortcutKeyDisplayString = "Enter" });
            SetColumns(compare ? CompareColumns() : SelfColumns);

            summary = new Label { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(list);
            right.Controls.Add(summary);

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(right);
            Controls.Add(split);
            HandleCreated += (_, _) => split.SplitterDistance = 230;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
            if (compare)
            {
                top.Controls.Add(new Label
                {
                    AutoSize = true, Padding = new Padding(0, 4, 0, 0),
                    Text = "自分と、この画面（SP/DP）のライバル全員の EX スコア・ランプを並べます。フォルダの件数・抽出は自分のデータで数えます。" +
                           "ライバルのランプはゲームの保存どおりで、PERFECT は FULLCOMBO（FC）になります。",
                });
            }
            else
            {
                top.Controls.Add(new Label { Text = "表示:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
                top.Controls.Add(player);
                top.Controls.Add(new Label
                {
                    AutoSize = true, Padding = new Padding(8, 6, 0, 0), ForeColor = SystemColors.GrayText,
                    Text = "ライバルを選ぶと、フォルダの件数・一覧がライバルの値になります（ライバルはミスカウント・判定の内訳なし）",
                });
                player.Items.Add("自分");
                player.SelectedIndex = 0;
                player.SelectedIndexChanged += (_, _) =>
                {
                    SetColumns(SelectedRival == null ? SelfColumns : RivalColumns);
                    if (db != null) { RebuildTree(); }
                };
            }
            Controls.Add(top);
        }

        void SetColumns(Column[] cols)
        {
            columns = cols;
            sortColumn = -1;
            list.ListViewItemSorter = null;
            list.BeginUpdate();
            list.Items.Clear();
            list.Columns.Clear();
            foreach (var c in cols) { list.Columns.Add(c.Header, c.Width, c.Align); }
            list.EndUpdate();
        }

        /// <summary>Reload rivals and the folder tree from the database, keeping the current selections</summary>
        public void Reload(ScoreDatabase database)
        {
            db = database;
            var newRivals = db.GetRivals(playSide);
            bool rivalsChanged = !newRivals.Select(r => r.ToString()).SequenceEqual(rivals.Select(r => r.ToString()));
            rivals = newRivals;
            if (compare)
            {
                if (rivalsChanged) { SetColumns(CompareColumns()); }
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
            RebuildTree();
        }

        void RebuildTree()
        {
            var selectedKey = tree.SelectedNode?.Name;
            var expanded = new HashSet<string>(tree.Nodes.Cast<TreeNode>().Where(n => n.IsExpanded).Select(n => n.Name));

            tree.BeginUpdate();
            tree.Nodes.Clear();
            foreach (var g in db.GetFolderTree(playSide, SelectedRival))
            {
                var groupNode = new TreeNode(g.Name) { Name = $"g{g.GroupId}", Tag = null };
                foreach (var f in g.Folders)
                {
                    var text = f.Count < 0 ? $"{f.Name} (条件エラー)" : $"{f.Name} ({f.Count})";
                    groupNode.Nodes.Add(new TreeNode(text) { Name = $"f{f.FolderId}", Tag = f });
                }
                tree.Nodes.Add(groupNode);
                if (expanded.Contains(groupNode.Name)) { groupNode.Expand(); }
            }
            tree.EndUpdate();

            var toSelect = selectedKey == null ? null : tree.Nodes.Find(selectedKey, true).FirstOrDefault();
            if (toSelect != null)
            {
                tree.SelectedNode = toSelect; /* triggers ShowSelectedFolder via AfterSelect */
            }
            else
            {
                list.Items.Clear();
                summary.Text = "左のフォルダを選択してください";
            }
        }

        void ShowSelectedFolder()
        {
            if (db == null) { return; }
            var node = tree.SelectedNode;
            List<ChartRow> rows;
            string title;
            var rival = SelectedRival;
            if (node?.Tag is FolderInfo f)
            {
                if (f.Count < 0) { list.Items.Clear(); summary.Text = $"条件式エラー: {f.Condition}"; return; }
                rows = db.GetCharts(playSide, f.Condition, rival);
                title = $"{node.Parent.Text} / {f.Name}";
            }
            else if (node != null)
            {
                rows = db.GetCharts(playSide, null, rival);
                title = $"{node.Text}（全譜面）";
            }
            else
            {
                return;
            }
            if (compare)
            {
                var scores = db.GetRivalScores(playSide);
                foreach (var r in rows) { r.Rivals = scores.GetValueOrDefault((r.SongId, r.Difficulty)); }
            }

            var scroll = list.TopItem?.Index ?? 0;
            list.BeginUpdate();
            list.Items.Clear();
            list.Items.AddRange(rows.Select(ToItem).ToArray());
            if (sortColumn >= 0) { list.ListViewItemSorter = new RowComparer(columns, sortColumn, sortDescending); }
            list.EndUpdate();
            if (scroll > 0 && scroll < list.Items.Count) { list.TopItem = list.Items[scroll]; }
            var who = player.SelectedItem is RivalInfo rv ? $"［{rv.DjName}］" : "";
            summary.Text = $"{who}{title}: {rows.Count} 譜面";
        }

        /// <summary>Who is shown (self or the selected rival), for the export information</summary>
        public string PlayerLabel => player.SelectedItem?.ToString() ?? "";

        /// <summary>Every chart of this side (whatever folder is selected) with the columns shown, for Excel</summary>
        public ExcelSheet ExportSheet(string name)
        {
            if (db == null) { return new ExcelSheet(name, columns.Select(c => c.Header), columns.Select(c => c.Align == HorizontalAlignment.Right), Array.Empty<string[]>()); }
            var rows = db.GetCharts(playSide, null, SelectedRival);
            if (compare)
            {
                var scores = db.GetRivalScores(playSide);
                foreach (var r in rows) { r.Rivals = scores.GetValueOrDefault((r.SongId, r.Difficulty)); }
            }
            return new ExcelSheet(name, columns.Select(c => c.Header), columns.Select(c => c.Align == HorizontalAlignment.Right),
                rows.Select(r => columns.Select(c => c.Text(r) ?? "").ToArray()));
        }

        ListViewItem ToItem(ChartRow r)
        {
            var item = new ListViewItem(columns[0].Text(r)) { Tag = r };
            for (int i = 1; i < columns.Length; i++)
            {
                item.SubItems.Add(columns[i].Text(r) ?? "");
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
