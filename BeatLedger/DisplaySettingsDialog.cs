namespace BeatLedger
{
    /// <summary>
    /// 表示設定: the columns of a list (shown or not, required ones always; the order with the buttons) and the tab's other display options.
    /// A tab with several kinds of list (曲スコア一覧: own scores / a rival's) picks the set from the drop-down. Nothing changes until OK
    /// </summary>
    public sealed class DisplaySettingsDialog : Form
    {
        readonly IReadOnlyList<IColumnSet> sets;
        readonly Dictionary<IColumnSet, List<ColumnChoice>> working = new();
        readonly ListView list = new()
        {
            View = View.Details, CheckBoxes = true, FullRowSelect = true, HideSelection = false, MultiSelect = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable, Dock = DockStyle.Fill,
        };
        readonly ComboBox setBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        readonly List<(DisplayOption option, CheckBox check)> checks = new();
        readonly List<(DisplayOption option, ComboBox box)> choices = new();
        IColumnSet current;
        bool filling;

        public DisplaySettingsDialog(string title, IReadOnlyList<IColumnSet> sets, int selected, IReadOnlyList<DisplayOption> options)
        {
            this.sets = sets;
            Text = $"表示設定 - {title}";
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(LogicalToDeviceUnits(660), LogicalToDeviceUnits(760));
            MinimumSize = new Size(LogicalToDeviceUnits(460), LogicalToDeviceUnits(420));

            list.Columns.Add("列", LogicalToDeviceUnits(170));
            list.Columns.Add("表示の条件", LogicalToDeviceUnits(240));
            /* The note column fills the rest of the width */
            list.Resize += (_, _) => list.Columns[1].Width = Math.Max(LogicalToDeviceUnits(120), list.ClientSize.Width - list.Columns[0].Width);
            list.ItemCheck += (_, e) =>
            {
                /* Required columns stay checked */
                if (!filling && list.Items[e.Index].Tag is ColumnChoice c && c.Required) { e.NewValue = CheckState.Checked; }
            };
            list.ItemChecked += (_, e) => { if (!filling && e.Item.Tag is ColumnChoice c) { c.Shown = e.Item.Checked || c.Required; } };
            list.SelectedIndexChanged += (_, _) => UpdateButtons();
            SetUpDragDrop();

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(8) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var head = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Margin = new Padding(0, 0, 0, 4) };
            if (sets.Count > 1)
            {
                head.Controls.Add(new Label { Text = "一覧:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
                foreach (var s in sets) { setBox.Items.Add(s.Caption); }
                setBox.SelectedIndexChanged += (_, _) => ShowSet(sets[setBox.SelectedIndex]);
                head.Controls.Add(setBox);
                head.SetFlowBreak(setBox, true);
            }
            head.Controls.Add(new Label
            {
                AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(0, 6, 0, 0),
                Text = "・チェックした列を、上から順に左から並べます\n・ドラッグでも並べ替えられます\n・（必須）の列は外せません",
            });
            root.Controls.Add(head, 0, 0);

            var middle = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
            middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            middle.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            middle.Controls.Add(list, 0, 0);
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            Button B(string text, Action act)
            {
                var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(LogicalToDeviceUnits(100), 0), Margin = new Padding(6, 0, 0, 4) };
                b.Click += (_, _) => act();
                buttons.Controls.Add(b);
                return b;
            }
            btnTop = B("先頭へ", () => MoveSelected(int.MinValue));
            btnUp = B("上へ", () => MoveSelected(-1));
            btnDown = B("下へ", () => MoveSelected(1));
            btnBottom = B("末尾へ", () => MoveSelected(int.MaxValue));
            var reset = B("初期に戻す", () =>
            {
                working[current] = current.DefaultChoices();
                Fill();
            });
            reset.Margin = new Padding(6, 16, 0, 4);
            middle.Controls.Add(buttons, 1, 0);
            root.Controls.Add(middle, 0, 1);

            if (options.Count > 0)
            {
                var group = new GroupBox { Text = "その他の表示", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 6) };
                var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
                var tip = new ToolTip { AutoPopDelay = 30000 };
                foreach (var o in options)
                {
                    if (o.Choices != null)
                    {
                        /* A choice of several: the label and a drop-down on one row */
                        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
                        var label = new Label { Text = o.Text + ":", AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
                        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = LogicalToDeviceUnits(220) };
                        box.Items.AddRange(o.Choices);
                        box.SelectedIndex = Math.Clamp(o.Choice, 0, o.Choices.Length - 1);
                        if (o.Tip != null) { tip.SetToolTip(label, o.Tip); tip.SetToolTip(box, o.Tip); }
                        row.Controls.Add(label);
                        row.Controls.Add(box);
                        flow.Controls.Add(row);
                        choices.Add((o, box));
                        continue;
                    }
                    var check = new CheckBox { Text = o.Text, Checked = o.Value, AutoSize = true };
                    if (o.Tip != null) { tip.SetToolTip(check, o.Tip); }
                    flow.Controls.Add(check);
                    checks.Add((o, check));
                }
                group.Controls.Add(flow);
                root.Controls.Add(group, 0, 2);
            }

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(LogicalToDeviceUnits(90), 0) };
            var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(LogicalToDeviceUnits(90), 0) };
            ok.Click += (_, _) =>
            {
                foreach (var (set, choices) in working) { ColumnLayout.Save(set.Key, choices); }
                foreach (var (o, check) in checks) { if (check.Checked != o.Value) { o.Set(check.Checked); } }
                foreach (var (o, box) in choices) { if (box.SelectedIndex != o.Choice) { o.SetChoice(box.SelectedIndex); } }
            };
            var bottom = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
            bottom.Controls.Add(cancel);
            bottom.Controls.Add(ok);
            root.Controls.Add(bottom, 0, 3);
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(root);

            if (sets.Count == 0) { list.Enabled = false; buttons.Enabled = false; }
            else if (sets.Count > 1) { setBox.SelectedIndex = Math.Clamp(selected, 0, sets.Count - 1); }
            else { ShowSet(sets[0]); }
        }

        readonly Button btnTop, btnUp, btnDown, btnBottom;

        void ShowSet(IColumnSet set)
        {
            current = set;
            if (!working.ContainsKey(set)) { working[set] = set.Choices(); }
            Fill();
        }

        void Fill(int select = -1)
        {
            filling = true;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var c in working[current])
            {
                var item = new ListViewItem(c.Required ? $"{c.Name}（必須）" : c.Name) { Tag = c, Checked = c.Shown || c.Required, UseItemStyleForSubItems = false };
                if (c.Required) { item.ForeColor = SystemColors.GrayText; }
                var note = item.SubItems.Add(c.Note == null ? "" : $"（{c.Note}）");
                note.ForeColor = SystemColors.GrayText;
                list.Items.Add(item);
            }
            list.EndUpdate();
            filling = false;
            if (select >= 0 && select < list.Items.Count)
            {
                list.Items[select].Selected = true;
                list.Items[select].Focused = true;
                list.EnsureVisible(select);
            }
            UpdateButtons();
        }

        /// <summary>Moves the selected column by delta (int.MinValue / MaxValue: to the top / bottom)</summary>
        void MoveSelected(int delta)
        {
            if (list.SelectedIndices.Count == 0) { return; }
            var choices = working[current];
            int from = list.SelectedIndices[0];
            int to = delta == int.MinValue ? 0 : delta == int.MaxValue ? choices.Count - 1 : Math.Clamp(from + delta, 0, choices.Count - 1);
            MoveTo(from, to);
        }

        void MoveTo(int from, int to)
        {
            var choices = working[current];
            to = Math.Clamp(to, 0, choices.Count - 1);
            if (to == from) { return; }
            var c = choices[from];
            choices.RemoveAt(from);
            choices.Insert(to, c);
            Fill(to);
            list.Focus();
        }

        /// <summary>Drag a row to move it: the insertion mark shows where it goes; the list scrolls near its top and bottom edges</summary>
        void SetUpDragDrop()
        {
            list.AllowDrop = true;
            list.ItemDrag += (_, e) =>
            {
                if (e.Button != MouseButtons.Left || e.Item is not ListViewItem item) { return; }
                item.Selected = true;
                list.DoDragDrop(item, DragDropEffects.Move);
                list.InsertionMark.Index = -1;
            };
            list.DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(typeof(ListViewItem)) == true ? DragDropEffects.Move : DragDropEffects.None;
            list.DragOver += (_, e) =>
            {
                if (e.Data?.GetDataPresent(typeof(ListViewItem)) != true) { e.Effect = DragDropEffects.None; return; }
                e.Effect = DragDropEffects.Move;
                var pt = list.PointToClient(new Point(e.X, e.Y));
                int index = list.InsertionMark.NearestIndex(pt);
                if (index >= 0)
                {
                    var bounds = list.GetItemRect(index);
                    list.InsertionMark.AppearsAfterItem = pt.Y > bounds.Top + bounds.Height / 2;
                }
                list.InsertionMark.Index = index;
                /* Scroll when the pointer is near the top or bottom edge */
                int edge = LogicalToDeviceUnits(16);
                var top = list.TopItem;
                if (top != null)
                {
                    if (pt.Y < edge && top.Index > 0) { list.EnsureVisible(top.Index - 1); }
                    else if (pt.Y > list.ClientSize.Height - edge)
                    {
                        var last = list.GetItemAt(LogicalToDeviceUnits(4), list.ClientSize.Height - 2);
                        if (last != null && last.Index < list.Items.Count - 1) { list.EnsureVisible(last.Index + 1); }
                    }
                }
            };
            list.DragLeave += (_, _) => list.InsertionMark.Index = -1;
            list.DragDrop += (_, e) =>
            {
                int mark = list.InsertionMark.Index;
                bool after = list.InsertionMark.AppearsAfterItem;
                list.InsertionMark.Index = -1;
                if (mark < 0 || e.Data?.GetData(typeof(ListViewItem)) is not ListViewItem item) { return; }
                int from = item.Index;
                int to = after ? mark + 1 : mark;
                if (from < to) { to--; }
                MoveTo(from, to);
            };
        }

        void UpdateButtons()
        {
            int i = list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1;
            btnTop.Enabled = btnUp.Enabled = i > 0;
            btnBottom.Enabled = btnDown.Enabled = i >= 0 && i < list.Items.Count - 1;
        }
    }
}
