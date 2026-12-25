using Microsoft.Data.Sqlite;
using System.Reflection;
using System.Text.Json;

namespace BeatLedger.Plugins
{
    /// <summary>
    /// A plugin: a class with a public parameterless constructor in plugins\*.dll next to the exe, loaded at start (window and command line).
    /// Build it against this exe's assembly (net9.0-windows); the client's assemblies (Microsoft.Data.Sqlite, ...) are the running exe's.
    /// </summary>
    public interface IClientPlugin
    {
        string Name { get; }
        void Initialize(IClientHost host);
    }

    /// <summary>A column a plugin adds at the right end of the score lists (曲スコア一覧, not the rival / arcade comparisons)</summary>
    public sealed class ScoreColumn
    {
        public string Header { get; init; }
        public int Width { get; init; } = 60;
        public HorizontalAlignment Align { get; init; } = HorizontalAlignment.Left;
        public Func<ChartRow, string> Text { get; init; }
        /// <summary>Sort key, the text when null</summary>
        public Func<ChartRow, IComparable> SortKey { get; init; }
        /// <summary>Also in the DOUBLE BATTLE category lists</summary>
        public bool DoubleBattle { get; init; }
        /// <summary>ApiVersion 2: right after the Lv column instead of the right end (values about the chart, e.g. a difficulty table)</summary>
        public bool NextToLevel { get; init; }
        /// <summary>ApiVersion 2: shown only when true for the charts listed (null: always), e.g. a table of ☆12 only in the folders of
        /// ☆12 charts: DifficultyTables.ShownForRatedLevels</summary>
        public Func<IReadOnlyList<ChartRow>, bool> ShownFor { get; init; }
        /// <summary>When a ShownFor column is shown, in the 表示設定 window as 「（…）」, e.g. "☆12 の譜面だけを出しているときのみ"; null: a general note</summary>
        public string ShownNote { get; init; }
        /// <summary>Off until the user shows it in the 表示設定 window (a column few people need)</summary>
        public bool HiddenByDefault { get; init; }
    }

    /// <summary>A folder a plugin adds to the folder tree: Condition is an SQL expression on v_chart (and the views with its columns)</summary>
    public sealed class PluginFolder
    {
        public string Name { get; init; }
        public string Condition { get; init; }
    }

    /// <summary>
    /// A group of folders a plugin adds after the client's own groups (曲スコア一覧・統計・ライバル比較・AC比較 trees; not the HTML export).
    /// Key must stay the same between runs: the tree remembers opened groups and the selected folder by it
    /// </summary>
    public sealed class PluginFolderGroup
    {
        public string Key { get; init; }
        public string Name { get; init; }
        /// <summary>"SP" or "DP": only that side's trees (not the DOUBLE BATTLE categories); null for every tree</summary>
        public string PlaySide { get; init; }
        public IReadOnlyList<PluginFolder> Folders { get; init; }
        /// <summary>A group of another site's difficulty table: under the tree's 外部難易度表 heading (after the other groups)</summary>
        public bool DifficultyTable { get; init; }
    }

    /// <summary>
    /// A difficulty table of another site, listed by the 難易度表... button (the client's own ones first): its state and its import
    /// </summary>
    public sealed class DifficultyTable
    {
        /// <summary>
        /// Short id, e.g. "sp12": the HTML export's choice (client.json HtmlExcludedTables) and its data. The table's folder groups are
        /// those whose PluginFolderGroup.Key starts with Key + "."
        /// </summary>
        public string Key { get; init; }
        /// <summary>The table's score list columns (also given to AddScoreColumn): the HTML export writes their values</summary>
        public IReadOnlyList<ScoreColumn> Columns { get; init; } = Array.Empty<ScoreColumn>();
        /// <summary>The 難易度表 column, e.g. "☆12参考表" (how it is read too, when not from the site: "ereter / DP難易度表（手動貼り付け）")</summary>
        public string Title { get; init; }
        /// <summary>The 対象 column: the play style and levels it rates, e.g. "SP☆12"</summary>
        public string PlaySide { get; init; }
        /// <summary>The URL column: the page the table is on (サイトを開く opens it)</summary>
        public string Url { get; init; }
        /// <summary>The 内容 column: what the table gives, one line</summary>
        public string Description { get; init; }
        /// <summary>Charts imported and the time (UTC, ISO 8601) of the import; (0, null) when not imported</summary>
        public Func<SqliteConnection, (int rows, string importedAt)> Current { get; init; }
        /// <summary>Asks for the data (site, file, paste), imports it and reloads the views</summary>
        public Func<IWin32Window, Task> Import { get; init; }
        /// <summary>Deletes what was imported (the client asks first and reloads the views after); null: no 削除</summary>
        public Action<SqliteConnection> Delete { get; init; }
    }

