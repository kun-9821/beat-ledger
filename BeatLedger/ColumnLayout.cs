namespace BeatLedger
{
    /// <summary>
    /// The columns a table shows and their order, chosen in the 表示設定 window (DisplaySettingsDialog), by column set: the columns of one
    /// kind of list (曲スコア一覧's own scores, a rival's, ライバル比較, 自己ベスト更新 ...; SP / DP / DOUBLE BATTLE share one).
    /// client.json keeps the order of every column ever arranged, those not there now included (a plugin taken out, a rival gone), and
    /// which of them are hidden; a column it doesn't know yet (a new version, a plugin added) goes after the column before it in the
    /// default order, shown unless it is off by default
    /// </summary>
    public sealed class ColumnLayoutSetting
    {
        public List<string> Order { get; set; } = new();
        public List<string> Hidden { get; set; } = new();
    }

    /// <summary>One column of a set as the 表示設定 window shows it</summary>
    public sealed class ColumnChoice
    {
        public string Id { get; init; }
        public string Name { get; init; }
        public bool Required { get; init; }
        /// <summary>When the column is shown at all (「（〜のときのみ）」), null: always</summary>
        public string Note { get; init; }
        public bool Shown { get; set; }
    }

    /// <summary>A column set for the 表示設定 window, whatever the views' column type</summary>
    public interface IColumnSet
    {
        string Key { get; }
        string Caption { get; }
        /// <summary>The columns there now, in the order and with the choices kept</summary>
        List<ColumnChoice> Choices();
        /// <summary>The same columns in the default order, shown but those off by default</summary>
        List<ColumnChoice> DefaultChoices();
    }

    /// <summary>
    /// One column set of a view's column type T: which ids are required (always shown) and off by default, and the notes of the columns
    /// shown only sometimes. Columns() gives the columns there now in the default order (for the window)
    /// </summary>
    public sealed class ColumnSet<T> : IColumnSet
    {
        public string Key { get; }
        public string Caption { get; }
        readonly Func<T, string> id;
        readonly Func<T, string> name;
        public ISet<string> Required { get; init; } = new HashSet<string>();
        public ISet<string> Off { get; init; } = new HashSet<string>();
        public Func<T, string> Note { get; init; } = _ => null;
        /// <summary>A column required as long as this is true (ライバル比較: the rival compared with)</summary>
        public Func<T, bool> Forced { get; init; } = _ => false;
        public Func<IReadOnlyList<T>> Columns { get; set; }

        public ColumnSet(string key, string caption, Func<T, string> id, Func<T, string> name = null)
        {
            Key = key;
            Caption = caption;
            this.id = id;
            this.name = name ?? id;
        }

        public string IdOf(T column) => id(column);

        bool IsRequired(T c) => Required.Contains(id(c));

        /// <summary>The columns in the kept order, with whether each is shown (required and forced ones always are)</summary>
        public List<(T column, bool shown)> Arrange(IEnumerable<T> columns)
        {
            var cols = columns.ToList();
            var ids = cols.Select(id).ToList();
            var kept = ColumnLayout.Get(Key);
            List<string> order;
            if (kept == null) { order = ids.ToList(); }
            else
            {
                var present = ids.ToHashSet();
                order = kept.Order.Where(present.Contains).Distinct().ToList();
                for (int i = 0; i < ids.Count; i++)
                {
                    if (order.Contains(ids[i])) { continue; }
                    /* New: right after the nearest column before it in the default order */
                    int at = 0;
                    for (int j = i - 1; j >= 0; j--)
                    {
                        int k = order.IndexOf(ids[j]);
                        if (k >= 0) { at = k + 1; break; }
                    }
                    order.Insert(at, ids[i]);
                }
            }
            bool Hidden(string x) => kept != null && kept.Order.Contains(x) ? kept.Hidden.Contains(x) : Off.Contains(x);
            var byId = new Dictionary<string, T>();
            foreach (var c in cols) { byId.TryAdd(id(c), c); }
            return order.Select(x => byId[x]).Select(c => (c, IsRequired(c) || Forced(c) || !Hidden(id(c)))).ToList();
        }

        /// <summary>The columns shown, in the kept order</summary>
        public T[] Shown(IEnumerable<T> columns) => Arrange(columns).Where(x => x.shown).Select(x => x.column).ToArray();

        /// <summary>Every column (shown or not), in the kept order: Excel's 全部の列</summary>
        public T[] All(IEnumerable<T> columns) => Arrange(columns).Select(x => x.column).ToArray();

        ColumnChoice Choice(T c, bool shown)
        {
            bool forced = Forced(c);
            return new ColumnChoice
            {
                Id = id(c), Name = name(c), Required = IsRequired(c), Shown = shown || IsRequired(c),
                Note = forced ? "比べる相手のときは必ず表示" : Note(c),
            };
        }

        /* A forced column shows its own choice in the window (it is shown anyway while forced) */
        public List<ColumnChoice> Choices() =>
            Arrange(Columns()).Select(x => Choice(x.column, Forced(x.column) ? !HiddenByChoice(x.column) : x.shown)).ToList();

        bool HiddenByChoice(T c)
        {
            var kept = ColumnLayout.Get(Key);
            return kept != null && kept.Order.Contains(id(c)) ? kept.Hidden.Contains(id(c)) : Off.Contains(id(c));
        }

        public List<ColumnChoice> DefaultChoices() => Columns().Select(c => Choice(c, !Off.Contains(id(c)))).ToList();
    }

    public static class ColumnLayout
    {
        static ClientSettings settings;

        /// <summary>A column set or the other display options were changed in the 表示設定 window: the views rebuild their columns</summary>
        public static event Action Changed;

        /// <summary>Call with the settings before the views are made</summary>
        public static ClientSettings Attach(ClientSettings value)
        {
            settings = value;
            settings.ColumnLayouts ??= new();
            return value;
        }

        /// <summary>The EX score short in headings and texts ("EX" alone reads as EXHARD)</summary>
        public const string ExShort = "EXSc";

        /// <summary>The DJ LEVEL column's heading (and id): short, its values are 1 to 3 letters</summary>
        public const string DjShort = "DJ LV";

        /// <summary>Column ids renamed: a kept layout reads the old id as the new one (its place and choice stay)</summary>
        static readonly Dictionary<string, string> RenamedIds = new()
        {
            ["INF EX"] = "INF " + ExShort, ["AC EX"] = "AC " + ExShort, ["EX差（INF−AC）"] = ExShort + "差（INF−AC）", ["自分のEX"] = "自分の" + ExShort,
            ["DJ LEVEL"] = DjShort, ["INF DJ LEVEL"] = "INF " + DjShort, ["AC DJ LEVEL"] = "AC " + DjShort,
        };

        public static ColumnLayoutSetting Get(string key)
        {
            var kept = settings?.ColumnLayouts?.GetValueOrDefault(key);
            if (kept != null)
            {
                kept.Order = kept.Order.Select(id => RenamedIds.GetValueOrDefault(id, id)).ToList();
                kept.Hidden = kept.Hidden.Select(id => RenamedIds.GetValueOrDefault(id, id)).ToList();
            }
            return kept;
        }

        /// <summary>Keeps the window's choices of a set (in its order); the columns not there now keep their places and choices</summary>
        public static void Save(string key, IReadOnlyList<ColumnChoice> choices)
        {
            if (settings == null) { return; }
            var old = Get(key);
            var order = choices.Select(c => c.Id).ToList();
            var hidden = choices.Where(c => !c.Shown && !c.Required).Select(c => c.Id).ToList();
            if (old != null)
            {
                var now = order.ToHashSet();
                for (int i = 0; i < old.Order.Count; i++)
                {
                    var x = old.Order[i];
                    if (now.Contains(x)) { continue; }
                    /* After the column before it in the old order, at the top when none of them is there */
                    int at = 0;
                    for (int j = i - 1; j >= 0; j--)
                    {
                        int k = order.IndexOf(old.Order[j]);
                        if (k >= 0) { at = k + 1; break; }
                    }
                    order.Insert(at, x);
                    now.Add(x);
                    if (old.Hidden.Contains(x)) { hidden.Add(x); }
                }
            }
            settings.ColumnLayouts[key] = new ColumnLayoutSetting { Order = order, Hidden = hidden };
        }

        /// <summary>Saves client.json and tells the views</summary>
        public static void Apply()
        {
            try { settings?.Save(); } catch { /* kept until the client is closed */ }
            Changed?.Invoke();
        }

        #region 譜面 shortened to one letter (LEGGENDARIA → L), a setting of each tab
        /// <summary>The tabs with the setting (keys of client.json's ShortChartTypes)</summary>
        public const string ScoresTab = "scores", CompareTab = "compare", TargetTab = "target", AcTab = "ac";

        /// <summary>Whether the tab's 譜面 column is one letter: on at first but in 曲スコア一覧 (the older one setting on: every tab)</summary>
        public static bool ShortChartType(string tab) =>
            tab != null && (settings?.ShortChartTypes != null && settings.ShortChartTypes.TryGetValue(tab, out var on) ? on
                : settings?.ShortChartType == true || tab != ScoresTab);

        /// <summary>The 譜面 column's text: the chart type, or its first letter (the color is by the chart type either way)</summary>
        public static string ChartTypeText(string tab, string chartType) =>
            ShortChartType(tab) && !string.IsNullOrEmpty(chartType) ? chartType.Substring(0, 1) : chartType;

        /// <summary>The key a column's width is kept by: the short 譜面 column keeps its own</summary>
        public static string WidthKey(string header, string tab = null) => header == "譜面" && ShortChartType(tab) ? "譜面:短縮" : header;

        /// <summary>The default width of a column: the short 譜面 column is narrow</summary>
        public static int DefaultWidth(string header, int width, string tab = null) => header == "譜面" && ShortChartType(tab) ? 50 : width;

        /// <summary>Adds a list column, its width kept by WidthKey (UiLayout)</summary>
        public static ColumnHeader AddColumn(ListView list, string header, int width, HorizontalAlignment align, string tab = null)
        {
            var key = WidthKey(header, tab);
            return list.Columns.Add(key, header, UiLayout.Width(list, key, DefaultWidth(header, width, tab)), align, -1);
        }

        public static DisplayOption ShortChartTypeOption(string tab) => new(
            "譜面の種類を1文字で表示（LEGGENDARIA → L など）",
            "・「譜面」の列を B / N / H / A / L の1文字にします\n・文字の色はそのままです\n・このタブだけの設定です",
            ShortChartType(tab), on => (settings.ShortChartTypes ??= new())[tab] = on);
        #endregion


        /// <summary>Whether the FAILED / EXHARD / FULLCOMBO marks flash (曲スコア一覧・ライバル比較・AC比較)</summary>
        public static bool LampAnimation => settings?.FolderLampAnimation ?? true;

        public static DisplayOption LampAnimationOption => new(
            "ランプを光らせる",
            "・FAILED・EXHARD・FULLCOMBO のランプを光らせます\n・フォルダと一覧のマークが対象です\n・曲スコア一覧・ライバル比較・AC比較で同じ設定です",
            LampAnimation, on => settings.FolderLampAnimation = on);
        #region クリアマーク shortened (FULLCOMBO CLEAR → FULLCOMBO → FC)
        /// <summary>0: as it is (FULLCOMBO CLEAR), 1: without CLEAR (FULLCOMBO), 2: two or three letters (FC)</summary>
        public static int ClearMarkStyle => Math.Clamp(settings?.ClearMarkStyle ?? 0, 0, 2);

        static readonly Dictionary<string, string> Short1 = new()
        {
            ["ASSIST CLEAR"] = "ASSIST", ["EASY CLEAR"] = "EASY", ["HARD CLEAR"] = "HARD", ["EXHARD CLEAR"] = "EXHARD",
            ["FULLCOMBO CLEAR"] = "FULLCOMBO", ["PERFECT CLEAR"] = "PERFECT", [ScoreDatabase.DanClearName] = "段位G",
        };
        static readonly Dictionary<string, string> Short2 = new()
        {
            ["NO PLAY"] = "NP", ["LOCKED"] = "未解禁", ["NOT DISPLAYED"] = "非表示", ["FAILED"] = "F", ["ASSIST CLEAR"] = "AC", ["EASY CLEAR"] = "EC",
            ["CLEAR"] = "CL", ["HARD CLEAR"] = "HC", ["EXHARD CLEAR"] = "EXH", ["FULLCOMBO CLEAR"] = "FC", ["PERFECT CLEAR"] = "PFC",
            [ScoreDatabase.DanClearName] = "段位G",
        };
        /* Back from any short form to the clear mark (the colors are by the clear mark) */
        static readonly Dictionary<string, string> FullOf = Short1.Concat(Short2).GroupBy(p => p.Value).ToDictionary(g => g.Key, g => g.First().Key);

        /// <summary>A clear mark as the lists show it (the clear mark columns; sorting stays by the clear mark)</summary>
        public static string ClearMarkText(string mark) => mark == null ? null
            : ClearMarkStyle switch { 1 => Short1.GetValueOrDefault(mark, mark), 2 => Short2.GetValueOrDefault(mark, mark), _ => mark };

        /// <summary>The clear mark of a list's text, shortened or not</summary>
        public static string FullClearMark(string text) => text != null && FullOf.TryGetValue(text, out var full) ? full : text;

        public static readonly string[] ClearMarkStyles = { "フル（FULLCOMBO CLEAR）", "短縮1（FULLCOMBO）", "短縮2（FC）" };

        public static DisplayOption ClearMarkOption => new(
            "クリアマークの表記",
            "・クリアマーク・クリアランプの列の書き方です\n・文字の色はそのままです\n・どのタブも同じ設定です",
            false, null)
        {
            Choices = ClearMarkStyles, Choice = ClearMarkStyle, SetChoice = i => settings.ClearMarkStyle = i,
        };
        #endregion


        /// <summary>
        /// Dragging a column header moves the column as the 表示設定 window would: the native move is undone, the new place is saved
        /// in the column set (next to its new neighbor; hidden columns keep their places) and the views make their columns again, so the
        /// copies, the Excel sheets and the window keep the order shown. The first fixedLeading columns (the mark column) stay where they are
        /// </summary>
        /// <param name="set">The set of the columns shown now</param>
        /// <param name="idAt">The set's id of the column at an index of the list, null for a column not in the set</param>
        public static void AttachHeaderDrag(ListView list, Func<IColumnSet> set, Func<int, string> idAt)
        {
            list.AllowColumnReorder = true;
            list.ColumnReordered += (_, e) =>
            {
                e.Cancel = true;
                int from = e.OldDisplayIndex, to = e.NewDisplayIndex;
                if (from == to || settings == null) { return; }
                /* The columns are made in display order: an index of the list is its display index */
                var ids = Enumerable.Range(0, list.Columns.Count).Select(idAt).ToList();
                if (ids[from] is not string moved || ids[to] == null) { return; }
                ids.RemoveAt(from);
                ids.Insert(to, moved);
                var shown = ids.Where(x => x != null).ToList();
                int at = shown.IndexOf(moved);
                var target = set();
                if (target == null) { return; }
                var choices = target.Choices();
                var item = choices.FirstOrDefault(c => c.Id == moved);
                if (item == null) { return; }
                choices.Remove(item);
                /* After the column now before it, else before the column now after it */
                int place = at > 0 ? choices.FindIndex(c => c.Id == shown[at - 1]) + 1
                    : at + 1 < shown.Count ? choices.FindIndex(c => c.Id == shown[at + 1]) : choices.Count;
                choices.Insert(Math.Clamp(place, 0, choices.Count), item);
                Save(target.Key, choices);
                /* Not while the list is handling the drag */
                list.BeginInvoke(Apply);
            };
        }
        /// <summary>The 表示設定... button of a tab's top row</summary>
        public static Button Button(Action open, Padding margin)
        {
            var b = new Button { Text = "表示設定...", AutoSize = true, Margin = margin };
            new ToolTip().SetToolTip(b, "・一覧に出す列と並びを選びます\n・ほかの表示のしかたもここで選びます");
            b.Click += (_, _) => open();
            return b;
        }

        /// <summary>表示設定... at the end of a list's right-click menu</summary>
        public static void AddMenu(ListView list, Action open)
        {
            if (list.ContextMenuStrip == null) { return; }
            list.ContextMenuStrip.Items.Add(new ToolStripSeparator());
            list.ContextMenuStrip.Items.Add(new ToolStripMenuItem("表示設定（列の表示・並び）...", null, (_, _) => open()));
        }

        /// <summary>Opens the window; true when OK was pressed (the choices are saved and Changed raised)</summary>
        public static bool Open(IWin32Window owner, string title, IReadOnlyList<IColumnSet> sets, int selected, params DisplayOption[] options)
        {
            using var dialog = new DisplaySettingsDialog(title, sets, selected, options);
            if (dialog.ShowDialog(owner) != DialogResult.OK) { return false; }
            Apply();
            return true;
        }
    }

    /// <summary>A display option in the 表示設定 window, a check (or with Choices a drop-down): applied on OK when changed</summary>
    public sealed record DisplayOption(string Text, string Tip, bool Value, Action<bool> Set)
    {
        public string[] Choices { get; init; }
        public int Choice { get; init; }
        public Action<int> SetChoice { get; init; }
    }
}
