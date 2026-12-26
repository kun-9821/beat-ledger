namespace BeatLedger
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
        readonly CheckBox chkNormalize = new() { Text = "曲名を正規化しても照合", AutoSize = true, Padding = new Padding(8, 4, 0, 0) };
        readonly ToolTip infoTip = new() { AutoPopDelay = 30000 };
        readonly ComboBox versionBox = DropDownFit.Attach(new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 });
        ScoreDatabase db;
        List<AcImportInfo> imports = new();
        bool filling;
        /// <summary>Status bar text of the main window</summary>
        public event Action<string> Status;

        /// <summary>One arcade version in the version box</summary>
        sealed record VersionItem(int No, string Text)
        {
            public override string ToString() => Text;
        }

        static string VersionName(int no) => Names.DefaultSeries.FirstOrDefault(s => s.no == no).name ?? $"Ver.{no}";

        int? SelectedVersion => (versionBox.SelectedItem as VersionItem)?.No;

        public AcCompareTab(ClientSettings settings)
        {
            this.settings = settings;
            var btnMatch = new Button { Text = "曲の照合を確認...", AutoSize = true, Margin = new Padding(12, 3, 3, 3) };
            btnMatch.Click += (_, _) => ShowMatches();
            versionBox.SelectedIndexChanged += (_, _) =>
            {
                if (filling) { return; }
                settings.AcVersion = SelectedVersion;
                try { settings.Save(); } catch (Exception e) { Status?.Invoke($"設定の保存に失敗: {e.Message}"); }
                ShowVersion();
            };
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

            /* One row (wraps only when the window is narrow): the version and the matching (importing and deleting are in the ファイル menu) */
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2, 2, 2, 0), WrapContents = true };
            bar.Controls.AddRange(new Control[]
            {
                new Label { Text = "比べる AC:", AutoSize = true, Padding = new Padding(4, 7, 0, 0) }, versionBox,
                btnMatch, chkNormalize,
                ColumnLayout.Button(() => AcChartList.OpenDisplaySettings(FindForm()), new Padding(12, 3, 3, 3)), importInfo,
            });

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
        public void Reload(ScoreDatabase database) => _ = ReloadAsync(database);

        /// <summary>Matches the arcade titles and reads the versions on the thread pool, then the two sides</summary>
        public async Task ReloadAsync(ScoreDatabase database)
        {
            db = database;
            bool normalize = settings.AcNormalizeTitles;
            (aliasWarnings, imports) = await db.ReadAsync(() =>
            {
                var resolver = new MusicAliasResolver(db.GetSongTitles(), normalize);
                db.ResolveAcSongs(resolver);
                var splits = AcChartSplits.Load();
                db.RefreshAcSplits(splits);
                return (resolver.Warnings.Count + splits.Warnings.Count, db.GetAcImports());
            });
            await FillVersions(settings.AcVersion);
        }

        int aliasWarnings;

        /// <summary>Versions that have a file, newest first; selects <paramref name="select"/> when it's there, else the newest</summary>
        Task FillVersions(int? select)
        {
            filling = true;
            versionBox.BeginUpdate();
            versionBox.Items.Clear();
            foreach (var g in imports.GroupBy(i => i.VersionNo).OrderByDescending(g => g.Key))
            {
                versionBox.Items.Add(new VersionItem(g.Key, $"{VersionName(g.Key)}（{string.Join("・", g.Select(i => i.Side).OrderByDescending(s => s))}）"));
            }
            versionBox.EndUpdate();
            var items = versionBox.Items.Cast<VersionItem>().ToList();
            versionBox.SelectedItem = items.FirstOrDefault(i => i.No == select) ?? items.FirstOrDefault();
            filling = false;
            return ShowVersion();
        }

        static string DateOnly(string played) => string.IsNullOrEmpty(played) ? "-" : played.Length >= 10 ? played[..10] : played;

        Task ShowVersion()
        {
            var ver = SelectedVersion;
            var files = imports.Where(i => i.VersionNo == ver).ToList();
            /* Short on the row (the date of the last play), the rest in the tooltip */
            importInfo.Text = ver == null
                ? "AC のスコア CSV はまだ取り込まれていません（メニューの「ファイル」→「AC のスコアCSV」から取り込めます）"
                : string.Join("　", files.Select(i => $"{i.Side} 最終プレー {DateOnly(i.NewestPlay)}"));
            var detail = ver == null
                ? "KONAMI のサイトの「スコアデータのダウンロード」の SP・DP の CSV を取り込んでください"
                : string.Join("\n", files.Select(i => $"{i.Side}: {i.Songs:N0}曲・最終プレー {i.NewestPlay ?? "-"}・取り込み {i.ImportedAt.ToLocalTime():yyyy/MM/dd HH:mm}（{i.FileName}）"));
            if (aliasWarnings > 0)
            {
                importInfo.Text += $"　別名ファイルの警告 {aliasWarnings} 件";
                detail += $"\n別名ファイルの警告 {aliasWarnings} 件（曲の照合を確認...）";
            }
            infoTip.SetToolTip(importInfo, detail);
            infoTip.SetToolTip(versionBox, detail);
            return Task.WhenAll(new[] { sp, dp }.Select(v => v.SetVersion(db, ver, ver == null ? null : VersionName(ver.Value), files.Any(i => i.Side == v.PlaySide))));
        }


        /// <summary>The AC のスコアCSV submenu of the ファイル menu: importing (files, a folder) and deleting the version selected here</summary>
        public void FillMenu(ToolStripMenuItem parent)
        {
            if (parent.DropDown is ToolStripDropDownMenu dd) { dd.ShowItemToolTips = true; }
            parent.DropDownItems.Add(new ToolStripMenuItem("CSVを取り込む...", null, (_, _) => Import())
            {
                ToolTipText = "・KONAMI のサイトからダウンロードした AC のスコア CSV（SP・DP）を取り込みます",
            });
            parent.DropDownItems.Add(new ToolStripMenuItem("フォルダから取り込む...", null, (_, _) => ImportFolder())
            {
                ToolTipText = "・選んだフォルダの下（サブフォルダも）の …_sp_score.csv・…_dp_score.csv をすべて取り込みます\n" +
                              "・AC のバージョンは CSV の中身で決まるので、フォルダ名は何でもかまいません",
            });
            parent.DropDownItems.Add(new ToolStripSeparator());
            var delete = new ToolStripMenuItem("削除...", null, (_, _) => DeleteVersion());
            parent.DropDownItems.Add(delete);
            /* The version selected in the AC比較 tab, named in the item */
            parent.DropDownOpening += (_, _) =>
            {
                var ver = SelectedVersion;
                delete.Enabled = ver != null;
                delete.Text = ver == null ? "削除..." : $"「{VersionName(ver.Value)}」の取り込みを削除...";
                delete.ToolTipText = "・AC比較タブの「比べる AC」で選んでいるバージョンの取り込みを削除します";
            };
        }
        bool CanImport()
        {
            if (db == null) { return false; }
            if (db.CountCharts() > 0) { return true; }
            MessageBox.Show(FindForm(), "先に Reflux に接続して INFINITAS の曲データを取得してください（曲名で照合するため）。", "AC のスコア CSV",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        void Import()
        {
            if (!CanImport()) { return; }
            using var dialog = new OpenFileDialog
            {
                Title = "AC のスコア CSV（SP・DP を両方選べます）",
                Filter = "スコア CSV (*.csv)|*.csv|すべてのファイル (*.*)|*.*",
                Multiselect = true,
            };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) { return; }
            var files = new List<(string path, string side)>();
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
                files.Add((path, side));
            }
            ImportFiles(files);
        }

        void ImportFolder()
        {
            if (!CanImport()) { return; }
            using var dialog = new FolderBrowserDialog
            {
                Description = "AC のスコア CSV のあるフォルダ（サブフォルダの …_sp_score.csv・…_dp_score.csv もすべて取り込みます）",
                UseDescriptionForTitle = true,
            };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) { return; }
            List<(string, string)> files;
            try
            {
                /* Only the site's file names (…_sp_score.csv), not other CSVs kept in the same folders */
                files = Directory.EnumerateFiles(dialog.SelectedPath, "*_score.csv", SearchOption.AllDirectories)
                    .Select(p => (p, AcScoreCsv.SideFromFileName(p))).Where(f => f.Item2 != null).OrderBy(f => f.p, StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception e)
            {
                MessageBox.Show(FindForm(), $"フォルダを読めませんでした: {e.Message}", "AC のスコア CSV", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (files.Count == 0)
            {
                MessageBox.Show(FindForm(), "…_sp_score.csv・…_dp_score.csv が見つかりませんでした。", "AC のスコア CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ImportFiles(files);
        }

        /// <summary>Read every file first; when several files are of the same version and side, the one with the newest play wins</summary>
        void ImportFiles(List<(string path, string side)> paths)
        {
            if (paths.Count == 0) { return; }
            var warnings = new List<string>();
            var read = new List<AcScoreFile>();
            Cursor = Cursors.WaitCursor;
            try
            {
                foreach (var (path, side) in paths)
                {
                    try
                    {
                        var file = AcScoreCsv.Read(path, side);
                        warnings.AddRange(file.Warnings.Select(w => $"{path} {w}"));
                        if (file.VersionNo == null) { warnings.Add($"{path}: AC のバージョンが分からないので取り込みません（{file.Version}）"); continue; }
                        read.Add(file);
                    }
                    catch (Exception e)
                    {
                        warnings.Add($"{path}: 読めませんでした（{e.Message}）");
                    }
                }
                var resolver = Resolver();
                var done = new List<AcScoreFile>();
                foreach (var g in read.GroupBy(f => (f.VersionNo, f.Side)))
                {
                    var file = g.OrderByDescending(f => f.NewestPlay ?? DateTime.MinValue).First();
                    foreach (var skipped in g.Where(f => f != file))
                    {
                        warnings.Add($"{skipped.Path}: {VersionName(g.Key.VersionNo.Value)} {g.Key.Side} の CSV が2つあるので、最終プレーの新しい {file.Path} を取り込みました");
                    }
                    /* Charts changed by hand: keep them, or take the file's */
                    bool keep = false;
                    int edits = db.CountAcEdits(g.Key.VersionNo.Value, g.Key.Side);
                    if (edits > 0)
                    {
                        var answer = MessageBox.Show(FindForm(),
                            $"{VersionName(g.Key.VersionNo.Value)} {g.Key.Side} には、手で編集した譜面が {edits:N0} 件あります。\n\n" +
                            "はい: 手で編集した譜面はそのまま残し、ほかを CSV の内容にする\nいいえ: すべて CSV の内容にする（手で編集した内容は消えます）\nキャンセル: この CSV は取り込まない",
                            "AC のスコア CSV", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                        if (answer == DialogResult.Cancel) { continue; }
                        keep = answer == DialogResult.Yes;
                    }
                    db.SaveAcScores(file, resolver, keep);
                    done.Add(file);
                }
                var versions = done.Select(f => f.VersionNo.Value).Distinct().ToList();
                imports = db.GetAcImports();
                aliasWarnings = resolver.Warnings.Count;
                /* One version imported: show it. Several: keep the current one (or the newest) */
                FillVersions(versions.Count == 1 ? versions[0] : SelectedVersion);
                if (versions.Count == 1) { settings.AcVersion = versions[0]; try { settings.Save(); } catch { /* shown next time */ } }
                if (done.Count > 0)
                {
                    Status?.Invoke("AC のスコア CSV を取り込みました: " + string.Join(" / ", done.OrderByDescending(f => f.VersionNo).ThenByDescending(f => f.Side)
                        .Select(f => $"{VersionName(f.VersionNo.Value)} {f.Side}（{f.Songs.Count:N0}曲・{f.Songs.Sum(s => s.Charts.Count):N0}譜面）")));
                }
            }
            finally { Cursor = Cursors.Default; }
            if (warnings.Count > 0)
            {
                MessageBox.Show(FindForm(), string.Join("\n", warnings.Take(30)) + (warnings.Count > 30 ? $"\n…ほか {warnings.Count - 30} 件" : ""),
                    "AC のスコア CSV", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void DeleteVersion()
        {
            if (db == null || SelectedVersion is not int ver) { return; }
            if (MessageBox.Show(FindForm(), $"{VersionName(ver)} の AC のスコア（SP・DP）を削除しますか？\n（CSV を取り込み直せば元に戻ります）", "AC のスコア CSV",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) { return; }
            db.DeleteAcVersion(ver);
            imports = db.GetAcImports();
            FillVersions(null);
            Status?.Invoke($"{VersionName(ver)} の AC のスコアを削除しました");
        }

        void ShowMatches()
        {
            if (db == null) { return; }
            using var dialog = new AcMatchDialog(db, Resolver);
            dialog.ShowDialog(FindForm());
            if (dialog.Changed) { Reload(db); }
        }

        /// <summary>Lists and lamp tables of both sides (every chart), for Excel</summary>
        public IEnumerable<ExcelSheet> ExportSheets(bool all = false)
        {
            foreach (var v in new[] { sp, dp })
            {
                yield return v.ExportList(v.PlaySide, all);
                yield return v.ExportCross(v.PlaySide + "_ランプ対照表");
            }
        }

        public IEnumerable<(string, string)> ExportInfo()
        {
            var ver = SelectedVersion;
            yield return ("比べた AC のバージョン", ver == null ? "（取り込みなし）" : VersionName(ver.Value));
            foreach (var i in imports.Where(i => i.VersionNo == ver))
            {
                yield return ($"AC {i.Side} の CSV", $"{i.FileName}（最終プレー {i.NewestPlay ?? "-"}、取り込み {i.ImportedAt.ToLocalTime():yyyy/MM/dd HH:mm}）");
            }
            yield return ("照合", settings.AcNormalizeTitles ? "曲名・別名の完全一致と、機械的な正規化" : "曲名・別名の完全一致のみ");
            yield return ("INF の未解禁・非表示", $"SP: {(sp.IncludeHidden ? "含める" : "除く")} / DP: {(dp.IncludeHidden ? "含める" : "除く")}");
            yield return ("譜面", $"SP: {sp.ScopeLabel} / DP: {dp.ScopeLabel}");
            yield return ("片方が NO PLAY の譜面", $"SP: {(sp.PlayedOnly ? "除く" : "含める")} / DP: {(dp.PlayedOnly ? "除く" : "含める")}");
            yield return ("INF の AC に対する勝敗 SP", sp.RecordText);
            yield return ("INF の AC に対する勝敗 DP", dp.RecordText);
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
        readonly CheckBox chkHidden = new() { Text = "INF の未解禁・非表示も数える", AutoSize = true, Padding = new Padding(8, 4, 0, 0) };
        readonly CheckBox chkPlayed = new() { Text = "片方が NO PLAY の譜面を除く", AutoSize = true, Checked = true, Padding = new Padding(8, 4, 0, 0) };
        /* The side's counts and wins / losses / draws in one line (wraps only when the window is narrow) */
        readonly WrapLabel sideSummary = new() { Dock = DockStyle.Top, Padding = new Padding(4, 3, 0, 3) };
        readonly WrapLabel folderSummary = new() { Dock = DockStyle.Bottom, Padding = new Padding(4, 3, 0, 3) };
        ScoreDatabase db;
        bool firstLoad = true;
        /// <summary>Arcade version shown, null when none; the side may have no file of that version (imported)</summary>
        int? acVer;
        string acVerName;
        bool imported;

        public bool IncludeHidden => chkHidden.Checked;
        public bool PlayedOnly => chkPlayed.Checked;
        public string ScopeLabel => ScopeText;
        /// <summary>The side's wins / losses / draws, for Excel</summary>
        public string RecordText => HasData ? sideRecord : "";
        bool HasData => db != null && acVer != null && imported;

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
        /// <summary>
        /// "片方が NO PLAY の譜面を除く": a chart on a side must be played there (INF LOCKED / NOT DISPLAYED count as NO PLAY).
        /// A chart only on one side stays when it is played on that side
        /// </summary>
        string PlayedCond => chkPlayed.Checked ? $"AND (NOT ({InfCond}) OR inf_rank > 0) AND (NOT ({AcCond}) OR ac_rank > 0)" : "";
        /// <summary>Chart scope of the buttons: all / top / djp / one difficulty ("SPA")</summary>
        string scope = "all";
        string ScopeCond => ScoreDatabase.AcChartScopeCondition(scope);
        string ScopeText => Scopes().First(s => s.key == scope).text;

        IEnumerable<(string key, string text, string tip)> Scopes()
        {
            yield return ("all", "全譜面", "すべての譜面");
            yield return ("top", "最上位譜面", "曲ごとにいちばん上の譜面だけ（INF・AC のどちらかにある譜面のうち、LEGGENDARIA があれば LEGGENDARIA、無ければ ANOTHER …）");
            yield return ("djp", "DJP対象譜面", "曲ごとに、INF で今いちばん DJ POINT が高い譜面だけ（曲スコア一覧の DJ POINT の * の譜面）。INF でプレーしていない曲は出ません");
            foreach (var t in "BNHAL")
            {
                if (PlaySide == "DP" && t == 'B') { continue; } /* DP has no BEGINNER */
                yield return ($"{PlaySide}{t}", $"{PlaySide}{t}", $"{Names.ChartTypes[t]} だけ");
            }
        }

        string Filter => (preset.SelectedItem as Preset ?? Presets[0]).Sql(InfCond, AcCond) + " " + PlayedCond + " " + ScopeCond;

        public AcCompareView(string playSide)
        {
            PlaySide = playSide;
            preset.Items.AddRange(Presets);
            preset.DisplayMember = nameof(Preset.Name);
            preset.SelectedIndex = 0;
            preset.SelectedIndexChanged += (_, _) => RebuildTree();
            chkHidden.CheckedChanged += (_, _) => Reload();
            chkPlayed.CheckedChanged += (_, _) => Reload();
            tree.AfterSelect += (_, _) => folderTask = ShowSelectedFolderAsync();
            list.EditRequested += EditAcScore;
            list.SplitRequested += ToggleSplit;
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

            /* Options in one row (wraps only when the window is narrow): chart scope buttons like the score list's, the preset, the checks */
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2), WrapContents = true };
            top.Controls.Add(new Label { Text = "譜面:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            var tip = new ToolTip { AutoPopDelay = 30000 };
            foreach (var (key, text, scopeTip) in Scopes())
            {
                var button = new RadioButton
                {
                    Text = text, Tag = key, Appearance = Appearance.Button, AutoSize = true, Checked = key == scope,
                    TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 2, 0, 2), MinimumSize = new Size(44, 0),
                };
                tip.SetToolTip(button, scopeTip);
                button.CheckedChanged += (_, _) =>
                {
                    if (!button.Checked) { return; }
                    scope = (string)button.Tag;
                    Reload();
                };
                top.Controls.Add(button);
            }
            preset.Width = 240;
            top.Controls.Add(new Label { Text = "絞り込み:", AutoSize = true, Padding = new Padding(12, 6, 0, 0) });
            top.Controls.Add(preset);
            top.Controls.Add(chkPlayed);
            top.Controls.Add(chkHidden);
            tip.SetToolTip(chkPlayed, "INF・AC の両方でプレーした譜面だけを比べます（INF の未解禁・非表示も NO PLAY 扱い）。\n片方にしか無い譜面は、ある側でプレーしていれば残します");
            tip.SetToolTip(chkHidden, "INF の未解禁・非表示（LOCKED・NOT DISPLAYED）の譜面も INF にあるものとして数えます");
            var help = new Label { Text = "ⓘ 表の見かた", AutoSize = true, ForeColor = SystemColors.HotTrack, Padding = new Padding(12, 6, 0, 0), Cursor = Cursors.Help };
            tip.SetToolTip(help,
                "フォルダの件数は絞り込みのとおりに数えます（Lv・シリーズは INF の値。AC だけの譜面は AC の値）。クリアマークのフォルダは INF のクリアマークです。\n" +
                "INF の PERFECT は FULLCOMBO と同じに比べます（AC の CSV に PERFECT は無い）。\n" +
                "AC の EX スコアが空欄の譜面は、そのバージョンでプレーしていない譜面（ランプだけが前作から引き継がれている）です。\n" +
                "INF の勝敗は、INF から見た AC に対する勝・敗・分で、INF・AC の両方にある譜面だけを数えます（絞り込みには関係なく、譜面のボタンには従う）。\n" +
                "ランプ対照表のセルをダブルクリック（Enter）で譜面一覧。");
            top.Controls.Add(help);

            Controls.Add(split);
            Controls.Add(sideSummary);
            Controls.Add(top);
        }

        /// <summary>Show one arcade version (null: none imported); <paramref name="hasFile"/> = this side has a file of that version</summary>
        public Task SetVersion(ScoreDatabase database, int? ver, string name, bool hasFile)
        {
            db = database;
            acVer = ver;
            acVerName = name;
            imported = hasFile;
            return ReloadAsync();
        }

        void Reload() => _ = ReloadAsync();

        /* The latest side / tree / folder asked for: an older read finishing later is dropped */
        int sideGeneration;
        int treeGeneration;
        int folderGeneration;
        Task folderTask = Task.CompletedTask;

        /// <summary>The side's counts, then the tree and the selected folder (read and counted on the thread pool)</summary>
        async Task ReloadAsync()
        {
            int generation = ++sideGeneration;
            if (!HasData)
            {
                sideSummary.Text = acVer == null
                    ? "AC のスコア CSV を取り込むと、ここに INF と AC の比較が出ます（メニューの「ファイル」→「AC のスコアCSV」）"
                    : $"{acVerName} の {PlaySide} の CSV は取り込まれていません";
                await RebuildTreeAsync();
                return;
            }
            int ver = acVer.Value;
            var scopeCond = ScopeCond;
            bool hidden = chkHidden.Checked, played = chkPlayed.Checked;
            string counts, record;
            try
            {
                (counts, record) = await db.ReadAsync(() =>
                {
                    var all = db.GetAcCharts(PlaySide, ver, null, scopeCond);
                    return (AcCounts.Of(all, hidden).Text, AcRecord.Of(all, hidden, played).Text);
                });
            }
            catch (Exception e)
            {
                if (generation == sideGeneration) { sideSummary.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != sideGeneration || IsDisposed) { return; }
            var scopeLabel = scope == "all" ? "" : $"［{ScopeText}］";
            sideRecord = record;
            sideSummary.Text = $"{PlaySide} 全体{scopeLabel}（AC {acVerName}）　" + counts + $"　｜　INF の勝敗　{sideRecord}";
            await RebuildTreeAsync();
        }

        string sideRecord = "";

        void RebuildTree() => _ = RebuildTreeAsync();

        async Task RebuildTreeAsync()
        {
            int generation = ++treeGeneration;
            if (!HasData)
            {
                folderGeneration++;
                tree.Nodes.Clear();
                list.SetRows(new List<AcChartRow>());
                cross.SetRows(new List<AcChartRow>());
                folderSummary.Text = "";
                return;
            }
            int ver = acVer.Value;
            var filter = Filter;
            int total;
            List<FolderGroupInfo> groups;
            try
            {
                (total, groups) = await db.ReadAsync(() => (db.GetAcCharts(PlaySide, ver, null, filter).Count, db.GetAcFolderTree(PlaySide, ver, filter)));
            }
            catch (Exception e)
            {
                if (generation == treeGeneration) { folderSummary.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != treeGeneration || IsDisposed) { return; }
            var selectedKey = tree.SelectedNode?.Name;
            var expanded = new HashSet<string>(tree.Nodes.Cast<TreeNode>().Where(n => n.IsExpanded).Select(n => n.Name));
            tree.BeginUpdate();
            tree.Nodes.Clear();
            TreeSections.AddGroups(tree, groups, g =>
            {
                var groupNode = new TreeNode(g.Name) { Name = $"g{g.GroupId}" };
                foreach (var f in g.Folders)
                {
                    var text = f.Count < 0 ? $"{f.Name} (条件エラー)" : $"{f.Name} ({f.Count})";
                    var node = new TreeNode(text) { Name = $"f{f.FolderId}", Tag = f };
                    TreeSections.MarkNotPurchased(node, f);
                    groupNode.Nodes.Add(node);
                }
                return groupNode;
            }, new TreeNode($"全譜面 ({total})") { Name = "all" });
            foreach (TreeNode n in tree.Nodes) { if (expanded.Contains(n.Name)) { n.Expand(); } }
            tree.EndUpdate();
            var toSelect = selectedKey == null ? null : tree.Nodes.Find(selectedKey, true).FirstOrDefault();
            if (toSelect == null && firstLoad) { toSelect = tree.Nodes.Find("all", false).FirstOrDefault(); }
            firstLoad = false;
            if (toSelect != null)
            {
                tree.SelectedNode = toSelect; /* triggers ShowSelectedFolderAsync (nodes are new objects) */
                await folderTask;
            }
            else
            {
                folderGeneration++;
                list.SetRows(new List<AcChartRow>());
                cross.SetRows(new List<AcChartRow>());
                folderSummary.Text = "左のフォルダを選択してください";
            }
        }

        (string condition, string title)? SelectedFolder()
        {
            var node = tree.SelectedNode;
            if (node == null || TreeSections.IsHeading(node)) { return null; }
            if (node.Tag is FolderInfo f) { return f.Count < 0 ? null : (f.Condition, $"{node.Parent.Text} / {f.Name}"); }
            return node.Name == "all" ? (null, "全譜面") : (TreeSections.GroupCondition(node), TreeSections.GroupTitle(node));
        }

        async Task ShowSelectedFolderAsync()
        {
            if (!HasData) { return; }
            int generation = ++folderGeneration;
            var selected = SelectedFolder();
            if (selected == null)
            {
                if (tree.SelectedNode?.Tag is FolderInfo bad) { folderSummary.Text = $"条件式エラー: {bad.Condition}"; }
                list.SetRows(new List<AcChartRow>());
                cross.SetRows(new List<AcChartRow>());
                return;
            }
            var (condition, title) = selected.Value;
            int ver = acVer.Value;
            var filter = Filter;
            var scopeCond = ScopeCond;
            bool hidden = chkHidden.Checked, played = chkPlayed.Checked;
            List<AcChartRow> shown;
            string counts, record;
            try
            {
                (shown, counts, record) = await db.ReadAsync(() =>
                {
                    var rows = db.GetAcCharts(PlaySide, ver, condition, filter);
                    db.AttachCharts(rows);
                    var folderAll = db.GetAcCharts(PlaySide, ver, condition, scopeCond);
                    return (rows, AcCounts.Of(folderAll, hidden).Text, AcRecord.Of(folderAll, hidden, played).Text);
                });
            }
            catch (Exception e)
            {
                if (generation == folderGeneration) { folderSummary.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != folderGeneration || IsDisposed) { return; }
            if (scope != "all") { title += $"［{ScopeText}］"; }
            list.SetRows(shown);
            cross.SetRows(shown);
            var name = (preset.SelectedItem as Preset)?.Name ?? "";
            folderSummary.Text = $"{title}　{counts}　｜　INF の勝敗　{record}" +
                                 $"　｜　表示（{name}）: {shown.Count:N0} 譜面";
        }

        /// <summary>Change the arcade score of a chart by hand (the premium service gone, no more CSV), then count everything again</summary>
        void EditAcScore(AcChartRow row)
        {
            if (!HasData) { return; }
            if (!row.InAc && row.SongId == null) { return; }
            if (!row.InAc && row.IsSplit)
            {
                MessageBox.Show(FindForm(), "この譜面は INF と AC で別の譜面として扱っています。\n・AC のスコアは「ACのみ」の行で編集してください。",
                    "AC のスコアを編集", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var dialog = new AcScoreEditDialog(row, acVerName);
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) { return; }
            try
            {
                if (dialog.DeleteRequested) { db.DeleteAcScore(row); }
                else { db.SaveAcScoreEdit(row, dialog.Level, dialog.Lamp, dialog.ExScore, dialog.MissCount, dialog.DjLevel); }
            }
            catch (Exception e)
            {
                MessageBox.Show(FindForm(), "保存できませんでした: " + e.Message, "AC のスコアを編集", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Reload();
        }

        /// <summary>Treat the chart as different on INFINITAS and the arcade, or as the same again (ac-different-charts.user.tsv)</summary>
        async void ToggleSplit(AcChartRow row, bool different)
        {
            if (row.SongId == null) { return; }
            try
            {
                AcChartSplits.SetUser(row.SongId, row.Difficulty, different, AcChartSplits.ByDefault(row.AcSplit), row.Title);
                await db.ReadAsync(() => { db.RefreshAcSplits(AcChartSplits.Load()); return 0; });
            }
            catch (Exception e)
            {
                MessageBox.Show(FindForm(), "保存できませんでした: " + e.Message, "別の譜面として扱う", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Reload();
        }

        /// <summary>Every chart of the side (whatever folder or filter is selected), for Excel</summary>
        public ExcelSheet ExportList(string name, bool all = false) => list.ExportSheet(name, AllRows(), all);

        List<AcChartRow> AllRows()
        {
            if (!HasData) { return new List<AcChartRow>(); }
            var rows = db.GetAcCharts(PlaySide, acVer.Value, null, Presets[0].Sql(InfCond, AcCond) + " " + PlayedCond + " " + ScopeCond);
            db.AttachCharts(rows);
            return rows;
        }

        public ExcelSheet ExportCross(string name)
        {
            var rows = AllRows();
            return AcCrossTable.Sheet(name, rows, chkHidden.Checked);
        }
    }

    /// <summary>
    /// Wins / losses / draws of INFINITAS against the arcade over the charts on both sides (whatever the preset).
    /// Clear lamp: PERFECT = FULLCOMBO; with "片方が NO PLAY の譜面を除く", charts NO PLAY on either side aren't counted.
    /// EX score: only charts with a score on both sides (an arcade score of 0 = not played in that version)
    /// </summary>
    public readonly record struct AcRecord(int LampWin, int LampLose, int LampDraw, int ExWin, int ExLose, int ExDraw)
    {
        public static AcRecord Of(IEnumerable<AcChartRow> rows, bool includeHidden, bool playedOnly)
        {
            int lw = 0, ll = 0, ld = 0, ew = 0, el = 0, ed = 0;
            foreach (var r in rows)
            {
                if (!AcCounts.OnInf(r, includeHidden) || !r.InAc) { continue; }
                int inf = r.InfRank ?? 0, ac = r.AcRank ?? 0;
                if (!playedOnly || (inf > 0 && ac > 0))
                {
                    if (inf > ac) { lw++; } else if (inf < ac) { ll++; } else { ld++; }
                }
                if (r.ExScore > 0 && r.AcExScore > 0)
                {
                    if (r.ExScore > r.AcExScore) { ew++; } else if (r.ExScore < r.AcExScore) { el++; } else { ed++; }
                }
            }
            return new AcRecord(lw, ll, ld, ew, el, ed);
        }

        public string Text => $"クリアランプ {LampWin:N0}勝 {LampLose:N0}敗 {LampDraw:N0}分　EXスコア {ExWin:N0}勝 {ExLose:N0}敗 {ExDraw:N0}分";
    }

    /// <summary>Songs and charts on each side and on both, shown as "INF 全 N曲 n譜面、AC 全 N曲 n譜面、共通 N曲 n譜面"</summary>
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
        /* Every column in the default order, and those shown (表示設定) */
        readonly Column[] allColumns;
        Column[] columns;
        int sortColumn = -1;
        bool sortDescending;

        static readonly ColumnSet<Column> AcSet = new("ac", "AC比較", c => c.Header)
        {
            Required = new HashSet<string> { "曲名", "譜面", InfHeader, AcHeader },
            /* INF and AC show the lamp, the DJ LEVEL and the EX score as marks: the separate columns are off at first */
            Off = new HashSet<string>
            {
                "INF Lv", "AC Lv", "Lv違い", SplitHeader, "INF クリアマーク", "INF " + ColumnLayout.DjShort, "INF " + ColumnLayout.ExShort, "AC クリアマーク", "AC " + ColumnLayout.DjShort, "AC " + ColumnLayout.ExShort, ColumnLayout.ExShort + "差（INF−AC）",
                "アーティスト", "BPM", "登場作品", "クリアレート", "追加日", "AC の曲名", "照合",
            },
        };

        /// <summary>The 表示設定 window of AC比較 (SP / DP and the lamp table's chart lists share the columns)</summary>
        public static void OpenDisplaySettings(IWin32Window owner) =>
            ColumnLayout.Open(owner, "AC比較", new[] { AcSet }, 0,
                ColumnLayout.LampAnimationOption, ColumnLayout.ShortChartTypeOption(ColumnLayout.AcTab), ColumnLayout.ClearMarkOption);

        /// <summary>The columns again as chosen, keeping the sort</summary>
        void SetColumns()
        {
            var sortHeader = sortColumn >= 0 && sortColumn < columns?.Length ? columns[sortColumn].Header : null;
            columns = AcSet.Shown(allColumns);
            sortColumn = sortHeader == null ? -1 : Array.FindIndex(columns, c => c.Header == sortHeader);
            list.BeginUpdate();
            list.Columns.Clear();
            foreach (var c in columns) { ColumnLayout.AddColumn(list, c.Header, c.Width, c.Align, ColumnLayout.AcTab); }
            list.EndUpdate();
            if (lamps != null) { lamps.Animate = ColumnLayout.LampAnimation; }
            list.Invalidate();
        }
        /* Virtual mode: the rows in display order, items are made when shown
           (also avoids ListView.Items.Clear() of .NET 9, which fails while a UI Automation client is attached) */
        List<AcChartRow> rows = new();
        public Func<bool> IncludeHidden = () => false;

        /* The players' columns of ライバル比較 for INF and AC: the DJ LEVEL and lamp as marks, the EX score and, for AC, INF's gap to it */
        const string InfHeader = "INF", AcHeader = "AC";
        ListLamps lamps;

        static readonly Dictionary<string, string> ShortMark = new()
        {
            ["NO PLAY"] = "", ["LOCKED"] = "未解禁", ["NOT DISPLAYED"] = "非表示", ["FAILED"] = "F", ["ASSIST CLEAR"] = "AC", ["EASY CLEAR"] = "EC", ["CLEAR"] = "CL",
            ["HARD CLEAR"] = "HC", ["EXHARD CLEAR"] = "EXH", ["FULLCOMBO CLEAR"] = "FC", ["PERFECT CLEAR"] = "PFC",
        };

        /// <summary>The INF / AC cell as text (copies, Excel, and the rows not drawn as marks): "2284 HC"</summary>
        static string CellText(int? ex, string mark) =>
            $"{(ex > 0 ? ex.ToString() : "")} {ShortMark.GetValueOrDefault(mark ?? "", mark ?? "")}".Trim();

        /* The rows as ListLamps draws them */
        static ChartRow InfRow(AcChartRow r) => new() { ClearMark = r.ClearMark ?? "NO PLAY", DjLevel = r.DjLevel ?? "", ExScore = r.ExScore, Notes = r.Notes ?? 0 };
        static ChartRow AcRow(AcChartRow r) =>
            new() { ClearMark = r.AcClearMark ?? "NO PLAY", DjLevel = r.AcDjLevel ?? "", ExScore = r.AcExScore > 0 ? r.AcExScore : null, Notes = r.Notes ?? 0 };

        ListLamps.ScoreCell? MarkCell(ListViewItem item, int col) =>
            col >= columns.Length || item.Tag is not AcChartRow r ? null
            : columns[col].Header == InfHeader ? (r.InInf ? new ListLamps.ScoreCell(InfRow(r), null, false) : null)
            : columns[col].Header == AcHeader ? (r.InAc ? new ListLamps.ScoreCell(AcRow(r), ExGap(r), true) : null)
            : null;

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

        static string Mark(string m) => ColumnLayout.ClearMarkText(m) ?? "";

        static string LevelText(AcChartRow r) =>
            !r.InInf ? r.AcLevel?.ToString() ?? ""
            : r.InAc && r.AcLevel is int ac && ac != r.Level ? $"{r.Level}（AC {ac}）"
            : r.Level?.ToString() ?? "";

        const string SplitHeader = "別譜面";

        /// <summary>Why the row is one side of a chart split in two (AcChartSplits)</summary>
        static string SplitText(string reason) => reason switch
        {
            AcChartSplits.Bundled => "別（同梱）",
            AcChartSplits.User => "別（手動）",
            AcChartSplits.Auto => "別（" + ColumnLayout.ExShort + "）",
            AcChartSplits.Same => "同じ（手動）",
            _ => "",
        };

        static string MatchJa(string m) => m switch
        {
            MusicAliasResolver.ByTitle => "",
            MusicAliasResolver.ByAlias => "別名",
            MusicAliasResolver.ByUserAlias => "別名（ユーザー）",
            MusicAliasResolver.ByNormalized => "機械的な正規化",
            ScoreDatabase.AcDuplicate => "重複（INF の同じ曲に別の AC の曲名）",
            _ => "",
        };

        public AcChartList()
        {
            allColumns = new Column[]
            {
                new("曲名", 220, HorizontalAlignment.Left, r => r.Title, r => r.Title),
                new("アーティスト", 120, HorizontalAlignment.Left, r => r.Artist ?? "", r => r.Artist ?? ""),
                new("BPM", 70, HorizontalAlignment.Right, r => r.Chart?.Bpm ?? "", r => r.Chart?.BpmMax ?? -1),
                new("登場作品", 120, HorizontalAlignment.Left, r => r.SeriesName, r => r.SeriesNo),
                new("譜面", 95, HorizontalAlignment.Left, r => ColumnLayout.ChartTypeText(ColumnLayout.AcTab, r.ChartType), r => Array.IndexOf(Names.ChartTypeOrder, r.ChartType)),
                /* INF's level (AC's for arcade-only charts), with AC's when it differs: "7（AC 10）" */
                new("Lv", 75, HorizontalAlignment.Right, LevelText, r => (r.InInf ? r.Level : r.AcLevel) ?? -1),
                new("INF Lv", 50, HorizontalAlignment.Right, r => r.InInf ? r.Level?.ToString() : "", r => r.InInf ? r.Level ?? -1 : -1),
                new(InfHeader, 125, HorizontalAlignment.Right, r => r.InInf ? CellText(r.ExScore, r.ClearMark) : "", r => r.InInf ? r.ExScore ?? -1 : -2),
                new("INF クリアマーク", 120, HorizontalAlignment.Left, r => r.InInf ? Mark(r.ClearMark) : "", r => r.InInf ? Array.IndexOf(Names.ClearMarks, r.ClearMark) : -1),
                new("INF " + ColumnLayout.DjShort, 70, HorizontalAlignment.Left, r => r.InInf ? Mark(r.DjLevel) : "", r => r.InInf ? Array.IndexOf(Names.DjLevels, r.DjLevel) : -1),
                new("INF " + ColumnLayout.ExShort, 65, HorizontalAlignment.Right, r => r.ExScore > 0 ? r.ExScore.ToString() : "", r => r.ExScore ?? -1),
                new("INF ミス", 60, HorizontalAlignment.Right, r => r.ExScore > 0 ? r.MissCount?.ToString() ?? "-" : "", r => r.ExScore > 0 ? r.MissCount ?? int.MaxValue : int.MaxValue),
                new("比較", 65, HorizontalAlignment.Center, r => Compare(r, IncludeHidden()), r => CompareKey(Compare(r, IncludeHidden()))),
                new(AcHeader, 175, HorizontalAlignment.Right, r => r.InAc ? CellText(r.AcExScore, r.AcClearMark) : "", r => r.InAc ? r.AcExScore ?? -1 : -2),
                new("AC クリアマーク", 120, HorizontalAlignment.Left, r => Mark(r.AcClearMark), r => r.AcRank ?? -1),
                new("AC " + ColumnLayout.DjShort, 70, HorizontalAlignment.Left, r => r.AcDjLevel ?? "", r => r.AcDjLevel == null ? -1 : Array.IndexOf(Names.DjLevels, r.AcDjLevel)),
                new("AC " + ColumnLayout.ExShort, 65, HorizontalAlignment.Right, r => r.AcExScore?.ToString() ?? "", r => r.AcExScore ?? -1),
                new("AC ミス", 60, HorizontalAlignment.Right, r => r.AcExScore > 0 ? r.AcMissCount?.ToString() ?? "-" : "", r => r.AcExScore > 0 ? r.AcMissCount ?? int.MaxValue : int.MaxValue),
                new("AC Lv", 50, HorizontalAlignment.Right, r => r.AcLevel?.ToString() ?? "", r => r.AcLevel ?? -1),
                new(ColumnLayout.ExShort + "差（INF−AC）", 105, HorizontalAlignment.Right, r => ExGap(r) is int g ? g.ToString("+0;-0;0") : "", r => ExGap(r) ?? int.MinValue),
                new("Lv違い", 55, HorizontalAlignment.Center, r => r.InInf && r.InAc && r.Level != r.AcLevel ? "≠" : "", r => r.InInf && r.InAc && r.Level != r.AcLevel ? 0 : 1),
                new(SplitHeader, 75, HorizontalAlignment.Left, r => SplitText(r.AcSplit), r => SplitText(r.AcSplit)),
                new("AC の曲名", 200, HorizontalAlignment.Left, r => r.AcTitle != null && r.AcTitle != r.Title ? r.AcTitle : "", r => r.AcTitle ?? ""),
                new("照合", 95, HorizontalAlignment.Left, r => MatchJa(r.AcMatch), r => r.AcMatch ?? ""),
                /* The arcade score was changed by hand (AcScoreEditDialog) */
                new("AC 手編集", 65, HorizontalAlignment.Center, r => r.AcEdited ? "✎" : "", r => r.AcEdited ? 0 : 1),
                new("クリアレート", 80, HorizontalAlignment.Right, r => r.Chart?.ClearRate is double v ? v.ToString("F2") + "%" : "", r => r.Chart?.ClearRate ?? -1),
                new("追加日", 80, HorizontalAlignment.Left, r => Names.AddedDate(r.Chart?.AddedVersion), r => r.Chart?.AddedVersion ?? ""),
            };
            AcSet.Columns ??= () => allColumns;
            lamps = new ListLamps(list)
            {
                ItemCell = MarkCell,
                ItemCellAnimated = (item, col) => MarkCell(item, col) is { } c && LampPainter.Animated(ListLamps.Of(c.Shown).lamp),
            };
            Disposed += (_, _) => lamps.Dispose();
            SetColumns();
            ColumnLayout.Changed += SetColumns;
            Disposed += (_, _) => ColumnLayout.Changed -= SetColumns;
            list.RetrieveVirtualItem += (_, e) => e.Item = ToItem(rows[e.ItemIndex]);
            /* Editing the arcade score: only where the owner handles it (not in the lamp table's chart lists) */
            var miEdit = new ToolStripMenuItem("AC のスコアを編集...", null, (_, _) => RequestEdit()) { ShortcutKeyDisplayString = "Enter / F2" };
            list.DoubleClick += (_, _) => RequestEdit();
            list.KeyDown += (_, e) =>
            {
                if (e.KeyCode is Keys.Enter or Keys.F2 && EditRequested != null) { RequestEdit(); e.Handled = true; }
            };
            list.ColumnClick += (_, e) =>
            {
                sortDescending = sortColumn == e.Column && !sortDescending;
                sortColumn = e.Column;
                Sort();
                list.Invalidate();
            };
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(list, true);
            ColumnLayout.AttachHeaderDrag(list, () => AcSet, i => columns != null && i < columns.Length ? columns[i].Header : null);
            var miSplit = new ToolStripMenuItem("INF と AC で別の譜面として扱う", null, (_, _) =>
            {
                if (Selected is AcChartRow r) { SplitRequested?.Invoke(r, !r.IsSplit); }
            });
            TableCopy.Attach(list, miEdit, miSplit);
            ColumnLayout.AddMenu(list, () => OpenDisplaySettings(FindForm()));
            list.ContextMenuStrip.Opening += (_, _) =>
            {
                miEdit.Visible = EditRequested != null;
                miEdit.Enabled = Selected != null;
                var r = Selected;
                /* Only charts both sides have (or had, when split) */
                miSplit.Visible = SplitRequested != null;
                miSplit.Enabled = r != null && r.SongId != null && (r.IsSplit || (r.InInf && r.InAc));
                miSplit.Checked = r?.IsSplit == true;
            };
            Controls.Add(list);
        }

        /// <summary>The owner edits the arcade score of a row (double-click, Enter, F2, right-click). Unset: the list is read only</summary>
        public event Action<AcChartRow> EditRequested;

        /// <summary>The owner treats the chart as different on the two sides (true) or as the same (false). Unset: no menu item</summary>
        public event Action<AcChartRow, bool> SplitRequested;

        AcChartRow Selected => list.SelectedIndices.Count > 0 && list.SelectedIndices[0] < rows.Count ? rows[list.SelectedIndices[0]] : null;

        void RequestEdit()
        {
            if (Selected is AcChartRow r) { EditRequested?.Invoke(r); }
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
            var item = new ListViewItem(columns[0].Text(r) ?? "") { Tag = r, UseItemStyleForSubItems = false };
            for (int i = 0; i < columns.Length; i++)
            {
                var sub = i == 0 ? item.SubItems[0] : item.SubItems.Add(columns[i].Text(r) ?? "");
                ChartColors.Paint(item, sub, columns[i].Header, r.ChartType);
                if (columns[i].Header == "比較")
                {
                    sub.ForeColor = sub.Text == "INF▲" ? InfBetter : sub.Text == "AC▲" ? AcBetter : SystemColors.GrayText;
                }
            }
            return item;
        }

        /// <summary>The rows with the columns shown (all: every column), for Excel</summary>
        public ExcelSheet ExportSheet(string name, List<AcChartRow> rows, bool all = false)
        {
            var cols = all ? AcSet.All(allColumns) : columns;
            return new(name, cols.Select(c => c.Header), cols.Select(c => c.Align == HorizontalAlignment.Right),
                rows.Select(r => cols.Select(c => c.Text(r) ?? "").ToArray()));
        }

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
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "INF ＼ AC", Width = UiLayout.Width(grid, "INF ＼ AC", 150), Frozen = true, SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (var c in colLabels.Append(Total))
            {
                var col = new DataGridViewTextBoxColumn { HeaderText = c, Width = UiLayout.Width(grid, c, 92), SortMode = DataGridViewColumnSortMode.NotSortable };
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

    /// <summary>Label docked top / bottom that is one line high, and grows only when its text wraps (a narrow window)</summary>
    public sealed class WrapLabel : Label
    {
        public WrapLabel()
        {
            AutoSize = false;
            TextAlign = ContentAlignment.MiddleLeft;
            Fit();
        }

        void Fit()
        {
            int width = ClientSize.Width - Padding.Horizontal;
            var text = string.IsNullOrEmpty(Text) ? "あ" : Text;
            var size = width <= 0
                ? TextRenderer.MeasureText("あ", Font)
                : TextRenderer.MeasureText(text, Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak);
            int h = size.Height + Padding.Vertical;
            if (Height != h) { Height = h; }
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Fit(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Fit(); }
        protected override void OnPaddingChanged(EventArgs e) { base.OnPaddingChanged(e); Fit(); }
    }
}
