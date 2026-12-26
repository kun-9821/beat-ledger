namespace BeatLedger
{
    /// <summary>
    /// DJ LEVEL borders: level k (E = 2 .. AAA = 8) needs EX score × 9 ≥ max × k (max = notes × 2), the same rule as the v_chart / v_rival_chart views
    /// </summary>
    public static class DjLevelBorder
    {
        static readonly string[] Levels = { "", "", "E", "D", "C", "B", "A", "AA", "AAA" };

        /// <summary>Lowest EX score of level k</summary>
        public static int Border(int notes, int k) => (notes * 2 * k + 8) / 9;

        /// <summary>The next DJ LEVEL above the score (MAX above AAA) and the EX score short of it (0 at MAX), null when the notes are unknown</summary>
        public static (string level, int gap)? Next(int ex, int notes)
        {
            if (notes <= 0) { return null; }
            int max = notes * 2;
            for (int k = 2; k <= 8; k++)
            {
                if (ex * 9 < max * k) { return (Levels[k], Border(notes, k) - ex); }
            }
            return ("MAX", Math.Max(0, max - ex));
        }

        static bool Played(ChartRow r) => r.ClearMark != "NO PLAY" && r.ClearMark != "LOCKED" && r.ClearMark != "NOT DISPLAYED";

        /// <summary>Header of the column with Text / Key (the game's "AA+100" / "AAA-50")</summary>
        public const string Header = "DJ LEVEL±";

        /// <summary>
        /// Like the game: the DJ LEVEL the score is nearer to, with the EX score above it ("AA+100") or short of it ("AAA-50").
        /// The half way point between two levels goes to the upper one ("MAX-" from 17/18 of the maximum). F is from 0, E from 2/9.
        /// "MAX" at MAX (MAX±0), "" when not played or the notes are unknown
        /// </summary>
        public static string Text(ChartRow r)
        {
            if (!Played(r) || r.ExScore is not int ex || r.Notes <= 0) { return ""; }
            int max = r.Notes * 2;
            if (ex >= max) { return "MAX"; }
            int k = 8;
            while (k >= 2 && ex * 9 < max * k) { k--; } /* current level k (2 E .. 8 AAA), below 2 is F */
            int low = k >= 2 ? k : 0;   /* level borders in ninths: F 0, E 2 .. AAA 8, MAX 9 */
            int high = k >= 2 ? k + 1 : 2;
            string Name(int ninths) => ninths == 0 ? "F" : ninths == 9 ? "MAX" : Levels[ninths];
            int Ex(int ninths) => ninths == 9 ? max : ninths == 0 ? 0 : Border(r.Notes, ninths);
            return ex * 18 >= max * (low + high) ? $"{Name(high)}-{Ex(high) - ex}" : $"{Name(low)}+{ex - Ex(low)}";
        }

        /// <summary>Sort key: the EX score short of the next DJ LEVEL, MAX reached and not played last</summary>
        public static int Key(ChartRow r) =>
            !Played(r) || r.ExScore is not int ex || Next(ex, r.Notes) is not var (_, gap) ? int.MaxValue : gap == 0 ? int.MaxValue - 1 : gap;

        /// <summary>AAA past the half way to MAX ("MAX-"), shown in its own color</summary>
        public static bool IsMaxMinus(ChartRow r) =>
            r.DjLevel == "AAA" && r.ExScore is int ex && r.Notes > 0 && ex * 18 >= r.Notes * 2 * 17;

        /// <summary>Text color of an AAA past "MAX-" (the folder lamp uses the same)</summary>
        public static readonly Color MaxMinusColor = Color.FromArgb(230, 120, 0);
    }

    /// <summary>
    /// 狙い目 tab: AC version and threshold settings on top, SP / DP sub tabs below (one TargetView each)
    /// </summary>
    public sealed class TargetTab : UserControl
    {
        readonly ClientSettings settings;
        readonly ComboBox versionBox = DropDownFit.Attach(new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 });
        readonly TargetView sp = new("SP") { Dock = DockStyle.Fill };
        readonly TargetView dp = new("DP") { Dock = DockStyle.Fill };
        ScoreDatabase db;
        bool filling;

        sealed record VersionItem(int No, string Text)
        {
            public override string ToString() => Text;
        }

        /// <summary>Version number of the "AC歴代自己ベスト" item: the best of all imported arcade versions</summary>
        public const int AllVersions = 0;
        const string AllVersionsName = "AC歴代自己ベスト";

        internal static string VersionName(int no) =>
            no == AllVersions ? AllVersionsName : Names.DefaultSeries.FirstOrDefault(s => s.no == no).name ?? $"Ver.{no}";

        const string AcHelp =
            "AC再現は、[AC比較] タブで取り込んだ AC のスコア CSV（KONAMI のサイトからダウンロードしたもの）と比べます。\n" +
            "メニューの「ファイル」→「AC のスコアCSV」の「CSVを取り込む...」「フォルダから取り込む...」で取り込んでください（手で入力・修正もできます）。\n\n" +
            "AC歴代自己ベスト: 取り込んだすべてのバージョンのうち一番良いクリアマーク（ミスカウントも一番少ないもの）と比べます。\n" +
            "途中のバージョンで削除曲のクリアマークが消えたり、前作のほうがスコアが良かったりする分も拾います";

        int? SelectedVersion => (versionBox.SelectedItem as VersionItem)?.No;

        public TargetTab(ClientSettings settings)
        {
            this.settings = settings;
            var btnSettings = new Button { Text = "閾値の設定...", AutoSize = true, Margin = new Padding(16, 3, 3, 3) };
            btnSettings.Click += (_, _) =>
            {
                using var dialog = new TargetSettingsDialog(settings.Targets);
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) { return; }
                settings.Targets = dialog.Values;
                try { settings.Save(); } catch { /* kept until the client is closed */ }
                ShowAll();
            };
            versionBox.SelectedIndexChanged += (_, _) =>
            {
                if (filling) { return; }
                settings.TargetAcVersion = SelectedVersion == AllVersions ? null : SelectedVersion;
                try { settings.Save(); } catch { }
                ShowAll();
            };

            var chkDan = new CheckBox { Text = "段位Gクリア", AutoSize = true, Checked = settings.ShowDanClear, Padding = new Padding(12, 5, 0, 0) };
            new ToolTip { AutoPopDelay = 30000 }.SetToolTip(chkDan,
                "段位ゲージで完走した譜面（ゲームのランプは NO PLAY・FAILED のまま）を「段位Gクリア」として、FAILED と ASSIST CLEAR の間に置きます。\n" +
                "「段位G狙い」（FAILED で、ミスカウントが閾値以内の譜面）を足し、クリアマークの列も「段位Gクリア」にします。\n" +
                "プレー履歴から決めるので、記録の無いプレーは分かりません。曲スコア一覧の「段位Gクリア」と同じ設定です");
            chkDan.CheckedChanged += (_, _) => DanClearOption.Set(settings, chkDan.Checked);
            DanClearOption.Changed += on => { chkDan.Checked = on; ShowAll(); };

            /* How to get arcade scores: a "!" mark beside the version box instead of a wrapping text */
            var help = new HelpMark(AcHelp) { Margin = new Padding(4, 6, 0, 0) };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2), WrapContents = false };
            bar.Controls.AddRange(new Control[]
            {
                new Label { Text = "AC再現で比べる AC のバージョン:", AutoSize = true, Padding = new Padding(4, 7, 0, 0) }, versionBox, help, btnSettings, chkDan,
                ColumnLayout.Button(() => TargetView.OpenDisplaySettings(FindForm()), new Padding(12, 3, 3, 3)),
                new Label
                {
                    AutoSize = true, Padding = new Padding(8, 7, 0, 0), ForeColor = SystemColors.GrayText,
                    Text = "自分のスコア（Reflux API Server が読んでいるプレイヤー）から、あと少しで届く譜面を出します。ランプ狙いはプレー済みの譜面だけ。PERFECT は FC と同じ",
                },
            });

            var tabs = new TabControl { Dock = DockStyle.Fill };
            var spPage = new TabPage("SP");
            spPage.Controls.Add(sp);
            var dpPage = new TabPage("DP");
            dpPage.Controls.Add(dp);
            tabs.TabPages.Add(spPage);
            tabs.TabPages.Add(dpPage);
            Controls.Add(tabs);
            Controls.Add(bar);
        }

        public async Task ReloadAsync(ScoreDatabase database)
        {
            db = database;
            var imports = await db.ReadAsync(db.GetAcImports);
            filling = true;
            var keep = SelectedVersion ?? settings.TargetAcVersion ?? AllVersions;
            versionBox.BeginUpdate();
            versionBox.Items.Clear();
            if (imports.Count > 0)
            {
                versionBox.Items.Add(new VersionItem(AllVersions, $"{AllVersionsName}（{imports.Select(i => i.VersionNo).Distinct().Count()} バージョン）"));
            }
            foreach (var g in imports.GroupBy(i => i.VersionNo).OrderByDescending(g => g.Key))
            {
                versionBox.Items.Add(new VersionItem(g.Key, $"{VersionName(g.Key)}（{string.Join("・", g.Select(i => i.Side).OrderByDescending(s => s))}）"));
            }
            versionBox.EndUpdate();
            var items = versionBox.Items.Cast<VersionItem>().ToList();
            versionBox.SelectedItem = items.FirstOrDefault(i => i.No == keep) ?? items.FirstOrDefault();
            filling = false;
            await ShowAllAsync();
        }

        void ShowAll() => _ = ShowAllAsync();

        Task ShowAllAsync()
        {
            if (db == null) { return Task.CompletedTask; }
            var ver = SelectedVersion;
            var name = ver == null ? null : VersionName(ver.Value);
            bool dan = settings.ShowDanClear;
            return Task.WhenAll(sp.ReloadAsync(db, settings.Targets, ver, name, dan), dp.ReloadAsync(db, settings.Targets, ver, name, dan));
        }

        public IEnumerable<(string, string)> ExportInfo()
        {
            var t = settings.Targets;
            yield return ("DJ LEVEL狙い", $"AAA-{t.Aaa}・AA-{t.Aa}・A-{t.A} 以内");
            yield return ("クリアランプ狙い（閾値）", $"FC: ComboBreak {t.FullComboCb} 以内またはミスカウント {t.FullComboMiss} 以内、ミスカウント EXHARD {t.ExHard}・HARD {t.Hard}・CLEAR {t.Clear}・EASY {t.Easy}・ASSIST {t.Assist} 以内" + (settings.ShowDanClear ? $"、段位G {t.Dan} 以内" : ""));
            yield return ("クリアランプ狙い（途中落ち）", $"HARD・EX HARD ゲージで落ちたプレー（アシスト・DB・H-RAN を除く）のうち、ノーツの {t.DeadReachPercent}% 以上まで行ったもの。Hard狙いには EX HARD で落ちたプレーも含む");
            yield return ("クリアランプ狙い（AC再現）", SelectedVersion is int v
                ? v == AllVersions ? $"{AllVersionsName}（取り込んだ全バージョンで一番良いクリアマーク）" : $"AC {VersionName(v)}"
                : "AC のスコアが未取り込み");
        }

        public IEnumerable<ExcelSheet> ExportSheets(bool all = false) => new[] { sp.ExportSheet("SP", all), dp.ExportSheet("DP", all) };
    }

    /// <summary>
    /// One play side of the 狙い目 tab: the target lists (with their counts) on the left, the charts of the selected one on the right
    /// </summary>
    public sealed class TargetView : UserControl
    {
        enum Kind { DjLevel, Lamp, AcLamp, Dead }

        /// <summary>One chart in a target list; Ac only for arcade lamp targets, Dead only for 途中落ち</summary>
        sealed record TargetRow(ChartRow Chart, AcChartRow Ac, DeadPlay Dead = null);

        sealed record Category(string Key, string Group, string Name, Kind Kind, List<TargetRow> Rows);

        record Column(string Header, int Width, HorizontalAlignment Align, Func<TargetRow, string> Text, Func<TargetRow, IComparable> Key);

        static bool Played(ChartRow r) => r.ClearMark != "NO PLAY" && r.ClearMark != "LOCKED" && r.ClearMark != "NOT DISPLAYED";

        /// <summary>Clear lamp rank 0 (NO PLAY, LOCKED, NOT DISPLAYED), 1 FAILED .. 7 FULL COMBO / PERFECT (as ScoreListView.MyRank)</summary>
        static int Rank(ChartRow r)
        {
            int i = Array.IndexOf(Names.ClearMarks, r.ClearMark);
            return i < 3 ? 0 : Math.Min(i - 2, 7);
        }

        static readonly Column[] HeadColumns =
        {
            new("曲名", 260, HorizontalAlignment.Left, t => t.Chart.Title, t => t.Chart.Title),
            new("アーティスト", 120, HorizontalAlignment.Left, t => t.Chart.Artist, t => t.Chart.Artist),
            new("BPM", 70, HorizontalAlignment.Right, t => t.Chart.Bpm, t => t.Chart.BpmMax),
            new("譜面", 95, HorizontalAlignment.Left, t => ColumnLayout.ChartTypeText(ColumnLayout.TargetTab, t.Chart.ChartType), t => Array.IndexOf(Names.ChartTypeOrder, t.Chart.ChartType)),
            new("Lv", 40, HorizontalAlignment.Right, t => t.Chart.Level.ToString(), t => t.Chart.Level),
            new("登場作品", 120, HorizontalAlignment.Left, t => t.Chart.SeriesName, t => t.Chart.SeriesNo),
            new("クリアレート", 80, HorizontalAlignment.Right, t => t.Chart.ClearRate is double v ? v.ToString("F2") + "%" : "", t => t.Chart.ClearRate ?? -1),
            new("追加日", 80, HorizontalAlignment.Left, t => Names.AddedDate(t.Chart.AddedVersion), t => t.Chart.AddedVersion ?? ""),
            new("クリアマーク", 120, HorizontalAlignment.Left, t => ColumnLayout.ClearMarkText(t.Chart.DanClear ? ScoreDatabase.DanClearName : t.Chart.ClearMark),
                t => t.Chart.DanClear ? Array.IndexOf(Names.ClearMarks, "FAILED") * 2 + 1 : Array.IndexOf(Names.ClearMarks, t.Chart.ClearMark) * 2),
            new(ColumnLayout.DjShort, 60, HorizontalAlignment.Left, t => t.Chart.DjLevel, t => Array.IndexOf(Names.DjLevels, t.Chart.DjLevel)),
            new("EXスコア", 70, HorizontalAlignment.Right, t => Played(t.Chart) ? t.Chart.ExScore?.ToString() : "", t => t.Chart.ExScore ?? -1),
        };

        static readonly Column[] TailColumns =
        {
            new(DjLevelBorder.Header, 80, HorizontalAlignment.Left, t => DjLevelBorder.Text(t.Chart), t => DjLevelBorder.Key(t.Chart)),
            new("ミスカウント", 80, HorizontalAlignment.Right, t => Played(t.Chart) ? (t.Chart.MissCount?.ToString() ?? "-") : "", t => t.Chart.MissCount ?? int.MaxValue),
            new("最少CB", 60, HorizontalAlignment.Right, t => t.Chart.BestComboBreak?.ToString() ?? "", t => t.Chart.BestComboBreak ?? int.MaxValue),
            new("クリア/プレー", 85, HorizontalAlignment.Right, t => t.Chart.PlayCount > 0 ? $"{t.Chart.ClearCount}/{t.Chart.PlayCount}" : "", t => t.Chart.PlayCount ?? -1),
        };

        static readonly Column[] AcColumns =
        {
            new("ACのクリアマーク", 120, HorizontalAlignment.Left, t => ColumnLayout.ClearMarkText(t.Ac?.AcClearMark) ?? "", t => t.Ac?.AcRank ?? -1),
            new("ACのミスカウント", 100, HorizontalAlignment.Right,
                t => t.Ac?.AcMissCount is int m && m >= 0 ? m.ToString() : t.Ac == null ? "" : "-", t => t.Ac?.AcMissCount is int m && m >= 0 ? m : int.MaxValue),
            /* 0 is a lamp carried over from the previous version without a play: blank as in AC比較 */
            new("ACのEXスコア", 85, HorizontalAlignment.Right, t => t.Ac?.AcExScore is int ex && ex > 0 ? ex.ToString() : "", t => t.Ac?.AcExScore ?? -1),
            new("ACのクリアマークの作品", 140, HorizontalAlignment.Left, t => t.Ac == null ? "" : TargetTab.VersionName(t.Ac.AcVer), t => t.Ac?.AcVer ?? -1),
        };

        static readonly Column[] DeadColumns =
        {
            new("到達", 65, HorizontalAlignment.Right, t => t.Dead == null ? "" : (t.Dead.Reach * 100).ToString("F1") + "%", t => t.Dead?.Reach ?? -1),
            new("終了位置", 130, HorizontalAlignment.Left, t => t.Dead?.EndText ?? "", t => t.Dead?.Reach ?? -1),
            new("ゲージ", 70, HorizontalAlignment.Left, t => t.Dead?.Gauge ?? "", t => t.Dead?.Gauge ?? ""),
            new("落ちた日時", 115, HorizontalAlignment.Left, t => t.Dead?.Time.ToString("yyyy/MM/dd HH:mm") ?? "", t => t.Dead?.Time ?? DateTime.MinValue),
        };

        static Column[] ColumnsOf(Kind kind) => kind switch
        {
            Kind.Dead => HeadColumns.Concat(DeadColumns).Concat(TailColumns).ToArray(),
                        Kind.AcLamp => HeadColumns.Concat(TailColumns).Concat(AcColumns).ToArray(),
            _ => HeadColumns.Concat(TailColumns).ToArray(),
        };

        static readonly Column[] ExportColumns = HeadColumns.Concat(DeadColumns).Concat(TailColumns).Concat(AcColumns).ToArray();

        /// <summary>The columns of every list in one set (表示設定): each list shows those of its kind, in the order chosen</summary>
        static readonly ColumnSet<Column> TargetSet = new("target", "狙い目", c => c.Header)
        {
            Required = new HashSet<string> { "曲名", "譜面", "Lv", "クリアマーク", ColumnLayout.DjShort, "EXスコア" },
            Off = new HashSet<string> { "アーティスト", "BPM", "登場作品", "追加日" },
            Note = c => AcColumns.Contains(c) ? "AC再現の一覧のみ" : DeadColumns.Contains(c) ? "途中落ちの一覧のみ" : null,
            Columns = () => ExportColumns,
        };

        /// <summary>The 表示設定 window of the tab (SP and DP share the columns)</summary>
        public static void OpenDisplaySettings(IWin32Window owner) =>
            ColumnLayout.Open(owner, "狙い目", new[] { TargetSet }, 0, ColumnLayout.ShortChartTypeOption(ColumnLayout.TargetTab), ColumnLayout.ClearMarkOption);

        void LayoutChanged()
        {
            shownKind = null;
            ShowSelected();
        }

        readonly string playSide;
        readonly TreeView tree = new() { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true };
        readonly ListView list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, HideSelection = false };
        readonly Label summary = new() { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
        List<Category> categories = new();
        Column[] columns = Array.Empty<Column>();
        Kind? shownKind;
        int sortColumn = -1;
        bool sortDescending;
        ScoreDatabase db;

        public TargetView(string playSide)
        {
            this.playSide = playSide;
            tree.AfterSelect += (_, _) => ShowSelected();
            list.ColumnClick += (_, e) =>
            {
                sortDescending = sortColumn == e.Column && !sortDescending;
                sortColumn = e.Column;
                list.ListViewItemSorter = new RowComparer(columns[sortColumn], sortDescending);
            };
            list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { OpenHistory(); e.Handled = true; } };
            list.DoubleClick += (_, _) => OpenHistory();
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(list, true);
            ColumnLayout.AttachHeaderDrag(list, () => TargetSet, i => i < columns.Length ? columns[i].Header : null);
            TableCopy.Attach(list, new ToolStripMenuItem("この譜面のプレー履歴", null, (_, _) => OpenHistory()) { ShortcutKeyDisplayString = "Enter" });
            ColumnLayout.AddMenu(list, () => OpenDisplaySettings(FindForm()));
            ColumnLayout.Changed += LayoutChanged;
            Disposed += (_, _) => ColumnLayout.Changed -= LayoutChanged;

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(list);
            right.Controls.Add(summary);
            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(right);
            Controls.Add(split);
            HandleCreated += (_, _) => split.SplitterDistance = 300;
        }

        void OpenHistory()
        {
            if (db == null || list.SelectedItems.Count == 0 || list.SelectedItems[0].Tag is not TargetRow t) { return; }
            using var dialog = new PlayHistoryDialog(db, t.Chart.SongId, t.Chart.Difficulty, t.Chart.Title);
            dialog.ShowDialog(FindForm());
        }

        /// <param name="acVer">Arcade version for the AC再現 lists, null when no arcade score is imported</param>
        int generation;

        /// <summary>Reads and sorts the targets on the thread pool, then shows them</summary>
        public async Task ReloadAsync(ScoreDatabase database, TargetThresholds t, int? acVer, string acName, bool dan)
        {
            db = database;
            int asked = ++generation;
            var me = CurrentPlayer.InfinitasId;
            List<Category> built;
            try { built = await db.ReadAsync(() => Read(me, t, acVer, acName, dan)); }
            catch (Exception) { return; }
            if (asked != generation || IsDisposed) { return; }
            categories = built;
            RebuildTree();
        }

        List<Category> Read(string me, TargetThresholds t, int? acVer, string acName, bool dan)
        {
            var charts = db.GetCharts(playSide, null);
            /* The scores are the core's current player's; combo breaks come from that player's plays */
            var players = db.GetPlayers();
            var player = me ?? (players.Count == 1 ? players[0] : null);
            var breaks = player == null ? new Dictionary<(string, string), int>() : db.GetBestComboBreaks(player);
            foreach (var r in charts) { r.BestComboBreak = breaks.TryGetValue((r.SongId, r.Difficulty), out var cb) ? cb : null; }
            var dead = player == null ? new List<DeadPlay>() : db.GetDeadPlays(player);
            if (dan && player != null)
            {
                var clears = db.GetDanClears(player);
                foreach (var r in charts) { r.DanClear = clears.Contains((r.SongId, r.Difficulty)); }
            }
            Dictionary<(string, string), AcChartRow> ac = new();
            bool acImported = false;
            if (acVer is int ver)
            {
                bool all = ver == TargetTab.AllVersions;
                acImported = db.GetAcImports().Any(i => i.Side == playSide && (all || i.VersionNo == ver));
                /* Two arcade titles can be matched to one song (the extra one is marked duplicate): prefer the real match, per version */
                var perVersion = db.GetAcScoresOfInfSongs(playSide, all ? null : ver)
                    .GroupBy(a => (a.SongId, a.Difficulty, a.AcVer))
                    .Select(g => g.OrderBy(a => a.AcMatch == ScoreDatabase.AcDuplicate).First());
                ac = BestOfVersions(perVersion);
            }
            return Build(charts, t, ac, acImported ? acName : null, dead, dan);
        }

        /// <summary>
        /// AC歴代自己ベスト: per chart the best clear lamp of all versions (AcVer = the oldest version with it), the fewest misses and the best EX score
        /// of all versions. A lamp can disappear in a later version (a deleted song) and the score of an older version can be better.
        /// With one version this is that version's row
        /// </summary>
        static Dictionary<(string, string), AcChartRow> BestOfVersions(IEnumerable<AcChartRow> rows)
        {
            var best = new Dictionary<(string, string), AcChartRow>();
            foreach (var g in rows.GroupBy(a => (a.SongId, a.Difficulty)))
            {
                if (g.Count() == 1) { best[g.Key] = g.First(); continue; }
                var lamp = g.OrderByDescending(a => a.AcRank ?? -1).ThenBy(a => a.AcVer).First();
                var misses = g.Where(a => a.AcMissCount is int m && m >= 0).Select(a => a.AcMissCount.Value).ToList();
                var scores = g.Where(a => a.AcExScore is int ex && ex > 0).Select(a => a.AcExScore.Value).ToList();
                best[g.Key] = new AcChartRow
                {
                    SongId = lamp.SongId, Difficulty = lamp.Difficulty, AcVer = lamp.AcVer, AcLamp = lamp.AcLamp, AcRank = lamp.AcRank,
                    AcLevel = lamp.AcLevel, AcTitle = lamp.AcTitle, AcMatch = lamp.AcMatch, PlaySide = lamp.PlaySide,
                    AcMissCount = misses.Count > 0 ? misses.Min() : lamp.AcMissCount,
                    AcExScore = scores.Count > 0 ? scores.Max() : lamp.AcExScore,
                };
            }
            return best;
        }

        static readonly (string name, string mark, int rank)[] LampTargets =
        {
            ("フルコン狙い", "FULLCOMBO", 7), ("ExHard狙い", "EXHARD", 6), ("Hard狙い", "HARD", 5),
            ("クリア狙い", "CLEAR", 4), ("Easy狙い", "EASY", 3), ("Assist狙い", "ASSIST", 2),
        };

        static int MissLimit(TargetThresholds t, int rank) => rank switch
        {
            7 => t.FullComboMiss, 6 => t.ExHard, 5 => t.Hard, 4 => t.Clear, 3 => t.Easy, _ => t.Assist,
        };

        static List<Category> Build(List<ChartRow> charts, TargetThresholds t, Dictionary<(string, string), AcChartRow> ac, string acName, List<DeadPlay> dead, bool dan)
        {
            var list = new List<Category>();
            const string dj = "DJ LEVEL狙い";
            foreach (var (level, k, margin) in new[] { ("AAA", 8, t.Aaa), ("AA", 7, t.Aa), ("A", 6, t.A) })
            {
                var rows = charts
                    .Where(r => Played(r) && r.ExScore is int && r.Notes > 0)
                    .Select(r => (r, gap: DjLevelBorder.Border(r.Notes, k) - r.ExScore.Value))
                    .Where(x => x.gap > 0 && x.gap <= margin)
                    .OrderBy(x => x.gap).ThenBy(x => x.r.Title, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.r.Difficulty)
                    .Select(x => new TargetRow(x.r, null))
                    .ToList();
                list.Add(new Category($"dj{level}", dj, $"{level}狙い（{level}-{margin} 以内）", Kind.DjLevel, rows));
            }

            const string lamp = "クリアランプ狙い（閾値）";
            foreach (var (name, _, rank) in LampTargets)
            {
                int margin = MissLimit(t, rank);
                /* フルコン狙い: the fewest combo breaks of the recorded plays OR the miss count (the game keeps no combo break) */
                bool fc = rank == 7;
                var rows = ByMiss(charts.Where(r => Rank(r) >= 1 && Rank(r) < rank &&
                        (r.MissCount is int m && m <= margin || fc && r.BestComboBreak is int cb && cb <= t.FullComboCb)))
                    .Select(r => new TargetRow(r, null)).ToList();
                var label = fc ? $"{name}（CB {t.FullComboCb}・ミス {margin} 以内）" : $"{name}（ミス {margin} 以内）";
                list.Add(new Category($"lamp{rank}", lamp, label, Kind.Lamp, rows));
            }
            if (dan)
            {
                /* 段位G狙い: FAILED (a NO PLAY chart has no miss count), not survived on a DAN gauge yet */
                var rows = ByMiss(charts.Where(r => Rank(r) == 1 && !r.DanClear && r.MissCount is int m && m <= t.Dan))
                    .Select(r => new TargetRow(r, null)).ToList();
                list.Add(new Category("lampDan", lamp, $"段位G狙い（ミス {t.Dan} 以内）", Kind.Lamp, rows));
            }

            /* 途中落ち: the play that went furthest on the gauge (an EX HARD play counts for Hard too), reach descending */
            const string deadGroup = "クリアランプ狙い（途中落ち）";
            var byChart = charts.ToDictionary(r => (r.SongId, r.Difficulty));
            foreach (var (name, rank, gauges) in new[] { ("ExHard狙い", 6, new[] { "EX HARD" }), ("Hard狙い", 5, new[] { "HARD", "EX HARD" }) })
            {
                var rows = dead
                    .Where(d => gauges.Contains(d.Gauge) && d.Reach * 100 >= t.DeadReachPercent)
                    .GroupBy(d => (d.SongId, d.Difficulty))
                    .Select(g => (chart: byChart.GetValueOrDefault(g.Key), best: g.OrderByDescending(d => d.Reach).ThenByDescending(d => d.Time).First()))
                    .Where(x => x.chart != null && Rank(x.chart) >= 1 && Rank(x.chart) < rank)
                    .OrderByDescending(x => x.best.Reach).ThenBy(x => x.chart.Title, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.chart.Difficulty)
                    .Select(x => new TargetRow(x.chart, null, x.best)).ToList();
                list.Add(new Category($"dead{rank}", deadGroup, $"{name}（到達 {t.DeadReachPercent}% 以上）", Kind.Dead, rows));
            }

            var acGroup = acName == null ? "クリアランプ狙い（AC再現・未取り込み → [AC比較] タブで取り込み）" : $"クリアランプ狙い（AC再現・{acName}）";
            foreach (var (name, mark, rank) in LampTargets)
            {
                var rows = ByMiss(charts.Where(r => Rank(r) >= 1 && Rank(r) < rank && ac.TryGetValue((r.SongId, r.Difficulty), out var a) && a.AcRank >= rank))
                    .Select(r => new TargetRow(r, ac[(r.SongId, r.Difficulty)])).ToList();
                list.Add(new Category($"ac{rank}", acGroup, $"{name}（AC で {mark} 以上）", Kind.AcLamp, rows));
            }
            return list;
        }

        /// <summary>Miss count ascending (unknown last), then title</summary>
        static IEnumerable<ChartRow> ByMiss(IEnumerable<ChartRow> rows) =>
            rows.OrderBy(r => r.MissCount ?? int.MaxValue).ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Difficulty);

        void RebuildTree()
        {
            var selectedKey = tree.SelectedNode?.Name;
            tree.BeginUpdate();
            tree.Nodes.Clear();
            foreach (var g in categories.GroupBy(c => c.Group))
            {
                var groupNode = new TreeNode(g.Key) { Name = "g" + g.First().Kind };
                foreach (var c in g) { groupNode.Nodes.Add(new TreeNode($"{c.Name} ({c.Rows.Count})") { Name = c.Key, Tag = c }); }
                tree.Nodes.Add(groupNode);
                groupNode.Expand();
            }
            tree.EndUpdate();
            var toSelect = tree.Nodes.Find(selectedKey ?? "djAAA", true).FirstOrDefault();
            if (toSelect != null && tree.SelectedNode != toSelect) { tree.SelectedNode = toSelect; }
            else { ShowSelected(); }
        }

        void ShowSelected()
        {
            if (tree.SelectedNode?.Tag is not Category c)
            {
                list.Items.Clear();
                summary.Text = "左の一覧を選択してください";
                return;
            }
            if (shownKind != c.Kind)
            {
                shownKind = c.Kind;
                var ofKind = ColumnsOf(c.Kind);
                columns = TargetSet.Shown(ExportColumns).Where(ofKind.Contains).ToArray();
                list.BeginUpdate();
                list.Items.Clear();
                list.Columns.Clear();
                foreach (var col in columns) { ColumnLayout.AddColumn(list, col.Header, col.Width, col.Align, ColumnLayout.TargetTab); }
                list.EndUpdate();
            }
            /* Each list opens in its own order (DJ LEVEL: EX short of the level, lamps: miss count); a click on a header sorts it */
            sortColumn = -1;
            list.ListViewItemSorter = null;
            var scroll = list.TopItem?.Index ?? 0;
            list.BeginUpdate();
            list.Items.Clear();
            list.Items.AddRange(c.Rows.Select(ToItem).ToArray());
            list.EndUpdate();
            if (scroll > 0 && scroll < list.Items.Count) { list.TopItem = list.Items[scroll]; }
            summary.Text = $"{c.Group} / {c.Name}: {c.Rows.Count} 譜面" +
                           (c.Kind switch { Kind.DjLevel => "（DJ LEVEL± の少ない順）", Kind.Dead => "（到達の高い順。落ちたプレーの中で一番先まで行ったもの）", _ => "（ミスカウントの少ない順）" }) + "。ダブルクリック・Enter でプレー履歴";
        }

        ListViewItem ToItem(TargetRow t)
        {
            var item = new ListViewItem(columns[0].Text(t)) { Tag = t };
            ChartColors.Paint(item, item.SubItems[0], columns[0].Header, t.Chart.ChartType);
            for (int i = 1; i < columns.Length; i++)
            {
                var sub = item.SubItems.Add(columns[i].Text(t) ?? "");
                ChartColors.Paint(item, sub, columns[i].Header, t.Chart.ChartType);
                if (columns[i].Header == ColumnLayout.DjShort && DjLevelBorder.IsMaxMinus(t.Chart))
                {
                    item.UseItemStyleForSubItems = false;
                    sub.ForeColor = DjLevelBorder.MaxMinusColor;
                }
            }
            return item;
        }

        /// <summary>Every list of this side in one sheet, the list name in the first columns</summary>
        public ExcelSheet ExportSheet(string name, bool all = false)
        {
            var cols = all ? TargetSet.All(ExportColumns) : TargetSet.Shown(ExportColumns);
            var headers = new[] { "区分", "狙い" }.Concat(cols.Select(c => c.Header));
            var numeric = new[] { false, false }.Concat(cols.Select(c => c.Align == HorizontalAlignment.Right));
            var rows = categories.SelectMany(c => c.Rows.Select(t => new[] { c.Group, c.Name }.Concat(cols.Select(col => col.Text(t) ?? "")).ToArray()));
            return new ExcelSheet(name, headers, numeric, rows.ToList());
        }

        sealed class RowComparer : System.Collections.IComparer
        {
            readonly Column column;
            readonly bool descending;
            public RowComparer(Column column, bool descending) { this.column = column; this.descending = descending; }
            public int Compare(object x, object y)
            {
                var a = (TargetRow)((ListViewItem)x).Tag;
                var b = (TargetRow)((ListViewItem)y).Tag;
                int c = Comparer<IComparable>.Default.Compare(column.Key(a), column.Key(b));
                if (c == 0) { c = string.Compare(a.Chart.Title, b.Chart.Title, StringComparison.OrdinalIgnoreCase); }
                if (c == 0) { c = Array.IndexOf(Names.ChartTypeOrder, a.Chart.ChartType).CompareTo(Array.IndexOf(Names.ChartTypeOrder, b.Chart.ChartType)); }
                return descending ? -c : c;
            }
        }
    }

    /// <summary>Thresholds of the 狙い目 tab (saved in client.json)</summary>
    public sealed class TargetSettingsDialog : Form
    {
        readonly (string label, NumericUpDown box, Func<TargetThresholds, int> get, Action<TargetThresholds, int> set)[] fields;

        public TargetThresholds Values
        {
            get
            {
                var t = new TargetThresholds();
                foreach (var f in fields) { f.set(t, (int)f.box.Value); }
                return t;
            }
        }

        public TargetSettingsDialog(TargetThresholds current)
        {
            Text = "狙い目の閾値";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            static NumericUpDown Box() => new() { Minimum = 0, Maximum = 9999, Width = 70 };
            fields = new (string, NumericUpDown, Func<TargetThresholds, int>, Action<TargetThresholds, int>)[]
            {
                ("AAA狙い: AAA まで " + ColumnLayout.ExShort, Box(), t => t.Aaa, (t, v) => t.Aaa = v),
                ("AA狙い: AA まで " + ColumnLayout.ExShort, Box(), t => t.Aa, (t, v) => t.Aa = v),
                ("A狙い: A まで " + ColumnLayout.ExShort, Box(), t => t.A, (t, v) => t.A = v),
                ("フルコン狙い: ComboBreak（最少）", Box(), t => t.FullComboCb, (t, v) => t.FullComboCb = v),
                ("　または ミスカウント", Box(), t => t.FullComboMiss, (t, v) => t.FullComboMiss = v),
                ("ExHard狙い: ミスカウント", Box(), t => t.ExHard, (t, v) => t.ExHard = v),
                ("Hard狙い: ミスカウント", Box(), t => t.Hard, (t, v) => t.Hard = v),
                ("クリア狙い: ミスカウント", Box(), t => t.Clear, (t, v) => t.Clear = v),
                ("Easy狙い: ミスカウント", Box(), t => t.Easy, (t, v) => t.Easy = v),
                ("Assist狙い: ミスカウント", Box(), t => t.Assist, (t, v) => t.Assist = v),
                ("段位G狙い: ミスカウント（「段位Gクリア」のとき）", Box(), t => t.Dan, (t, v) => t.Dan = v),
                ("ExHard・Hard狙い（途中落ち）: 到達 %", Box(), t => t.DeadReachPercent, (t, v) => t.DeadReachPercent = v),
            };

            var table = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, Padding = new Padding(10) };
            foreach (var f in fields)
            {
                if (f.label.Contains("到達")) { f.box.Maximum = 100; }
                f.box.Value = Math.Clamp(f.get(current), 0, (int)f.box.Maximum);
                table.Controls.Add(new Label { Text = f.label, AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
                table.Controls.Add(f.box);
                table.Controls.Add(new Label { Text = f.label.Contains("到達") ? "以上" : "以内", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            }

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
            var reset = new Button { Text = "初期値に戻す", AutoSize = true };
            reset.Click += (_, _) =>
            {
                var d = new TargetThresholds();
                foreach (var f in fields) { f.box.Value = f.get(d); }
            };
            var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10, 0, 10, 10), WrapContents = false };
            buttons.Controls.AddRange(new Control[] { reset, ok, cancel });
            var root = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            root.Controls.Add(table);
            root.Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(root);
        }
    }
}
