namespace Reflux.ScoreManager
{
    /// <summary>
    /// Personal best updates picked from the play table: plays that raised the clear lamp, raised the EX score or lowered the miss count,
    /// against the best of the earlier plays of the same chart (same player). A year / month tree on the left, the updates of the
    /// selected period on the right grouped by day, with the changed values colored.
    /// </summary>
    public sealed class PbHistoryView : UserControl
    {
        /// <summary>One play that updated at least one of the bests</summary>
        sealed class PbUpdate
        {
            public PlayRow Play;
            public DateTime Local;
            /// <summary>The first recorded play of the chart (no earlier play to compare with)</summary>
            public bool First;
            public bool Lamp, Ex, Miss;
            public string PrevLamp;
            public int? PrevEx, PrevMiss;
        }

        record Column(string Header, int Width, HorizontalAlignment Align, Func<PbUpdate, string> Text, Func<PbUpdate, IComparable> Key,
            Func<PbUpdate, Color?> Back = null);

        /// <summary>Lamp codes from worst to best (INFINITAS keeps PFC as FC, kept here for safety)</summary>
        static readonly string[] LampOrder = { "NP", "F", "AC", "EC", "NC", "HC", "EX", "FC", "PFC" };
        static int LampRank(string lamp) => Math.Max(0, Array.IndexOf(LampOrder, lamp));
        static string LampName(string lamp) => lamp != null && Names.LampToClearMark.TryGetValue(lamp, out var n) ? n : lamp ?? "";

