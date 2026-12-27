using System.Runtime.InteropServices;
using System.Text;

namespace BeatLedger
{
    /// <summary>
    /// Runs without the window (for the task scheduler):
    ///   BeatLedger.exe --export-html [出力先フォルダ] [--player C-xxxx-xxxx-xxxx] [--no-sync] [--refresh-images] [--sides sp,dp,db]
    ///                                [--plays | --no-plays] [--play-images | --no-play-images] [--image-width px] [--image-quality 1-100 | --image-original]
    ///                                [--analytics-file ファイル]
    ///   (--export-pb: the first name, the same)
    ///   BeatLedger.exe --export-csv [出力先フォルダ] [--no-sync] [--no-rivals]
    /// Fetches what the core has newer than the database (songs and charts, scores, clear rates, plays, the list of screenshots;
    /// client.json's connection), then writes the static site (HtmlExport). Without the core it exports what the local database has.
    /// The messages go to the console when started from one, and to export-pb.log in the data folder.
    /// Exit code: 0 done, 1 failed, 2 wrong arguments.
    /// </summary>
    public static class CommandLine
    {
        [DllImport("kernel32.dll")]
        static extern bool AttachConsole(int processId);

        const string Usage =
            "使い方: BeatLedger.exe --export-html [出力先フォルダ] [オプション]\n" +
            "  曲スコア一覧・自己ベスト更新・プレー履歴・統計・AC比較（1人分。ライバルは含めない）を静的な HTML として書き出します。\n" +
            "  --export-pb は以前の名前で、同じ動きです。\n" +
            "  出力先を省略すると、前回画面から書き出したフォルダ（client.json の PbHtmlExportDir）。\n" +
            "オプション:\n" +
            "  --player <INFINITAS ID>  書き出すプレイヤー（省略時は Reflux API Server の今のプレイヤー、無ければ最後にプレーしたプレイヤー）\n" +
            "  --no-sync                Reflux API Server に接続せず、手元の DB と画像だけで書き出す\n" +
            "  --refresh-images         書き出し済みの画像もすべて作り直す\n" +
            "  --sides <部門>           書き出す部門を sp・dp・db から選んでカンマでつなぐ（例 --sides sp,db。db = DOUBLE BATTLE）\n" +
            "                           外した部門はスコア・自己ベスト更新・プレー履歴・AC比較を書き出さない。省略時は全部門\n" +
            "                           （client.json は見ない。画面の「DOUBLE BATTLE を表示」に関係なく db を書き出す）\n" +
            "  --plays / --no-plays     プレー履歴タブを書き出す／書き出さない（省略時は client.json の HtmlExportPlays。\n" +
            "                           画面の「HTMLエクスポート...」で最後に選んだもの、初期値は書き出さない）\n" +
            "  --play-images / --no-play-images\n" +
            "                           プレー履歴タブに、自己ベスト更新でないプレーのリザルト画像も載せる／載せない\n" +
            "                           （省略時は client.json の HtmlExportPlayImages、初期値は載せる。自己ベスト更新の画像は常に載せる）\n" +
            "  --image-width <px>       リザルト画像の幅（縮めるだけ。0 は撮ったまま。省略時は client.json の HtmlImageWidth、初期値 1920）\n" +
            "  --image-quality <1-100>  リザルト画像の JPEG の品質（省略時は client.json の HtmlImageQuality、初期値 90）\n" +
            "  --image-original         リザルト画像を撮ったままの大きさ・形式で載せる（PNG は PNG のまま。容量は大きい）\n" +
            "                           大きさ・品質を変えても書き出し済みの画像はそのまま（--refresh-images で全部作り直す）\n" +
            "  --analytics-file <ファイル>\n" +
            "                           閲覧数の計測サービスのコード（サービスが示す HTML）を書いたファイル。index.html の <head> に入れる\n" +
            "                           （省略時は入れない。client.json は見ない）\n" +
            "\n" +
            "使い方: BeatLedger.exe --export-csv [出力先フォルダ] [オプション]\n" +
            "  自分（と、ゲームのライバル）のスコアを KONAMI の公式サイトの INFINITAS のスコア CSV に似せた形式（公式風CSV）で書き出します\n" +
            "  （C-xxxx-xxxx-xxxx_sp_score.csv / _dp_score.csv。日付の列は「---」）。同じ名前のファイルを上書きし、変化が無ければ書きません。\n" +
            "  出力先を省略すると、前回画面から書き出したフォルダ（client.json の CsvExportDir、未設定ならドキュメント\\BeatLedger\\csv）。\n" +
            "オプション:\n" +
            "  --no-sync                Reflux API Server に接続せず、手元の DB で書き出す\n" +
            "  --no-rivals              自分の分だけ書き出す（省略時は client.json の CsvExportRivals、初期値はライバルも書く）\n" +
            "終了コード: 0 = 成功、1 = 失敗、2 = 引数の誤り。ログはデータフォルダの export-pb.log にも残ります。";

