namespace BeatLedger
{
    /// <summary>
    /// Play history from the local play table (synced from the core's /api/plays). Newest first, filtered by player
    /// (INFINITAS ID), period, play side and title. With a fixed chart it shows that chart's history only (score list double-click).
    /// </summary>
    public sealed class PlayHistoryView : UserControl
    {
        record Column(string Header, int Width, HorizontalAlignment Align, Func<PlayRow, string> Text, Func<PlayRow, IComparable> Key);

        static string N(int? v) => v?.ToString() ?? "";
        const string CommentHeader = "コメント";

        static readonly Column[] Columns = OwnColumns().Concat(Plugins.PluginHost.PlayColumns.Select(p =>
            new Column(p.Header, p.Width, p.Align, p.Text, p.SortKey ?? (r => p.Text(r) ?? "")))).ToArray();

        static Column[] OwnColumns() => new Column[]
        {
            new("日時", 140, HorizontalAlignment.Left, r => r.Time.ToLocalTime().ToString("yyyy/MM/dd HH:mm"), r => r.Time),
            new("画像", 40, HorizontalAlignment.Center, r => ScreenshotStore.Has(r) ? "○" : "", r => ScreenshotStore.Has(r)),
            new("曲名", 230, HorizontalAlignment.Left, r => r.Title, r => r.Title),
            new("アーティスト", 120, HorizontalAlignment.Left, r => r.Chart?.Artist ?? "", r => r.Chart?.Artist ?? ""),
            new("BPM", 70, HorizontalAlignment.Right, r => r.Chart?.Bpm ?? "", r => r.Chart?.BpmMax ?? -1),
            new("登場作品", 120, HorizontalAlignment.Left, r => r.Chart?.SeriesName ?? "", r => r.Chart?.SeriesNo ?? -1),
            new("譜面", 50, HorizontalAlignment.Left, r => r.DifficultyLabel, r => r.DifficultyLabel),
            /* DOUBLE BATTLE category (DoubleBattle) */
            new("DB部門", 60, HorizontalAlignment.Left, r => r.DbCategory == null ? "" : DoubleBattle.Name(r.DbCategory),
                r => r.DbCategory == null ? -1 : Array.FindIndex(DoubleBattle.Categories, c => c.code == r.DbCategory)),
            new("Lv", 35, HorizontalAlignment.Right, r => N(r.Level), r => r.Level ?? -1),
            new("クリアランプ", 120, HorizontalAlignment.Left, r => ColumnLayout.ClearMarkText(r.LampName), r => Array.IndexOf(Names.ClearMarks, r.LampName)),
            new(ColumnLayout.DjShort, 60, HorizontalAlignment.Left, r => r.Grade, r => Array.IndexOf(Names.DjLevels, r.Grade)),
            new("EXスコア", 70, HorizontalAlignment.Right, r => N(r.ExScore), r => r.ExScore ?? -1),
            new("ミス", 45, HorizontalAlignment.Right, r => r.MissCount?.ToString() ?? "-", r => r.MissCount ?? int.MaxValue),
            /* The player's comment (PlayComments), on one line */
            new(CommentHeader, 180, HorizontalAlignment.Left, r => r.CommentLine, r => r.CommentLine),
            new("PG", 45, HorizontalAlignment.Right, r => N(r.PGreat), r => r.PGreat ?? -1),
            new("GR", 45, HorizontalAlignment.Right, r => N(r.Great), r => r.Great ?? -1),
            new("GD", 40, HorizontalAlignment.Right, r => N(r.Good), r => r.Good ?? -1),
            new("BD", 40, HorizontalAlignment.Right, r => N(r.Bad), r => r.Bad ?? -1),
            new("PR", 40, HorizontalAlignment.Right, r => N(r.Poor), r => r.Poor ?? -1),
            new("CB", 40, HorizontalAlignment.Right, r => N(r.ComboBreak), r => r.ComboBreak ?? -1),
            new("FAST", 45, HorizontalAlignment.Right, r => N(r.Fast), r => r.Fast ?? -1),
            new("SLOW", 45, HorizontalAlignment.Right, r => N(r.Slow), r => r.Slow ?? -1),
            new("ゲージ", 50, HorizontalAlignment.Right, r => r.GaugePercent.HasValue ? r.GaugePercent + "%" : "", r => r.GaugePercent ?? -1),
            new("途中終了", 60, HorizontalAlignment.Left, PlayEnd.Label, PlayEnd.Label),
            /* The result screen's DEAD / MEASURE: sorted by the notes left */
            new("終了位置", 120, HorizontalAlignment.Left, r => r.EndText, r => r.EndNote is int n && r.Notes is int all ? all - n : int.MaxValue),
            /* Notes taken out by AUTO SCRATCH / LEGACY NOTE (AssistNotes, from the chart the core read) */
            new("ノーツ", 50, HorizontalAlignment.Right, r => N(r.Notes), r => r.Notes ?? -1),
            new("アシスト除外", 130, HorizontalAlignment.Left, r => r.Assisted?.Label ?? "", r => r.Assisted?.Removed ?? -1),
            new("正味ノーツ", 70, HorizontalAlignment.Right, r => r.Assisted is { } a ? (a.Estimated ? "≈" : "") + a.Net : "", r => r.Assisted?.Net ?? -1),
            new("オプション", 230, HorizontalAlignment.Left, r => r.Options, r => r.Options),
            new("プレイヤー", 130, HorizontalAlignment.Left, r => Names.FormatInfinitasId(r.InfinitasId), r => r.InfinitasId ?? ""),
            /* Not play data */
            new("クリアレート", 80, HorizontalAlignment.Right, r => r.Chart?.ClearRate is double v ? v.ToString("F2") + "%" : "", r => r.Chart?.ClearRate ?? -1),
            new("追加日", 80, HorizontalAlignment.Left, r => Names.AddedDate(r.Chart?.AddedVersion), r => r.Chart?.AddedVersion ?? ""),
        };

