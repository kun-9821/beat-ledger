namespace Reflux.ScoreManager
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
        /// <summary>One play that updated at least one of the bests</summary>
        sealed class PbUpdate
        {
            public PlayRow Play;
            public DateTime Local;
            /// <summary>The chart's first play: no earlier play to compare with, or compared with NO PLAY (never played)</summary>
            public bool First;
            public bool Lamp, Ex, Miss;
            /// <summary>The DJ LEVEL went up (always with an EX score update)</summary>
            public bool Grade;
            public string PrevGrade, NewGrade;
            public string PrevLamp;
            /// <summary>The play's lamp as shown here: the play's own, or DAN for a DAN gauge play survived to the end</summary>
            public string NewLamp;
            public int? PrevEx, PrevMiss;
            /// <summary>What the play was compared with: ゲーム / 基準 / 履歴 (empty for a first record)</summary>
            public string Basis = "";
        }

        record Column(string Header, int Width, HorizontalAlignment Align, Func<PbUpdate, string> Text, Func<PbUpdate, IComparable> Key,
            Func<PbUpdate, Color?> Back = null);

        /// <summary>Lamp codes from worst to best</summary>
        /// DAN (段位Gクリア) is this tab's own: a play with the DAN gauge survived to the end. The game keeps no lamp for it (the result
        /// shows NO PLAY), so it isn't a clear lamp anywhere else (no DJ POINT either). It ranks between ASSIST CLEAR and EASY CLEAR
        /// (an assist clear can be the easier one), or between FAILED and ASSIST CLEAR when the option is off (user's choice).
        /// Static, as there is one instance of this view
        static readonly string[] DanAboveAssistOrder = { "NP", "F", "AC", "DAN", "EC", "NC", "HC", "EX", "FC", "PFC" };
        static readonly string[] DanBelowAssistOrder = { "NP", "F", "DAN", "AC", "EC", "NC", "HC", "EX", "FC", "PFC" };
        static string[] LampOrder = DanAboveAssistOrder;
        /// <summary>PFC ranks as FC: INFINITAS keeps a PERFECT as FULLCOMBO, so the game's best stays FC after one</summary>
        static int LampRank(string lamp) => Math.Min(Math.Max(0, Array.IndexOf(LampOrder, lamp)), Array.IndexOf(LampOrder, "FC"));
        static string LampName(string lamp) => lamp == "DAN" ? "段位Gクリア" : lamp != null && Names.LampToClearMark.TryGetValue(lamp, out var n) ? n : lamp ?? "";

        /// <summary>
        /// The lamp of a play for this tab: NO PLAY (or no lamp) with a score and a miss count is a DAN gauge play survived to the end
        /// (a DAN gauge play that ran out of gauge has no miss count, like any play ended prematurely)
        /// </summary>
        static string PlayLamp(PlayRow p) =>
            (p.Lamp == null || p.Lamp == "NP") && !p.PrematureEnd && (p.ExScore ?? 0) > 0 && p.MissCount.HasValue ? "DAN" : p.Lamp;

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

        static string N(int? v) => v?.ToString() ?? "-";

        static readonly string[] GradeOrder = { "F", "E", "D", "C", "B", "A", "AA", "AAA" };
        static readonly Color GradeColor = Color.FromArgb(0xC8, 0xE6, 0xC9);

        /// <summary>DJ LEVEL of an EX score: the k-th level from F needs k/9 of the max (notes × 2). null when unknown</summary>
        static string GradeOf(int? ex, int? notes)
        {
            if (!ex.HasValue || !notes.HasValue || notes <= 0) { return null; }
            int k = 0;
            while (k < 7 && ex.Value * 9 >= notes.Value * 2 * (k + 2)) { k++; }
            return GradeOrder[k];
        }

        static string GradeText(PbUpdate u) => u.Grade && !u.First ? $"{u.PrevGrade} → {u.NewGrade}" : u.NewGrade ?? u.Play.Grade;

        static string LampText(PbUpdate u) => u.Lamp && !u.First ? $"{LampName(u.PrevLamp)} → {LampName(u.NewLamp)}" : LampName(u.NewLamp);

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
            if (u.Grade) { kinds.Add("DJレベル"); }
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
            new("クリアランプ", 230, HorizontalAlignment.Left, LampText, u => LampRank(u.NewLamp),
                u => u.Lamp && LampColors.TryGetValue(u.NewLamp ?? "", out var c) ? c : null),
            new("DJ LEVEL", 90, HorizontalAlignment.Left, GradeText, u => Array.IndexOf(GradeOrder, u.NewGrade ?? u.Play.Grade),
                u => u.Grade ? GradeColor : null),
            new("EXスコア", 140, HorizontalAlignment.Right, ExText, u => u.Play.ExScore ?? -1, u => u.Ex ? ExColor : null),
            new("ミス", 110, HorizontalAlignment.Right, MissText, u => u.Play.MissCount ?? int.MaxValue, u => u.Miss ? MissColor : null),
            new("更新内容", 150, HorizontalAlignment.Left, Kinds, Kinds),
            new("比較元", 55, HorizontalAlignment.Left, u => u.Basis, u => u.Basis),
            new("オプション", 230, HorizontalAlignment.Left, u => u.Play.Options, u => u.Play.Options),
            new("プレイヤー", 130, HorizontalAlignment.Left, u => Names.FormatInfinitasId(u.Play.InfinitasId), u => u.Play.InfinitasId ?? ""),
        };

        readonly TreeView tree = new() { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true };
        readonly ListView list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        readonly ComboBox player = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        readonly ComboBox side = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
        readonly TextBox search = new() { Width = 200, PlaceholderText = "曲名で絞り込み" };
        readonly CheckBox chkLamp = new() { Text = "クリアランプ", AutoSize = true, Checked = true, Padding = new Padding(6, 4, 0, 0) };
        readonly CheckBox chkGrade = new() { Text = "DJレベル", AutoSize = true, Checked = true, BackColor = GradeColor, Padding = new Padding(6, 4, 4, 0) };
        readonly CheckBox chkEx = new() { Text = "EXスコア", AutoSize = true, Checked = true, BackColor = ExColor, Padding = new Padding(6, 4, 4, 0) };
        readonly CheckBox chkMiss = new() { Text = "ミスカウント", AutoSize = true, Checked = true, BackColor = MissColor, Padding = new Padding(6, 4, 4, 0) };
        readonly CheckBox chkFirst = new() { Text = "初記録も含める", AutoSize = true, Checked = false, Padding = new Padding(12, 4, 0, 0) };
        readonly CheckBox chkDanAssist = new() { Text = "ASSIST → 段位Gクリアも更新", AutoSize = true, Padding = new Padding(12, 4, 0, 0) };
        readonly Label summary = new() { Dock = DockStyle.Bottom, Height = 22, Padding = new Padding(4, 4, 0, 0) };
        readonly Button btnBaseline = new() { Text = "基準を取り込む...", AutoSize = true, Margin = new Padding(16, 2, 3, 2) };
        readonly Label baselineInfo = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(2, 7, 0, 0) };
        readonly Font boldFont;
        ScoreDatabase db;
        /// <summary>Every update of the selected player, before the side / title / kind filters</summary>
        List<PbUpdate> updates = new();
        int sortColumn = 0;
        bool sortDescending = true;

        public PbHistoryView(ClientSettings settings)
        {
            Dock = DockStyle.Fill;
            chkDanAssist.Checked = settings.PbDanAboveAssist;
            LampOrder = settings.PbDanAboveAssist ? DanAboveAssistOrder : DanBelowAssistOrder;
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
                LampOrder = chkDanAssist.Checked ? DanAboveAssistOrder : DanBelowAssistOrder;
                try { settings.Save(); } catch { /* the choice still applies until the client is closed */ }
                Reload();
            };
            top.Controls.Add(btnBaseline);
            top.Controls.Add(baselineInfo);
            btnBaseline.Click += (_, _) => ImportBaseline();
            player.SelectedIndexChanged += (_, _) => Reload();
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
        public void Reload(ScoreDatabase database)
        {
            db = database;
            PlayerItem.Fill(player, db);
            Reload();
        }

        void Reload()
        {
            if (db == null || player.SelectedItem == null) { return; }
            var baselines = db.GetBaselines();
            updates = Compute(db.GetPlays(((PlayerItem)player.SelectedItem).Id, null, null, null, null, null), baselines);
            var id = BaselinePlayer();
            baselineInfo.Text = id != null && baselines.takenAt.TryGetValue(id, out var at)
                ? $"基準: {at.ToLocalTime():yyyy/MM/dd HH:mm} 時点のスコア"
                : "基準なし（記録より前の自己ベストは不明）";
            Refill();
        }

        static (string lamp, int? ex, int? miss) Better((string lamp, int? ex, int? miss) a, (string lamp, int? ex, int? miss) b) => (
            LampRank(b.lamp) > LampRank(a.lamp) ? b.lamp : a.lamp,
            (b.ex ?? -1) > (a.ex ?? -1) ? b.ex : a.ex,
            b.miss.HasValue && (!a.miss.HasValue || b.miss < a.miss) ? b.miss : a.miss);

        /// <summary>
        /// Walks the plays oldest first and keeps the best lamp / EX score / miss count by player and chart.
        /// Plays ended prematurely are skipped (the game does not keep them as the best either).
        /// </summary>
        static List<PbUpdate> Compute(List<PlayRow> plays,
            (Dictionary<(string id, string song, string diff), (string lamp, int ex, int? miss)> scores, Dictionary<string, DateTime> takenAt) baselines)
        {
            var best = new Dictionary<(string, string, string), (string lamp, int? ex, int? miss)>();
            var baselined = new HashSet<(string, string, string)>();
            /* Charts with a DAN gauge clear: the game's best (prev_*) never has it, so it is kept here */
            var danCleared = new HashSet<(string, string, string)>();
            var result = new List<PbUpdate>();
            foreach (var p in plays.OrderBy(p => p.Time))
            {
                /* DOUBLE BATTLE / H-RANDOM: the game keeps no best for them, so they are not personal bests (play history only) */
                if (p.PrematureEnd || p.Battle || p.Hran) { continue; }
                var key = (p.InfinitasId, p.SongId, p.Difficulty);
                var lamp = PlayLamp(p);
                bool known = best.TryGetValue(key, out var b);
                string basis = "履歴";
                if (p.PrevLamp != null)
                {
                    /* The game's own best just before the play: includes plays before the history and plays Reflux missed */
                    b = (p.PrevLamp, p.PrevExScore, p.PrevMissCount);
                    if (danCleared.Contains(key) && LampRank(b.lamp) < LampRank("DAN")) { b.lamp = "DAN"; }
                    known = true;
                    basis = "ゲーム";
                    baselined.Add(key);
                }
                else if (!baselined.Contains(key) && baselines.takenAt.TryGetValue(p.InfinitasId, out var at) && p.Time >= at)
                {
                    /* First play of the chart after the baseline: the baseline holds every play before it (charts missing from it were unplayed) */
                    baselined.Add(key);
                    var s = baselines.scores.TryGetValue(key, out var v) ? (v.lamp, (int?)v.ex, v.miss) : ("NP", (int?)0, (int?)null);
                    if (s.Item1 == "NP" && s.Item2 == 0) { s.Item3 = null; }
                    b = known ? Better(b, s) : s;
                    known = true;
                    basis = "基準";
                }
                PbUpdate u;
                if (!known)
                {
                    u = new PbUpdate { First = true, Lamp = LampRank(lamp) > 0, Ex = (p.ExScore ?? 0) > 0, Miss = p.MissCount.HasValue };
                    b = ("NP", null, null);
                    basis = "";
                }
                else
                {
                    u = new PbUpdate
                    {
                        Lamp = LampRank(lamp) > LampRank(b.lamp),
                        Ex = p.ExScore.HasValue && p.ExScore > (b.ex ?? 0),
                        Miss = p.MissCount.HasValue && (!b.miss.HasValue || p.MissCount < b.miss),
                        /* Compared with NO PLAY (never played before, per the game or the baseline): the chart's first play */
                        First = LampRank(b.lamp) == 0 && (b.ex ?? 0) == 0,
                    };
                }
                /* DJ LEVEL from the EX scores (the one compared with has no DJ LEVEL of its own) */
                var newGrade = GradeOf(p.ExScore, p.Notes) ?? p.Grade;
                var prevGrade = GradeOf(b.ex, p.Notes);
                u.Grade = u.Ex && newGrade != null && (u.First ? newGrade != "F"
                    : prevGrade != null && Array.IndexOf(GradeOrder, newGrade) > Array.IndexOf(GradeOrder, prevGrade));
                if (u.Lamp || u.Ex || u.Miss)
                {
                    u.PrevGrade = prevGrade;
                    u.NewGrade = newGrade;
                    u.Play = p;
                    u.Local = p.Time.ToLocalTime();
                    u.PrevLamp = b.lamp;
                    u.NewLamp = lamp;
                    u.PrevEx = b.ex;
                    u.PrevMiss = b.miss;
                    u.Basis = basis;
                    result.Add(u);
                }
                if (u.Lamp && lamp == "DAN") { danCleared.Add(key); }
                best[key] = (u.Lamp ? lamp : b.lamp, u.Ex ? p.ExScore : b.ex, u.Miss ? p.MissCount : b.miss);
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
                    && ((chkLamp.Checked && u.Lamp) || (chkGrade.Checked && u.Grade) || (chkEx.Checked && u.Ex) || (chkMiss.Checked && u.Miss))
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
                + $"　ランプ {rows.Count(u => u.Lamp)}・DJレベル {rows.Count(u => u.Grade)}・スコア {rows.Count(u => u.Ex)}・ミス {rows.Count(u => u.Miss)}"
                + "　比較元: ゲーム＝プレー直前のゲームの自己ベスト／基準＝取り込んだ基準のスコア／履歴＝それまでのプレー";
        }

        /// <summary>Every update of every player, newest first, for Excel</summary>
        public ExcelSheet ExportSheet(string name)
        {
            var rows = db == null ? new List<PbUpdate>()
                : Compute(db.GetPlays(null, null, null, null, null, null), db.GetBaselines()).OrderByDescending(u => u.Play.Time).ToList();
            return new ExcelSheet(name, Columns.Select(c => c.Header), Columns.Select(c => c.Align == HorizontalAlignment.Right),
                rows.Select(u => Columns.Select(c => c.Text(u) ?? "").ToArray()));
        }

        /// <summary>The player a baseline is for: the selected one, else the current player, else the only player of the history</summary>
        string BaselinePlayer()
        {
            if ((player.SelectedItem as PlayerItem)?.Id is string id) { return id; }
            if (CurrentPlayer.InfinitasId != null) { return CurrentPlayer.InfinitasId; }
            var ids = db?.GetPlayers() ?? new List<string>();
            return ids.Count == 1 ? ids[0] : null;
        }

        /// <summary>Take the scores of an older copy of reflux-client.db as the player's baseline</summary>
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
                Title = "基準にする reflux-client.db（以前のコピー）を選ぶ",
                Filter = "Score Manager の DB (*.db)|*.db|すべてのファイル (*.*)|*.*",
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
                    "この時刻より後のプレーは、コアが記録した直前の自己ベストが無ければ、この基準と比べます。" +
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