        public static int Run(string[] args)
        {
            AttachConsole(-1);
            if (AppPaths.DataDirectory != null && AppPaths.PointerError != null)
            {
                /* Not the default folder instead: an export from an empty database would replace the site */
                Console.Error.WriteLine($"データフォルダ {AppPaths.PointerTarget} が使えません（{AppPaths.PointerError}）。"
                    + $"指定は {Path.Combine(AppPaths.HomeDirectory, AppPaths.PointerFileName)} にあります。");
                return 1;
            }
            var command = Plugins.PluginHost.Commands.FirstOrDefault(c => string.Equals(c.Name, args[0], StringComparison.OrdinalIgnoreCase)
                && !OwnNames.Contains(args[0].ToLowerInvariant()));
            if (command != null)
            {
                try
                {
                    using var db = OpenDatabase();
                    using var session = Plugins.PluginHost.Session();
                    return command.Run(args.Skip(1).ToArray()).GetAwaiter().GetResult();
                }
                catch (Exception e)
                {
                    Log($"失敗しました: {e}");
                    return 1;
                }
            }
            string dir = null, player = null, analyticsFile = null;
            List<string> sides = null;
            bool export = false, csv = false, noSync = false, refresh = false, noRivals = false;
            bool? plays = null, playImages = null;
            int? imageWidth = null, imageQuality = null;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i].ToLowerInvariant())
                {
                    case "--export-html" or "--export-pb": export = true; break;
                    case "--export-csv": csv = true; break;
                    case "--no-rivals": noRivals = true; break;
                    case "--no-sync": noSync = true; break;
                    case "--refresh-images": refresh = true; break;
                    case "--plays": plays = true; break;
                    case "--no-plays": plays = false; break;
                    case "--play-images": playImages = true; break;
                    case "--no-play-images": playImages = false; break;
                    case "--image-width" when i + 1 < args.Length && int.TryParse(args[i + 1], out var w) && w >= 0: imageWidth = w; i++; break;
                    case "--image-original": imageWidth = 0; imageQuality = 0; break;
                    case "--image-quality" when i + 1 < args.Length && int.TryParse(args[i + 1], out var q) && q is >= 1 and <= 100: imageQuality = q; i++; break;
                    case "--player" when i + 1 < args.Length: player = args[++i]; break;
                    case "--analytics-file" when i + 1 < args.Length: analyticsFile = args[++i]; break;
                    case "--sides" when i + 1 < args.Length:
                        sides = args[++i].Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.ToUpperInvariant()).ToList();
                        if (sides.Count == 0 || sides.Any(s => !HtmlExport.PartCodes.Contains(s)))
                        {
                            Console.Error.WriteLine($"--sides は sp・dp・db をカンマでつないで指定してください: {args[i]}\n\n{Usage}");
                            return 2;
                        }
                        break;
                    case "--help" or "-h" or "/?": Console.WriteLine(Usage + Plugins.PluginHost.CommandUsage()); return 0;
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
            if (export == csv)
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }
            string analytics = null;
            if (analyticsFile != null)
            {
                try { analytics = File.ReadAllText(analyticsFile, Encoding.UTF8); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    Console.Error.WriteLine($"--analytics-file のファイルを読めません: {analyticsFile}（{e.Message}）");
                    return 2;
                }
                if (HtmlExport.AnalyticsError(analytics) is string error)
                {
                    Console.Error.WriteLine($"--analytics-file のファイル {analyticsFile}: {error}");
                    return 2;
                }
            }
            try
            {
                return csv ? ExportCsv(dir, noSync, noRivals).GetAwaiter().GetResult()
                    : Export(dir, player, noSync, refresh, sides, plays, playImages, imageWidth, imageQuality, analytics).GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                Log($"失敗しました: {e}");
                return 1;
            }
        }

        static async Task<int> Export(string dir, string player, bool noSync, bool refresh, List<string> sides, bool? plays, bool? playImages, int? imageWidth, int? imageQuality, string analytics)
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
            if (AppPaths.TakenOverFrom != null) { Log($"旧 Score Manager のデータを {AppPaths.TakenOverFrom} から {AppPaths.DataDirectory} に引き継ぎました"); }
            if (AppPaths.TakeOverError != null) { Log($"旧 Score Manager のデータを引き継げませんでした: {AppPaths.TakeOverError}"); }
            using var db = OpenDatabase();
            using var session = Plugins.PluginHost.Session();
            using var api = noSync ? null : new ApiClient(settings.Host, settings.Port, settings.ApiKey);
            string corePlayer = null;
            if (api != null)
            {
                try
                {
                    corePlayer = await Sync(api, db, settings);
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
                {
                    Log($"Reflux API Server {api.BaseAddress} に接続できないため、手元の DB と画像で書き出します（{e.Message}）");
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
            /* For this run only (settings isn't saved after this) */
            settings.HtmlExportPlays = plays ?? settings.HtmlExportPlays;
            settings.HtmlExportPlayImages = playImages ?? settings.HtmlExportPlayImages;
            settings.HtmlImageWidth = imageWidth ?? settings.HtmlImageWidth;
            settings.HtmlImageQuality = imageQuality ?? settings.HtmlImageQuality;
            var r = await HtmlExport.RunAsync(db, id, settings, dir, sides, refresh, Log, analytics);
            Log(Describe(r, id));
            return 0;
        }

        static async Task<int> ExportCsv(string dir, bool noSync, bool noRivals)
        {
            var settings = ClientSettings.Load();
            dir = Path.GetFullPath(dir ?? settings.CsvExportDir ?? InfCsvExport.DefaultDir);
            using var db = OpenDatabase();
            using var session = Plugins.PluginHost.Session();
            using var api = noSync ? null : new ApiClient(settings.Host, settings.Port, settings.ApiKey);
            string corePlayer = null;
            if (api != null)
            {
                try
                {
                    corePlayer = await Sync(api, db, settings);
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
                {
                    Log($"Reflux API Server {api.BaseAddress} に接続できないため、手元の DB で書き出します（{e.Message}）");
                }
            }
            var self = corePlayer ?? db.ScorePlayer();
            if (self == null) { Log("自分のスコアのプレイヤーが分からないため、自分の分は書き出しません（一度 Reflux API Server から取得してください）"); }
            var results = InfCsvExport.Run(db, dir, self, settings.CsvExportRivals && !noRivals);
            Log(InfCsvExport.Describe(results, dir));
            return results.Count > 0 ? 0 : 1;
        }

        /// <summary>
        /// What the window's sync takes, once: the songs, scores, clear rates and rivals the core has read (none while INFINITAS was not read
        /// since the core started), the new plays and the list of screenshots. Returns the core's player
        /// </summary>
        static async Task<string> Sync(ApiClient api, ScoreDatabase db, ClientSettings settings)
        {
            var status = await api.GetStatusAsync();
            if (settings.RememberDjName(status.InfinitasId, status.DjName) | settings.RememberProfile(status))
            {
                try { settings.Save(); } catch { /* used for this export anyway */ }
            }
            var got = new List<string>();
            if (status.SongsRevision > 0)
            {
                var songs = await api.GetSongsAsync();
                db.SaveSongsAndCharts(songs, await api.GetChartsAsync(), status.GameVersion);
                db.SetSynced("songs", DateTime.UtcNow);
                got.Add($"曲 {songs.Count}");
            }
            if (status.ScoresRevision > 0)
            {
                var scores = await api.GetScoresAsync();
                db.SaveScores(scores, status.InfinitasId);
                db.SetSynced("scores", DateTime.UtcNow);
                got.Add($"スコア {scores.Count}");
            }
            if (status.ClearRatesRevision > 0)
            {
                db.SaveClearRates(await api.GetClearRatesAsync());
                db.SetSynced("clearRates", DateTime.UtcNow);
            }
            if (status.RivalsRevision > 0)
            {
                var rivals = await api.GetRivalsAsync();
                db.SaveRivals(rivals, await api.GetRivalScoresAsync());
                db.SetSynced("rivals", DateTime.UtcNow);
                got.Add($"ライバル {rivals.Count}");
            }
            if (status.FavoritesRevision > 0)
            {
                db.SaveFavorites(await api.GetFavoritesAsync());
                db.SetSynced("favorites", DateTime.UtcNow);
            }
            var plays = await api.GetPlaysAsync(db.LastPlayTime());
            var added = db.SavePlays(plays);
            db.SetSynced("plays", DateTime.UtcNow);
            Plugins.PluginHost.Client = () => api;
            await Plugins.PluginHost.SyncAsync(new Plugins.SyncContext { Status = status, NewInstance = true, PlaysAdded = added > 0, NewPlays = plays });
            Plugins.PluginHost.Client = () => null;
            got.Add($"新しいプレー {added}");
            try
            {
                ScreenshotStore.SetAvailable(await api.GetScreenshotsAsync());
                ScreenshotStore.Client = () => api;
            }
            catch (HttpRequestException) { /* Core without screenshot support */ }
            Log($"Reflux API Server {api.BaseAddress} から取得しました: {string.Join("・", got)}" +
                (status.ScoresRevision > 0 ? "" : "（Reflux API Server がまだゲームのスコアを読んでいないため、スコアは手元の DB のまま）"));
            return status.InfinitasId;
        }

        /// <summary>C-1234-5678-9012 or C123456789012 → C123456789012 (as stored)</summary>
        public static string NormalizeId(string id) => id.Replace("-", "").Trim().ToUpperInvariant();

        public static string Describe(HtmlExport.Result r, string id) =>
            $"{Names.FormatInfinitasId(id)} の HTML を書き出しました（譜面 {r.Charts}・自己ベスト更新 {r.Updates} 件" +
            (r.Plays is int n ? $"・プレー履歴 {n} 件" : "") + $"）: {r.IndexPath}\n" +
            $"  画像 {r.Images} 枚（新しく書いた {r.ImagesWritten}・消した {r.ImagesDeleted}" +
            (r.ImagesMissing > 0 ? $"・取得できなかった {r.ImagesMissing}" : "") + "）";

        /// <summary>The client's own commands: never given to a plugin</summary>
        static readonly HashSet<string> OwnNames = new() { "--export-html", "--export-pb", "--export-csv", "--help", "-h", "/?" };

        /// <summary>The database for a command line run, given to the plugins (their OnDatabaseOpened runs)</summary>
        static ScoreDatabase OpenDatabase()
        {
            var db = new ScoreDatabase(AppPaths.DatabasePath);
            Plugins.PluginHost.Database = db;
            Plugins.PluginHost.Status = Log;
            Plugins.PluginHost.DatabaseOpened(db.Connection);
            return db;
        }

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