        readonly ListView list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        readonly ComboBox player = DropDownFit.Attach(new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 });
        readonly ComboBox period = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
        /// <summary>From / to day of the period (both ends included). Unchecked = open. Typed or picked from the calendar</summary>
        readonly DateTimePicker fromDay = DayPicker(), toDay = DayPicker();
        bool settingDays;
        const int PeriodCustom = 4;
        readonly ComboBox side = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
        readonly TextBox search = new() { Width = 200, PlaceholderText = "曲名で絞り込み" };
        readonly Label summary = new() { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
        readonly string fixedSong, fixedDifficulty, fixedDbCategory;
        ScoreDatabase db;
        /* The sort column by header (日時 is required, so always there) */
        string sortHeader = "日時";
        bool sortDescending = true;
        /* The columns shown, as chosen in the 表示設定 window */
        Column[] columns;

        /* The song information (ScoreDatabase.AttachCharts): off at first, read only when one of them is shown */
        static readonly HashSet<string> ChartInfoColumns = new() { "アーティスト", "BPM", "登場作品", "クリアレート", "追加日" };

        static readonly ColumnSet<Column> PlaySet = new("plays", "プレー履歴", c => c.Header)
        {
            Required = new HashSet<string> { "日時", "曲名", "譜面", "Lv", "クリアランプ", ColumnLayout.DjShort, "EXスコア" },
            Off = new HashSet<string>(ChartInfoColumns) { "アシスト除外", "正味ノーツ", "プレイヤー" },
            Columns = () => Columns,
        };

        Column SortColumn => columns.FirstOrDefault(c => c.Header == sortHeader) ?? columns.First(c => c.Header == "日時");

        void SetColumns()
        {
            columns = PlaySet.Shown(Columns);
            list.BeginUpdate();
            list.Items.Clear();
            list.Columns.Clear();
            foreach (var c in columns) { ColumnLayout.AddColumn(list, c.Header, c.Width, c.Align); }
            list.EndUpdate();
        }

        void OpenDisplaySettings() => ColumnLayout.Open(FindForm(), "プレー履歴", new[] { PlaySet }, 0, ColumnLayout.ClearMarkOption);

        void LayoutChanged()
        {
            SetColumns();
            Reload();
        }

        /// <param name="songId">With a chart: show only that chart's plays (all periods)</param>
        /// <param name="dbCategory">With a chart: its DOUBLE BATTLE plays of that category instead of the chart's own</param>
        public PlayHistoryView(string songId = null, string difficulty = null, string dbCategory = null)
        {
            fixedSong = songId;
            fixedDifficulty = difficulty;
            fixedDbCategory = dbCategory;
            Dock = DockStyle.Fill;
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
            ColumnLayout.AttachHeaderDrag(list, () => PlaySet, i => columns != null && i < columns.Length ? columns[i].Header : null);
            TableCopy.Attach(list, new ToolStripMenuItem("リザルト画像を開く", null, (_, _) => OpenScreenshot()) { ShortcutKeyDisplayString = "Enter" },
                miKeep, miDelete, miComment);
            Plugins.PluginHost.AddRowMenu(list.ContextMenuStrip, Plugins.PluginHost.PlayMenuItems,
                () => list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as PlayRow : null, FindForm);
            ColumnLayout.AddMenu(list, OpenDisplaySettings);
            ColumnLayout.Changed += LayoutChanged;
            Disposed += (_, _) => ColumnLayout.Changed -= LayoutChanged;
            list.ContextMenuStrip.Opening += (_, _) =>
            {
                miDelete.Enabled = list.SelectedItems.Cast<ListViewItem>().Any(i => i.Tag is PlayRow r && ScreenshotStore.Has(r));
                miKeep.Enabled = ScreenshotStore.AvailableKnown && list.SelectedItems.Cast<ListViewItem>().Any(i => i.Tag is PlayRow r && !ScreenshotStore.Has(r));
                miComment.Enabled = list.SelectedItems.Count > 0;
            };
            list.DoubleClick += (_, _) => OpenScreenshot();
            list.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter) { OpenScreenshot(); e.Handled = true; }
                else if (e.KeyCode == Keys.F2) { EditComment(); e.Handled = true; }
            };