    /// <summary>A column a plugin adds at the right end of the play history (プレー履歴 tab, a chart's history; also in its Excel sheet)</summary>
    public sealed class PlayColumn
    {
        public string Header { get; init; }
        public int Width { get; init; } = 60;
        public HorizontalAlignment Align { get; init; } = HorizontalAlignment.Left;
        public Func<PlayRow, string> Text { get; init; }
        /// <summary>Sort key, the text when null</summary>
        public Func<PlayRow, IComparable> SortKey { get; init; }
    }

    /// <summary>An item a plugin adds at the end of a list's right-click menu, for the selected row (the first one when several are)</summary>
    public sealed class RowMenuItem<T> where T : class
    {
        public string Text { get; init; }
        public Action<T, IWin32Window> OnClick { get; init; }
        /// <summary>Whether the item can be used for the row; null: whenever a row is selected</summary>
        public Func<T, bool> Enabled { get; init; }
    }

    /// <summary>An HTML export that was written (window and command line)</summary>
    public sealed class HtmlExportContext
    {
        /// <summary>The site's folder (index.html, assets, data, images): a plugin may add its own files, in a folder of its own</summary>
        public string Directory { get; init; }
        public string InfinitasId { get; init; }
        /// <summary>The client's database: the export holds it, so read it here (WithDatabaseAsync would wait for the export to end)</summary>
        public SqliteConnection Connection { get; init; }
        /// <summary>The export's progress / log (status bar, or the console and export-pb.log)</summary>
        public Action<string> Log { get; init; }
    }

    /// <summary>A command of the command line: BeatLedger.exe &lt;Name&gt; [arguments]</summary>
    public sealed class PluginCommand
    {
        /// <summary>The first argument, e.g. "--my-export" (compared ignoring case; the client's own names are never passed to a plugin)</summary>
        public string Name { get; init; }
        /// <summary>Lines added to the --help text</summary>
        public string Usage { get; init; }
        /// <summary>Runs with the arguments after the name; returns the exit code. The database is open (WithDatabaseAsync), no core is connected</summary>
        public Func<string[], Task<int>> Run { get; init; }
    }

    /// <summary>One sync with the core (after the client's own data was fetched)</summary>
    public sealed class SyncContext
    {
        public StatusDto Status { get; init; }
        /// <summary>A core instance not synced before (restarted, or 全データ再取得): fetch everything</summary>
        public bool NewInstance { get; init; }
        /// <summary>New plays were fetched in this sync</summary>
        public bool PlaysAdded { get; init; }
        /// <summary>The plays fetched in this sync (newer than the newest stored; empty when none were fetched)</summary>
        public IReadOnlyList<PlayDto> NewPlays { get; init; } = Array.Empty<PlayDto>();
        /// <summary>The core's status.pluginRevisions[name], 0 when the core has none</summary>
        public int Revision(string name) => Status?.PluginRevisions != null && Status.PluginRevisions.TryGetValue(name, out var r) ? r : 0;
    }

    /// <summary>What the client gives a plugin</summary>
    public interface IClientHost
    {
        /// <summary><see cref="PluginHost.ApiVersion"/></summary>
        int ApiVersion { get; }
        /// <summary>The client's data folder (client.json, the database); keep plugin files in a subfolder</summary>
        string DataDirectory { get; }
        JsonSerializerOptions JsonOptions { get; }

