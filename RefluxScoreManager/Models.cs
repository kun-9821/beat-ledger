namespace Reflux.ScoreManager
{
    /* DTOs matching the Reflux core API (Reflux/Api/*.cs). JSON is camelCase. */

    public class StatusDto
    {
        public int ApiVersion { get; set; }
        public string InstanceId { get; set; }
        public string RefluxVersion { get; set; }
        public string AttachState { get; set; }
        public DateTime AttachStateSince { get; set; }
        public string Message { get; set; }
        public int? ProcessId { get; set; }
        public string GameVersion { get; set; }
        public string OffsetsVersion { get; set; }
        public string InfinitasId { get; set; }
        public bool PlayStateDetection { get; set; }
        public string GameState { get; set; }
        public CurrentChartDto CurrentChart { get; set; }
        public int SongsRevision { get; set; }
        public int ScoresRevision { get; set; }
        public int ClearRatesRevision { get; set; }
        public int RivalsRevision { get; set; }
        public int SessionPlays { get; set; }
        /// <summary>rivals / clearRates / playCounts the core can't read (null from older cores)</summary>
        public List<string> DataWarnings { get; set; }
        public DateTime ServerTime { get; set; }
    }

    public class CurrentChartDto
    {
        public string SongId { get; set; }
        public string Title { get; set; }
        public string Difficulty { get; set; }
    }

    public class SongDto
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Title2 { get; set; }
        public string Artist { get; set; }
        public string Genre { get; set; }
        public int Folder { get; set; }
        public string UnlockType { get; set; }
        public string Label { get; set; }
        /// <summary>False: not in the game's unlock data, not shown on song select. Null from older cores</summary>
        public bool? Listed { get; set; }
    }

    public class ChartDto
    {
        public string SongId { get; set; }
        public string Difficulty { get; set; }
        public int Level { get; set; }
        public int Notes { get; set; }
        public string Bpm { get; set; }
    }

    /// <summary>Clear rate among every player (server statistics), percent with 2 decimals</summary>
    public class ClearRateDto
    {
        public string SongId { get; set; }
        public string Difficulty { get; set; }
        public double Rate { get; set; }
    }

    /// <summary>Core runtime settings (GET|PUT /api/settings)</summary>
    public class CoreSettingsValues
    {
        public int PollIntervalMs { get; set; }
        /// <summary>Null from cores without the setting (and then not sent back)</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public int? PlayPollIntervalMs { get; set; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public int? ResultPollIntervalMs { get; set; }
        public int UnlockCheckSeconds { get; set; }
        public string TrackerTsv { get; set; }
        public string ProcessPriority { get; set; }
        public string SessionFile { get; set; }
    }

    public class CoreSettingsResponse
    {
        public CoreSettingsValues Values { get; set; }
        public CoreSettingsValues Defaults { get; set; }
    }

    /// <summary>Rival registered in the game (SP and DP rivals are separate)</summary>
    public class RivalDto
    {
        public string Side { get; set; }
        public int Index { get; set; }
        public string InfinitasId { get; set; }
        public string DjName { get; set; }
        public int PrefId { get; set; }
        public int GradeSp { get; set; }
        public int GradeDp { get; set; }
        public int Charts { get; set; }
    }

    public class RivalScoreDto
    {
        public string Side { get; set; }
        public int Index { get; set; }
        public string SongId { get; set; }
        public string Difficulty { get; set; }
        public int ExScore { get; set; }
        public string Lamp { get; set; }
    }

    /// <summary>One recorded play (GET /api/plays). Values are strings as in /api/latest</summary>
    public class PlayDto
    {
        public string InfinitasId { get; set; }
        public string Source { get; set; }
        public string Timestamp { get; set; }
        public string Songid { get; set; }
        public string Title { get; set; }
        public string Diff { get; set; }
        public string Level { get; set; }
        public string Notecount { get; set; }
        public string Lamp { get; set; }
        public string Grade { get; set; }
        public string Exscore { get; set; }
        public string Misscount { get; set; }
        public string Pgreat { get; set; }
        public string Great { get; set; }
        public string Good { get; set; }
        public string Bad { get; set; }
        public string Poor { get; set; }
        public string Combobreak { get; set; }
        public string Fast { get; set; }
        public string Slow { get; set; }
        public string Gaugepercent { get; set; }
        public string Prematureend { get; set; }
        /// <summary>The game's best just before the play (core 2026-10-31 and later)</summary>
        public string PrevLamp { get; set; }
        public string PrevExScore { get; set; }
        public string PrevMissCount { get; set; }
        public string Playtype { get; set; }
        public string Style { get; set; }
        public string Style2 { get; set; }
        public string Gauge { get; set; }
        public string Assist { get; set; }
        public string Range { get; set; }
    }

    public class ScoreDto
    {
        public string SongId { get; set; }
        public string Difficulty { get; set; }
        public bool Unlocked { get; set; }
        public string Lamp { get; set; }
        public string Grade { get; set; }
        public int ExScore { get; set; }
        public int? MissCount { get; set; }
        public int? PGreat { get; set; }
        public int? Great { get; set; }
        public int? Bad { get; set; }
        public int? Poor { get; set; }
        public int? ClearCount { get; set; }
        public int? PlayCount { get; set; }
    }

    /// <summary>
    /// Display names and orders shared by the UI and the database view
    /// </summary>
    public static class Names
    {
        public static readonly string[] ClearMarks =
        {
            "NOT DISPLAYED", "LOCKED", "NO PLAY", "FAILED", "ASSIST CLEAR", "EASY CLEAR", "CLEAR",
            "HARD CLEAR", "EXHARD CLEAR", "FULLCOMBO CLEAR", "PERFECT CLEAR",
        };

        public static readonly string[] DjLevels =
        {
            "NOT DISPLAYED", "LOCKED", "NO PLAY", "F", "E", "D", "C", "B", "A", "AA", "AAA", "MAX",
        };

        /// <summary>Lamp code from the core API → clear mark display name</summary>
        public static readonly Dictionary<string, string> LampToClearMark = new()
        {
            ["NP"] = "NO PLAY",
            ["F"] = "FAILED",
            ["AC"] = "ASSIST CLEAR",
            ["EC"] = "EASY CLEAR",
            ["NC"] = "CLEAR",
            ["HC"] = "HARD CLEAR",
            ["EX"] = "EXHARD CLEAR",
            ["FC"] = "FULLCOMBO CLEAR",
            ["PFC"] = "PERFECT CLEAR",
        };

        public static readonly Dictionary<char, string> ChartTypes = new()
        {
            ['B'] = "BEGINNER",
            ['N'] = "NORMAL",
            ['H'] = "HYPER",
            ['A'] = "ANOTHER",
            ['L'] = "LEGGENDARIA",
        };

        public static readonly string[] ChartTypeOrder = { "BEGINNER", "NORMAL", "HYPER", "ANOTHER", "LEGGENDARIA" };

        /// <summary>
        /// Default series names by the game's version folder number. Stored in the series table on first run,
        /// edit the table to correct names. Checked against the real game (2026101400): 0 is 1st style, 1 is substream,
        /// 2 and later are the version numbers, 80 is INFINITAS original songs.
        /// </summary>
        public static readonly (int no, string name)[] DefaultSeries =
        {
            (0, "1st style"), (1, "substream"), (2, "2nd style"), (3, "3rd style"), (4, "4th style"), (5, "5th style"),
            (6, "6th style"), (7, "7th style"), (8, "8th style"), (9, "9th style"), (10, "10th style"),
            (11, "11 IIDX RED"), (12, "12 HAPPY SKY"), (13, "13 DistorteD"), (14, "14 GOLD"),
            (15, "15 DJ TROOPERS"), (16, "16 EMPRESS"), (17, "17 SIRIUS"), (18, "18 Resort Anthem"),
            (19, "19 Lincle"), (20, "20 tricoro"), (21, "21 SPADA"), (22, "22 PENDUAL"), (23, "23 copula"),
            (24, "24 SINOBUZ"), (25, "25 CANNON BALLERS"), (26, "26 Rootage"), (27, "27 HEROIC VERSE"),
            (28, "28 BISTROVER"), (29, "29 CastHour"), (30, "30 RESIDENT"), (31, "31 EPOLIS"),
            (32, "32 Pinky Crush"), (33, "33 Sparkle Shower"), (80, "INFINITAS"),
        };

        /// <summary>"C123456789012" → "C-1234-5678-9012" (as shown on the e-amusement site)</summary>
        public static string FormatInfinitasId(string id) =>
            id != null && id.Length == 13 && id[0] == 'C' ? $"C-{id.Substring(1, 4)}-{id.Substring(5, 4)}-{id.Substring(9, 4)}" : id ?? "";

        public static string AttachStateJa(string state) => state switch
        {
            "waitingForProcess" => "INFINITAS 待機中",
            "checkingVersion" => "バージョン確認中",
            "offsetMismatch" => "オフセット不一致（INFINITAS の更新の可能性。API で設定するか、ゲームPCのコンソールで Enter）",
            "layoutMismatch" => "曲データの形が合わない（INFINITAS の更新の可能性。API で構造体の配置を直す）",
            "offsetSearch" => "対話式オフセット探索中（ゲームPCのコンソールで操作が必要）",
            "loading" => "曲データ読込中",
            "ready" => "監視中",
            null => "-",
            _ => state,
        };

        /// <summary>"読めないデータ: ライバル、全国クリアレート" from status.dataWarnings, null when there are none</summary>
        public static string DataWarningsJa(IEnumerable<string> warnings)
        {
            var names = (warnings ?? Enumerable.Empty<string>()).Select(w => w switch
            {
                "rivals" => "ライバル",
                "clearRates" => "全国クリアレート",
                "playCounts" => "クリア・プレー回数",
                _ => w,
            }).ToList();
            return names.Count == 0 ? null : "読めないデータ: " + string.Join("、", names) + "（INFINITAS の更新の可能性）";
        }

        public static string GameStateJa(string state) => state switch
        {
            "starting" => "起動中（データ受信中）",
            "songSelect" => "メニュー画面",
            "playing" => "プレー中",
            "resultScreen" => "リザルト",
            null => "-",
            _ => state,
        };
    }
}
