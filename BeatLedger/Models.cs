namespace BeatLedger
{
    /* DTOs matching the Reflux core API (Reflux/Api/*.cs). JSON is camelCase. */

    public class StatusDto
    {
        public int ApiVersion { get; set; }
        public string InstanceId { get; set; }
        public string RefluxVersion { get; set; }
        /// <summary>The core's custom version number (the N of 1.16.6-custom.N), null from cores before it was sent</summary>
        public int? CustomRevision { get; set; }
        /// <summary>
        /// The custom version number to compare with <see cref="RequiredCoreRevision"/>: cores that don't send it are custom.1
        /// ("1.16.6+custom.yyyymmdd"), 0 for anything else
        /// </summary>
        public int CoreRevision => CustomRevision ?? (RefluxVersion?.Contains("+custom.") == true ? 1 : 0);
        /// <summary>The oldest Reflux API Server this client works with (1.16.6-custom.N). Raise it when the client starts to need something newer</summary>
        public const int RequiredCoreRevision = 2; /* custom.2: /api/favorites */
        public string AttachState { get; set; }
        public DateTime AttachStateSince { get; set; }
        public string Message { get; set; }
        public int? ProcessId { get; set; }
        public string GameVersion { get; set; }
        public string OffsetsVersion { get; set; }
        public string InfinitasId { get; set; }
        /// <summary>DJ NAME of the logged-in player (null until the core read it)</summary>
        public string DjName { get; set; }
        /// <summary>The player's prefecture and SP / DP dan grades (null until read, and from cores before custom.4)</summary>
        public int? PrefId { get; set; }
        public int? GradeSp { get; set; }
        public int? GradeDp { get; set; }
        public bool PlayStateDetection { get; set; }
        public string GameState { get; set; }
        public CurrentChartDto CurrentChart { get; set; }
        public int SongsRevision { get; set; }
        public int ScoresRevision { get; set; }
        public int ClearRatesRevision { get; set; }
        public int RivalsRevision { get; set; }
        /// <summary>Changes when the favorites (MY FAVORITE) change; 0 from cores without /api/favorites</summary>
        public int FavoritesRevision { get; set; }
        /// <summary>Plugins the core loaded (name and version; null from older cores)</summary>
        public List<string> Plugins { get; set; }
        /// <summary>Revisions of the core plugins' data (name → count; null from older cores)</summary>
        public Dictionary<string, int> PluginRevisions { get; set; }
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
        /// <summary>Song pack item ID ("I1800001"..), null when the song isn't sold in a pack or the core is older</summary>
        public string PackItemId { get; set; }
        /// <summary>Title / artist reading in katakana (the game's sort table), null when not read or the core is older</summary>
        public string TitleReading { get; set; }
        public string ArtistReading { get; set; }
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

    /// <summary>The player's favorite songs per play side (MY FAVORITE folder of song select), song IDs</summary>
    public class FavoritesDto
    {
        public List<string> Sp { get; set; } = new List<string>();
        public List<string> Dp { get; set; } = new List<string>();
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
        /// <summary>"true" for plays the game keeps no best for (DOUBLE BATTLE / H-RANDOM, core 2026-11-04 and later)</summary>
        public string Unsaved { get; set; }
        public string Battle { get; set; }
        public string Hran { get; set; }
        /// <summary>"true" for ALL SCRATCH / REGUL-SPEED plays (premium options, core 2026-11-28 and later; the game keeps nothing for them)</summary>
        public string Allscratch { get; set; }
        public string Regulspeed { get; set; }
        /// <summary>The gauge percent when the play started (core 2026-11-28 and later)</summary>
        public string Gaugestart { get; set; }
        /// <summary>EROSION gauge level 1..5 (reserved: the core doesn't read it yet)</summary>
        public string Erosionlevel { get; set; }
        /// <summary>ALL-SCR / REGUL-SPEED joined with " / " as stored in play.special, null when neither</summary>
        public string SpecialOptions => string.Join(" / ", new[] { Allscratch == "true" ? "ALL-SCR" : null, Regulspeed == "true" ? "REGUL-SPEED" : null }
            .Where(v => v != null)) is var s && s.Length > 0 ? s : null;
        /// <summary>first / pb / nopb / failed / dead / quit / idle (core 2026-11-15 and later)</summary>
        public string ResultKind { get; set; }
        /// <summary>Ended prematurely: the measure (the result screen's MEASURE) and the notes passed (DEAD = PG + GR + GD + combo breaks), core 2026-11-18 and later</summary>
        public string Endmeasure { get; set; }
        public string Endnote { get; set; }
        /// <summary>
        /// The chart's notes per lane, comma separated: 1P key 1..7, 1P scratch, then 2P the same when the chart has 2P notes
        /// (core 2026-11-15 and later, from the chart the game loaded; RANDOM doesn't change it). Charge notes / backspin scratches
        /// counted once here, their ends are ChargeNotes / BackspinScratches. DOUBLE BATTLE: the SP chart's lanes, the counts below twice
        /// </summary>
        public string LaneNotes { get; set; }
        public string ChargeNotes { get; set; }
        public string BackspinScratches { get; set; }
        public string ScratchNotes { get; set; }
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

        /// <summary>
        /// Song packs in the order of the game's pack folders (folder table No 50..96 since 2026121600): item ID of the unlock data (music_pack_item_id),
        /// folder name as shown on song select, and the folder image (so_pack_*). Checked against the real game (2026101400, 2026-11-04):
        /// music packs vol.1..30, startup selections vol.1..3, then the collaboration packs (ot1..14 are their release order; ot14 = jubeat vol.2 added on 2026121600,
        /// the game lists them by series). An item ID missing here gets a folder named after the ID at the end.
        /// </summary>
        public static readonly (string itemId, string name, string image)[] Packs = BuildPacks();

        static (string, string, string)[] BuildPacks()
        {
            var list = new List<(string, string, string)>();
            int[] music = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 16, 18, 20, 23, 24, 26, 27, 28, 30, 31, 32, 35, 37, 38, 40, 42, 45 };
            for (int i = 0; i < music.Length; i++) { list.Add(($"I18{music[i]:D5}", $"楽曲パック vol.{i + 1}", $"so_pack_mu{i + 1}")); }
            int[] startup = { 14, 17, 19 };
            for (int i = 0; i < startup.Length; i++) { list.Add(($"I18{startup[i]:D5}", $"スタートアップセレクション 楽曲パック vol.{i + 1}", $"so_pack_st{i + 1}")); }
            (int item, int ot, string name)[] collab =
            {
                (15, 1, "pop'n music セレクション 楽曲パック vol.1"), (29, 5, "pop'n music セレクション 楽曲パック vol.2"),
                (41, 10, "GITADORA セレクション 楽曲パック vol.1"), (21, 2, "jubeat セレクション 楽曲パック vol.1"), (47, 14, "jubeat セレクション 楽曲パック vol.2"),
                (25, 4, "SOUND VOLTEX セレクション 楽曲パック vol.1"), (39, 9, "SOUND VOLTEX セレクション 楽曲パック vol.2"),
                (46, 13, "DanceDanceRevolution セレクション 楽曲パック vol.1"), (36, 8, "ULTIMATE MOBILE セレクション 楽曲パック vol.1"),
                (22, 3, "BPL セレクション 楽曲パック vol.1"), (33, 6, "BPL セレクション 楽曲パック vol.2"), (44, 12, "BPL セレクション 楽曲パック vol.3"),
                (43, 11, "The 4th セレクション 楽曲パック vol.1"), (34, 7, "東方Project セレクション 楽曲パック vol.1"),
            };
            foreach (var c in collab) { list.Add(($"I18{c.item:D5}", c.name, $"so_pack_ot{c.ot}")); }
            return list.ToArray();
        }

        /// <summary>
        /// Folders of the song title initial, as on song select. The game mostly goes by the first letter of the official title
        /// (疾風迅雷 is in OTHERS although its romanized title is LIGHTNING SPEED, checked 2026-11-04); title2 is presumably the sort key within the folder.
        /// No rule fits every song (ＵＬＴｉＭΛＴＥ is in U-Z, Ｘ↑Ｘ↓ and ＰＡＳＴＥＬＩＳＭ are in OTHERS) and no field for it was found in memory,
        /// so songs the rule gets wrong are listed in InitialOverrides.
        /// </summary>
        /// <remarks>Built from InitialOverrides: declared after it, static fields are initialized in declaration order</remarks>
        public static (string name, string condition)[] InitialFolders => initialFolders ??= BuildInitialFolders();
        static (string, string)[] initialFolders;

        /// <summary>Song ID → the letter the game files the song under (a digit for 数字, '#' for その他), where the first letter of the title says otherwise</summary>
        public static readonly (string songId, char initial)[] InitialOverrides =
        {
            ("11011", 'U'), /* ＵＬＴｉＭΛＴＥ (full-width), in U-Z on song select */
        };

        static (string, string)[] BuildInitialFolders()
        {
            var c = "upper(substr(title, 1, 1))";
            if (InitialOverrides.Length > 0)
            {
                c = "(CASE song_id " + string.Concat(InitialOverrides.Select(o => $"WHEN '{o.songId}' THEN '{o.initial}' ")) + $"ELSE {c} END)";
            }
            return new[]
            {
                ("A-D", $"{c} BETWEEN 'A' AND 'D'"), ("E-H", $"{c} BETWEEN 'E' AND 'H'"), ("I-L", $"{c} BETWEEN 'I' AND 'L'"),
                ("M-P", $"{c} BETWEEN 'M' AND 'P'"), ("Q-T", $"{c} BETWEEN 'Q' AND 'T'"), ("U-Z", $"{c} BETWEEN 'U' AND 'Z'"),
                ("数字", $"{c} BETWEEN '0' AND '9'"), ("その他", $"NOT ({c} BETWEEN 'A' AND 'Z' OR {c} BETWEEN '0' AND '9')"),
            };
        }

        /// <summary>"C123456789012" → "C-1234-5678-9012" (as shown on the e-amusement site)</summary>
        public static string FormatInfinitasId(string id) =>
            id != null && id.Length == 13 && id[0] == 'C' ? $"C-{id.Substring(1, 4)}-{id.Substring(5, 4)}-{id.Substring(9, 4)}" : id ?? "";

        /// <summary>P2D:J:B:A:2026111100 → 2026111100, null when unknown</summary>
        public static string GameVersionNumber(string gameVersion) =>
            string.IsNullOrEmpty(gameVersion) ? null : gameVersion[(gameVersion.LastIndexOf(':') + 1)..];

        /// <summary>Added version 2026111100 → 2026/11/11 (the date of the game update), "" when unknown</summary>
        public static string AddedDate(string addedVersion) =>
            addedVersion is { Length: >= 8 } v && v[..8].All(char.IsDigit) ? $"{v[..4]}/{v[4..6]}/{v[6..8]}" : addedVersion == "" ? "?" : "";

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
                "favorites" => "お気に入り",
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