        /// <summary>Connected to a core (a window session: Connect pressed; the command line: during its sync)</summary>
        bool Connected { get; }
        /// <summary>GET from the core ("api/..."), the body as text; HttpRequestException for an error status (404: the core has no such endpoint)</summary>
        Task<string> GetStringAsync(string path, CancellationToken ct = default);
        Task<byte[]> GetBytesAsync(string path, CancellationToken ct = default);

        /// <summary>Work on the client's SQLite database on the thread pool, one at a time with the client's syncs and exports</summary>
        Task<T> WithDatabaseAsync<T>(Func<SqliteConnection, T> work);

        /// <summary>Called after every sync with the core; return true when the plugin changed data the views show (they are reloaded)</summary>
        void OnSync(Func<SyncContext, Task<bool>> handler);
        /// <summary>Called on the UI thread before the views are reloaded: read what the plugin's columns show</summary>
        void OnReload(Action<SqliteConnection> handler);
        void AddScoreColumn(ScoreColumn column);
        /// <summary>Text added to the score lists' summary line, given the charts listed</summary>
        void AddScoreSummary(Func<IReadOnlyList<ChartRow>, string> summary);
        /// <summary>A table on the マスター tab, built from the database each time the tab is shown</summary>
        void AddMaster(Func<SqliteConnection, MasterDto> table);
        /// <summary>An item of the ツール menu (it was a button on the connection bar)</summary>
        void AddButton(string text, string toolTip, Func<IWin32Window, Task> onClick);
        void SetStatus(string text);

        /* ApiVersion 2 */
        /// <summary>Folder groups added to the trees, built from the database each time a tree is built (return none to show nothing)</summary>
        void AddFolderGroups(Func<SqliteConnection, IEnumerable<PluginFolderGroup>> groups);
        /// <summary>Reload the views (after the plugin changed data outside a sync, e.g. from its button); on the UI thread</summary>
        void ReloadViews();
        /// <summary>A table listed by the 難易度表... button (its folders: AddFolderGroups)</summary>
        void AddDifficultyTable(DifficultyTable table);

        /* Life cycle */
        /// <summary>Once the database is open (window, command line), before anything else uses it: create or upgrade the plugin's tables</summary>
        void OnDatabaseOpened(Action<SqliteConnection> handler);
        /// <summary>When the window closes or a command line run ends (the database is still open)</summary>
        void OnClosing(Action handler);
        /// <summary>The API接続 / 切断 button (true: connecting to the core starts; false: disconnected)</summary>
        void OnConnectionChanged(Action<bool> handler);
        /// <summary>INFINITAS ID of the player the core reads now (null when not known yet)</summary>
        string CurrentInfinitasId { get; }

        /* Window */
        /// <summary>A main tab before Reflux設定, made once when the window is built (fill it in OnReload or from its own events)</summary>
        void AddTab(string title, Func<Control> create);
        /// <summary>An item of the right-click menu of the score lists (曲スコア一覧, ライバル比較)</summary>
        void AddChartMenuItem(RowMenuItem<ChartRow> item);
        /// <summary>An item of the right-click menu of the play lists (プレー履歴, a chart's history, 自己ベスト更新)</summary>
        void AddPlayMenuItem(RowMenuItem<PlayRow> item);
        void AddPlayColumn(PlayColumn column);
        /// <summary>Opens the history of a chart (as the double click of a score list); on the UI thread</summary>
        void ShowChartPlays(IWin32Window owner, string songId, string difficulty);

        /* Export and command line */
        /// <summary>After every HTML export, when its files are written</summary>
        void OnHtmlExport(Func<HtmlExportContext, Task> handler);
        void AddCommand(PluginCommand command);

        /// <summary>A line of the client's log (logs\BeatLedger_yyyyMM.log in the data folder) with the plugin's name: what it fetched from where, its errors</summary>
        void Log(string message);
    }

    /// <summary>Loads the plugins and passes the client's events to them</summary>
    public static class PluginHost
    {
        /// <summary>Raised when members are added to IClientHost</summary>
        public const int ApiVersion = 2;

