using System.Text.Json;

namespace BeatLedger
{
    /// <summary>
    /// Connection settings, stored as client.json in AppPaths.DataDirectory (normally next to the executable)
    /// </summary>
    public class ClientSettings
    {
        public string Host { get; set; } = "localhost";
        public int Port { get; set; } = 8790;
        public string ApiKey { get; set; } = "";
        public int PollIntervalMs { get; set; } = 2000;
        /// <summary>
        /// Arcade score CSV: also match titles after mechanical normalization (full-width characters, wave dash ...).
        /// Off by default: titles are matched exactly by the INFINITAS title or music-alias.tsv only
        /// </summary>
        public bool AcNormalizeTitles { get; set; }
        /// <summary>Arcade version (series number) shown on the AC比較 tab, null for the newest imported</summary>
        public int? AcVersion { get; set; }
        /// <summary>自己ベスト更新: 段位Gクリア ranks above ASSIST CLEAR (an update from it), else between FAILED and ASSIST CLEAR</summary>
        public bool PbDanAboveAssist { get; set; } = true;
        /// <summary>
        /// 曲スコア一覧 and 狙い目: 段位Gクリア (survived to the end on a DAN gauge; the game keeps NO PLAY / FAILED) between FAILED and ASSIST CLEAR:
        /// its folder in クリアマーク別, the クリアマーク column, and 段位G狙い. One setting for both tabs
        /// </summary>
        public bool ShowDanClear { get; set; }
        /// <summary>自己ベスト更新: the fields a play didn't update show the best beside the play's value (in gray)</summary>
        public bool PbShowBest { get; set; } = true;
        /// <summary>
        /// DOUBLE BATTLE: the DB category tabs of 曲スコア一覧 / 統計, DB plays in プレー履歴 / 自己ベスト更新 and DB in the HTML export.
        /// Off by default (DB is a niche many don't play)
        /// </summary>
        public bool ShowDoubleBattle { get; set; }
        /// <summary>The マスター tab (the game's tables, for checking the data). Off by default: not needed for score keeping (表示 > マスタータブを表示)</summary>
        public bool ShowMastersTab { get; set; }
        /// <summary>The menu bar is shown (表示 > メニューバーを表示); hidden, Alt or ≡ shows it for one use</summary>
        public bool MenuBarVisible { get; set; } = true;
        /// <summary>曲スコア一覧: the folder tree shows each folder's DJ LEVEL (the lowest of its charts) beside the clear lamp</summary>
        public bool FolderDjLevelLamp { get; set; } = true;
        /// <summary>曲スコア一覧: the folder lamps of FAILED / EXHARD / FULL COMBO flash like in the game</summary>
        public bool FolderLampAnimation { get; set; } = true;
        /// <summary>曲スコア一覧: the breakdown bars (clear lamp / DJ LEVEL) above the list are open</summary>
        public bool ScoreBreakdownOpen { get; set; } = true;
        /// <summary>曲スコア一覧's 未解禁を含める: list (and count in the folders and the breakdown) LOCKED / NOT DISPLAYED charts too</summary>
        public bool ScoreBreakdownIncludeLocked { get; set; }
        /// <summary>曲スコア一覧: the clear lamp and DJ LEVEL bars side by side in one row</summary>
        public bool ScoreBreakdownOneRow { get; set; }
        /// <summary>ライバル比較: the breakdown bars (mine and the rival compared with) above the list are open</summary>
        public bool RivalBreakdownOpen { get; set; } = true;
        /// <summary>ライバル比較: the win / lose table (every rival's counts and bars) is open</summary>
        public bool RivalStandingsOpen { get; set; } = true;
        /// <summary>ライバル比較: the clear lamp and DJ LEVEL bars side by side (each with mine above the rival's)</summary>
        public bool RivalBreakdownOneRow { get; set; } = true;
        /// <summary>ライバル比較: the folder tree's bars are the EX score's wins / losses (false: the clear lamp's)</summary>
        public bool RivalTreeBarScore { get; set; } = true;
        /// <summary>ライバル比較's filter: the charts (all / both / theirs), the EX score and clear lamp outcomes (null, win, lose, draw), either of them (or)</summary>
        public string RivalFilterTarget { get; set; } = "both";
        public string RivalFilterScore { get; set; }
        public string RivalFilterClear { get; set; }
        public bool RivalFilterOr { get; set; }
        /// <summary>ライバル比較 in the DJP mode (the chart scope DJP対象譜面): the DJP outcome (null, win, lose, draw)</summary>
        public string RivalFilterDjp { get; set; }
        /// <summary>ライバル比較's tree bars: score / clear / djp (null: RivalTreeBarScore of older versions)</summary>
        public string RivalTreeBarAxis { get; set; }
        /// <summary>統計's bars: colored by DJ LEVEL (false: by clear lamp)</summary>
        public bool StatsBarsDjLevel { get; set; }
        /// <summary>統計's bars: lamp / dj / pair (both bars in each row) / split (the clear lamp table, then the DJ LEVEL one); null: by StatsBarsDjLevel</summary>
        public string StatsBarsColor { get; set; }
        /// <summary>統計's bars: the bars' lengths by the number of charts (false: every bar as long, by the shares)</summary>
        public bool StatsBarsByCount { get; set; }
        /// <summary>統計's bars: the rows from the last to the first (the total stays last)</summary>
        public bool StatsBarsReverse { get; set; }
        /// <summary>統計's bars: the clear lamp shares ("or better") shown right of the bars, by LampBars.Share.Name</summary>
        public string[] StatsBarsLampColumns { get; set; } = { "ASSIST CLEAR", "EASY CLEAR", "CLEAR", "HARD CLEAR", "EXHARD CLEAR" };
        /// <summary>統計's bars: the DJ LEVEL shares ("or better") shown right of the bars</summary>
        public string[] StatsBarsDjColumns { get; set; } = { "B", "A", "AA", "AAA", "MAX-" };
        /// <summary>B or better was added to the DJ LEVEL shares: a file with the former defaults (A .. MAX-) gets it once</summary>
        public bool StatsBarsDjHasB { get; set; }
        /// <summary>統計's bars: the widths of the name, count and share columns set by dragging (px at 96 dpi), 0 to fit the texts</summary>
        public int StatsBarsNameWidth { get; set; }
        public int StatsBarsCountWidth { get; set; }
        public int StatsBarsShareWidth { get; set; }
        /// <summary>Result screen screenshots: paint over the rivals' DJ NAMEs (display, clipboard and save)</summary>
        public bool MaskRivalNames { get; set; } = true;
        /// <summary>自己ベスト更新 HTML export: the last folder (the default of the command line --export-pb too)</summary>
        public string PbHtmlExportDir { get; set; }
        /// <summary>
        /// 自己ベスト更新 HTML export: paint over the rivals' DJ NAMEs on the images. Apart from MaskRivalNames (the viewer's check),
        /// as the export is for publishing
        /// </summary>
        public bool PbHtmlMaskRivalNames { get; set; } = true;
        /// <summary>自己ベスト更新 HTML export: the comments on the plays (PlayComments) are written too</summary>
        public bool PbHtmlComments { get; set; } = true;
        /// <summary>HTML export: the プレー履歴 tab (every play of the player). Off by default (the export window and --plays turn it on)</summary>
        public bool HtmlExportPlays { get; set; }
        /// <summary>HTML export with the プレー履歴 tab: the result screenshots of the plays that are no personal best update too</summary>
        public bool HtmlExportPlayImages { get; set; } = true;
        /// <summary>
        /// HTML export window: the parts exported (SP, DP, DB; HtmlExport.PartCodes), as last chosen there. Not read by the command line
        /// (--sides, every part when left out)
        /// </summary>
        public List<string> HtmlExportSides { get; set; } = new() { "SP", "DP", "DB" };
        /// <summary>
        /// HTML export window: put the analytics code (HtmlExport.AnalyticsPath, edited in the window) into index.html. Not read by the
        /// command line (--analytics-file, none when left out)
        /// </summary>
        public bool HtmlAnalytics { get; set; }
        /// <summary>HTML export: the width of the result screenshots in px (made narrower only; 0 = as taken). Applies to the images written from then on</summary>
        public int HtmlImageWidth { get; set; } = 1920;
        /// <summary>HTML export: the JPEG quality of the result screenshots (1..100; 0 = オリジナルのまま, the screenshot's file as it is). Applies to the images written from then on</summary>
        public int HtmlImageQuality { get; set; } = 90;
        /// <summary>Difficulty tables (DifficultyTable.Key) left out of the HTML export (the 難易度表... window's checks); the others go in</summary>
        public List<string> HtmlExcludedTables { get; set; } = new();
        /// <summary>狙い目 tab: how close a chart must be to a DJ LEVEL / clear lamp to be listed</summary>
        public TargetThresholds Targets { get; set; } = new();
        /// <summary>狙い目 tab: arcade version of the AC再現 lists, null for the newest imported</summary>
        public int? TargetAcVersion { get; set; }
        /// <summary>
        /// Score CSV export (the KONAMI site's INFINITAS format): the folder, written in place every time (a synced folder keeps the files'
        /// share links), null for ドキュメント\BeatLedger\csv. The default of the command line --export-csv too
        /// </summary>
        public string CsvExportDir { get; set; }
        /// <summary>Score CSV export: also the game's rivals (one file per rival and play side)</summary>
        public bool CsvExportRivals { get; set; } = true;
        /// <summary>DJ NAME by INFINITAS ID, as last read by the core (for the HTML export when the game isn't running)</summary>
        public Dictionary<string, string> DjNames { get; set; } = new();
        /// <summary>Prefecture and dan grades by INFINITAS ID, as last read by the core (the badge and the HTML export when the game isn't running)</summary>
        public Dictionary<string, PlayerProfile> Profiles { get; set; } = new();
        /// <summary>Main window bounds when last closed (the normal bounds when maximized), null for the default size at the center</summary>
        public WindowBounds Window { get; set; }
        /// <summary>Splitter positions of the tabs when last closed, by UiLayout key (SP / DP share one)</summary>
        public Dictionary<string, int> Splitters { get; set; } = new();
        /// <summary>Column widths of the tables changed with the mouse, by UiLayout key and column header (SP / DP share one)</summary>
        public Dictionary<string, Dictionary<string, int>> ColumnWidths { get; set; } = new();
        /// <summary>The columns shown and their order, by column set (ColumnLayout; chosen in the 表示設定 window)</summary>
        public Dictionary<string, ColumnLayoutSetting> ColumnLayouts { get; set; } = new();
        /// <summary>The 譜面 column as one letter in every tab: the setting before ShortChartTypes (read only as the default)</summary>
        public bool ShortChartType { get; set; }
        /// <summary>The 譜面 column as one letter, by tab (ColumnLayout.ScoresTab ...; absent: on but in 曲スコア一覧)</summary>
        public Dictionary<string, bool> ShortChartTypes { get; set; }
        /// <summary>The clear mark columns: 0 FULLCOMBO CLEAR, 1 FULLCOMBO, 2 FC (ColumnLayout.ClearMarkText)</summary>
        public int ClearMarkStyle { get; set; } = 1;
        /// <summary>Excel export: every column of the lists (false: the columns shown, as on screen)</summary>
        public bool ExcelAllColumns { get; set; }

