using System.Text;

namespace BeatLedger
{
    /// <summary>
    /// Select all / copy as TSV for every table of the app: Ctrl+A, Ctrl+C (rows only), Ctrl+Shift+C (with the header row),
    /// and the same commands on the right click menu. ListView copies the selected rows, DataGridView the selected cells.
    /// </summary>
    public static class TableCopy
    {
        /// <summary>Extra menu items (e.g. "open the play history") go above the copy commands</summary>
        public static void Attach(ListView list, params ToolStripItem[] extra)
        {
            list.KeyDown += (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.A) { SelectAll(list); Done(e); }
                else if (e.Control && e.KeyCode == Keys.C) { Copy(list, e.Shift); Done(e); }
            };
            list.ContextMenuStrip = Menu(extra, () => SelectAll(list), header => Copy(list, header), () => list.SelectedIndices.Count > 0);
        }

        public static void Attach(DataGridView grid, params ToolStripItem[] extra)
        {
            grid.KeyDown += (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.A) { grid.SelectAll(); Done(e); }
                else if (e.Control && e.KeyCode == Keys.C) { Copy(grid, e.Shift); Done(e); }
            };
            /* Right click on a cell outside the selection selects that cell first, like spreadsheet apps */
            grid.CellMouseDown += (_, e) =>
            {
                if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.ColumnIndex < 0) { return; }
                var cell = grid[e.ColumnIndex, e.RowIndex];
                if (!cell.Selected) { grid.ClearSelection(); cell.Selected = true; grid.CurrentCell = cell; }
            };
            grid.ContextMenuStrip = Menu(extra, grid.SelectAll, header => Copy(grid, header), () => grid.SelectedCells.Count > 0);
        }

        static void Done(KeyEventArgs e)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        static ContextMenuStrip Menu(ToolStripItem[] extra, Action selectAll, Action<bool> copy, Func<bool> hasSelection)
        {
            var menu = new ContextMenuStrip();
            if (extra.Length > 0)
            {
                menu.Items.AddRange(extra);
                menu.Items.Add(new ToolStripSeparator());
            }
            var miCopy = new ToolStripMenuItem("コピー（TSV）", null, (_, _) => copy(false)) { ShortcutKeyDisplayString = "Ctrl+C" };
            var miCopyHeader = new ToolStripMenuItem("見出し付きでコピー（TSV）", null, (_, _) => copy(true)) { ShortcutKeyDisplayString = "Ctrl+Shift+C" };
            var miAll = new ToolStripMenuItem("すべて選択", null, (_, _) => selectAll()) { ShortcutKeyDisplayString = "Ctrl+A" };
            menu.Items.AddRange(new ToolStripItem[] { miCopy, miCopyHeader, new ToolStripSeparator(), miAll });
            menu.Opening += (_, _) => miCopy.Enabled = miCopyHeader.Enabled = hasSelection();
            return menu;
        }

        static void SelectAll(ListView list)
        {
            list.BeginUpdate();
            try
            {
                if (list.VirtualMode)
                {
                    /* A virtual list can't enumerate its items */
                    for (int i = 0; i < list.VirtualListSize; i++) { list.SelectedIndices.Add(i); }
                }
                else
                {
                    foreach (ListViewItem item in list.Items) { item.Selected = true; }
                }
            }
            finally { list.EndUpdate(); }
        }

        /// <summary>Selected items in the order shown (virtual lists make them on request)</summary>
        static IEnumerable<ListViewItem> SelectedInOrder(ListView list) =>
            list.VirtualMode
                ? list.SelectedIndices.Cast<int>().OrderBy(i => i).Select(i => list.Items[i])
                : list.Items.Cast<ListViewItem>().Where(item => item.Selected);

        /// <summary>A cell value safe inside TSV (tabs and line breaks become spaces)</summary>
        static string Cell(string s) => (s ?? "").Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');

        static void SetText(string text)
        {
            if (text.Length == 0) { return; }
            try { Clipboard.SetText(text); }
            catch (System.Runtime.InteropServices.ExternalException e) { MessageBox.Show("クリップボードにコピーできませんでした: " + e.Message); }
        }

        /// <summary>Selected rows in the order shown, columns in the order shown</summary>
        public static void Copy(ListView list, bool header)
        {
            var columns = list.Columns.Cast<ColumnHeader>().Where(c => c.Width > 0 && c.Tag as string != ListLamps.NoCopy).OrderBy(c => c.DisplayIndex).ToList();
            var sb = new StringBuilder();
            if (header) { sb.Append(string.Join("\t", columns.Select(c => Cell(c.Text)))).Append("\r\n"); }
            foreach (var item in SelectedInOrder(list))
            {
                sb.Append(string.Join("\t", columns.Select(c => Cell(c.Index < item.SubItems.Count ? item.SubItems[c.Index].Text : "")))).Append("\r\n");
            }
            if (sb.Length > 0 && (!header || list.SelectedIndices.Count > 0)) { SetText(sb.ToString()); }
        }

        /// <summary>The rectangle spanning the selected cells (cells inside it that aren't selected are left empty)</summary>
        public static void Copy(DataGridView grid, bool header)
        {
            var cells = grid.SelectedCells.Cast<DataGridViewCell>().ToList();
            if (cells.Count == 0) { return; }
            var rows = cells.Select(c => c.RowIndex).Distinct().OrderBy(i => i).ToList();
            var columns = cells.Select(c => grid.Columns[c.ColumnIndex]).Distinct().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
            var selected = cells.Select(c => (c.RowIndex, c.ColumnIndex)).ToHashSet();
            var sb = new StringBuilder();
            if (header) { sb.Append(string.Join("\t", columns.Select(c => Cell(c.HeaderText.Replace("\n", " "))))).Append("\r\n"); }
            foreach (var r in rows)
            {
                sb.Append(string.Join("\t", columns.Select(c =>
                    selected.Contains((r, c.Index)) ? Cell(grid[c.Index, r].FormattedValue?.ToString()) : ""))).Append("\r\n");
            }
            SetText(sb.ToString());
        }
    }
}