        static readonly List<IClientPlugin> loaded = new();
        static readonly List<Func<SyncContext, Task<bool>>> syncHandlers = new();
        static readonly List<Action<SqliteConnection>> reloadHandlers = new();
        static readonly List<Func<IReadOnlyList<ChartRow>, string>> summaries = new();
        static readonly List<Func<SqliteConnection, MasterDto>> masters = new();
        static readonly List<Func<SqliteConnection, IEnumerable<PluginFolderGroup>>> folderGroups = new();
        internal static readonly List<ScoreColumn> ScoreColumns = new();
        internal static readonly List<(string text, string toolTip, Func<IWin32Window, Task> onClick)> Buttons = new();
        internal static readonly List<string> Messages = new();
        internal static readonly List<DifficultyTable> DifficultyTables = new();
        static readonly List<Action<SqliteConnection>> openedHandlers = new();
        static readonly List<Action> closingHandlers = new();
        static readonly List<Action<bool>> connectionHandlers = new();
        static readonly List<Func<HtmlExportContext, Task>> exportHandlers = new();
        internal static readonly List<(string title, Func<Control> create)> Tabs = new();
        internal static readonly List<RowMenuItem<ChartRow>> ChartMenuItems = new();
        internal static readonly List<RowMenuItem<PlayRow>> PlayMenuItems = new();
        internal static readonly List<PlayColumn> PlayColumns = new();
        internal static readonly List<PluginCommand> Commands = new();

        /* Set by the window or the command line */
        internal static Func<ApiClient> Client = () => null;
        internal static Func<Func<Task<object>>, Task<object>> DatabaseLock = work => work();
        internal static ScoreDatabase Database;
        internal static Action<string> Status = _ => { };
        internal static Action ReloadViews = () => { };

        public static IReadOnlyList<string> Names => loaded.Select(p => p.Name).ToList();

        /// <summary>Loads plugins\*.dll next to the exe; a plugin that fails is skipped (its message is in Messages)</summary>
        internal static void Load()
        {
            /* The client's own difficulty tables use the same host: their folders and button come before the plugins' */
            BeatLedger.DifficultyTables.Initialize(new Host("BeatLedger"));
            var dir = Path.Combine(AppContext.BaseDirectory, "plugins");
            if (!Directory.Exists(dir)) { return; }
            foreach (var file in Directory.GetFiles(dir, "*.dll").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var asm = Assembly.LoadFrom(file);
                    foreach (var t in asm.GetTypes().Where(t => typeof(IClientPlugin).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null))
                    {
                        var p = (IClientPlugin)Activator.CreateInstance(t);
                        p.Initialize(new Host(p.Name ?? t.Name));
                        loaded.Add(p);
                    }
                }
                catch (Exception e)
                {
                    var detail = e is ReflectionTypeLoadException r ? string.Join("; ", r.LoaderExceptions.Select(x => x?.Message).Distinct()) : e.Message;
                    Messages.Add($"プラグイン {Path.GetFileName(file)} を読み込めませんでした: {detail}");
                    AppLog.Write("plugins", $"{Path.GetFileName(file)} を読み込めませんでした: {e}");
                }
            }
        }

        /// <summary>Runs the plugins' sync handlers; true when one changed data. A handler's error is reported, not thrown</summary>
        internal static async Task<bool> SyncAsync(SyncContext context)
        {
            bool changed = false;
            foreach (var h in syncHandlers.ToList())
            {
                try { changed |= await h(context); }
                catch (HttpRequestException) { /* Core without the plugin's endpoint */ }
                catch (Exception e) { Fail("同期", e); }
            }
            return changed;
        }

        internal static void Reload(ScoreDatabase db)
        {
            foreach (var h in reloadHandlers.ToList())
            {
                try { h(db.Connection); }
                catch (Exception e) { Fail("表示の更新", e); }
            }
        }

        internal static string Summary(IReadOnlyList<ChartRow> rows) => string.Concat(summaries.Select(s =>
        {
            try { return s(rows) ?? ""; }
            catch (Exception) { return ""; }
        }));

        internal static IEnumerable<MasterDto> Masters(ScoreDatabase db)
        {
            foreach (var m in masters.ToList())
            {
                MasterDto table;
                try { table = m(db.Connection); }
                catch (Exception e) { Fail("マスターの表", e); continue; }
                if (table != null) { yield return table; }
            }
        }

