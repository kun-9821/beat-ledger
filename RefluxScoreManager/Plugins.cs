using Microsoft.Data.Sqlite;
using System.Reflection;
using System.Text.Json;

namespace Reflux.ScoreManager.Plugins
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
    }

    /// <summary>One sync with the core (after the client's own data was fetched)</summary>
    public sealed class SyncContext
    {
        public StatusDto Status { get; init; }
        /// <summary>A core instance not synced before (restarted, or 全データ再取得): fetch everything</summary>
        public bool NewInstance { get; init; }
        /// <summary>New plays were fetched in this sync</summary>
        public bool PlaysAdded { get; init; }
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
        /// <summary>A button on the connection bar</summary>
        void AddButton(string text, string toolTip, Func<IWin32Window, Task> onClick);
        void SetStatus(string text);
    }

    /// <summary>Loads the plugins and passes the client's events to them</summary>
    public static class PluginHost
    {
        /// <summary>Raised when members are added to IClientHost</summary>
        public const int ApiVersion = 1;

        static readonly List<IClientPlugin> loaded = new();
        static readonly List<Func<SyncContext, Task<bool>>> syncHandlers = new();
        static readonly List<Action<SqliteConnection>> reloadHandlers = new();
        static readonly List<Func<IReadOnlyList<ChartRow>, string>> summaries = new();
        static readonly List<Func<SqliteConnection, MasterDto>> masters = new();
        internal static readonly List<ScoreColumn> ScoreColumns = new();
        internal static readonly List<(string text, string toolTip, Func<IWin32Window, Task> onClick)> Buttons = new();
        internal static readonly List<string> Messages = new();

        /* Set by the window or the command line */
        internal static Func<ApiClient> Client = () => null;
        internal static Func<Func<Task<object>>, Task<object>> DatabaseLock = work => work();
        internal static ScoreDatabase Database;
        internal static Action<string> Status = _ => { };

        public static IReadOnlyList<string> Names => loaded.Select(p => p.Name).ToList();

        /// <summary>Loads plugins\*.dll next to the exe; a plugin that fails is skipped (its message is in Messages)</summary>
        internal static void Load()
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "plugins");
            if (!Directory.Exists(dir)) { return; }
            var host = new Host();
            foreach (var file in Directory.GetFiles(dir, "*.dll").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var asm = Assembly.LoadFrom(file);
                    foreach (var t in asm.GetTypes().Where(t => typeof(IClientPlugin).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null))
                    {
                        var p = (IClientPlugin)Activator.CreateInstance(t);
                        p.Initialize(host);
                        loaded.Add(p);
                    }
                }
                catch (Exception e)
                {
                    var detail = e is ReflectionTypeLoadException r ? string.Join("; ", r.LoaderExceptions.Select(x => x?.Message).Distinct()) : e.Message;
                    Messages.Add($"プラグイン {Path.GetFileName(file)} を読み込めませんでした: {detail}");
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
                catch (Exception e) { Status($"プラグインの同期に失敗: {e.Message}"); }
            }
            return changed;
        }

        internal static void Reload(ScoreDatabase db)
        {
            foreach (var h in reloadHandlers.ToList())
            {
                try { h(db.Connection); }
                catch (Exception e) { Status($"プラグインの表示の更新に失敗: {e.Message}"); }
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
                catch (Exception e) { Status($"プラグインの表を作れませんでした: {e.Message}"); continue; }
                if (table != null) { yield return table; }
            }
        }

        sealed class Host : IClientHost
        {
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
        }
    }
}