            period.Items.AddRange(new object[] { "今日", "7日間", "30日間", "全期間", "期間指定" });
            period.SelectedIndex = fixedSong == null ? 1 : 3;
            ShowPeriodDays();
            side.Items.AddRange(new object[] { "すべて", "SP", "DP", "DB" });
            side.SelectedIndex = 0;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
            void Add(string label, Control c)
            {
                top.Controls.Add(new Label { Text = label, AutoSize = true, Padding = new Padding(6, 6, 0, 0) });
                top.Controls.Add(c);
            }
            Add("プレイヤー:", player);
            if (fixedSong == null)
            {
                Add("期間:", period);
                top.Controls.Add(fromDay);
                top.Controls.Add(new Label { Text = "〜", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
                top.Controls.Add(toDay);
                Add("種別:", side);
                Add("", search);
            }
            player.SelectedIndexChanged += (_, _) => Reload();
            period.SelectedIndexChanged += (_, _) => { ShowPeriodDays(); Reload(); };
            foreach (var picker in new[] { fromDay, toDay })
            {
                /* Changing a day switches to 期間指定 */
                picker.ValueChanged += (_, _) =>
                {
                    if (settingDays) { return; }
                    if (period.SelectedIndex != PeriodCustom) { settingDays = true; period.SelectedIndex = PeriodCustom; settingDays = false; }
                    Reload();
                };
            }
            side.SelectedIndexChanged += (_, _) => Reload();
            search.TextChanged += (_, _) => Reload();

            Controls.Add(list);
            Controls.Add(summary);
            top.Controls.Add(ColumnLayout.Button(OpenDisplaySettings, new Padding(12, 2, 3, 2)));
            Controls.Add(top);
        }

        /// <summary>Refresh the player list and the rows (called after a sync, and by the filters)</summary>
        public void Reload(ScoreDatabase database)
        {
            db = database;
            PlayerItem.Fill(player, db);
            Reload();
        }

        static DateTimePicker DayPicker() => new()
        {
            Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy/MM/dd", Width = 120, ShowCheckBox = true, Margin = new Padding(3, 3, 0, 3),
        };

        /// <summary>Days of the period chosen in the list (local days, both included), null = open</summary>
        (DateTime? from, DateTime? to) PresetDays() => period.SelectedIndex switch
        {
            0 => (DateTime.Today, DateTime.Today),
            1 => (DateTime.Today.AddDays(-6), DateTime.Today),
            2 => (DateTime.Today.AddDays(-29), DateTime.Today),
            _ => (null, null),
        };

        /// <summary>Show the chosen period in the day pickers (期間指定 keeps what is there)</summary>
        void ShowPeriodDays()
        {
            if (period.SelectedIndex == PeriodCustom || settingDays) { return; }
            var (from, to) = PresetDays();
            settingDays = true;
            fromDay.Value = from ?? DateTime.Today;
            fromDay.Checked = from.HasValue;
            toDay.Value = to ?? DateTime.Today;
            toDay.Checked = to.HasValue;
            settingDays = false;
        }

        void Reload()
        {
            if (db == null || player.SelectedItem == null || settingDays) { return; }
            DateTime? from = null, to = null;
            if (fixedSong == null)
            {
                if (period.SelectedIndex == PeriodCustom)
                {
                    from = fromDay.Checked ? fromDay.Value.Date : null;
                    to = toDay.Checked ? toDay.Value.Date : null;
                }
                else { (from, to) = PresetDays(); }
            }
            var rows = db.GetPlays(((PlayerItem)player.SelectedItem).Id, from?.ToUniversalTime(),
                fixedSong != null || side.SelectedIndex == 0 ? null : (string)side.SelectedItem,
                fixedSong == null ? search.Text : null, fixedSong, fixedDifficulty, to?.AddDays(1).ToUniversalTime(), fixedDbCategory);
            if (columns.Any(c => ChartInfoColumns.Contains(c.Header))) { db.AttachCharts(rows); }
            list.BeginUpdate();
            list.Items.Clear();
            list.Items.AddRange(rows.Select(r =>
            {
                var item = new ListViewItem(columns[0].Text(r) ?? "") { Tag = r };
                ChartColors.Paint(item, item.SubItems[0], columns[0].Header, r.DifficultyLabel);
                foreach (var c in columns.Skip(1)) { ChartColors.Paint(item, item.SubItems.Add(c.Text(r) ?? ""), c.Header, r.DifficultyLabel); }
                return item;
            }).ToArray());
            list.ListViewItemSorter = new Comparer(SortColumn, sortDescending);
            list.EndUpdate();
            var days = rows.Select(r => r.Time.ToLocalTime().Date).Distinct().Count();
            summary.Text = $"{rows.Count} プレー（{days} 日）" +
                (fixedSong == null ? "" : rows.Count > 0 ? $"　最高 {ColumnLayout.ExShort} {rows.Max(r => r.ExScore ?? 0)}" : "");
        }

        /// <summary>Every play of every player, newest first, for Excel: the columns shown (all: every column)</summary>
        public ExcelSheet ExportSheet(string name, bool all = false)
        {
            var rows = db?.GetPlays(null, null, null, null, null, null) ?? new List<PlayRow>();
            if (db != null) { db.AttachCharts(rows); }
            var cols = all ? PlaySet.All(Columns) : columns;
            return new ExcelSheet(name, cols.Select(c => c.Header), cols.Select(c => c.Align == HorizontalAlignment.Right),
                rows.Select(r => cols.Select(c => c.Text(r) ?? "").ToArray()));
        }

        void OpenScreenshot()
        {
            if (list.SelectedItems.Count == 0 || !(list.SelectedItems[0].Tag is PlayRow r)) { return; }
            using var dialog = new ScreenshotDialog(r);
            dialog.ShowDialog(FindForm());
            if (dialog.Deleted) { RefreshScreenshots(); }
            else
            {
                if (dialog.CommentChanged) { ShowComment(list.SelectedItems[0]); }
                list.Refresh(); /* The image column may change once it is kept locally */
            }
        }

        void EditComment()
        {
            if (list.SelectedItems.Count == 0 || !(list.SelectedItems[0].Tag is PlayRow r)) { return; }
            if (PlayComments.Edit(FindForm(), r)) { ShowComment(list.SelectedItems[0]); }
        }

        /// <summary>Redraw the comment cell of a row in place (the rows and the scroll position stay)</summary>
        void ShowComment(ListViewItem item)
        {
            int i = Array.FindIndex(columns, c => c.Header == CommentHeader);
            if (i >= 0 && item.Tag is PlayRow r) { item.SubItems[i].Text = r.CommentLine; }
        }

        void KeepPendingScreenshots()
        {
            var rows = list.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).OfType<PlayRow>().ToList();
            if (ScreenshotStore.KeepPending(FindForm(), rows)) { RefreshScreenshots(); }
        }

