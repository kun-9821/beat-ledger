namespace Reflux.ScoreManager
{
    /// <summary>
    /// "AC比較" main tab: imports the arcade score CSV from the KONAMI site and compares it with INFINITAS (SP / DP sub tabs).
    /// Arcade titles are matched to INFINITAS songs by the INFINITAS title or music-alias.tsv exactly (mechanical normalization is an option).
    /// </summary>
    public class AcCompareTab : UserControl
    {
        readonly ClientSettings settings;
        readonly AcCompareView sp = new("SP") { Dock = DockStyle.Fill };
        readonly AcCompareView dp = new("DP") { Dock = DockStyle.Fill };
        readonly Label importInfo = new() { AutoSize = true, Padding = new Padding(8, 7, 0, 0), ForeColor = SystemColors.GrayText };
        readonly CheckBox chkNormalize = new() { Text = "タイトルを機械的に正規化しても照合する", AutoSize = true, Padding = new Padding(12, 4, 0, 0) };
        ScoreDatabase db;
        /// <summary>Status bar text of the main window</summary>
        public event Action<string> Status;

        public AcCompareTab(ClientSettings settings)
        {
            this.settings = settings;
            var btnImport = new Button { Text = "ACのスコアCSVを取り込む...", AutoSize = true };
            var btnMatch = new Button { Text = "曲の照合を確認...", AutoSize = true };
            btnImport.Click += (_, _) => Import();
            btnMatch.Click += (_, _) => ShowMatches();
            chkNormalize.Checked = settings.AcNormalizeTitles;
            chkNormalize.CheckedChanged += (_, _) =>
            {
                settings.AcNormalizeTitles = chkNormalize.Checked;
                try { settings.Save(); } catch (Exception e) { Status?.Invoke($"設定の保存に失敗: {e.Message}"); }
                if (db != null) { Reload(db); }
            };
            new ToolTip().SetToolTip(chkNormalize,
                "OFF（初期値）: INF の曲名か music-alias.tsv の別名と完全に一致したものだけを同じ曲とみなします。\n" +
                "ON: 全角英数字・波ダッシュ・ダッシュ・三点リーダなどをそろえてからも比べます（照合の確認画面で「機械的な正規化」と表示）。");

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2, 2, 2, 0), WrapContents = false };
            bar.Controls.AddRange(new Control[] { btnImport, btnMatch, chkNormalize, importInfo });

            var sideTabs = new TabControl { Dock = DockStyle.Fill };
            var spPage = new TabPage("SP");
            spPage.Controls.Add(sp);
            var dpPage = new TabPage("DP");
            dpPage.Controls.Add(dp);
            sideTabs.TabPages.Add(spPage);
            sideTabs.TabPages.Add(dpPage);

            Controls.Add(sideTabs);
            Controls.Add(bar);
        }

        MusicAliasResolver Resolver() => new(db.GetSongTitles(), settings.AcNormalizeTitles);

        /// <summary>Match the arcade titles again (aliases, the option or the INFINITAS songs may have changed) and redraw</summary>
        public void Reload(ScoreDatabase database)
        {
            db = database;
            var resolver = Resolver();
            db.ResolveAcSongs(resolver);
            var imports = db.GetAcImports();
            importInfo.Text = imports.Count == 0
                ? "AC のスコア CSV はまだ取り込まれていません（KONAMI のサイトの「スコアデータのダウンロード」の SP・DP の CSV）"
                : string.Join("　", imports.Select(i => $"{i.Side}: {i.Version}（{i.Songs:N0}曲・最終プレー {i.NewestPlay ?? "-"}・取り込み {i.ImportedAt.ToLocalTime():yyyy/MM/dd HH:mm}）"))
                  + (resolver.Warnings.Count > 0 ? $"　別名ファイルの警告 {resolver.Warnings.Count} 件（曲の照合を確認...）" : "");
            sp.Reload(db);
            dp.Reload(db);
        }

        void Import()
        {
            if (db == null) { return; }
            if (db.CountCharts() == 0)
            {
                MessageBox.Show(FindForm(), "先に Reflux に接続して INFINITAS の曲データを取得してください（曲名で照合するため）。", "AC のスコア CSV",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var dialog = new OpenFileDialog
            {
                Title = "AC のスコア CSV（SP・DP を両方選べます）",
                Filter = "スコア CSV (*.csv)|*.csv|すべてのファイル (*.*)|*.*",
                Multiselect = true,
            };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) { return; }
            var resolver = Resolver();
            var done = new List<string>();
            var warnings = new List<string>();
            foreach (var path in dialog.FileNames)
            {
                var side = AcScoreCsv.SideFromFileName(path);
                if (side == null)
                {
                    var answer = MessageBox.Show(FindForm(), $"{Path.GetFileName(path)}\n\nSP の CSV ですか？（「いいえ」で DP、「キャンセル」で取り込まない）",
                        "SP か DP か分かりません", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (answer == DialogResult.Cancel) { continue; }
                    side = answer == DialogResult.Yes ? "SP" : "DP";
                }
                try
                {
                    var file = AcScoreCsv.Read(path, side);
                    db.SaveAcScores(file, resolver);
                    done.Add($"{side}: {Path.GetFileName(path)}（{file.Version}、{file.Songs.Count:N0}曲・{file.Songs.Sum(s => s.Charts.Count):N0}譜面）");
                    warnings.AddRange(file.Warnings.Select(w => $"{Path.GetFileName(path)} {w}"));
                }
                catch (Exception e)
                {
                    warnings.Add($"{Path.GetFileName(path)}: 読めませんでした（{e.Message}）");
                }
            }
            Reload(db);
            if (done.Count > 0) { Status?.Invoke("AC のスコア CSV を取り込みました: " + string.Join(" / ", done)); }
            if (warnings.Count > 0)
            {
                MessageBox.Show(FindForm(), string.Join("\n", warnings.Take(30)) + (warnings.Count > 30 ? $"\n…ほか {warnings.Count - 30} 件" : ""),
                    "AC のスコア CSV", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ShowMatches()
        {
            if (db == null) { return; }
            using var dialog = new AcMatchDialog(db, Resolver);
            dialog.ShowDialog(FindForm());
            if (dialog.Changed) { Reload(db); }
        }

        /// <summary>Lists and lamp tables of both sides (every chart), for Excel</summary>
        public IEnumerable<ExcelSheet> ExportSheets()
        {
            foreach (var v in new[] { sp, dp })
            {
                yield return v.ExportList(v.PlaySide);
                yield return v.ExportCross(v.PlaySide + "_ランプ対照表");
            }
        }

        public IEnumerable<(string, string)> ExportInfo()
        {
            foreach (var i in db?.GetAcImports() ?? new List<AcImportInfo>())
            {
                yield return ($"AC {i.Side} の CSV", $"{i.FileName}（{i.Version}、最終プレー {i.NewestPlay ?? "-"}、取り込み {i.ImportedAt.ToLocalTime():yyyy/MM/dd HH:mm}）");
            }
            yield return ("照合", settings.AcNormalizeTitles ? "曲名・別名の完全一致と、機械的な正規化" : "曲名・別名の完全一致のみ");
            yield return ("INF の未解禁・非表示", $"SP: {(sp.IncludeHidden ? "含める" : "除く")} / DP: {(dp.IncludeHidden ? "含める" : "除く")}");
        }
    }

    /// <summary>
    /// One play side: folder tree (counted with the chosen filter) on the left; the chart list (INFINITAS on the left, arcade on the right)
    /// and the lamp table (INFINITAS lamp × arcade lamp) of the selected folder on the right.
    /// </summary>
    public class AcCompareView : UserControl
    {
        public string PlaySide { get; }
        readonly TreeView tree = new() { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true };
        readonly AcChartList list = new() { Dock = DockStyle.Fill };
        readonly AcCrossTable cross = new() { Dock = DockStyle.Fill };
        readonly ComboBox preset = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
        readonly CheckBox chkHidden = new() { Text = "INF の未解禁・非表示（LOCKED・NOT DISPLAYED）の譜面も INF にあるものとして数える", AutoSize = true, Padding = new Padding(8, 4, 0, 0) };
        readonly Label sideSummary = new() { Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
        readonly Label folderSummary = new() { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
        ScoreDatabase db;
        bool firstLoad = true;

        public bool IncludeHidden => chkHidden.Checked;

        record Preset(string Name, Func<string, string, string> Sql);

        /* inf / ac: SQL conditions "the chart is on that side" (inf follows the LOCKED / NOT DISPLAYED option) */
        static readonly Preset[] Presets =
        {
            new("すべての譜面", (inf, ac) => $"AND (({inf}) OR ({ac}))"),
            new("INF・AC の両方にある譜面", (inf, ac) => $"AND ({inf}) AND ({ac})"),
            new("クリアランプ: INF の方が良い", (inf, ac) => $"AND ({inf}) AND ({ac}) AND inf_rank > ac_rank"),
            new("クリアランプ: AC の方が良い", (inf, ac) => $"AND ({inf}) AND ({ac}) AND ac_rank > inf_rank"),
            new("クリアランプ: 同じ（未プレー同士を除く）", (inf, ac) => $"AND ({inf}) AND ({ac}) AND inf_rank = ac_rank AND inf_rank > 0"),
            new("EXスコア: INF の方が上", (inf, ac) => $"AND ({inf}) AND ({ac}) AND ex_score > 0 AND ac_ex_score > 0 AND ex_score > ac_ex_score"),
            new("EXスコア: AC の方が上", (inf, ac) => $"AND ({inf}) AND ({ac}) AND ex_score > 0 AND ac_ex_score > 0 AND ac_ex_score > ex_score"),
            new("INF だけにある譜面", (inf, ac) => $"AND ({inf}) AND NOT ({ac})"),
            new("AC だけにある譜面", (inf, ac) => $"AND ({ac}) AND NOT ({inf})"),
        };

        string InfCond => chkHidden.Checked ? "in_inf = 1" : "in_inf = 1 AND inf_hidden = 0";
        const string AcCond = "in_ac = 1";
        string Filter => (preset.SelectedItem as Preset ?? Presets[0]).Sql(InfCond, AcCond);

        public AcCompareView(string playSide)
        {
            PlaySide = playSide;
            preset.Items.AddRange(Presets);
            preset.DisplayMember = nameof(Preset.Name);
            preset.SelectedIndex = 0;
            preset.SelectedIndexChanged += (_, _) => { if (db != null) { RebuildTree(); } };
            chkHidden.CheckedChanged += (_, _) => { if (db != null) { Reload(db); } };
            tree.AfterSelect += (_, _) => ShowSelectedFolder();
            list.IncludeHidden = cross.IncludeHidden = () => chkHidden.Checked;
            cross.CellOpened += (title, rows) =>
            {
                using var dialog = new AcChartListDialog($"{PlaySide} {title}", rows, chkHidden.Checked);
                dialog.ShowDialog(FindForm());
            };

            var inner = new TabControl { Dock = DockStyle.Fill };
            var listPage = new TabPage("譜面一覧（左 INF・右 AC）");
            listPage.Controls.Add(list);
            var crossPage = new TabPage("ランプ対照表");
            crossPage.Controls.Add(cross);
            inner.TabPages.Add(listPage);
            inner.TabPages.Add(crossPage);

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(inner);
            right.Controls.Add(folderSummary);

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(right);
            HandleCreated += (_, _) => split.SplitterDistance = 230;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2), WrapContents = false };
            top.Controls.Add(new Label { Text = "絞り込み:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            top.Controls.Add(preset);
            top.Controls.Add(chkHidden);

            var note = new Label
            {
                Dock = DockStyle.Bottom, Height = 36, ForeColor = SystemColors.GrayText, Padding = new Padding(4, 2, 4, 2),
                Text = "フォルダの件数は絞り込みのとおりに数えます（Lv・シリーズは INF の値。AC だけの譜面は AC の値）。クリアマークのフォルダは INF のクリアマークです。" +
                       "INF の PERFECT は FULLCOMBO と同じに比べます（AC の CSV に PERFECT は無い）。\n" +
                       "AC の EX スコアが空欄の譜面は、今作でプレーしていない譜面（ランプだけが前作から引き継がれている）です。ランプ対照表のセルをダブルクリック（Enter）で譜面一覧。",
            };

            Controls.Add(split);
            Controls.Add(sideSummary);
            Controls.Add(top);
            Controls.Add(note);
        }

        public void Reload(ScoreDatabase database)
        {
            db = database;
            var all = db.GetAcCharts(PlaySide, null, "");
            sideSummary.Text = $"{PlaySide} 全体　" + AcCounts.Of(all, chkHidden.Checked).Text;
            RebuildTree();
        }

        void RebuildTree()
        {
            var selectedKey = tree.SelectedNode?.Name;
            var expanded = new HashSet<string>(tree.Nodes.Cast<TreeNode>().Where(n => n.IsExpanded).Select(n => n.Name));
            tree.BeginUpdate();
            tree.Nodes.Clear();
            int total = db.GetAcCharts(PlaySide, null, Filter).Count;
            tree.Nodes.Add(new TreeNode($"全譜面 ({total})") { Name = "all" });
            foreach (var g in db.GetAcFolderTree(PlaySide, Filter))
            {
                var groupNode = new TreeNode(g.Name) { Name = $"g{g.GroupId}" };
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
            if (toSelect == null && firstLoad) { toSelect = tree.Nodes[0]; }
            firstLoad = false;
            if (toSelect != null)
            {
                tree.SelectedNode = toSelect; /* triggers ShowSelectedFolder (nodes are new objects) */
            }
            else
            {
                list.SetRows(new List<AcChartRow>());
                cross.SetRows(new List<AcChartRow>());
                folderSummary.Text = "左のフォルダを選択してください";
            }
        }

        (string condition, string title)? SelectedFolder()
        {
            var node = tree.SelectedNode;
            if (node == null) { return null; }
            if (node.Tag is FolderInfo f) { return f.Count < 0 ? null : (f.Condition, $"{node.Parent.Text} / {f.Name}"); }
            return (null, node.Name == "all" ? "全譜面" : $"{node.Text}（全譜面）");
        }

        void ShowSelectedFolder()
        {
            if (db == null) { return; }
            var selected = SelectedFolder();
            if (selected == null)
            {
                if (tree.SelectedNode?.Tag is FolderInfo bad) { folderSummary.Text = $"条件式エラー: {bad.Condition}"; }
                list.SetRows(new List<AcChartRow>());
                cross.SetRows(new List<AcChartRow>());
                return;
            }
            var (condition, title) = selected.Value;
            var shown = db.GetAcCharts(PlaySide, condition, Filter);
            var folderAll = db.GetAcCharts(PlaySide, condition, "");
            list.SetRows(shown);
            cross.SetRows(shown);
            var name = (preset.SelectedItem as Preset)?.Name ?? "";
            folderSummary.Text = $"{title}　{AcCounts.Of(folderAll, chkHidden.Checked).Text}　｜　表示（{name}）: {shown.Count:N0} 譜面";
        }

        /// <summary>Every chart of the side (whatever folder or filter is selected), for Excel</summary>
        public ExcelSheet ExportList(string name) => list.ExportSheet(name, db == null ? new List<AcChartRow>() : db.GetAcCharts(PlaySide, null, Presets[0].Sql(InfCond, AcCond)));

        public ExcelSheet ExportCross(string name)
        {
            var rows = db == null ? new List<AcChartRow>() : db.GetAcCharts(PlaySide, null, Presets[0].Sql(InfCond, AcCond));
            return AcCrossTable.Sheet(name, rows, chkHidden.Checked);
        }
    }

    /// <summary>Songs and charts on each side and on both, the way the user asked for: "INF 全 N曲 n譜面、AC 全 N曲 n譜面、共通 N曲 n譜面"</summary>
    public readonly record struct AcCounts(int InfSongs, int InfCharts, int AcSongs, int AcCharts, int BothSongs, int BothCharts)
    {
        public static bool OnInf(AcChartRow r, bool includeHidden) => r.InInf && (includeHidden || !r.InfHidden);

        public static AcCounts Of(IReadOnlyCollection<AcChartRow> rows, bool includeHidden)
        {
            var infSongs = rows.Where(r => OnInf(r, includeHidden)).Select(r => r.SongKey).ToHashSet();
            var acSongs = rows.Where(r => r.InAc).Select(r => r.SongKey).ToHashSet();
            return new AcCounts(infSongs.Count, rows.Count(r => OnInf(r, includeHidden)), acSongs.Count, rows.Count(r => r.InAc),
                infSongs.Count(acSongs.Contains), rows.Count(r => OnInf(r, includeHidden) && r.InAc));
        }

        public string Text => $"INF 全 {InfSongs:N0}曲 {InfCharts:N0}譜面　AC 全 {AcSongs:N0}曲 {AcCharts:N0}譜面　共通 {BothSongs:N0}曲 {BothCharts:N0}譜面";
    }

    /// <summary>List of AcChartRow: INFINITAS columns, the comparison, then the arcade columns</summary>
    public class AcChartList : UserControl
    {
        record Column(string Header, int Width, HorizontalAlignment Align, Func<AcChartRow, string> Text, Func<AcChartRow, IComparable> Key);

        readonly ListView list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, HideSelection = false, VirtualMode = true };
        readonly Column[] columns;
        int sortColumn = -1;
        bool sortDescending;
        /* Virtual mode: the rows in display order, items are made when shown
           (also avoids ListView.Items.Clear() of .NET 9, which fails while a UI Automation client is attached) */
        List<AcChartRow> rows = new();
        public Func<bool> IncludeHidden = () => false;

        static readonly Color InfBetter = Color.FromArgb(0, 120, 0), AcBetter = Color.FromArgb(190, 30, 30);

        /// <summary>Comparison text: lamp first, then EX score</summary>
        public static string Compare(AcChartRow r, bool includeHidden)
        {
            bool inf = AcCounts.OnInf(r, includeHidden);
            if (inf && !r.InAc) { return "INFのみ"; }
            if (!inf && r.InAc) { return "ACのみ"; }
            if (!inf) { return ""; }
            if (r.InfRank > r.AcRank) { return "INF▲"; }
            if (r.AcRank > r.InfRank) { return "AC▲"; }
            return r.InfRank > 0 ? "=" : "";
        }

        static int CompareKey(string s) => s switch { "INF▲" => 0, "=" => 1, "AC▲" => 2, "" => 3, "INFのみ" => 4, _ => 5 };

        static int? ExGap(AcChartRow r) => r.ExScore > 0 && r.AcExScore > 0 ? r.ExScore - r.AcExScore : null;

        static string Mark(string m) => m ?? "";

        static string MatchJa(string m) => m switch
        {
            MusicAliasResolver.ByTitle => "",
            MusicAliasResolver.ByAlias => "別名",
            MusicAliasResolver.ByUserAlias => "別名（ユーザー）",
            MusicAliasResolver.ByNormalized => "機械的な正規化",
            _ => "",
        };

        public AcChartList()
        {
            columns = new Column[]
            {
                new("曲名", 220, HorizontalAlignment.Left, r => r.Title, r => r.Title),
                new("登場作品", 120, HorizontalAlignment.Left, r => r.SeriesName, r => r.SeriesNo),
                new("譜面", 95, HorizontalAlignment.Left, r => r.ChartType, r => Array.IndexOf(Names.ChartTypeOrder, r.ChartType)),
                new("INF Lv", 50, HorizontalAlignment.Right, r => r.InInf ? r.Level?.ToString() : "", r => r.InInf ? r.Level ?? -1 : -1),
                new("INF クリアマーク", 120, HorizontalAlignment.Left, r => r.InInf ? Mark(r.ClearMark) : "", r => r.InInf ? Array.IndexOf(Names.ClearMarks, r.ClearMark) : -1),
                new("INF DJ LEVEL", 80, HorizontalAlignment.Left, r => r.InInf ? Mark(r.DjLevel) : "", r => r.InInf ? Array.IndexOf(Names.DjLevels, r.DjLevel) : -1),
                new("INF EX", 60, HorizontalAlignment.Right, r => r.ExScore > 0 ? r.ExScore.ToString() : "", r => r.ExScore ?? -1),
                new("INF ミス", 60, HorizontalAlignment.Right, r => r.ExScore > 0 ? r.MissCount?.ToString() ?? "-" : "", r => r.ExScore > 0 ? r.MissCount ?? int.MaxValue : int.MaxValue),
                new("比較", 65, HorizontalAlignment.Center, r => Compare(r, IncludeHidden()), r => CompareKey(Compare(r, IncludeHidden()))),
                new("AC クリアマーク", 120, HorizontalAlignment.Left, r => Mark(r.AcClearMark), r => r.AcRank ?? -1),
                new("AC DJ LEVEL", 80, HorizontalAlignment.Left, r => r.AcDjLevel ?? "", r => r.AcDjLevel == null ? -1 : Array.IndexOf(Names.DjLevels, r.AcDjLevel)),
                new("AC EX", 60, HorizontalAlignment.Right, r => r.AcExScore?.ToString() ?? "", r => r.AcExScore ?? -1),
                new("AC ミス", 60, HorizontalAlignment.Right, r => r.AcExScore > 0 ? r.AcMissCount?.ToString() ?? "-" : "", r => r.AcExScore > 0 ? r.AcMissCount ?? int.MaxValue : int.MaxValue),
                new("AC Lv", 50, HorizontalAlignment.Right, r => r.AcLevel?.ToString() ?? "", r => r.AcLevel ?? -1),
                new("EX差（INF−AC）", 95, HorizontalAlignment.Right, r => ExGap(r) is int g ? g.ToString("+0;-0;0") : "", r => ExGap(r) ?? int.MinValue),
                new("Lv違い", 55, HorizontalAlignment.Center, r => r.InInf && r.InAc && r.Level != r.AcLevel ? "≠" : "", r => r.InInf && r.InAc && r.Level != r.AcLevel ? 0 : 1),
                new("AC の曲名", 200, HorizontalAlignment.Left, r => r.AcTitle != null && r.AcTitle != r.Title ? r.AcTitle : "", r => r.AcTitle ?? ""),
                new("照合", 95, HorizontalAlignment.Left, r => MatchJa(r.AcMatch), r => r.AcMatch ?? ""),
            };
            foreach (var c in columns) { list.Columns.Add(c.Header, c.Width, c.Align); }
            list.RetrieveVirtualItem += (_, e) => e.Item = ToItem(rows[e.ItemIndex]);
            list.ColumnClick += (_, e) =>
            {
                sortDescending = sortColumn == e.Column && !sortDescending;
                sortColumn = e.Column;
                Sort();
                list.Invalidate();
            };
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(list, true);
            TableCopy.Attach(list);
            Controls.Add(list);
        }

        void Sort()
        {
            if (sortColumn < 0) { return; }
            var comparer = new RowComparer(columns[sortColumn], sortDescending);
            rows.Sort(comparer.Compare);
        }

        public void SetRows(List<AcChartRow> newRows)
        {
            int top = 0;
            try { top = list.VirtualListSize > 0 ? list.TopItem?.Index ?? 0 : 0; } catch (ArgumentException) { }
            list.SelectedIndices.Clear();
            rows = newRows.ToList();
            Sort();
            list.VirtualListSize = rows.Count;
            list.Invalidate();
            if (top > 0 && top < rows.Count) { try { list.TopItem = list.Items[top]; } catch (ArgumentException) { } }
        }

        ListViewItem ToItem(AcChartRow r)
        {
            var item = new ListViewItem(columns[0].Text(r)) { Tag = r, UseItemStyleForSubItems = false };
            for (int i = 1; i < columns.Length; i++)
            {
                var sub = item.SubItems.Add(columns[i].Text(r) ?? "");
                if (columns[i].Header == "比較")
                {
                    sub.ForeColor = sub.Text == "INF▲" ? InfBetter : sub.Text == "AC▲" ? AcBetter : SystemColors.GrayText;
                }
            }
            return item;
        }

        public ExcelSheet ExportSheet(string name, List<AcChartRow> rows) =>
            new(name, columns.Select(c => c.Header), columns.Select(c => c.Align == HorizontalAlignment.Right),
                rows.Select(r => columns.Select(c => c.Text(r) ?? "").ToArray()));

        sealed class RowComparer
        {
            readonly Column column;
            readonly bool descending;
            public RowComparer(Column column, bool descending) { this.column = column; this.descending = descending; }
            public int Compare(AcChartRow a, AcChartRow b)
            {
                int c = Comparer<IComparable>.Default.Compare(column.Key(a), column.Key(b));
                if (c == 0) { c = string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase); }
                if (c == 0) { c = string.CompareOrdinal(a.Difficulty, b.Difficulty); }
                return descending ? -c : c;
            }
        }
    }

    /// <summary>Window with the charts behind a lamp table cell</summary>
    public sealed class AcChartListDialog : Form
    {
        public AcChartListDialog(string title, List<AcChartRow> rows, bool includeHidden)
        {
            Text = $"{title}（{rows.Count} 譜面）";
            Width = 1500;
            Height = 700;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            var list = new AcChartList { Dock = DockStyle.Fill, IncludeHidden = () => includeHidden };
            list.SetRows(rows);
            Controls.Add(list);
            Controls.Add(new Label { Dock = DockStyle.Bottom, Height = 22, Padding = new Padding(4, 4, 0, 0), ForeColor = SystemColors.GrayText, Text = "列の見出しをクリックで並べ替え。Esc で閉じる" });
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { Close(); } };
        }
    }

    /// <summary>Cross table of the INFINITAS lamp (rows) × the arcade lamp (columns), cells colored by which side is better</summary>
    public class AcCrossTable : UserControl
    {
        /* Rows: INFINITAS clear mark, best first; columns: arcade clear mark (no PERFECT in the arcade CSV) */
        static readonly string[] InfMarks = { "PERFECT CLEAR", "FULLCOMBO CLEAR", "EXHARD CLEAR", "HARD CLEAR", "CLEAR", "EASY CLEAR", "ASSIST CLEAR", "FAILED", "NO PLAY" };
        static readonly string[] AcMarks = { "FULLCOMBO CLEAR", "EXHARD CLEAR", "HARD CLEAR", "CLEAR", "EASY CLEAR", "ASSIST CLEAR", "FAILED", "NO PLAY" };
        const string InfHiddenLabel = "未解禁・非表示", NotInInf = "INF に無い", NotInAc = "AC に無い", Total = "合計";
        static readonly Dictionary<string, int> Rank = new()
        {
            ["PERFECT CLEAR"] = 7, ["FULLCOMBO CLEAR"] = 7, ["EXHARD CLEAR"] = 6, ["HARD CLEAR"] = 5, ["CLEAR"] = 4, ["EASY CLEAR"] = 3,
            ["ASSIST CLEAR"] = 2, ["FAILED"] = 1, ["NO PLAY"] = 0, [InfHiddenLabel] = 0,
        };
        static readonly Color InfBack = Color.FromArgb(220, 240, 220), AcBack = Color.FromArgb(248, 222, 222), SameBack = Color.FromArgb(235, 235, 235);

        /// <summary>DataGridView handles Enter itself (moves to the next row) before KeyDown, so catch it here</summary>
        sealed class EnterGrid : DataGridView
        {
            public event Action EnterPressed;
            protected override bool ProcessDialogKey(Keys keyData)
            {
                if (keyData == Keys.Enter && EnterPressed != null) { EnterPressed(); return true; }
                return base.ProcessDialogKey(keyData);
            }
            protected override bool ProcessDataGridViewKey(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && e.Modifiers == Keys.None && EnterPressed != null) { EnterPressed(); return true; }
                return base.ProcessDataGridViewKey(e);
            }
        }

        readonly EnterGrid grid = new()
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.CellSelect, BackgroundColor = SystemColors.Window, BorderStyle = BorderStyle.None,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
        };
        List<AcChartRow> rows = new();
        string[] rowLabels = Array.Empty<string>(), colLabels = Array.Empty<string>();
        public Func<bool> IncludeHidden = () => false;
        public event Action<string, List<AcChartRow>> CellOpened;

        static string InfLabel(AcChartRow r, bool includeHidden) =>
            !r.InInf || (r.InfHidden && !includeHidden) ? NotInInf : r.InfHidden ? InfHiddenLabel : r.ClearMark;

        static string AcLabel(AcChartRow r) => r.InAc ? r.AcClearMark : NotInAc;

        public AcCrossTable()
        {
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.RowTemplate.Height = 24;
            grid.CellDoubleClick += (_, e) => Open(e.RowIndex, e.ColumnIndex);
            grid.EnterPressed += () => { if (grid.CurrentCell != null) { Open(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex); } };
            TableCopy.Attach(grid, new ToolStripMenuItem("このセルの譜面一覧", null, (_, _) =>
            {
                if (grid.CurrentCell != null) { Open(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex); }
            }) { ShortcutKeyDisplayString = "Enter" });
            var note = new Label
            {
                Dock = DockStyle.Top, Height = 22, Padding = new Padding(4, 4, 0, 0), ForeColor = SystemColors.GrayText,
                Text = "縦: INF のクリアマーク、横: AC のクリアマーク。緑 = INF の方が良い、赤 = AC の方が良い、灰色 = 同じ（PERFECT は FULLCOMBO と同じ扱い）",
            };
            Controls.Add(grid);
            Controls.Add(note);
        }

        /// <summary>Labels used in the table, counts by (INF label, AC label)</summary>
        static (string[] rows, string[] cols, Dictionary<(string, string), List<AcChartRow>> cells) Build(List<AcChartRow> rows, bool includeHidden)
        {
            var cells = rows.GroupBy(r => (InfLabel(r, includeHidden), AcLabel(r))).ToDictionary(g => g.Key, g => g.ToList());
            var rowLabels = InfMarks.Append(InfHiddenLabel).Append(NotInInf)
                .Where(l => InfMarks.Contains(l) || cells.Keys.Any(k => k.Item1 == l)).ToArray();
            var colLabels = AcMarks.Append(NotInAc).ToArray();
            return (rowLabels, colLabels, cells);
        }

        public void SetRows(List<AcChartRow> newRows)
        {
            rows = newRows;
            var (rl, cl, cells) = Build(rows, IncludeHidden());
            rowLabels = rl;
            colLabels = cl;
            grid.SuspendLayout();
            grid.Rows.Clear();
            grid.Columns.Clear();
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "INF ＼ AC", Width = 150, Frozen = true, SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (var c in colLabels.Append(Total))
            {
                var col = new DataGridViewTextBoxColumn { HeaderText = c, Width = 92, SortMode = DataGridViewColumnSortMode.NotSortable };
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                grid.Columns.Add(col);
            }
            foreach (var r in rowLabels.Append(Total))
            {
                var values = new List<object> { r };
                foreach (var c in colLabels.Append(Total)) { values.Add(Count(cells, r, c).ToString("N0")); }
                int idx = grid.Rows.Add(values.ToArray());
                for (int i = 0; i < colLabels.Length; i++)
                {
                    if (!Rank.TryGetValue(r, out var ir) || !Rank.TryGetValue(colLabels[i], out var ar)) { continue; }
                    grid.Rows[idx].Cells[i + 1].Style.BackColor = ir > ar ? InfBack : ir < ar ? AcBack : SameBack;
                }
                if (r == Total) { grid.Rows[idx].DefaultCellStyle.Font = new Font(grid.Font, FontStyle.Bold); }
            }
            grid.Columns[^1].DefaultCellStyle.Font = new Font(grid.Font, FontStyle.Bold);
            grid.ResumeLayout();
        }

        static int Count(Dictionary<(string, string), List<AcChartRow>> cells, string r, string c) =>
            cells.Where(kv => (r == Total || kv.Key.Item1 == r) && (c == Total || kv.Key.Item2 == c)).Sum(kv => kv.Value.Count);

        void Open(int rowIndex, int columnIndex)
        {
            if (rowIndex < 0 || columnIndex < 1 || rowIndex > rowLabels.Length || columnIndex > colLabels.Length + 1) { return; }
            var r = rowIndex < rowLabels.Length ? rowLabels[rowIndex] : Total;
            var c = columnIndex - 1 < colLabels.Length ? colLabels[columnIndex - 1] : Total;
            bool hidden = IncludeHidden();
            var charts = rows.Where(x => (r == Total || InfLabel(x, hidden) == r) && (c == Total || AcLabel(x) == c)).ToList();
            if (charts.Count == 0) { return; }
            CellOpened?.Invoke($"INF {r} × AC {c}", charts);
        }

        public static ExcelSheet Sheet(string name, List<AcChartRow> rows, bool includeHidden)
        {
            var (rl, cl, cells) = Build(rows, includeHidden);
            var headers = new[] { "INF ＼ AC" }.Concat(cl).Append(Total);
            var data = rl.Append(Total).Select(r => new[] { r }.Concat(cl.Append(Total).Select(c => Count(cells, r, c).ToString("N0"))).ToArray());
            return new ExcelSheet(name, headers, headers.Select((_, i) => i > 0), data) { Caption = "縦: INF のクリアマーク、横: AC のクリアマーク（全譜面）" };
        }
    }
}
