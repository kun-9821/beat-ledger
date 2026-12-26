namespace BeatLedger
{
    /// <summary>
    /// Window listing the charts behind a statistics cell (opened by double-clicking the cell).
    /// </summary>
    public sealed class ChartListDialog : Form
    {
        record Column(string Header, int Width, HorizontalAlignment Align, Func<ChartRow, string> Text, Func<ChartRow, IComparable> Key);

        static bool Played(ChartRow r) => r.ClearMark != "NO PLAY" && r.ClearMark != "LOCKED" && r.ClearMark != "NOT DISPLAYED";

        static readonly Column[] BaseColumns =
        {
            new("曲名", 260, HorizontalAlignment.Left, r => r.Title, r => r.Title),
            new("譜面", 95, HorizontalAlignment.Left, r => r.ChartType, r => Array.IndexOf(Names.ChartTypeOrder, r.ChartType)),
            new("Lv", 40, HorizontalAlignment.Right, r => r.Level.ToString(), r => r.Level),
            new("登場作品", 120, HorizontalAlignment.Left, r => r.SeriesName, r => r.SeriesNo),
            new("クリアレート", 80, HorizontalAlignment.Right, r => r.ClearRate.HasValue ? r.ClearRate.Value.ToString("F2") + "%" : "", r => r.ClearRate ?? -1),
            new("クリアマーク", 120, HorizontalAlignment.Left, r => r.Shown(r.ClearMark), r => Array.IndexOf(Names.ClearMarks, r.ClearMark)),
            new(ColumnLayout.DjShort, 60, HorizontalAlignment.Left, r => r.Shown(r.DjLevel), r => Array.IndexOf(Names.DjLevels, r.DjLevel)),
            new("EXスコア", 70, HorizontalAlignment.Right, r => Played(r) ? r.ExScore?.ToString() : "", r => r.ExScore ?? -1),
            new("DJ POINT", 75, HorizontalAlignment.Right, r => r.DjPoint.HasValue ? r.DjPoint.Value.ToString("F2") + (r.IsSongBest ? "*" : "") : "", r => r.DjPoint ?? -1),
        };

        static readonly Column[] SelfColumns =
        {
            new("クリア/プレー", 85, HorizontalAlignment.Right, r => r.PlayCount > 0 ? $"{r.ClearCount}/{r.PlayCount}" : "", r => r.PlayCount ?? -1),
            new("ミスカウント", 80, HorizontalAlignment.Right, r => Played(r) ? (r.MissCount?.ToString() ?? "-") : "", r => r.MissCount ?? int.MaxValue),
        };

        static readonly Column[] RivalColumns =
        {
            new("自分との差", 75, HorizontalAlignment.Right,
                r => r.ExScore > 0 && r.MyExScore > 0 ? (r.ExScore - r.MyExScore).Value.ToString("+0;-0;0") : "",
                r => r.ExScore > 0 && r.MyExScore > 0 ? r.ExScore - r.MyExScore : int.MinValue),
            new("自分のクリアマーク", 120, HorizontalAlignment.Left, r => r.Shown(r.MyClearMark), r => Array.IndexOf(Names.ClearMarks, r.MyClearMark)),
        };

        readonly ListView list;
        readonly Column[] columns;
        int sortColumn = -1;
        bool sortDescending;

        public ChartListDialog(string title, IReadOnlyCollection<ChartRow> rows, bool rival)
        {
            Text = $"{title}（{rows.Count} 譜面）";
            Width = 1250;
            Height = 700;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            columns = BaseColumns.Concat(rival ? RivalColumns : SelfColumns).ToArray();

            list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
            foreach (var c in columns) { list.Columns.Add(c.Header, c.Width, c.Align); }
            list.Items.AddRange(rows
                .OrderBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => Array.IndexOf(Names.ChartTypeOrder, r.ChartType))
                .Select(r =>
                {
                    var item = new ListViewItem(columns[0].Text(r)) { Tag = r };
                    ChartColors.Paint(item, item.SubItems[0], columns[0].Header, r.ChartType);
                    foreach (var c in columns.Skip(1)) { ChartColors.Paint(item, item.SubItems.Add(c.Text(r) ?? ""), c.Header, r.ChartType); }
                    return item;
                }).ToArray());
            list.ColumnClick += (_, e) =>
            {
                sortDescending = sortColumn == e.Column && !sortDescending;
                sortColumn = e.Column;
                list.ListViewItemSorter = new Comparer(columns[sortColumn], sortDescending);
            };
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(list, true);
            TableCopy.Attach(list);

            var note = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 22,
                Padding = new Padding(4, 4, 0, 0),
                ForeColor = SystemColors.GrayText,
                Text = "列の見出しをクリックで並べ替え。Esc で閉じる",
            };
            Controls.Add(list);
            Controls.Add(note);
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { Close(); } };
        }

        sealed class Comparer : System.Collections.IComparer
        {
            readonly Column column;
            readonly bool descending;
            public Comparer(Column column, bool descending) { this.column = column; this.descending = descending; }
            public int Compare(object x, object y)
            {
                var a = (ChartRow)((ListViewItem)x).Tag;
                var b = (ChartRow)((ListViewItem)y).Tag;
                int c = Comparer<IComparable>.Default.Compare(column.Key(a), column.Key(b));
                if (c == 0) { c = string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase); }
                return descending ? -c : c;
            }
        }
    }
}