        void DeleteScreenshot()
        {
            var rows = list.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).OfType<PlayRow>().ToList();
            if (ScreenshotStore.ConfirmDelete(FindForm(), rows)) { RefreshScreenshots(); }
        }

        /// <summary>Redraw the image column after the list of screenshots changed</summary>
        public void RefreshScreenshots()
        {
            if (db != null) { Reload(); }
        }

        sealed class Comparer : System.Collections.IComparer
        {
            readonly Column column;
            readonly bool descending;
            public Comparer(Column column, bool descending) { this.column = column; this.descending = descending; }
            public int Compare(object x, object y)
            {
                var a = (PlayRow)((ListViewItem)x).Tag;
                var b = (PlayRow)((ListViewItem)y).Tag;
                int c = Comparer<IComparable>.Default.Compare(column.Key(a), column.Key(b));
                if (c == 0) { c = a.Time.CompareTo(b.Time); }
                return descending ? -c : c;
            }
        }
    }

    /// <summary>History of one chart in its own window (score list double-click)</summary>
    public sealed class PlayHistoryDialog : Form
    {
        /// <param name="dbCategory">The DOUBLE BATTLE plays of that category (DB tabs of the score list)</param>
        public PlayHistoryDialog(ScoreDatabase db, string songId, string difficulty, string title, string dbCategory = null)
        {
            Text = dbCategory == null ? $"プレー履歴: {title} [{difficulty}]"
                : $"プレー履歴: {title} [DB{difficulty[^1]}・{DoubleBattle.Name(dbCategory)}]";
            Width = 1500;
            Height = 600;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            var view = new PlayHistoryView(songId, difficulty, dbCategory);
            Controls.Add(view);
            view.Reload(db);
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { Close(); } };
        }
    }

    /// <summary>Item of the player combo boxes of the play history tabs (null = every player)</summary>
    internal sealed record PlayerItem(string Id)
    {
        public override string ToString() => Id == null ? "全員" : Names.FormatInfinitasId(Id) + (Id == CurrentPlayer.InfinitasId ? "（今のプレイヤー）" : "");

        /// <summary>Refresh the players of the combo box, keeping the selection (the current player at first)</summary>
        public static void Fill(ComboBox player, ScoreDatabase db) => Fill(player, db.GetPlayers());

        /// <summary>The players of the history (read beforehand, as on the thread pool)</summary>
        public static void Fill(ComboBox player, List<string> ids)
        {
            if (CurrentPlayer.InfinitasId != null && !ids.Contains(CurrentPlayer.InfinitasId)) { ids.Insert(0, CurrentPlayer.InfinitasId); }
            var keep = (player.SelectedItem as PlayerItem)?.Id ?? CurrentPlayer.InfinitasId;
            var items = new List<PlayerItem> { new PlayerItem((string)null) };
            items.AddRange(ids.Select(i => new PlayerItem(i)));
            if (!items.Select(i => i.Id).SequenceEqual(player.Items.Cast<PlayerItem>().Select(i => i.Id)))
            {
                player.BeginUpdate();
                player.Items.Clear();
                player.Items.AddRange(items.ToArray());
                player.EndUpdate();
                player.SelectedItem = items.FirstOrDefault(i => i.Id == keep) ?? items[0];
            }
        }
    }

    /// <summary>INFINITAS ID of the player currently logged in to the game the client is connected to</summary>
    public static class CurrentPlayer
    {
        public static string InfinitasId { get; set; }
    }
}