        /// <summary>
        /// The plugins' folder groups for a tree of the side (SP / DP / a DOUBLE BATTLE category), with ids from their keys
        /// (groups 1,000,000 and up, folders 1,000,000,000 and up: apart from the client's)
        /// </summary>
        internal static List<FolderGroupInfo> FolderGroups(SqliteConnection c, string playSide)
        {
            var list = new List<FolderGroupInfo>();
            foreach (var source in folderGroups.ToList())
            {
                List<PluginFolderGroup> groups;
                try { groups = source(c)?.ToList() ?? new(); }
                catch (Exception e) { Fail("フォルダ", e); continue; }
                foreach (var g in groups.Where(g => g?.Key != null && (g.PlaySide == null || g.PlaySide == playSide)))
                {
                    var info = new FolderGroupInfo { GroupId = 1_000_000 + (int)(Hash(g.Key) % 1_000_000), Name = g.Name ?? g.Key, DifficultyTable = g.DifficultyTable, Key = g.Key };
                    foreach (var f in g.Folders ?? Array.Empty<PluginFolder>())
                    {
                        if (f?.Condition == null) { continue; }
                        info.Folders.Add(new FolderInfo { FolderId = 1_000_000_000 + (int)(Hash(g.Key + "\n" + f.Name) % 1_000_000_000), Name = f.Name, Condition = f.Condition });
                    }
                    list.Add(info);
                }
            }
            /* The difficulty tables last: under the 外部難易度表 heading (TreeSections) */
            return list.OrderBy(g => g.DifficultyTable).ToList();
        }

        /// <summary>A plugin's handler failed: the status bar and the log</summary>
        internal static void Fail(string what, Exception e)
        {
            Status($"プラグインの処理（{what}）に失敗: {e.Message}");
            AppLog.Write("plugins", $"{what}: {e}");
        }

        static void Each<T>(List<T> handlers, string what, Action<T> run)
        {
            foreach (var h in handlers.ToList())
            {
                try { run(h); }
                catch (Exception e) { Fail(what, e); }
            }
        }

        internal static void DatabaseOpened(SqliteConnection c) => Each(openedHandlers, "データベースの準備", h => h(c));
        internal static void Closing() => Each(closingHandlers, "終了", h => h());
        internal static void ConnectionChanged(bool connected) => Each(connectionHandlers, "接続", h => h(connected));

        /// <summary>For a command line run: the plugins' OnClosing when disposed (declare it after the database so it runs first)</summary>
        internal static IDisposable Session() => new SessionEnd();
        sealed class SessionEnd : IDisposable { public void Dispose() => Closing(); }

        internal static async Task HtmlExported(HtmlExportContext context)
        {
            foreach (var h in exportHandlers.ToList())
            {
                try { await h(context); }
                catch (Exception e) { Fail("HTML 書き出し", e); context.Log?.Invoke($"プラグインの処理に失敗: {e.Message}"); }
            }
        }

        /// <summary>Adds the plugins' items to a list's right-click menu (enabled for the selected row when the menu opens)</summary>
        internal static void AddRowMenu<T>(ContextMenuStrip menu, List<RowMenuItem<T>> items, Func<T> selected, Func<IWin32Window> owner) where T : class
        {
            if (menu == null || items.Count == 0) { return; }
            menu.Items.Add(new ToolStripSeparator());
            var made = new List<(RowMenuItem<T> item, ToolStripMenuItem mi)>();
            foreach (var item in items)
            {
                var mi = new ToolStripMenuItem(item.Text);
                mi.Click += (_, _) =>
                {
                    if (selected() is not T row) { return; }
                    try { item.OnClick(row, owner()); }
                    catch (Exception e) { Fail(item.Text, e); }
                };
                menu.Items.Add(mi);
                made.Add((item, mi));
            }
            menu.Opening += (_, _) =>
            {
                var row = selected();
                foreach (var (item, mi) in made)
                {
                    bool enabled;
                    try { enabled = row != null && (item.Enabled == null || item.Enabled(row)); }
                    catch (Exception) { enabled = false; }
                    mi.Enabled = enabled;
                }
            };
        }