        /// <summary>Remembers the core's player's DJ NAME. True when it changed (save the settings then)</summary>
        public bool RememberDjName(string infinitasId, string djName)
        {
            if (string.IsNullOrEmpty(infinitasId) || string.IsNullOrEmpty(djName) || DjNames.GetValueOrDefault(infinitasId) == djName) { return false; }
            DjNames[infinitasId] = djName;
            return true;
        }

        /// <summary>Remembers the core's player's prefecture and dan grades (values the core couldn't read keep what was known). True when it changed</summary>
        public bool RememberProfile(StatusDto status)
        {
            var id = status.InfinitasId;
            if (string.IsNullOrEmpty(id) || (status.PrefId == null && status.GradeSp == null && status.GradeDp == null)) { return false; }
            var old = Profiles.GetValueOrDefault(id);
            var p = new PlayerProfile { PrefId = status.PrefId ?? old?.PrefId, GradeSp = status.GradeSp ?? old?.GradeSp, GradeDp = status.GradeDp ?? old?.GradeDp };
            if (old != null && old.PrefId == p.PrefId && old.GradeSp == p.GradeSp && old.GradeDp == p.GradeDp) { return false; }
            Profiles[id] = p;
            return true;
        }

        static string FilePath => AppPaths.Data("client.json");
        static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

