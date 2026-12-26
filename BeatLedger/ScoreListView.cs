namespace BeatLedger
{
    /// <summary>
    /// Folder tree (2 levels: folder group → folder) on the left, chart list of the selected folder on the right.
    /// One instance per play side (SP / DP).
    /// Normal mode has a player selector: my own scores, or one rival's (folders, counts and values follow the selection).
    /// Compare mode lists my score next to every rival of the play side.
    /// </summary>
    public class ScoreListView : UserControl
    {
        readonly string playSide;
        readonly bool compare;
        readonly TreeView tree;
        readonly ListView list;
        readonly Label summary;
        readonly ComboBox player = DropDownFit.Attach(new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 });
        /* Compare mode: the rival compared with, the filter and its buttons, the win / lose / draw table, the tree's bars */
        readonly ComboBox rivalBox = DropDownFit.Attach(new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 });
        RivalCompare.Filter rivalFilter = RivalCompare.Filter.Default;
        SegmentedButtons targetButtons, clearButtons, scoreButtons, joinButtons, djpButtons, treeAxisButtons;
        /* The filter row's EX score / clear lamp part and its DJP part (shown in the DJP mode instead) */
        Control[] chartFilterControls = Array.Empty<Control>(), djpFilterControls = Array.Empty<Control>();
        bool settingFilter, changingRival, settingScope;
        /* The rivals' DJ POINT of each song of the side (RivalCompare.SongDjps), read with the counts */
        RivalCompare.SongDjps songDjps = new();
        /// <summary>The DJP mode: ライバル比較 with the chart scope DJP対象譜面 (one row per song; the players' columns, the gap and the filter on DJP)</summary>
        bool DjpMode => compare && scope == "djp";
        readonly RivalStandings standings;
        readonly RivalTreeBars treeBars;
        /* The tree's bars: the EX score, the clear lamp or DJP */
        RivalCompare.Axis treeAxis = RivalCompare.Axis.Score;
        Dictionary<int, RivalCompare.Tallies> sideTally = new();
        /* Folder id → rival index → counts (every chart of the folder in the chart scope) */
        Dictionary<int, Dictionary<int, RivalCompare.Tallies>> folderTallies = new();
        ScoreDatabase db;
        int sortColumn = -1;
        bool sortDescending;
        List<RivalInfo> rivals = new();
        /* The view's columns, and those shown for the folder (ShownFor) */
        Column[] allColumns;
        Column[] columns;
        /* Normal mode: which charts are shown (all, each song's highest, one difficulty) and the folder lamps of the tree */
        string scope = "all";
        readonly FolderLamps lamps;
        readonly ListLamps listLamps;
        /* Normal mode: the clear lamp / DJ LEVEL bars of the shown charts above the list */
        readonly FolderBreakdown breakdown;
        /* Normal mode: list (and count in the folders) LOCKED / NOT DISPLAYED charts too */
        readonly CheckBox chkLocked = new() { Text = "未解禁を含める", AutoSize = true, Padding = new Padding(16, 4, 0, 0) };
        /* Normal mode, SP / DP: 段位Gクリア in クリアマーク別 and the クリアマーク column (ClientSettings.ShowDanClear, shared with 狙い目) */
        readonly CheckBox chkDan = new() { Text = "段位Gクリア", AutoSize = true, Padding = new Padding(16, 4, 0, 0) };
        bool DanShown => !compare && !DoubleBattle.IsDb(playSide) && settings?.ShowDanClear == true && SelectedRival == null;
        ClientSettings settings;

        /// <summary>Settings of the folder lamps (the checks are saved to client.json)</summary>
        public void UseSettings(ClientSettings value)
        {
            settings = value;
            if (lamps != null) { lamps.ShowDjLevel = value.FolderDjLevelLamp; }
            if (lamps != null) { lamps.Animate = value.FolderLampAnimation; }
            listLamps.Animate = value.FolderLampAnimation;
            chkLocked.Checked = value.ScoreBreakdownIncludeLocked;
            chkDan.Checked = value.ShowDanClear;
            if (compare)
            {
                breakdown.Apply(value.RivalBreakdownOpen, value.RivalBreakdownOneRow);
                standings.SetOpen(value.RivalStandingsOpen);
                treeAxis = value.RivalTreeBarAxis switch
                {
                    "clear" => RivalCompare.Axis.Clear, "djp" => RivalCompare.Axis.Djp, "score" => RivalCompare.Axis.Score,
                    _ => value.RivalTreeBarScore ? RivalCompare.Axis.Score : RivalCompare.Axis.Clear,
                };
                treeAxisButtons.SelectedIndex = (int)treeAxis;
                ApplyFilter(RivalCompare.Filter.Load(value), save: false);
                return;
            }
            breakdown?.Apply(value.ScoreBreakdownOpen, value.ScoreBreakdownOneRow);
        }

        /// <summary>Chart scopes of the buttons: key for ScoreDatabase.ChartScopeCondition, caption, tooltip</summary>
        IEnumerable<(string key, string text, string tip)> Scopes()
        {
            yield return ("all", "全譜面", "すべての譜面");
            yield return ("top", "最上位譜面", "曲ごとにいちばん上の譜面だけ（LEGGENDARIA があれば LEGGENDARIA、無ければ ANOTHER …）。ゲームのフォルダランプの「全曲」に当たります");
            if (!DoubleBattle.IsDb(playSide)) yield return ("djp", "DJP対象譜面", "曲ごとに、今いちばん DJ POINT が高い譜面だけ（その曲の DJ POINT になっている譜面。DJ POINT の列の * の譜面）。プレーしていない曲は出ません");
            foreach (var t in "BNHAL")
            {
                if (playSide == "DP" && t == 'B') { continue; } /* DP has no BEGINNER */
                /* DOUBLE BATTLE charts are the SP charts (shown as DBA ...) */
                if (DoubleBattle.IsDb(playSide)) { yield return ($"SP{t}", $"DB{t}", $"{Names.ChartTypes[t]} だけ"); continue; }
                yield return ($"{playSide}{t}", $"{playSide}{t}", $"{Names.ChartTypes[t]} だけ");
            }
        }

        string ScopeText => Scopes().First(s => s.key == scope).text;

        /// <summary>Condition of the chart scope on the player's view (compare mode: on my v_chart), null for every chart</summary>
        string ScopeCondition => DjpMode && CompareRival is RivalInfo djpRival ? ScoreDatabase.RivalDjpScopeCondition(djpRival.Index)
            : ScoreDatabase.ChartScopeCondition(scope, SelectedRival, playSide);

        /// <summary>Normal mode without 未解禁を含める: leaves out LOCKED / NOT DISPLAYED charts (from the list and the folders' counts)</summary>
        string LockedCondition => compare || chkLocked.Checked ? null : "clear_mark NOT IN ('LOCKED', 'NOT DISPLAYED')";

        /// <summary>Chart scope buttons in the same row as the other options (no third level of tabs)</summary>
        void AddScopeButtons(FlowLayoutPanel top, ToolTip tip, Padding labelPadding)
        {
            top.Controls.Add(new Label { Text = "譜面:", AutoSize = true, Padding = labelPadding });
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
                    if (!button.Checked || settingScope) { return; }
                    scope = (string)button.Tag;
                    UpdateModeControls();
                    if (db == null) { return; }
                    _ = ScopeChangedAsync();
                };
                top.Controls.Add(button);
            }
        }

        /* Column definition: header, width, value for display, key for sorting */
        record Column(string Header, int Width, HorizontalAlignment Align, Func<ChartRow, string> Text, Func<ChartRow, IComparable> Key)
        {
            /// <summary>Shown only when true for the charts listed (the difficulty tables: in the folders of ☆12 charts), null: always</summary>
            public Func<IReadOnlyList<ChartRow>, bool> ShownFor { get; init; }
            /// <summary>The mark column (ListLamps): drawn, not in the copies nor the Excel sheets</summary>
            public bool Mark { get; init; }
            /// <summary>ライバル比較: a player's column drawn as the mark and the EX score (ListLamps.MarkCell): SelfMark or the rival's index</summary>
            public int? ScoreMark { get; init; }
            /// <summary>When a ShownFor column is shown, for the 表示設定 window</summary>
            public string Note { get; init; }
            /// <summary>The column's id in the column sets (ColumnLayout): the header, a rival's index in ライバル比較</summary>
            public string Id => ScoreMark is int idx && idx != SelfMark ? $"rival:{idx}" : Header;
        }

        static Column FromPlugin(Plugins.ScoreColumn p)
        {
            if (p.HiddenByDefault) { OffColumns.Add(p.Header); }
            return C(p.Header, p.Width, p.Align, p.Text, p.SortKey ?? (r => p.Text(r) ?? "")) with
            {
                ShownFor = p.ShownFor, Note = p.ShownFor == null ? null : p.ShownNote ?? "対象のフォルダのみ",
            };
        }

        #region Column sets (表示設定)
        /* クリアマーク and DJ LEVEL may be hidden: the mark column left of the title draws both */
        static readonly HashSet<string> RequiredColumns = new() { "曲名", "譜面", "Lv", "EXスコア" };
        /* Plugin columns with HiddenByDefault are added as they are made */
        static readonly HashSet<string> OffColumns = new() { "アーティスト", "BPM", "登場作品", "追加日", "GD" };

        static readonly ColumnSet<Column> SelfSet = new("scores.self", "自分のスコア", c => c.Id, c => c.Header)
        {
            Required = RequiredColumns, Off = OffColumns, Note = c => c.Note,
        };

        static readonly ColumnSet<Column> RivalSet = new("scores.rival", "ライバルを表示しているとき", c => c.Id, c => c.Header)
        {
            Required = RequiredColumns, Off = OffColumns, Note = c => c.Note, Columns = () => RivalColumns.Where(c => !c.Mark).ToArray(),
        };

        ColumnSet<Column> compareSet;

        /// <summary>ライバル比較's set: the rival compared with is always shown (beside the gap)</summary>
        ColumnSet<Column> CompareSet => compareSet ??= new("scores.compare", "ライバル比較", c => c.Id, c => c.Header)
        {
            Required = new HashSet<string> { "曲名", "譜面", "Lv", "自分", GapHeader }, Off = OffColumns, Note = c => c.Note,
            Forced = c => c.ScoreMark is int idx && idx != SelfMark && CompareRival?.Index == idx,
            Columns = () => CompareColumns(),
        };

        /// <summary>The set of the columns being shown</summary>
        ColumnSet<Column> CurrentSet => compare ? CompareSet : SelectedRival == null ? SelfSet : RivalSet;

        /// <summary>The columns of the view's mode before the choices of the set</summary>
        Column[] Source() => compare ? CompareColumns() : SelectedRival == null ? OwnColumns : RivalColumns;

        /// <summary>The tab of the settings kept by tab (the 譜面 column as one letter)</summary>
        string Tab => compare ? ColumnLayout.CompareTab : ColumnLayout.ScoresTab;

        /// <summary>The mark column first, then the set's columns in the chosen order (all: hidden ones too)</summary>
        Column[] Arranged(Column[] cols, bool all = false)
        {
            var set = CurrentSet;
            var rest = cols.Where(c => !c.Mark);
            return cols.Where(c => c.Mark).Concat(all ? set.All(rest) : set.Shown(rest)).ToArray();
        }

        void OpenDisplaySettings()
        {
            SelfSet.Columns = () => OwnColumns.Where(c => !c.Mark).ToArray();
            var options = new List<DisplayOption>();
            if (!compare)
            {
                options.Add(new("フォルダランプに DJ LEVEL を出す", "・フォルダのランプの横に DJ LEVEL を出します\n・フォルダでいちばん低い譜面の DJ LEVEL です",
                    settings?.FolderDjLevelLamp ?? true, on => settings.FolderDjLevelLamp = on));
            }
            options.Add(ColumnLayout.LampAnimationOption);
            options.Add(ColumnLayout.ShortChartTypeOption(Tab));
            options.Add(ColumnLayout.ClearMarkOption);
            if (compare) { ColumnLayout.Open(FindForm(), "ライバル比較", new[] { CompareSet }, 0, options.ToArray()); }
            else { ColumnLayout.Open(FindForm(), "曲スコア一覧", new[] { SelfSet, RivalSet }, SelectedRival == null ? 0 : 1, options.ToArray()); }
        }

        /// <summary>After the 表示設定 window: the options from the settings, the columns again (keeping the sort), the list again</summary>
        void LayoutChanged()
        {
            if (settings != null)
            {
                if (lamps != null && lamps.ShowDjLevel != settings.FolderDjLevelLamp)
                {
                    lamps.ShowDjLevel = settings.FolderDjLevelLamp;
                    if (db != null) { _ = RebuildTreeAsync(); }
                }
                /* 光らせる is one setting for every list (曲スコア一覧 SP/DP/DB, ライバル比較) */
                if (lamps != null) { lamps.Animate = settings.FolderLampAnimation; }
                listLamps.Animate = settings.FolderLampAnimation;
            }
            RefreshColumns(force: true);
        }

        /// <summary>
        /// Builds the columns again when the choices give others (force: always; ライバル比較: the rival compared with is always shown),
        /// keeping the sort, and (reload) lists the folder again. True when they were built again
        /// </summary>
        bool RefreshColumns(bool force = false, bool reload = true)
        {
            var next = Arranged(Source());
            if (!force && allColumns != null && next.Select(c => c.Id).SequenceEqual(allColumns.Select(c => c.Id))) { return false; }
            var sortId = sortColumn >= 0 && sortColumn < columns.Length ? columns[sortColumn].Id : null;
            bool desc = sortDescending;
            SetColumns(Source());
            if (sortId != null) { pendingSort = (sortId, desc); }
            if (compare) { UpdateGapHeader(); }
            if (reload && db != null) { listTask = ShowSelectedFolderAsync(); }
            return true;
        }

        /// <summary>The sort to set again once the columns are rebuilt (by column id)</summary>
        (string id, bool desc)? pendingSort;
        #endregion

        static Column C(string header, int width, HorizontalAlignment align, Func<ChartRow, string> text, Func<ChartRow, IComparable> key) =>
            new(header, width, align, text, key);

        static readonly Column[] ChartColumns = new[]
        {
            C(ListLamps.Header, ListLamps.ColumnWidth, HorizontalAlignment.Left, r => "", r => ListLamps.Key(r)) with { Mark = true },
            C("曲名", 220, HorizontalAlignment.Left, r => r.Title, r => r.Title),
            C("アーティスト", 120, HorizontalAlignment.Left, r => r.Artist, r => r.Artist),
            C("BPM", 70, HorizontalAlignment.Right, r => r.Bpm, r => r.BpmMax),
            C("登場作品", 120, HorizontalAlignment.Left, r => r.SeriesName, r => r.SeriesNo),
            C("譜面", 100, HorizontalAlignment.Left, r => ColumnLayout.ChartTypeText(ColumnLayout.ScoresTab, r.ChartType), r => Array.IndexOf(Names.ChartTypeOrder, r.ChartType)),
            C("Lv", 40, HorizontalAlignment.Right, r => r.Level.ToString(), r => r.Level),
        }.Concat(Plugins.PluginHost.ScoreColumns.Where(p => p.NextToLevel).Select(FromPlugin)).ToArray();

        /* Not play data: at the right end of every view */
        static readonly Column[] InfoColumns = new[]
        {
            C("クリアレート", 80, HorizontalAlignment.Right, r => r.ClearRate.HasValue ? r.ClearRate.Value.ToString("F2") + "%" : "", r => r.ClearRate ?? -1),
            C("追加日", 80, HorizontalAlignment.Left, r => Names.AddedDate(r.AddedVersion), r => r.AddedVersion ?? ""),
        }.Concat(Plugins.PluginHost.ScoreColumns.Where(p => !p.NextToLevel).Select(FromPlugin)).ToArray();

        /// <summary>Plugin columns not shown in the DOUBLE BATTLE lists</summary>
        static readonly HashSet<string> NotForDoubleBattle = Plugins.PluginHost.ScoreColumns.Where(p => !p.DoubleBattle).Select(p => p.Header).ToHashSet();

        static readonly Column[] SelfColumns = ChartColumns.Concat(new[]
        {
            C("クリアマーク", 120, HorizontalAlignment.Left, ClearMarkText, r => ClearMarkKey(r)),
            C(ColumnLayout.DjShort, 60, HorizontalAlignment.Left, r => r.Shown(r.DjLevel), r => Array.IndexOf(Names.DjLevels, r.DjLevel)),
            C("EXスコア", 70, HorizontalAlignment.Right, r => Played(r) ? r.ExScore?.ToString() : "", r => r.ExScore ?? -1),
            C(DjLevelBorder.Header, 80, HorizontalAlignment.Left, DjLevelBorder.Text, r => DjLevelBorder.Key(r)),
            C("クリア/プレー", 85, HorizontalAlignment.Right, r => r.PlayCount > 0 ? $"{r.ClearCount}/{r.PlayCount}" : "", r => r.PlayCount ?? -1),
            C("PG", 50, HorizontalAlignment.Right, r => Dash(r, r.PGreat), r => r.PGreat ?? -1),
            C("GR", 50, HorizontalAlignment.Right, r => Dash(r, r.Great), r => r.Great ?? -1),
            C("GD", 50, HorizontalAlignment.Right, r => Dash(r, r.Good), r => r.Good ?? -1),
            C("ミスカウント", 80, HorizontalAlignment.Right, r => Played(r) ? (r.MissCount?.ToString() ?? "-") : "", r => r.MissCount ?? int.MaxValue),
            C("BAD", 50, HorizontalAlignment.Right, r => Dash(r, r.Bad), r => r.Bad ?? -1),
            C("POOR", 50, HorizontalAlignment.Right, r => Dash(r, r.Poor), r => r.Poor ?? -1),
            C("DJ POINT", 75, HorizontalAlignment.Right, r => Djp(r.DjPoint, r.IsSongBest), r => r.DjPoint ?? -1),
            C("曲DJP", 70, HorizontalAlignment.Right, r => Djp(r.SongDjPoint, false), r => r.SongDjPoint ?? -1),
        }).Concat(InfoColumns).ToArray();

        /* DOUBLE BATTLE: no clear rate, DJ POINT, nor the plugin columns about the SP chart */
        static readonly Column[] DbColumns = SelfColumns
            .Where(c => c.Header is not ("クリアレート" or "DJ POINT" or "曲DJP") && !NotForDoubleBattle.Contains(c.Header)).ToArray();

        Column[] OwnColumns => DoubleBattle.IsDb(playSide) ? DbColumns : SelfColumns;

        /* Rival scores have no judge breakdown (nor a miss count, but for the CSV rivals); show the gap to my score instead */
        static readonly Column[] RivalColumns = ChartColumns.Concat(new[]
        {
            C("クリアマーク", 120, HorizontalAlignment.Left, ClearMarkText, r => ClearMarkKey(r)),
            C(ColumnLayout.DjShort, 60, HorizontalAlignment.Left, r => r.Shown(r.DjLevel), r => Array.IndexOf(Names.DjLevels, r.DjLevel)),
            C("EXスコア", 70, HorizontalAlignment.Right, r => Played(r) ? r.ExScore?.ToString() : "", r => r.ExScore ?? -1),
            /* Only CSV rivals have these (the game sends no miss / play counts for its rivals) */
            C("ミスカウント", 80, HorizontalAlignment.Right, r => Played(r) ? r.MissCount?.ToString() ?? "" : "", r => r.MissCount ?? int.MaxValue),
            C("プレー回数", 70, HorizontalAlignment.Right, r => r.PlayCount > 0 ? r.PlayCount.ToString() : "", r => r.PlayCount ?? -1),
            C("自分との差", 75, HorizontalAlignment.Right, r => Gap(r) is int g ? g.ToString("+0;-0;0") : "", r => Gap(r) ?? int.MinValue),
            C("自分の" + ColumnLayout.ExShort, 75, HorizontalAlignment.Right, r => r.MyExScore > 0 ? r.MyExScore.ToString() : "", r => r.MyExScore ?? -1),
            C("自分のクリアマーク", 120, HorizontalAlignment.Left, r => ColumnLayout.ClearMarkText(r.Shown(r.MyClearMark)), r => Array.IndexOf(Names.ClearMarks, r.MyClearMark)),
            C("DJ POINT", 75, HorizontalAlignment.Right, r => Djp(r.DjPoint, r.IsSongBest), r => r.DjPoint ?? -1),
            C("曲DJP", 70, HorizontalAlignment.Right, r => Djp(r.SongDjPoint, false), r => r.SongDjPoint ?? -1),
        }).Concat(InfoColumns).ToArray();

        /// <summary>Rival EX minus my EX, null unless both played</summary>
        static int? Gap(ChartRow r) => r.ExScore > 0 && r.MyExScore > 0 ? r.ExScore - r.MyExScore : (int?)null;

        /// <summary>2 decimals, "*" marks the chart that counts as the song's DJ POINT</summary>
        static string Djp(double? v, bool songBest) => v.HasValue ? v.Value.ToString("F2") + (songBest ? "*" : "") : "";

        static bool Played(ChartRow r) => r.ClearMark != "NO PLAY" && r.ClearMark != "LOCKED" && r.ClearMark != "NOT DISPLAYED";
        static string Dash(ChartRow r, int? v) => Played(r) ? (v?.ToString() ?? "-") : "";

        static readonly Dictionary<string, string> ShortLamp = new()
        {
            ["NP"] = "", ["F"] = "F", ["AC"] = "AC", ["EC"] = "EC", ["NC"] = "CL", ["HC"] = "HC", ["EX"] = "EXH", ["FC"] = "FC", ["PFC"] = "PFC",
        };
        static readonly Dictionary<string, string> ShortMark = new()
        {
            ["NO PLAY"] = "", ["LOCKED"] = "未解禁", ["NOT DISPLAYED"] = "非表示", ["FAILED"] = "F", ["ASSIST CLEAR"] = "AC", ["EASY CLEAR"] = "EC", ["CLEAR"] = "CL",
            ["HARD CLEAR"] = "HC", ["EXHARD CLEAR"] = "EXH", ["FULLCOMBO CLEAR"] = "FC", ["PERFECT CLEAR"] = "PFC",
        };

        /// <summary>Column.ScoreMark of 自分</summary>
        const int SelfMark = -1;

        /// <summary>Compare mode: my score, then one column per rival, then my rank among everyone who played</summary>
        Column[] CompareColumns()
        {
            /* No mark column: 自分 has the mark as the rivals do, side by side with them */
            var cols = ChartColumns.Where(c => !c.Mark)
                .Select(c => c.Header == "譜面" ? c with { Text = r => ColumnLayout.ChartTypeText(ColumnLayout.CompareTab, r.ChartType) } : c).ToList();
            /* In the DJP mode the players' columns and the gap are the songs' DJ POINT (the rival's chart beside it when it isn't this one) */
            cols.Add(C("自分", 125, HorizontalAlignment.Right,
                r => DjpMode ? (RivalCompare.MyDjp(r) is var d && d > 0 ? d.ToString("F2") : "")
                    : Played(r) ? $"{r.ExScore} {ShortMark.GetValueOrDefault(r.ClearMark, "")}".Trim() : r.PackNotPurchased && r.ClearMark == "LOCKED" ? ChartRow.NotPurchasedMark : ShortMark.GetValueOrDefault(r.ClearMark, ""),
                r => DjpMode ? RivalCompare.MyDjp(r) : Played(r) ? r.ExScore ?? -1 : -1) with { ScoreMark = SelfMark });
            cols.Add(C(GapHeader, 110, HorizontalAlignment.Right,
                r => CompareRival is not RivalInfo cr ? ""
                    : DjpMode ? (RivalCompare.DjpGap(songDjps, r, cr.Index) is double dg ? dg.ToString("+0.00;-0.00;0.00") : "")
                    : RivalCompare.Gap(r, cr.Index) is int g ? g.ToString("+0;-0;0") : "",
                r => CompareRival is not RivalInfo cr ? double.MinValue
                    : DjpMode ? RivalCompare.DjpGap(songDjps, r, cr.Index) ?? double.MinValue
                    : RivalCompare.Gap(r, cr.Index) is int g ? g : double.MinValue));
            foreach (var rv in rivals)
            {
                int idx = rv.Index;
                cols.Add(C(rv.Name, 170, HorizontalAlignment.Right,
                    r => DjpMode ? RivalDjpText(r, idx)
                        : r.Rivals != null && r.Rivals.TryGetValue(idx, out var s) ? $"{s.ex} {ShortLamp.GetValueOrDefault(s.lamp, s.lamp)}".Trim() : "",
                    r => DjpMode ? RivalCompare.TheirDjp(songDjps, r, idx)?.djp ?? -1
                        : r.Rivals != null && r.Rivals.TryGetValue(idx, out var s) ? s.ex : -1) with { ScoreMark = idx });
            }
            cols.Add(C("自分の順位", 75, HorizontalAlignment.Right, r => Rank(r) is int k ? $"{k}/{Players(r)}" : "", r => Rank(r) ?? int.MaxValue));
            cols.AddRange(InfoColumns);
            return cols.ToArray();
        }

        /// <summary>
        /// The DJP mode's player cell: the letter of the chart the DJ POINT comes from, the lamp and DJ LEVEL there, the DJ POINT and,
        /// for a rival, my gap to it; null when the player has no DJ POINT for the song
        /// </summary>
        ListLamps.ScoreCell? DjpCell(ChartRow r, int idx)
        {
            if (idx == SelfMark) { return RivalCompare.MyDjp(r) is var d && d > 0 ? new ListLamps.ScoreCell(r, null, false, r.Difficulty, d.ToString("F2")) : null; }
            if (RivalCompare.TheirDjp(songDjps, r, idx) is not { } t) { return null; }
            return new ListLamps.ScoreCell(RivalCompare.DjpRow(r, t), null, true, t.diff, t.djp.ToString("F2"), RivalCompare.DjpGap(songDjps, r, idx));
        }

        /// <summary>The DJP mode's rival cell: "62.15 (+1.20)", with the rival's chart when theirs isn't this row's ("SPH 62.15 (+1.20)")</summary>
        string RivalDjpText(ChartRow r, int rival)
        {
            if (RivalCompare.TheirDjp(songDjps, r, rival) is not { } t) { return ""; }
            var gap = RivalCompare.DjpGap(songDjps, r, rival) is double g ? $" ({g:+0.00;-0.00;±0.00})" : "";
            var chart = t.diff != r.Difficulty ? $"{t.diff} " : "";
            return $"{chart}{t.djp:F2}{gap}";
        }

        /// <summary>CSV rivals who are also the game's rivals of the side: counted once in the rank (as the game's rival)</summary>
        HashSet<int> sameAsGameRival = new();

        int Players(ChartRow r) => 1 + (r.Rivals?.Count(kv => kv.Value.ex > 0 && !sameAsGameRival.Contains(kv.Key)) ?? 0);

        int? Rank(ChartRow r)
        {
            if (!Played(r) || !(r.ExScore > 0)) { return null; }
            return 1 + (r.Rivals?.Count(kv => kv.Value.ex > r.ExScore && !sameAsGameRival.Contains(kv.Key)) ?? 0);
        }

        int? SelectedRival => !compare && player.SelectedItem is RivalInfo rv ? rv.Index : (int?)null;

        #region Win / lose against a rival (compare mode)
        /// <summary>The rival the filter, the tree's bars, the rival's breakdown and the score gaps compare with</summary>
        RivalInfo CompareRival => compare ? rivalBox.SelectedItem as RivalInfo : null;

        /// <summary>SQL condition of the filter on v_chart, null for none</summary>
        string OutcomeFilter => CompareRival is RivalInfo rv ? RivalCompare.Condition(rivalFilter, rv.Index, DjpMode) : null;

        string OutcomeLabel => OutcomeFilter == null ? "" : $"{CompareRival.Name} と比べて {rivalFilter.Text(DjpMode)}";

        static string And(string a, string b) => a == null ? b : b == null ? a : $"({a}) AND ({b})";

        void AttachRivals(List<ChartRow> rows)
        {
            var scores = db.GetRivalScores(playSide);
            foreach (var r in rows) { r.Rivals = scores.GetValueOrDefault((r.SongId, r.Difficulty)); }
        }

        /// <summary>
        /// Wins / losses of every chart of the side in the chart scope (regardless of the outcome filter), and of each folder
        /// against every rival (the tree's bars), from one read of the charts and one scan of the folders. DJP counts every song of
        /// the side / the folder, whatever the chart scope (the rivals' DJ POINT of the songs are read first: the DJP mode's
        /// conditions use them)
        /// </summary>
        async Task CountSideAsync()
        {
            var all = rivals;
            int? djpRival = CompareRival?.Index;
            bool djpMode = DjpMode;
            (sideTally, folderTallies, songDjps) = await db.ReadAsync(() =>
            {
                var djps = db.RefreshRivalSongDjps(playSide);
                var condition = djpMode && djpRival is int dr ? ScoreDatabase.RivalDjpScopeCondition(dr) : ScoreDatabase.ChartScopeCondition(scope, null, playSide);
                var rows = db.GetCharts(playSide, condition);
                AttachRivals(rows);
                var every = condition == null ? rows : db.GetCharts(playSide, null);
                var byKey = rows.ToDictionary(r => (r.SongId, r.Difficulty));
                var everyByKey = every.ToDictionary(r => (r.SongId, r.Difficulty));
                var folders = db.GetFolderTree(playSide, counted: false).SelectMany(g => g.Folders).ToList();
                var members = db.GetFolderMembers(playSide, folders, condition);
                var everyMembers = condition == null ? members : db.GetFolderMembers(playSide, folders, null);
                IEnumerable<ChartRow> Rows(Dictionary<int, List<(string, string)>> m, Dictionary<(string, string), ChartRow> map, int id) =>
                    m.TryGetValue(id, out var keys) ? keys.Select(k => map.GetValueOrDefault(k)).Where(r => r != null) : Enumerable.Empty<ChartRow>();
                var perFolder = everyMembers.Keys.Union(members.Keys).ToDictionary(id => id,
                    id => RivalCompare.Count(Rows(members, byKey, id), all, Rows(everyMembers, everyByKey, id), djps));
                return (RivalCompare.Count(rows, all, every, djps), perFolder, djps);
            });
            FillStandings(null, null);
            UpdateTreeTips();
            tree.Invalidate();
        }

        async Task ScopeChangedAsync()
        {
            try
            {
                if (compare) { await CountSideAsync(); }
                await RebuildTreeAsync();
            }
            catch (Exception e) { summary.Text = $"読み込みに失敗しました: {e.Message}"; }
        }

        /* The latest tree / list asked for: an older read finishing later is dropped */
        int treeGeneration;
        int listGeneration;
        Task listTask = Task.CompletedTask;

        /// <summary>Win / lose table: every chart of the side, and the selected folder (both in the chart scope, regardless of the filter)</summary>
        void FillStandings(Dictionary<int, RivalCompare.Tallies> folder, string folderTitle)
        {
            standings.SetData(rivals, sideTally, folder, folderTitle);
            standings.SetState(CompareRival, rivalFilter, DjpMode);
        }

        /// <summary>The tally of a tree node against the rival compared with (the tree's bars), null for none</summary>
        RivalCompare.Tally TreeTally(TreeNode node)
        {
            if (CompareRival is not RivalInfo rv || node.Tag is not FolderInfo f) { return null; }
            var map = node.Name == "all" ? sideTally : folderTallies.GetValueOrDefault(f.FolderId);
            return map != null && map.TryGetValue(rv.Index, out var t) ? t.Of(treeAxis) : null;
        }

        /// <summary>The folders' tooltips: the counts against the rival compared with</summary>
        void UpdateTreeTips()
        {
            if (!compare) { return; }
            void Tip(TreeNodeCollection nodes)
            {
                foreach (TreeNode n in nodes)
                {
                    n.ToolTipText = TreeTally(n) is RivalCompare.Tally t ? RivalTreeBars.TipText(CompareRival.Name, treeAxis, t) : "";
                    Tip(n.Nodes);
                }
            }
            Tip(tree.Nodes);
        }

        /// <summary>A new filter: the buttons, the table's and the tree's marks, then (rebuild) the tree's counts and the list</summary>
        void ApplyFilter(RivalCompare.Filter value, bool save = true, bool rebuild = true)
        {
            rivalFilter = value;
            settingFilter = true;
            try
            {
                targetButtons.SelectedIndex = (int)value.Target;
                clearButtons.SelectedIndex = OutcomeIndex(value.Clear);
                scoreButtons.SelectedIndex = OutcomeIndex(value.Score);
                djpButtons.SelectedIndex = OutcomeIndex(value.Djp);
                joinButtons.SelectedIndex = value.Or ? 1 : 0;
            }
            finally { settingFilter = false; }
            bool outcomes = value.Target != RivalCompare.Target.TheirsOnly;
            clearButtons.Enabled = scoreButtons.Enabled = djpButtons.Enabled = outcomes;
            joinButtons.Enabled = outcomes && value.Clear != null && value.Score != null;
            treeBars.Target = value.Target;
            if (save) { SaveSettings(value.Save); }
            UpdateModeControls();
            tree.Invalidate();
            if (rebuild && db != null) { _ = RebuildTreeAsync(); }
        }

        /// <summary>The DJP mode or not: the filter row's parts, the table's marks and the gap's heading</summary>
        void UpdateModeControls()
        {
            if (!compare) { return; }
            bool djp = DjpMode;
            foreach (var c in chartFilterControls) { c.Visible = !djp; }
            foreach (var c in djpFilterControls) { c.Visible = djp; }
            standings.SetState(CompareRival, rivalFilter, djp);
            UpdateGapHeader();
            if (!djp || columns == null || columns.Length != list.Columns.Count) { return; }
            /* The DJP mode's players' cells are wider (the chart's letter, the mark, the DJ POINT and the gap): widen, never narrow */
            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i].ScoreMark is not int idx) { continue; }
                int need = listLamps.DjpCellWidth(idx != SelfMark);
                if (list.Columns[i].Width < need) { list.Columns[i].Width = need; }
            }
        }

        /// <summary>Selects a chart scope button without its own reload (the caller counts and rebuilds)</summary>
        void SetScope(string key)
        {
            scope = key;
            settingScope = true;
            try
            {
                foreach (var b in topBar.Controls.OfType<RadioButton>()) { b.Checked = (string)b.Tag == key; }
            }
            finally { settingScope = false; }
        }

        /* The outcome buttons: すべて, 勝ち, 負け, 分け */
        static readonly RivalCompare.Vs?[] OutcomeButtons = { null, RivalCompare.Vs.Win, RivalCompare.Vs.Lose, RivalCompare.Vs.Draw };
        static int OutcomeIndex(RivalCompare.Vs? v) => Array.IndexOf(OutcomeButtons, v);

        /// <summary>The filter the buttons show (a choice of the user)</summary>
        RivalCompare.Filter FilterOfButtons() => new(
            (RivalCompare.Target)targetButtons.SelectedIndex, OutcomeButtons[clearButtons.SelectedIndex], OutcomeButtons[scoreButtons.SelectedIndex],
            joinButtons.SelectedIndex == 1, OutcomeButtons[djpButtons.SelectedIndex]);

        /// <summary>
        /// A count or a segment of the table: its rival becomes the one compared with and the list is filtered by it, in the whole
        /// side (the 全曲 folder) or the folder; the same again clears that filter
        /// </summary>
        /// <remarks>
        /// A DJP count switches to the DJP mode (the chart scope DJP対象譜面: one row per song), an EX score / clear lamp count in the
        /// DJP mode back to every chart
        /// </remarks>
        void OutcomeClicked(RivalInfo rv, bool inFolder, RivalCompare.Axis axis, RivalCompare.Vs vs)
        {
            bool sameRival = CompareRival == rv;
            bool toDjp = axis == RivalCompare.Axis.Djp;
            bool sameMode = toDjp == DjpMode;
            var f = rivalFilter;
            RivalCompare.Filter next;
            if (vs == RivalCompare.Vs.TheirsOnly)
            {
                next = sameRival && sameMode && f.Target == RivalCompare.Target.TheirsOnly ? RivalCompare.Filter.Default : new(RivalCompare.Target.TheirsOnly, null, null, false);
            }
            else
            {
                var other = axis == RivalCompare.Axis.Score ? RivalCompare.Axis.Clear : RivalCompare.Axis.Score;
                bool same = sameRival && sameMode && f.Target != RivalCompare.Target.TheirsOnly && f.Of(axis) == vs && (toDjp || f.Of(other) == null);
                var target = f.Target == RivalCompare.Target.TheirsOnly ? RivalCompare.Target.All : f.Target;
                next = same ? new(target, null, null, false) : axis switch
                {
                    RivalCompare.Axis.Score => new(target, null, vs, false),
                    RivalCompare.Axis.Clear => new(target, vs, null, false),
                    _ => new(target, null, null, false, vs),
                };
                if (!same && treeAxis != axis) { treeAxisButtons.SelectedIndex = (int)axis; SetTreeAxis(axis); }
            }
            if (!sameRival)
            {
                changingRival = true;
                try { rivalBox.SelectedItem = rv; }
                finally { changingRival = false; }
                RivalChanged(reload: false);
            }
            if (!sameMode) { SetScope(toDjp ? "djp" : "all"); }
            if (!inFolder && tree.Nodes.Find("all", true).FirstOrDefault() is TreeNode allNode && tree.SelectedNode != allNode) { tree.SelectedNode = allNode; }
            /* The DJP mode's charts depend on the rival (the songs only the rival has a DJ POINT for): count again with the tree */
            bool recount = !sameMode || (DjpMode && !sameRival);
            ApplyFilter(next, rebuild: !recount);
            if (recount && db != null) { _ = ScopeChangedAsync(); }
        }

        void SetTreeAxis(RivalCompare.Axis axis)
        {
            treeAxis = axis;
            SaveSettings(s => s.RivalTreeBarAxis = axis switch { RivalCompare.Axis.Clear => "clear", RivalCompare.Axis.Djp => "djp", _ => "score" });
            UpdateTreeTips();
            tree.Invalidate();
        }

        /// <summary>Another rival to compare with: the marks, and (reload) the tree's counts with a filter, else the list</summary>
        void RivalChanged(bool reload = true)
        {
            standings.SetState(CompareRival, rivalFilter, DjpMode);
            UpdateTreeTips();
            /* A rival whose column is hidden is shown while compared with */
            bool rebuilt = RefreshColumns(reload: false);
            UpdateGapHeader();
            tree.Invalidate();
            if (rebuilt && (!reload || db == null)) { if (db != null) { listTask = ShowSelectedFolderAsync(); } return; }
            if (!reload || db == null) { return; }
            if (DjpMode) { _ = ScopeChangedAsync(); return; } /* the DJP mode's charts depend on the rival */
            if (OutcomeFilter != null) { _ = RebuildTreeAsync(); }
            else { listTask = ShowSelectedFolderAsync(); }
        }

        /* ライバル比較's list: the EX score gap to the rival compared with, a bar from the number to the left (blue: ahead, red: behind) */
        const string GapHeader = "相手との差";
        /// <summary>The gap that fills the bar's room: one DJ LEVEL (a ninth of the maximum EX score), 100 when the notes are unknown</summary>
        static double GapScale(ChartRow r) => r.Notes > 0 ? r.Notes * 2 / 9.0 : 100;

        /// <summary>The widest gap of the list as "-000" (its width is kept for the numbers, the bar right next to it)</summary>
        string gapSample = "-000";

        string GapSample(IEnumerable<ChartRow> rows)
        {
            if (DjpMode)
            {
                double most = 0;
                if (CompareRival is RivalInfo dr) { foreach (var r in rows) { if (RivalCompare.DjpGap(songDjps, r, dr.Index) is double g) { most = Math.Max(most, Math.Abs(g)); } } }
                return "-" + new string('0', Math.Max(1, ((int)most).ToString().Length)) + ".00";
            }
            int widest = 0;
            if (CompareRival is RivalInfo rv)
            {
                foreach (var r in rows) { if (RivalCompare.Gap(r, rv.Index) is int g) { widest = Math.Max(widest, Math.Abs(g)); } }
            }
            return "-" + new string('0', Math.Max(1, widest.ToString().Length));
        }

        /// <summary>The DJP gap that fills the bar's room</summary>
        const double DjpGapScale = 5;

        /// <summary>
        /// The gap column's heading names the rival, and the rival compared with comes right after it (no mark: the gap's heading names them);
        /// the other rivals stay in the game's order. Only the shown order changes (the column's Name keeps the width)
        /// </summary>
        void UpdateGapHeader()
        {
            if (columns == null || columns.Length != list.Columns.Count) { return; }
            int gap = Array.FindIndex(columns, c => c.Header == GapHeader);
            if (gap < 0) { return; }
            var cr = CompareRival;
            list.Columns[gap].Text = cr != null ? $"{(DjpMode ? "DJP差" : "差")}（{cr.Name}）" : GapHeader;
            int selected = -1;
            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i].ScoreMark is not int idx || idx == SelfMark) { continue; }
                if (cr != null && idx == cr.Index) { selected = i; }
            }
            var order = Enumerable.Range(0, columns.Length).Where(i => i != selected).ToList();
            if (selected >= 0) { order.Insert(order.IndexOf(gap) + 1, selected); }
            for (int pos = 0; pos < order.Count; pos++)
            {
                if (list.Columns[order[pos]].DisplayIndex != pos) { list.Columns[order[pos]].DisplayIndex = pos; }
            }
        }

        bool DrawGap(DrawListViewSubItemEventArgs e)
        {
            if (!compare || e.ColumnIndex >= columns.Length || columns[e.ColumnIndex].Header != GapHeader || e.Item?.Tag is not ChartRow r) { return false; }
            var b = e.Bounds;
            bool selected = e.Item.Selected;
            var back = selected ? (list.Focused ? SystemColors.Highlight : SystemColors.Control) : e.Item.BackColor;
            using (var brush = new SolidBrush(back)) { e.Graphics.FillRectangle(brush, b); }
            if (CompareRival is not RivalInfo rv) { return true; }
            double gap, scale;
            string text;
            if (DjpMode)
            {
                if (RivalCompare.DjpGap(songDjps, r, rv.Index) is not double dg) { return true; }
                (gap, scale, text) = (dg, DjpGapScale, dg.ToString("+0.00;-0.00;0.00"));
            }
            else
            {
                if (RivalCompare.Gap(r, rv.Index) is not int g) { return true; }
                (gap, scale, text) = (g, GapScale(r), g.ToString("+0;-0;0"));
            }
            const TextFormatFlags flags = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            int px(int v) => (int)Math.Round(v * list.DeviceDpi / 96f);
            /* The numbers right aligned in the width of the widest one of the list, the bar right next to them */
            int textWidth = TextRenderer.MeasureText(e.Graphics, gapSample, list.Font, Size.Empty, flags).Width;
            int textRight = b.Right - px(4);
            var area = new Rectangle(b.Left + px(3), b.Top + px(3), textRight - textWidth - px(3) - (b.Left + px(3)), b.Height - px(6));
            if (area.Width >= px(8))
            {
                /* From the number to the left, as long as the gap (blue ahead, red behind) */
                int length = (int)Math.Round(area.Width * Math.Min(Math.Abs(gap) / scale, 1));
                if (gap != 0 && length == 0) { length = 1; }
                using var fill = new SolidBrush(gap > 0 ? RivalCompare.WinFill : RivalCompare.LoseFill);
                e.Graphics.FillRectangle(fill, area.Right - length, area.Top, length, area.Height);
            }
            var fore = selected && list.Focused ? SystemColors.HighlightText : gap > 0 ? Color.FromArgb(25, 90, 190) : gap < 0 ? Color.FromArgb(190, 40, 40) : list.ForeColor;
            TextRenderer.DrawText(e.Graphics, text, list.Font, new Rectangle(b.Left, b.Top, textRight - b.Left, b.Height), fore, flags);
            return true;
        }
        #endregion

        public ScoreListView(string playSide, bool compare = false)
        {
            this.playSide = playSide;
            this.compare = compare;

            tree = new TreeView { Dock = DockStyle.Fill, HideSelection = false, FullRowSelect = true, ShowNodeToolTips = true };
            tree.AfterSelect += (_, _) => listTask = ShowSelectedFolderAsync();
            if (!compare)
            {
                lamps = new FolderLamps(tree);
                Disposed += (_, _) => lamps.Dispose();
            }
            else
            {
                treeBars = new RivalTreeBars(tree, TreeTally);
            }

            list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,
            };
            list.ColumnClick += OnColumnClick;
            list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { OpenHistory(); e.Handled = true; } };
            list.DoubleClick += (_, _) => OpenHistory();
            void OpenHistory()
            {
                if (db == null || list.SelectedItems.Count == 0 || !(list.SelectedItems[0].Tag is ChartRow r)) { return; }
                using var dialog = new PlayHistoryDialog(db, r.SongId, r.Difficulty, r.Title, DoubleBattle.IsDb(playSide) ? playSide : null);
                dialog.ShowDialog(FindForm());
            }
            EnableDoubleBuffer(list);
            listLamps = new ListLamps(list)
            {
                DrawCell = DrawGap,
                /* 自分 and the rivals' columns: the DJ LEVEL and lamp (as the mark column), the EX score and, for a rival, my gap to them */
                MarkCell = (r, col) => !compare || col >= columns.Length || columns[col].ScoreMark is not int idx ? null
                    : DjpMode ? DjpCell(r, idx)
                    : idx == SelfMark ? new ListLamps.ScoreCell(r, null, false)
                    : new ListLamps.ScoreCell(RivalCompare.RivalRow(r, idx), RivalCompare.Gap(r, idx), true),
                MarkCellAnimated = (r, col) => compare && col < columns.Length && columns[col].ScoreMark is int idx
                    && (DjpMode ? DjpCell(r, idx) is { } c && LampPainter.Animated(ListLamps.Of(c.Shown).lamp)
                        : idx == SelfMark ? LampPainter.Animated(ListLamps.Of(r).lamp)
                        : r.Rivals != null && r.Rivals.TryGetValue(idx, out var s) && s.lamp is "F" or "EX" or "FC" or "PFC"),
            };
            Disposed += (_, _) => listLamps.Dispose();
            /* A header dragged: the column moved in the set shown now (the mark column stays first) */
            ColumnLayout.AttachHeaderDrag(list, () =>
            {
                SelfSet.Columns = () => OwnColumns.Where(c => !c.Mark).ToArray();
                return CurrentSet;
            }, i => columns != null && i < columns.Length && !columns[i].Mark ? columns[i].Id : null);
            TableCopy.Attach(list, new ToolStripMenuItem("この譜面のプレー履歴", null, (_, _) => OpenHistory()) { ShortcutKeyDisplayString = "Enter" });
            Plugins.PluginHost.AddRowMenu(list.ContextMenuStrip, Plugins.PluginHost.ChartMenuItems,
                () => list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as ChartRow : null, FindForm);
            ColumnLayout.AddMenu(list, OpenDisplaySettings);
            SetColumns(compare ? CompareColumns() : OwnColumns);
            ColumnLayout.Changed += LayoutChanged;
            Disposed += (_, _) => ColumnLayout.Changed -= LayoutChanged;

            if (compare)
            {
                standings = new RivalStandings();
                standings.RivalClicked += rv => { if (rivalBox.SelectedItem != rv) { rivalBox.SelectedItem = rv; } };
                standings.OutcomeClicked += OutcomeClicked;
                standings.OpenChanged += v => SaveSettings(s => s.RivalStandingsOpen = v);
            }

            summary = new Label { Dock = DockStyle.Bottom, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(list);
            right.Controls.Add(summary);
            breakdown = new FolderBreakdown();
            breakdown.OpenChanged += v => SaveSettings(s => { if (compare) { s.RivalBreakdownOpen = v; } else { s.ScoreBreakdownOpen = v; } });
            breakdown.OneRowChanged += v => SaveSettings(s => { if (compare) { s.RivalBreakdownOneRow = v; } else { s.ScoreBreakdownOneRow = v; } });
            if (compare) { breakdown.Apply(true, true); }
            right.Controls.Add(breakdown);

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(right);
            Controls.Add(split);
            HandleCreated += (_, _) => split.SplitterDistance = 230;

            var top = topBar;
            if (compare)
            {
                /* Everything in one row (wraps only when the window is narrow), the notes in a tooltip, like AC比較 */
                var tip = new ToolTip { AutoPopDelay = 30000 };
                AddScopeButtons(top, tip, new Padding(0, 6, 0, 0));
                rivalBox.Width = 180;
                top.Controls.Add(new Label { Text = "比べる相手:", AutoSize = true, Padding = new Padding(12, 6, 0, 0) });
                top.Controls.Add(rivalBox);
                var help = new Label { Text = "ⓘ 表の見かた", AutoSize = true, ForeColor = SystemColors.HotTrack, Padding = new Padding(12, 6, 0, 0), Cursor = Cursors.Help };
                tip.SetToolTip(help,
                    "自分と、この画面（SP/DP）のライバル全員の EX スコア・ランプを1譜面1行で並べます。フォルダの件数・抽出・譜面のボタン（最上位・DJP対象）は自分のデータで決めます。\n" +
                    "ライバルのランプはゲームの保存どおりで、PERFECT は FULLCOMBO（FC）になります。PERFECT は FC と同じに比べます。\n" +
                    "勝敗は両方プレー済みの譜面だけで数えます（自分の未解禁・非表示は NO PLAY と同じ）。相手だけプレー済みの譜面は別に数え、ほかの譜面は「比較外」です。\n" +
                    "勝敗表は、全体（譜面のボタンの範囲）と選んだフォルダの、全ライバルとのクリア・スコアの勝敗です（絞り込みには関係なく、譜面のボタンには従う）。\n" +
                    "帯は 勝ち（青）・引き分け（灰）・負け（赤）・相手だけプレー済み（薄い赤）・比較外（薄い灰）の割合です。\n" +
                    "勝敗表の数字か帯をクリックすると、その人が比べる相手になり、その譜面に絞り込みます（全体の数字なら「全曲」のフォルダへ。もう一度で解除）。名前のクリックで比べる相手だけ変えます。\n" +
                    "左のフォルダの帯は、比べる相手とのスコア・クリア・DJP のどれかの勝敗です（「ツリーの帯」で切り替え）。\n" +
                    "DJP は曲ごとの DJ POINT（その面でいちばん高い譜面の値）の勝敗で、曲の数で数えます（難易度のボタンには関係なく、全曲・フォルダの中の曲）。\n" +
                    "DJP の数字か帯をクリックするか、譜面の「DJP対象譜面」を選ぶと、一覧が1曲1行になり、各人の DJ POINT と差を並べます（DJP モード）。\n" +
                    "一覧の上は、表示している譜面の自分と比べる相手のクリアランプ・DJ LEVEL の内訳です。一覧の「差」は比べる相手との EX スコアの差（右に青: 勝ち、左に赤: 負け。帯は DJ LEVEL 1つ分（最大 EX スコアの 1/9）の差で端まで）。");
                top.Controls.Add(help);
                top.Controls.Add(ColumnLayout.Button(OpenDisplaySettings, new Padding(16, 2, 3, 2)));
                rivalBox.SelectedIndexChanged += (_, _) => { if (!changingRival) { RivalChanged(); } };

                /* The filter: which charts, then the clear lamp and the EX score outcomes (both: かつ / または), in one click each */
                var filterBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2, 0, 2, 2) };
                Label Caption(string text, int left = 12) => new() { Text = text, AutoSize = true, Padding = new Padding(left, 6, 2, 0) };
                targetButtons = new SegmentedButtons(tip,
                    ("全譜面", "絞り込まない（勝敗の帯は、比較外・相手だけプレー済みの譜面も含めた割合）"),
                    ("両方プレー済み", "自分と比べる相手の両方がプレーした譜面だけ（勝敗の帯も両方プレー済みの譜面の割合）"),
                    ("相手だけプレー済み", "比べる相手はプレーしていて、自分は NO PLAY（未解禁・非表示を含む）の譜面"));
                (string, string)[] outcomes = { ("すべて", null), ("勝ち", null), ("負け", null), ("分け", null) };
                clearButtons = new SegmentedButtons(tip, outcomes);
                scoreButtons = new SegmentedButtons(tip, outcomes);
                djpButtons = new SegmentedButtons(tip, outcomes);
                joinButtons = new SegmentedButtons(tip,
                    ("かつ", "スコアとクリアの両方が選んだとおりの譜面"),
                    ("または", "スコアとクリアのどちらかが選んだとおりの譜面（例: スコア負け または クリア負け）"));
                treeAxisButtons = new SegmentedButtons(tip,
                    ("スコア", "左のフォルダの帯を、比べる相手との EX スコアの勝敗にします"),
                    ("クリア", "左のフォルダの帯を、比べる相手とのクリアランプの勝敗にします"),
                    ("DJP", "左のフォルダの帯を、比べる相手との曲ごとの DJ POINT の勝敗にします（フォルダの中の曲の数）"));
                joinButtons.Margin = new Padding(6, 0, 0, 0);
                tip.SetToolTip(clearButtons, "比べる相手とのクリアランプの勝ち・負け・引き分け");
                tip.SetToolTip(scoreButtons, "比べる相手との EX スコアの勝ち・負け・引き分け");
                tip.SetToolTip(djpButtons, "比べる相手との、曲ごとの DJ POINT（その面でいちばん高い譜面）の勝ち・負け・引き分け");
                Control scoreCaption = Caption("スコア"), clearCaption = Caption("クリア", 4), djpCaption = Caption("DJP");
                chartFilterControls = new Control[] { scoreCaption, scoreButtons, joinButtons, clearCaption, clearButtons };
                djpFilterControls = new Control[] { djpCaption, djpButtons };
                filterBar.Controls.AddRange(new Control[]
                {
                    Caption("絞り込み:", 0), targetButtons, scoreCaption, scoreButtons, joinButtons,
                    clearCaption, clearButtons, djpCaption, djpButtons, Caption("ツリーの帯:", 20), treeAxisButtons,
                });
                foreach (var b in new[] { targetButtons, clearButtons, scoreButtons, joinButtons, djpButtons })
                {
                    b.Changed += () => { if (!settingFilter) { ApplyFilter(FilterOfButtons()); } };
                }
                treeAxisButtons.Changed += () => SetTreeAxis((RivalCompare.Axis)treeAxisButtons.SelectedIndex);
                ApplyFilter(RivalCompare.Filter.Default, save: false);
                Controls.Add(standings);
                Controls.Add(filterBar);
            }
            else
            {
                var tip = new ToolTip();
                top.Controls.Add(new Label { Text = "表示:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
                player.Width = 220;
                top.Controls.Add(player);
                tip.SetToolTip(player, "ライバルを選ぶと、フォルダの件数・ランプ・一覧がライバルの値になります（ライバルはミスカウント・判定の内訳なし）");

                AddScopeButtons(top, tip, new Padding(16, 6, 0, 0));

                top.Controls.Add(chkLocked);
                tip.SetToolTip(chkLocked, "未解禁（LOCKED・未購入）の譜面と、選曲画面に出ない曲（NOT DISPLAYED）の譜面も一覧に出し、フォルダの件数・内訳のグラフにも数えます");
                if (!DoubleBattle.IsDb(playSide))
                {
                    top.Controls.Add(chkDan);
                    tip.SetToolTip(chkDan,
                        "段位ゲージで完走した譜面（ゲームのランプは NO PLAY・FAILED のまま）を「段位Gクリア」として、FAILED と ASSIST CLEAR の間に出します。\n" +
                        "「クリアマーク別」に「段位Gクリア」のフォルダを足し（その譜面は NO PLAY・FAILED のフォルダから外します）、一覧のクリアマークの列も「段位Gクリア」にします。\n" +
                        "自分のスコアだけ。プレー履歴から決めるので、記録の無いプレーは分かりません。統計・フォルダランプ・内訳のグラフ・DJ POINT は今までどおりです。\n" +
                        "狙い目タブの「段位Gクリア」と同じ設定です");
                    chkDan.CheckedChanged += (_, _) => DanClearOption.Set(settings, chkDan.Checked);
                    DanClearOption.Changed += on =>
                    {
                        chkDan.Checked = on;
                        if (db != null) { _ = RebuildTreeAsync(); }
                    };
                }
                top.Controls.Add(ColumnLayout.Button(OpenDisplaySettings, new Padding(16, 2, 3, 2)));
                chkLocked.CheckedChanged += (_, _) =>
                {
                    if (settings == null || settings.ScoreBreakdownIncludeLocked == chkLocked.Checked) { return; } /* loading the settings */
                    SaveSettings(s => s.ScoreBreakdownIncludeLocked = chkLocked.Checked);
                    if (db != null) { _ = RebuildTreeAsync(); }
                };
                player.Items.Add("自分");
                player.SelectedIndex = 0;
                player.SelectedIndexChanged += (_, _) =>
                {
                    SetColumns(SelectedRival == null ? OwnColumns : RivalColumns);
                    if (db != null) { _ = RebuildTreeAsync(); }
                };
            }
            Controls.Add(top);
        }

        readonly FlowLayoutPanel topBar = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };

        /// <summary>段位Gクリア on: marks the rows the player survived to the end on a DAN gauge (on the reading thread)</summary>
        void MarkDanClears(List<ChartRow> rows, string me)
        {
            if (db.ScorePlayer(me) is not string player) { return; }
            var set = db.GetDanClears(player);
            foreach (var r in rows) { r.DanClear = set.Contains((r.SongId, r.Difficulty)); }
        }

        /// <summary>The GD column: from the plays (ScoreDatabase.FillGoods)</summary>
        void FillGoods(List<ChartRow> rows, string me)
        {
            if (db.ScorePlayer(me) is string player) { db.FillGoods(rows, player); }
        }

        /// <summary>The クリアマーク column: 段位Gクリア between FAILED and ASSIST CLEAR</summary>
        static string ClearMarkText(ChartRow r) => ColumnLayout.ClearMarkText(r.DanClear ? ScoreDatabase.DanClearName : r.Shown(r.ClearMark));
        static int ClearMarkKey(ChartRow r) => r.DanClear ? Array.IndexOf(Names.ClearMarks, "FAILED") * 2 + 1 : Array.IndexOf(Names.ClearMarks, r.ClearMark) * 2;

        void SaveSettings(Action<ClientSettings> change)
        {
            if (settings == null) { return; }
            change(settings);
            try { settings.Save(); } catch { /* kept until the client is closed */ }
        }

        /// <summary>The columns of the mode, as chosen in the 表示設定 window (the ShownFor ones are added for the folders they are for)</summary>
        void SetColumns(Column[] cols)
        {
            allColumns = Arranged(cols);
            columns = allColumns.Where(c => c.ShownFor == null).ToArray();
            sortColumn = -1;
            list.ListViewItemSorter = null;
            list.BeginUpdate();
            list.Items.Clear();
            list.Columns.Clear();
            foreach (var c in columns) { AddColumn(c); }
            list.EndUpdate();
        }

        /// <summary>Reload rivals and the folder tree from the database, keeping the current selections</summary>
        /// <summary>Reads the database again (on the thread pool; the tree and the list are filled when the reads are done)</summary>
        public async Task ReloadAsync(ScoreDatabase database)
        {
            db = database;
            var newRivals = await db.ReadAsync(() => db.GetRivals(playSide));
            bool rivalsChanged = !newRivals.Select(r => r.ToString()).SequenceEqual(rivals.Select(r => r.ToString()));
            rivals = newRivals;
            var gameIds = rivals.Where(r => !r.Csv).Select(r => r.InfinitasId).ToHashSet();
            sameAsGameRival = rivals.Where(r => r.Csv && gameIds.Contains(r.InfinitasId)).Select(r => r.Index).ToHashSet();
            if (compare)
            {
                if (rivalsChanged)
                {
                    SetColumns(CompareColumns());
                    UpdateGapHeader();
                    var keep = (rivalBox.SelectedItem as RivalInfo)?.Index;
                    rivalBox.BeginUpdate();
                    rivalBox.Items.Clear();
                    foreach (var r in rivals) { rivalBox.Items.Add(r); }
                    rivalBox.EndUpdate();
                    rivalBox.SelectedItem = rivals.FirstOrDefault(r => r.Index == keep) ?? rivals.FirstOrDefault();
                }
                await CountSideAsync();
            }
            else if (rivalsChanged)
            {
                var keep = SelectedRival;
                player.BeginUpdate();
                while (player.Items.Count > 1) { player.Items.RemoveAt(1); }
                foreach (var r in rivals) { player.Items.Add(r); }
                player.EndUpdate();
                var again = rivals.FirstOrDefault(r => r.Index == keep);
                player.SelectedItem = again != null ? again : player.Items[0]; /* Rebuilds the tree through SelectedIndexChanged when it changes */
            }
            await RebuildTreeAsync();
        }

        async Task RebuildTreeAsync()
        {
            int generation = ++treeGeneration;
            var rival = SelectedRival;
            var condition = And(And(OutcomeFilter, ScopeCondition), LockedCondition);
            bool withLamps = lamps != null, withAll = withLamps || compare;
            bool dan = DanShown;
            var me = CurrentPlayer.InfinitasId;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            if (tree.Nodes.Count == 0)
            {
                /* The folder names first (counting the charts and the lamps takes seconds): the frame of the tree while they are counted */
                summary.Text = "フォルダの件数を集計中...";
                try
                {
                    var names = await db.ReadAsync(() => db.GetFolderTree(playSide, rival, condition, counted: false, danPlayer: dan ? db.ScorePlayer(me) : null));
                    if (generation != treeGeneration || IsDisposed) { return; }
                    if (tree.Nodes.Count == 0)
                    {
                        FillTree(withAll ? new FolderInfo { FolderId = 0, Name = "全曲", Condition = "1 = 1" } : null, names, counted: false, new HashSet<string>());
                    }
                }
                catch (Exception) { /* the counting below reports it */ }
            }
            List<FolderGroupInfo> groups;
            FolderInfo all;
            try
            {
                (all, groups) = await db.ReadAsync(() => (
                    withAll ? db.GetAllFolder("全曲", playSide, rival, condition, lamps: withLamps) : null,
                    db.GetFolderTree(playSide, rival, condition, lamps: withLamps, danPlayer: dan ? db.ScorePlayer(me) : null)));
            }
            catch (Exception e)
            {
                if (generation == treeGeneration) { summary.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            if (generation != treeGeneration || IsDisposed) { return; }
            StartupTiming.Add($"  {playSide}:フォルダの集計", watch.ElapsedMilliseconds);
            watch.Restart();

            /* What is selected and open now (the folders may have been opened while they were counted) */
            var selectedKey = tree.SelectedNode?.Name;
            var expanded = new HashSet<string>(tree.Nodes.Cast<TreeNode>().Where(n => n.IsExpanded).Select(n => n.Name));
            FillTree(all, groups, counted: true, expanded);

            var toSelect = selectedKey == null ? null : tree.Nodes.Find(selectedKey, true).FirstOrDefault();
            StartupTiming.Add($"  {playSide}:ツリー", watch.ElapsedMilliseconds);
            if (toSelect != null)
            {
                tree.SelectedNode = toSelect; /* triggers ShowSelectedFolderAsync via AfterSelect */
                await listTask;
            }
            else
            {
                listGeneration++;
                list.Items.Clear();
                breakdown?.SetRows(null, null, false);
                summary.Text = "左のフォルダを選択してください";
                if (compare) { FillStandings(null, null); }
            }
        }

        /// <summary>The tree of the folders: with the counts and lamps, or (!counted) the names while they are counted</summary>
        void FillTree(FolderInfo all, List<FolderGroupInfo> groups, bool counted, HashSet<string> expanded)
        {
            string Text(FolderInfo f) => !counted ? $"{f.Name} (…)" : f.Count < 0 ? $"{f.Name} (条件エラー)" : $"{f.Name} ({f.Count})";
            tree.BeginUpdate();
            tree.Nodes.Clear();
            lamps?.Begin();
            var top = new List<TreeNode>();
            if (all != null)
            {
                /* 全曲 at the top: every chart of the scope, the lamp space only when it has a lamp (the group nodes have none) */
                var allNode = new TreeNode(Text(all)) { Name = "all", Tag = all };
                SetLamp(allNode, all, onlyLit: true);
                top.Add(allNode);
            }
            TreeSections.AddGroups(tree, groups, g =>
            {
                var groupNode = new TreeNode(g.Name) { Name = $"g{g.GroupId}", Tag = null };
                foreach (var f in g.Folders)
                {
                    var node = new TreeNode(Text(f)) { Name = $"f{f.FolderId}", Tag = f };
                    TreeSections.MarkNotPurchased(node, f);
                    SetLamp(node, f);
                    groupNode.Nodes.Add(node);
                }
                return groupNode;
            }, top.ToArray());
            foreach (TreeNode n in tree.Nodes) { if (expanded.Contains(n.Name)) { n.Expand(); } }
            lamps?.End();
            UpdateTreeTips();
            tree.EndUpdate();
        }

        void SetLamp(TreeNode node, FolderInfo f, bool onlyLit = false)
        {
            if (lamps == null) { return; }
            lamps.Set(node, f.Lamp, f.DjRank, onlyLit);
            if (f.NotPurchased) { return; }
            node.ToolTipText = f.Lamp == null
                ? "フォルダランプ: なし（解禁済みの譜面が無い）"
                : $"フォルダランプ: {FolderLamps.LampNames[f.Lamp.Value]}　DJ LEVEL: {FolderLamps.DjLevelTip(f.DjRank ?? 0)}（未解禁・非表示の譜面を除く）";
        }

        async Task ShowSelectedFolderAsync()
        {
            if (db == null) { return; }
            int generation = ++listGeneration;
            var node = tree.SelectedNode;
            List<ChartRow> rows;
            string title;
            var rival = SelectedRival;
            var filter = OutcomeFilter;
            string folderCondition;
            if (node?.Tag is FolderInfo f)
            {
                if (f.Count < 0) { list.Items.Clear(); breakdown?.SetRows(null, null, false); summary.Text = $"条件式エラー: {f.Condition}"; return; }
                folderCondition = f.Condition;
                title = node.Parent == null ? f.Name : $"{node.Parent.Text} / {f.Name}";
            }
            else if (TreeSections.IsHeading(node))
            {
                list.Items.Clear();
                breakdown?.SetRows(null, null, false);
                summary.Text = "左のフォルダを選択してください";
                if (compare) { FillStandings(null, null); }
                return;
            }
            else if (node != null)
            {
                folderCondition = TreeSections.GroupCondition(node);
                title = TreeSections.GroupTitle(node);
            }
            else
            {
                return;
            }
            var scopeCondition = And(ScopeCondition, LockedCondition);
            bool dan = DanShown;
            var me = CurrentPlayer.InfinitasId;
            Dictionary<int, RivalCompare.Tallies> folderTally = null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                (rows, folderTally) = await db.ReadAsync(() =>
                {
                    var found = db.GetCharts(playSide, And(And(folderCondition, filter), scopeCondition), rival);
                    if (dan) { MarkDanClears(found, me); }
                    if (rival == null && !DoubleBattle.IsDb(playSide)) { FillGoods(found, me); }
                    if (!compare) { return (found, null); }
                    AttachRivals(found);
                    var folderAll = found;
                    if (filter != null)
                    {
                        folderAll = db.GetCharts(playSide, And(folderCondition, scopeCondition));
                        AttachRivals(folderAll);
                    }
                    /* DJP: every song of the folder, whatever the chart scope */
                    var folderSongs = scopeCondition == null && filter == null ? found : db.GetCharts(playSide, folderCondition);
                    return (found, RivalCompare.Count(folderAll, rivals, folderSongs, songDjps));
                });
            }
            catch (Exception e)
            {
                if (generation == listGeneration) { summary.Text = $"読み込みに失敗しました: {e.Message}"; }
                return;
            }
            StartupTiming.Add($"  {playSide}:一覧の読み込み", watch.ElapsedMilliseconds);
            watch.Restart();
            if (compare) { FillStandings(folderTally, title); }

            var scroll = list.TopItem?.Index ?? 0;
            list.BeginUpdate();
            list.Items.Clear();
            ShowColumnsFor(rows);
            if (compare) { gapSample = GapSample(rows); }
            list.Items.AddRange(rows.Select(ToItem).ToArray());
            if (sortColumn >= 0) { list.ListViewItemSorter = new RowComparer(columns, sortColumn, sortDescending); }
            list.EndUpdate();
            if (scroll > 0 && scroll < list.Items.Count) { list.TopItem = list.Items[scroll]; }
            var who = player.SelectedItem is RivalInfo rv ? $"［{rv.Name}］" : "";
            var scopeText = scope == "all" ? "" : $"［{ScopeText}］";
            if (compare)
            {
                var cr = CompareRival;
                breakdown.SetPair(rows, cr == null ? null : rows.Select(r => RivalCompare.RivalRow(r, cr.Index)).ToList(), cr?.Name, $"{title}{scopeText}");
                UpdateGapHeader();
            }
            else
            {
                breakdown.SetRows(rows, $"{who}{title}{scopeText}", rival != null);
            }
            StartupTiming.Add($"  {playSide}:一覧の表示 {rows.Count}件", watch.ElapsedMilliseconds);
            summary.Text = $"{who}{title}{scopeText}: {rows.Count} 譜面" + DjPointText(rows) + (filter != null ? $"（{OutcomeLabel}）" : "") + (DoubleBattle.IsDb(playSide) ? "" : Plugins.PluginHost.Summary(rows));
        }

        /// <summary>
        /// The DJ POINT total of the listed charts after the count, and of those that count for their songs' DJ POINT
        /// (DJP対象: the * charts) when that differs; empty for DOUBLE BATTLE and charts without a DJ POINT
        /// </summary>
        static string DjPointText(List<ChartRow> rows)
        {
            if (!rows.Any(r => r.DjPoint.HasValue)) { return ""; }
            double all = rows.Sum(r => r.DjPoint ?? 0), best = rows.Where(r => r.IsSongBest).Sum(r => r.DjPoint ?? 0);
            return $"　DJ POINT 合計 {all:N2}" + (rows.All(r => r.IsSongBest || !r.DjPoint.HasValue) ? "" : $"（DJP対象譜面 {best:N2}）");
        }

        /// <summary>The columns with something to show for the rows (keeping the widths and the sort of the columns kept); in BeginUpdate</summary>
        void ShowColumnsFor(List<ChartRow> rows)
        {
            var shown = Shown(rows);
            if (!shown.SequenceEqual(columns))
            {
                var widths = new Dictionary<string, int>();
                for (int i = 0; i < columns.Length && i < list.Columns.Count; i++) { widths[columns[i].Id] = list.Columns[i].Width; }
                var sortKey = sortColumn >= 0 && sortColumn < columns.Length ? columns[sortColumn].Id : null;
                columns = shown;
                list.Columns.Clear();
                foreach (var c in shown) { AddColumn(c, widths.TryGetValue(c.Id, out var w) ? w : null); }
                sortColumn = sortKey == null ? -1 : Array.FindIndex(shown, c => c.Id == sortKey);
                list.ListViewItemSorter = null; /* set again with the new columns after the items are added */
            }
            /* The sort kept over a rebuild of the columns (RefreshColumns) */
            if (pendingSort is { } kept)
            {
                pendingSort = null;
                sortColumn = Array.FindIndex(columns, c => c.Id == kept.id);
                sortDescending = kept.desc;
            }
        }

        /// <summary>Adds a list column: the width given, else the remembered one (UiLayout, by ColumnLayout.WidthKey), else the default</summary>
        void AddColumn(Column c, int? width = null)
        {
            var key = ColumnLayout.WidthKey(c.Header, Tab);
            int w = width ?? UiLayout.Width(list, key, ColumnLayout.DefaultWidth(c.Header, c.Width, Tab));
            list.Columns.Add(key, c.Header, c.Mark ? Math.Max(w, listLamps.MinWidth) : w, c.Align, -1).Tag = c.Mark ? ListLamps.NoCopy : null;
        }

        Column[] Shown(List<ChartRow> rows) => Shown(rows, allColumns);

        static Column[] Shown(List<ChartRow> rows, IEnumerable<Column> from) =>
            from.Where(c =>
            {
                if (c.ShownFor == null) { return true; }
                try { return c.ShownFor(rows); }
                catch (Exception) { return false; }
            }).ToArray();

        /// <summary>Who is shown (self or the selected rival), for the export information</summary>
        public string PlayerLabel => (player.SelectedItem?.ToString() ?? "") + (compare || scope == "all" ? "" : $"（{ScopeText}）");

        /// <summary>Chart scope shown, for the export information</summary>
        public string ScopeLabel => ScopeText;

        /// <summary>Every chart of this side in the chart scope (whatever folder is selected) with the columns shown (all: every column), for Excel</summary>
        public ExcelSheet ExportSheet(string name, bool all = false)
        {
            var from = all ? Arranged(Source(), all: true) : allColumns;
            if (db == null)
            {
                var none = from.Where(c => !c.Mark && c.ShownFor == null).ToList();
                return new ExcelSheet(name, none.Select(c => c.Header), none.Select(c => c.Align == HorizontalAlignment.Right), Array.Empty<string[]>());
            }
            var rows = db.GetCharts(playSide, ScopeCondition, SelectedRival);
            if (DanShown) { MarkDanClears(rows, CurrentPlayer.InfinitasId); }
            if (SelectedRival == null && !DoubleBattle.IsDb(playSide)) { FillGoods(rows, CurrentPlayer.InfinitasId); }
            if (compare) { AttachRivals(rows); }
            var cols = Shown(rows, from).Where(c => !c.Mark).ToArray();
            return new ExcelSheet(name, cols.Select(c => c.Header), cols.Select(c => c.Align == HorizontalAlignment.Right),
                rows.Select(r => cols.Select(c => c.Text(r) ?? "").ToArray()));
        }

        ListViewItem ToItem(ChartRow r)
        {
            var item = new ListViewItem(columns[0].Text(r)) { Tag = r };
            for (int i = 1; i < columns.Length; i++)
            {
                var sub = item.SubItems.Add(columns[i].Text(r) ?? "");
                ChartColors.Paint(item, sub, columns[i].Header, r.ChartType);
                if (columns[i].Header == ColumnLayout.DjShort && DjLevelBorder.IsMaxMinus(r))
                {
                    /* AAA past the half way to MAX ("MAX-") */
                    item.UseItemStyleForSubItems = false;
                    sub.ForeColor = DjLevelBorder.MaxMinusColor;
                }
            }
            return item;
        }

        void OnColumnClick(object sender, ColumnClickEventArgs e)
        {
            sortDescending = sortColumn == e.Column && !sortDescending;
            sortColumn = e.Column;
            list.ListViewItemSorter = new RowComparer(columns, sortColumn, sortDescending);
        }

        class RowComparer : System.Collections.IComparer
        {
            readonly Column[] columns;
            readonly int column;
            readonly bool descending;
            public RowComparer(Column[] columns, int column, bool descending) { this.columns = columns; this.column = column; this.descending = descending; }
            public int Compare(object x, object y)
            {
                var a = (ChartRow)((ListViewItem)x).Tag;
                var b = (ChartRow)((ListViewItem)y).Tag;
                int c = Comparer<IComparable>.Default.Compare(columns[column].Key(a), columns[column].Key(b));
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
