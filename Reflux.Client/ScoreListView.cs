namespace Reflux.Client
{
    /// <summary>
    /// Folder tree (2 levels: folder group → folder) on the left, chart list of the selected folder on the right.
    /// One instance per play side (SP / DP).
    /// </summary>
    public class ScoreListView : UserControl
    {
        readonly string playSide;
        readonly TreeView tree;
        readonly ListView list;
        readonly Label summary;
        ScoreDatabase db;
        int sortColumn = -1;
        bool sortDescending;

        /* Column definitions: header, width, value for display, key for sorting */
        static readonly (string header, int width, HorizontalAlignment align, Func<ChartRow, string> text, Func<ChartRow, IComparable> key)[] Columns =
        {
            ("曲名", 220, HorizontalAlignment.Left, r => r.Title, r => r.Title),
            ("アーティスト", 140, HorizontalAlignment.Left, r => r.Artist, r => r.Artist),
            ("BPM", 70, HorizontalAlignment.Right, r => r.Bpm, r => r.BpmMax),
            ("登場作品", 120, HorizontalAlignment.Left, r => r.SeriesName, r => r.SeriesNo),
            ("譜面", 100, HorizontalAlignment.Left, r => r.ChartType, r => Array.IndexOf(Names.ChartTypeOrder, r.ChartType)),
            ("Lv", 40, HorizontalAlignment.Right, r => r.Level.ToString(), r => r.Level),
            ("クリアレート", 80, HorizontalAlignment.Right, r => r.ClearRate.HasValue ? r.ClearRate.Value.ToString("F2") + "%" : "", r => r.ClearRate ?? -1),
            ("クリアマーク", 120, HorizontalAlignment.Left, r => r.ClearMark, r => Array.IndexOf(Names.ClearMarks, r.ClearMark)),
            ("DJ LEVEL", 75, HorizontalAlignment.Left, r => r.DjLevel, r => Array.IndexOf(Names.DjLevels, r.DjLevel)),
            ("EXスコア", 70, HorizontalAlignment.Right, r => Played(r) ? r.ExScore?.ToString() : "", r => r.ExScore ?? -1),
            ("PG", 50, HorizontalAlignment.Right, r => Dash(r, r.PGreat), r => r.PGreat ?? -1),
            ("GR", 50, HorizontalAlignment.Right, r => Dash(r, r.Great), r => r.Great ?? -1),
            ("ミスカウント", 80, HorizontalAlignment.Right, r => Played(r) ? (r.MissCount?.ToString() ?? "-") : "", r => r.MissCount ?? int.MaxValue),
            ("BAD", 50, HorizontalAlignment.Right, r => Dash(r, r.Bad), r => r.Bad ?? -1),
            ("POOR", 50, HorizontalAlignment.Right, r => Dash(r, r.Poor), r => r.Poor ?? -1),
            ("DJ POINT", 75, HorizontalAlignment.Right, r => Djp(r.DjPoint, r.IsSongBest), r => r.DjPoint ?? -1),
            ("曲DJP", 70, HorizontalAlignment.Right, r => Djp(r.SongDjPoint, false), r => r.SongDjPoint ?? -1),
        };

        /// <summary>2 decimals, "*" marks the chart that counts as the song's DJ POINT</summary>
        static string Djp(double? v, bool songBest) => v.HasValue ? v.Value.ToString("F2") + (songBest ? "*" : "") : "";

        static bool Played(ChartRow r) => r.ClearMark != "NO PLAY" && r.ClearMark != "LOCKED";
        static string Dash(ChartRow r, int? v) => Played(r) ? (v?.ToString() ?? "-") : "";

        public ScoreListView(string playSide)
        {
            this.playSide = playSide;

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
            foreach (var c in Columns)
            {
                list.Columns.Add(c.header, c.width, c.align);
            }
            list.ColumnClick += OnColumnClick;
            EnableDoubleBuffer(list);

            summary = new Label { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(list);
            right.Controls.Add(summary);

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(right);
            Controls.Add(split);
            HandleCreated += (_, _) => split.SplitterDistance = 230;
        }

        /// <summary>Rebuild the folder tree from the database, keeping the current selection</summary>
        public void Reload(ScoreDatabase database)
        {
            db = database;
            var selectedKey = tree.SelectedNode?.Name;
            var expanded = new HashSet<string>(tree.Nodes.Cast<TreeNode>().Where(n => n.IsExpanded).Select(n => n.Name));

            tree.BeginUpdate();
            tree.Nodes.Clear();
            foreach (var g in db.GetFolderTree(playSide))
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
            if (node?.Tag is FolderInfo f)
            {
                if (f.Count < 0) { list.Items.Clear(); summary.Text = $"条件式エラー: {f.Condition}"; return; }
                rows = db.GetCharts(playSide, f.Condition);
                title = $"{node.Parent.Text} / {f.Name}";
            }
            else if (node != null)
            {
                rows = db.GetCharts(playSide, null);
                title = $"{node.Text}（全譜面）";
            }
            else
            {
                return;
            }

            var scroll = list.TopItem?.Index ?? 0;
            list.BeginUpdate();
            list.Items.Clear();
            list.Items.AddRange(rows.Select(ToItem).ToArray());
            if (sortColumn >= 0) { list.ListViewItemSorter = new RowComparer(sortColumn, sortDescending); }
            list.EndUpdate();
            if (scroll > 0 && scroll < list.Items.Count) { list.TopItem = list.Items[scroll]; }
            summary.Text = $"{title}: {rows.Count} 譜面";
        }

        static ListViewItem ToItem(ChartRow r)
        {
            var item = new ListViewItem(Columns[0].text(r)) { Tag = r };
            for (int i = 1; i < Columns.Length; i++)
            {
                item.SubItems.Add(Columns[i].text(r) ?? "");
            }
            return item;
        }

        void OnColumnClick(object sender, ColumnClickEventArgs e)
        {
            sortDescending = sortColumn == e.Column && !sortDescending;
            sortColumn = e.Column;
            list.ListViewItemSorter = new RowComparer(sortColumn, sortDescending);
        }

        class RowComparer : System.Collections.IComparer
        {
            readonly int column;
            readonly bool descending;
            public RowComparer(int column, bool descending) { this.column = column; this.descending = descending; }
            public int Compare(object x, object y)
            {
                var a = (ChartRow)((ListViewItem)x).Tag;
                var b = (ChartRow)((ListViewItem)y).Tag;
                int c = Comparer<IComparable>.Default.Compare(Columns[column].key(a), Columns[column].key(b));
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
