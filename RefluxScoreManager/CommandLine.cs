using System.Runtime.InteropServices;

namespace Reflux.ScoreManager
{
    /// <summary>
    /// Runs without the window (for the task scheduler):
    ///   RefluxScoreManager.exe --export-pb [出力先フォルダ] [--player C-xxxx-xxxx-xxxx] [--no-sync] [--refresh-images]
    /// Fetches the new plays and the list of screenshots from the core (client.json's connection), then writes the 自己ベスト更新
    /// HTML (PbHtmlExport). Without the core it exports what the local database has. The messages go to the console when started
    /// from one, and to export-pb.log in the data folder. Exit code: 0 done, 1 failed, 2 wrong arguments.
    /// </summary>
    public static class CommandLine
    {
        [DllImport("kernel32.dll")]
        static extern bool AttachConsole(int processId);

        const string Usage =
            "使い方: RefluxScoreManager.exe --export-pb [出力先フォルダ] [オプション]\n" +
            "  自己ベスト更新タブの内容（1人分）を静的な HTML として書き出します。\n" +
            "  出力先を省略すると、前回画面から書き出したフォルダ（client.json の PbHtmlExportDir）。\n" +
            "オプション:\n" +
            "  --player <INFINITAS ID>  書き出すプレイヤー（省略時はコアの今のプレイヤー、無ければ最後にプレーしたプレイヤー）\n" +
            "  --no-sync                コアに接続せず、手元の DB と画像だけで書き出す\n" +
            "  --refresh-images         書き出し済みの画像もすべて作り直す\n" +
            "終了コード: 0 = 成功、1 = 失敗、2 = 引数の誤り。ログはデータフォルダの export-pb.log にも残ります。";

        public static int Run(string[] args)
        {
            AttachConsole(-1);
            string dir = null, player = null;
            bool export = false, noSync = false, refresh = false;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i].ToLowerInvariant())
                {
                    case "--export-pb": export = true; break;
                    case "--no-sync": noSync = true; break;
                    case "--refresh-images": refresh = true; break;
                    case "--player" when i + 1 < args.Length: player = args[++i]; break;
                    case "--help" or "-h" or "/?": Console.WriteLine(Usage); return 0;
                    default:
                        if (args[i].StartsWith("-") || dir != null)
                        {
                            Console.Error.WriteLine($"引数が正しくありません: {args[i]}\n\n{Usage}");
                            return 2;
                        }
                        dir = args[i];
                        break;
                }
            }
            if (!export)
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }
            try
            {
                return ExportPb(dir, player, noSync, refresh).GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                Log($"失敗しました: {e}");
                return 1;
            }
        }

        static async Task<int> ExportPb(string dir, string player, bool noSync, bool refresh)
        {
            var settings = ClientSettings.Load();
            dir ??= settings.PbHtmlExportDir;
            if (string.IsNullOrWhiteSpace(dir))
            {
                Console.Error.WriteLine($"出力先フォルダを指定してください。\n\n{Usage}");
                return 2;
            }
            dir = Path.GetFullPath(dir);
            ScreenshotStore.Settings = settings;
            using var db = new ScoreDatabase(AppPaths.Data("reflux-client.db"));
            using var api = noSync ? null : new ApiClient(settings.Host, settings.Port, settings.ApiKey);
            string corePlayer = null;
            if (api != null)
            {
                try
                {
                    var status = await api.GetStatusAsync();
                    corePlayer = status.InfinitasId;
                    var added = db.SavePlays(await api.GetPlaysAsync(db.LastPlayTime()));
                    db.SetSynced("plays", DateTime.UtcNow);
                    ScreenshotStore.SetAvailable(await api.GetScreenshotsAsync());
                    ScreenshotStore.Client = () => api;
                    Log($"コア {api.BaseAddress} から新しいプレー {added} 件を取得しました");
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
                {
                    Log($"コア {api.BaseAddress} に接続できないため、手元の DB と画像で書き出します（{e.Message}）");
                }
            }

            var id = player != null ? NormalizeId(player)
                : corePlayer ?? db.GetPlays(null, null, null, null, null, null).FirstOrDefault()?.InfinitasId;
            if (string.IsNullOrEmpty(id))
            {
                Log("プレー履歴がありません");
                return 1;
            }
            if (!db.GetPlayers().Contains(id))
            {
                Log($"プレイヤー {Names.FormatInfinitasId(id)} のプレー履歴がありません（あるのは {string.Join(", ", db.GetPlayers().Select(Names.FormatInfinitasId))}）");
                return 1;
            }
            var r = await PbHtmlExport.RunAsync(db, id, settings, dir, refresh, Log);
            Log(Describe(r, id));
            return 0;
        }

        /// <summary>C-1234-5678-9012 or C123456789012 → C123456789012 (as stored)</summary>
        public static string NormalizeId(string id) => id.Replace("-", "").Trim().ToUpperInvariant();

        public static string Describe(PbHtmlExport.Result r, string id) =>
            $"{Names.FormatInfinitasId(id)} の自己ベスト更新 {r.Updates} 件を書き出しました: {r.IndexPath}\n" +
            $"  画像 {r.Images} 枚（新しく書いた {r.ImagesWritten}・消した {r.ImagesDeleted}" +
            (r.ImagesMissing > 0 ? $"・取得できなかった {r.ImagesMissing}" : "") + "）";

        static void Log(string message)
        {
            Console.WriteLine(message);
            try
            {
                File.AppendAllText(AppPaths.Data("export-pb.log"),
                    string.Join("", message.Split('\n').Select(l => $"{DateTime.Now:yyyy/MM/dd HH:mm:ss} {l}\r\n")));
            }
            catch { /* the console still has it */ }
        }
    }
}