        public static ClientSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = JsonSerializer.Deserialize<ClientSettings>(File.ReadAllText(FilePath)) ?? new ClientSettings();
                    if (!s.StatsBarsDjHasB)
                    {
                        if (s.StatsBarsDjColumns != null && s.StatsBarsDjColumns.SequenceEqual(new[] { "A", "AA", "AAA", "MAX-" }))
                        {
                            s.StatsBarsDjColumns = new[] { "B", "A", "AA", "AAA", "MAX-" };
                        }
                        s.StatsBarsDjHasB = true;
                    }
                    return s;
                }
            }
            catch
            {
                /* Fall back to defaults on broken file */
            }
            return new ClientSettings();
        }

        public void Save()
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
    }

    /// <summary>Window position and size in virtual screen pixels (so the display is remembered too)</summary>
    public sealed class WindowBounds
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Maximized { get; set; }
    }

    /// <summary>
    /// 狙い目 thresholds. DJ LEVEL: EX score short of the level by at most this much.
    /// Clear lamps: miss count at most this much
    /// </summary>
    /// <summary>The 段位Gクリア check of 曲スコア一覧 and 狙い目 (ClientSettings.ShowDanClear): a change on one is applied to all</summary>
    public static class DanClearOption
    {
        public static event Action<bool> Changed;

        public static void Set(ClientSettings settings, bool on)
        {
            if (settings == null || settings.ShowDanClear == on) { return; }
            settings.ShowDanClear = on;
            try { settings.Save(); } catch { /* kept until the client is closed */ }
            Changed?.Invoke(on);
        }
    }

    public class TargetThresholds
    {
        public int Aaa { get; set; } = 30;
        public int Aa { get; set; } = 30;
        public int A { get; set; } = 30;
        /// <summary>フルコン狙い: listed when the fewest combo breaks of the player's plays OR the miss count is within its threshold</summary>
        public int FullComboCb { get; set; } = 4;
        public int FullComboMiss { get; set; } = 5;
        public int ExHard { get; set; } = 25;
        public int Hard { get; set; } = 65;
        public int Clear { get; set; } = 80;
        public int Easy { get; set; } = 100;
        public int Assist { get; set; } = 150;
        /// <summary>段位G狙い (with ShowDanClear): FAILED charts within this miss count</summary>
        public int Dan { get; set; } = 160;
        /// <summary>ExHard / Hard狙い（途中落ち）: plays that ended on the gauge after passing at least this % of the notes</summary>
        public int DeadReachPercent { get; set; } = 90;
    }
}