        /// <summary>The plugins' commands for the --help text</summary>
        internal static string CommandUsage() => string.Concat(Commands.Where(c => !string.IsNullOrEmpty(c.Usage)).Select(c => "\n" + c.Usage.TrimEnd() + "\n"));

        /// <summary>FNV-1a: the same every run (string.GetHashCode is not)</summary>
        static uint Hash(string s)
        {
            uint h = 2166136261;
            foreach (var ch in s) { h = (h ^ ch) * 16777619; }
            return h;
        }

        sealed class Host : IClientHost
        {
            readonly string name;
            public Host(string name) => this.name = name;

            public int ApiVersion => PluginHost.ApiVersion;
            public string DataDirectory => AppPaths.DataDirectory;
            public JsonSerializerOptions JsonOptions => ApiClient.JsonOptions;
            public bool Connected => Client() != null;

            ApiClient Api => Client() ?? throw new InvalidOperationException("Reflux に接続していません");
            public Task<string> GetStringAsync(string path, CancellationToken ct = default) => Api.GetStringAsync(path, ct);
            public Task<byte[]> GetBytesAsync(string path, CancellationToken ct = default) => Api.GetBytesAsync(path, ct);

            public async Task<T> WithDatabaseAsync<T>(Func<SqliteConnection, T> work)
            {
                var db = Database ?? throw new InvalidOperationException("no database");
                return (T)await DatabaseLock(async () => await Task.Run(() => (object)work(db.Connection)));
            }

            public void OnSync(Func<SyncContext, Task<bool>> handler) => syncHandlers.Add(handler);
            public void OnReload(Action<SqliteConnection> handler) => reloadHandlers.Add(handler);
            public void AddScoreColumn(ScoreColumn column) => ScoreColumns.Add(column);
            public void AddScoreSummary(Func<IReadOnlyList<ChartRow>, string> summary) => summaries.Add(summary);
            public void AddMaster(Func<SqliteConnection, MasterDto> table) => masters.Add(table);
            public void AddButton(string text, string toolTip, Func<IWin32Window, Task> onClick) => Buttons.Add((text, toolTip, onClick));
            public void SetStatus(string text) => Status(text);
            public void AddFolderGroups(Func<SqliteConnection, IEnumerable<PluginFolderGroup>> groups) => folderGroups.Add(groups);
            public void ReloadViews() => PluginHost.ReloadViews();
            public void AddDifficultyTable(DifficultyTable table) => DifficultyTables.Add(table);
            public void OnDatabaseOpened(Action<SqliteConnection> handler) => openedHandlers.Add(handler);
            public void OnClosing(Action handler) => closingHandlers.Add(handler);
            public void OnConnectionChanged(Action<bool> handler) => connectionHandlers.Add(handler);
            public string CurrentInfinitasId => CurrentPlayer.InfinitasId;
            public void AddTab(string title, Func<Control> create) => Tabs.Add((title, create));
            public void AddChartMenuItem(RowMenuItem<ChartRow> item) => ChartMenuItems.Add(item);
            public void AddPlayMenuItem(RowMenuItem<PlayRow> item) => PlayMenuItems.Add(item);
            public void AddPlayColumn(PlayColumn column) => PlayColumns.Add(column);
            public void OnHtmlExport(Func<HtmlExportContext, Task> handler) => exportHandlers.Add(handler);
            public void AddCommand(PluginCommand command) => Commands.Add(command);
            public void Log(string message) => AppLog.Write(name, message);

            public void ShowChartPlays(IWin32Window owner, string songId, string difficulty)
            {
                var db = Database ?? throw new InvalidOperationException("no database");
                var title = BeatLedger.DifficultyTables.Rows(db.Connection, "SELECT title FROM song WHERE song_id = $id", ("$id", songId)).FirstOrDefault()?[0] as string ?? songId;
                using var dialog = new PlayHistoryDialog(db, songId, difficulty, title);
                dialog.ShowDialog(owner);
            }
        }
    }
}