        /// <summary>Background of a raised lamp, by the new lamp</summary>
        static readonly Dictionary<string, Color> LampColors = new()
        {
            ["F"] = Color.FromArgb(0xE0, 0xE0, 0xE0),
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

        static string N(int? v) => v?.ToString() ?? "-";

        static string LampText(PbUpdate u) => u.Lamp && !u.First ? $"{LampName(u.PrevLamp)} → {LampName(u.Play.Lamp)}" : LampName(u.Play.Lamp);

        static string ExText(PbUpdate u) => u.Ex && !u.First
            ? $"{N(u.PrevEx)} → {N(u.Play.ExScore)}（+{u.Play.ExScore - (u.PrevEx ?? 0)}）"
            : N(u.Play.ExScore);

        static string MissText(PbUpdate u) => u.Miss && !u.First
            ? u.PrevMiss.HasValue ? $"{u.PrevMiss} → {u.Play.MissCount}（-{u.PrevMiss - u.Play.MissCount}）" : $"- → {u.Play.MissCount}"
            : N(u.Play.MissCount);

        static string Kinds(PbUpdate u)
        {
            var kinds = new List<string>();
            if (u.Lamp) { kinds.Add("ランプ"); }
            if (u.Ex) { kinds.Add("スコア"); }
            if (u.Miss) { kinds.Add("ミス"); }
            return (u.First ? "初記録: " : "") + string.Join("・", kinds);
        }

        static readonly Column[] Columns =
        {
            new("日時", 120, HorizontalAlignment.Left, u => u.Local.ToString("yyyy/MM/dd HH:mm"), u => u.Local),
            new("画像", 40, HorizontalAlignment.Center, u => ScreenshotStore.Has(u.Play) ? "○" : "", u => ScreenshotStore.Has(u.Play)),
            new("曲名", 230, HorizontalAlignment.Left, u => u.Play.Title, u => u.Play.Title),
            new("譜面", 50, HorizontalAlignment.Left, u => u.Play.Difficulty, u => u.Play.Difficulty),
            new("Lv", 35, HorizontalAlignment.Right, u => u.Play.Level?.ToString() ?? "", u => u.Play.Level ?? -1),
            new("クリアランプ", 230, HorizontalAlignment.Left, LampText, u => LampRank(u.Play.Lamp),
                u => u.Lamp && LampColors.TryGetValue(u.Play.Lamp ?? "", out var c) ? c : null),
            new("DJ LEVEL", 70, HorizontalAlignment.Left, u => u.Play.Grade, u => Array.IndexOf(Names.DjLevels, u.Play.Grade)),
            new("EXスコア", 140, HorizontalAlignment.Right, ExText, u => u.Play.ExScore ?? -1, u => u.Ex ? ExColor : null),
            new("ミス", 110, HorizontalAlignment.Right, MissText, u => u.Play.MissCount ?? int.MaxValue, u => u.Miss ? MissColor : null),
            new("更新内容", 150, HorizontalAlignment.Left, Kinds, Kinds),
            new("オプション", 230, HorizontalAlignment.Left, u => u.Play.Options, u => u.Play.Options),
            new("プレイヤー", 130, HorizontalAlignment.Left, u => Names.FormatInfinitasId(u.Play.InfinitasId), u => u.Play.InfinitasId ?? ""),
        };

        readonly TreeView tree = new() { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true };
        readonly ListView list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        readonly ComboBox player = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        readonly ComboBox side = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
        readonly TextBox search = new() { Width = 200, PlaceholderText = "曲名で絞り込み" };
        readonly CheckBox chkLamp = new() { Text = "クリアランプ", AutoSize = true, Checked = true, Padding = new Padding(6, 4, 0, 0) };
        readonly CheckBox chkEx = new() { Text = "EXスコア", AutoSize = true, Checked = true, BackColor = ExColor, Padding = new Padding(6, 4, 4, 0) };
        readonly CheckBox chkMiss = new() { Text = "ミスカウント", AutoSize = true, Checked = true, BackColor = MissColor, Padding = new Padding(6, 4, 4, 0) };
        readonly CheckBox chkFirst = new() { Text = "初記録も含める", AutoSize = true, Checked = false, Padding = new Padding(12, 4, 0, 0) };
        readonly Label summary = new() { Dock = DockStyle.Bottom, Height = 22, Padding = new Padding(4, 4, 0, 0) };
        readonly Font boldFont;
        ScoreDatabase db;
        /// <summary>Every update of the selected player, before the side / title / kind filters</summary>
        List<PbUpdate> updates = new();
        int sortColumn = 0;
        bool sortDescending = true;

        public PbHistoryView()
        {
            Dock = DockStyle.Fill;
            boldFont = new Font(list.Font, FontStyle.Bold);
            foreach (var c in Columns) { list.Columns.Add(c.Header, c.Width, c.Align); }
            list.ColumnClick += (_, e) =>
            {
                sortDescending = sortColumn == e.Column ? !sortDescending : e.Column == 0;
                sortColumn = e.Column;
                list.ListViewItemSorter = new Comparer(Columns[sortColumn], sortDescending);
            };
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(list, true);
            TableCopy.Attach(list,
                new ToolStripMenuItem("リザルト画像を開く", null, (_, _) => OpenScreenshot()) { ShortcutKeyDisplayString = "Enter" },
                new ToolStripMenuItem("この譜面のプレー履歴", null, (_, _) => OpenChartHistory()));
            list.DoubleClick += (_, _) => OpenScreenshot();
            list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { OpenScreenshot(); e.Handled = true; } };

            side.Items.AddRange(new object[] { "SP+DP", "SP", "DP" });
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
            top.Controls.Add(chkEx);
            top.Controls.Add(chkMiss);
            top.Controls.Add(chkFirst);
            player.SelectedIndexChanged += (_, _) => Reload();
            side.SelectedIndexChanged += (_, _) => Refill();
            search.TextChanged += (_, _) => Refill();
            foreach (var chk in new[] { chkLamp, chkEx, chkMiss, chkFirst }) { chk.CheckedChanged += (_, _) => Refill(); }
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
        public void Reload(ScoreDatabase database)
        {
            db = database;
            PlayerItem.Fill(player, db);
            Reload();
        }

        void Reload()
        {
            if (db == null || player.SelectedItem == null) { return; }
            updates = Compute(db.GetPlays(((PlayerItem)player.SelectedItem).Id, null, null, null, null, null));
            Refill();
        }

        /// <summary>
        /// Walks the plays oldest first and keeps the best lamp / EX score / miss count by player and chart.
        /// Plays ended prematurely are skipped (the game does not keep them as the best either).
        /// </summary>
        static List<PbUpdate> Compute(List<PlayRow> plays)
        {
            var best = new Dictionary<(string, string, string), (string lamp, int? ex, int? miss)>();
            var result = new List<PbUpdate>();
            foreach (var p in plays.OrderBy(p => p.Time))
            {
                if (p.PrematureEnd) { continue; }
                var key = (p.InfinitasId, p.SongId, p.Difficulty);
                PbUpdate u;
                if (!best.TryGetValue(key, out var b))
                {
                    u = new PbUpdate { First = true, Lamp = LampRank(p.Lamp) > 0, Ex = (p.ExScore ?? 0) > 0, Miss = p.MissCount.HasValue };
                    b = ("NP", null, null);
                }
                else
                {
                    u = new PbUpdate
                    {
                        Lamp = LampRank(p.Lamp) > LampRank(b.lamp),
                        Ex = p.ExScore.HasValue && p.ExScore > (b.ex ?? 0),
                        Miss = p.MissCount.HasValue && (!b.miss.HasValue || p.MissCount < b.miss),
                    };
                }
                if (u.Lamp || u.Ex || u.Miss)
                {
                    u.Play = p;
                    u.Local = p.Time.ToLocalTime();
                    u.PrevLamp = b.lamp;
                    u.PrevEx = b.ex;
                    u.PrevMiss = b.miss;
                    result.Add(u);
                }
                best[key] = (u.Lamp ? p.Lamp : b.lamp, u.Ex ? p.ExScore : b.ex, u.Miss ? p.MissCount : b.miss);
            }
            return result;
        }

        /// <summary>The updates after the side / title / kind filters</summary>
        List<PbUpdate> Filtered()
        {
            var s = side.SelectedIndex == 0 ? null : (string)side.SelectedItem;
            var text = search.Text.Trim();
            return updates.Where(u =>
                    (chkFirst.Checked || !u.First)
                    && ((chkLamp.Checked && u.Lamp) || (chkEx.Checked && u.Ex) || (chkMiss.Checked && u.Miss))
                    && (s == null || u.Play.Difficulty.StartsWith(s))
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
                int lamps = day.Count(u => u.Lamp), exs = day.Count(u => u.Ex), misses = day.Count(u => u.Miss);
                if (lamps > 0) { parts.Add($"ランプ {lamps}"); }
                if (exs > 0) { parts.Add($"スコア {exs}"); }
                if (misses > 0) { parts.Add($"ミス {misses}"); }
                var g = new ListViewGroup($"{day.Key:yyyy/MM/dd（ddd）}　{day.Count()} 譜面　{string.Join(" / ", parts)}");
                list.Groups.Add(g);
                groups[day.Key] = g;
            }
            list.Items.AddRange(rows.Select(u =>
            {
                var item = new ListViewItem(Columns[0].Text(u)) { Tag = u, UseItemStyleForSubItems = false, Group = groups[u.Local.Date] };
                foreach (var c in Columns.Skip(1))
                {
                    var sub = item.SubItems.Add(c.Text(u) ?? "");
                    if (c.Back?.Invoke(u) is Color back)
                    {
                        sub.BackColor = back;
                        sub.Font = boldFont;
                    }
                }
                return item;
            }).ToArray());
            list.ListViewItemSorter = new Comparer(Columns[sortColumn], sortDescending);
            list.EndUpdate();
            summary.Text = $"{rows.Count} 件（{rows.Select(u => (u.Play.SongId, u.Play.Difficulty)).Distinct().Count()} 譜面・{groups.Count} 日）"
                + $"　ランプ {rows.Count(u => u.Lamp)}・スコア {rows.Count(u => u.Ex)}・ミス {rows.Count(u => u.Miss)}"
                + "　※ プレー履歴に残っているプレーどうしで比べた結果（記録を取り始める前の自己ベストは知らない）";
        }

        /// <summary>Every update of every player, newest first, for Excel</summary>
        public ExcelSheet ExportSheet(string name)
        {
            var rows = db == null ? new List<PbUpdate>() : Compute(db.GetPlays(null, null, null, null, null, null)).OrderByDescending(u => u.Play.Time).ToList();
            return new ExcelSheet(name, Columns.Select(c => c.Header), Columns.Select(c => c.Align == HorizontalAlignment.Right),
                rows.Select(u => Columns.Select(c => c.Text(u) ?? "").ToArray()));
        }

        PbUpdate Selected => list.SelectedItems.Count == 0 ? null : list.SelectedItems[0].Tag as PbUpdate;

        void OpenScreenshot()
        {
            if (Selected is not PbUpdate u) { return; }
            using var dialog = new ScreenshotDialog(u.Play);
            dialog.ShowDialog(FindForm());
            list.Refresh();
        }

        void OpenChartHistory()
        {
            if (Selected is not PbUpdate u || db == null) { return; }
            using var dialog = new PlayHistoryDialog(db, u.Play.SongId, u.Play.Difficulty, u.Play.Title);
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
