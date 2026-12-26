using Microsoft.Data.Sqlite;

namespace BeatLedger
{
    /// <summary>One chart row of the v_chart view</summary>
    public class ChartRow
    {
        public string SongId { get; set; }
        public string Difficulty { get; set; }
        public string PlaySide { get; set; }
        public string ChartType { get; set; }
        public int Level { get; set; }
        public int Notes { get; set; }
        public string Bpm { get; set; }
        public int BpmMax { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Genre { get; set; }
        public int SeriesNo { get; set; }
        public string SeriesName { get; set; }
        public string ClearMark { get; set; }
        public string DjLevel { get; set; }
        public int? ExScore { get; set; }
        public int? MissCount { get; set; }
        public int? PGreat { get; set; }
        public int? Great { get; set; }
        /// <summary>曲スコア一覧 only: GOOD of the play the PG / GR came from (ScoreDatabase.FillGoods), null when unknown</summary>
        public int? Good { get; set; }
        public int? Bad { get; set; }
        public int? Poor { get; set; }
        /// <summary>DJ POINT of this chart, null when not played</summary>
        public double? DjPoint { get; set; }
        /// <summary>DJ POINT of the song (highest chart of the same song and play side)</summary>
        public double? SongDjPoint { get; set; }
        /// <summary>This chart is the one that counts for the song's DJ POINT (one chart per song and play side)</summary>
        public bool IsSongBest { get; set; }
        /// <summary>Clear rate among every player in percent, null when the game has none</summary>
        public double? ClearRate { get; set; }
        /// <summary>My clear / play counts kept by the game (null for rivals or before the core read them)</summary>
        public int? ClearCount { get; set; }
        public int? PlayCount { get; set; }
        /// <summary>Game version (yyyymmddnn) the client first saw the chart in, null for charts it had from the first sync</summary>
        public string AddedVersion { get; set; }
        /// <summary>Rival views only: my own EX score and clear mark of the chart</summary>
        public int? MyExScore { get; set; }
        public string MyClearMark { get; set; }
        /// <summary>狙い目 only: fewest combo breaks among my recorded plays, null when none has one</summary>
        public int? BestComboBreak { get; set; }
        /// <summary>曲スコア一覧 / 狙い目 with 段位Gクリア on: NO PLAY / FAILED in the game, but survived to the end on a DAN gauge (ScoreDatabase.DanClearCondition)</summary>
        public bool DanClear { get; set; }
        /// <summary>Rival comparison only: (EX score, lamp code) by rival index</summary>
        public Dictionary<int, (int ex, string lamp)> Rivals { get; set; }
        /// <summary>The song is in a song pack the player hasn't bought (every chart of the pack's songs LOCKED, ScoreDatabase.GetUnpurchasedPacks)</summary>
        public bool PackNotPurchased { get; set; }

        /// <summary>A clear mark or DJ LEVEL to show: LOCKED of a pack not bought reads 未購入 (the value stays LOCKED for the counts)</summary>
        public string Shown(string mark) => mark == "LOCKED" && PackNotPurchased ? NotPurchasedMark : mark;
        public const string NotPurchasedMark = "未購入";

        /// <summary>A shallow copy (ライバル比較: the rival's score in a copy of my row)</summary>
        public ChartRow Copy() => (ChartRow)MemberwiseClone();
    }

    /// <summary>One chart of the v_ac_chart view: INFINITAS on the left, the arcade score CSV on the right</summary>
    public class AcChartRow
    {
        /// <summary>INFINITAS song, null for arcade songs INFINITAS doesn't have</summary>
        public string SongId { get; set; }
        /// <summary>The INF chart's song information for the extra columns (ScoreDatabase.AttachCharts), null for AC-only charts or when not read</summary>
        public ChartInfo Chart { get; set; }
        public string Difficulty { get; set; }
        public string ChartType { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public int SeriesNo { get; set; }
        public string SeriesName { get; set; }
        public bool InInf { get; set; }
        /// <summary>INFINITAS chart is LOCKED or NOT DISPLAYED</summary>
        public bool InfHidden { get; set; }
        public bool InAc { get; set; }
        public bool SongInInf { get; set; }
        public bool SongInAc { get; set; }
        public int? Level { get; set; }
        public string ClearMark { get; set; }
        public string DjLevel { get; set; }
        public int? ExScore { get; set; }
        public int? MissCount { get; set; }
        public int? InfRank { get; set; }
        public string AcTitle { get; set; }
        public string AcVersion { get; set; }
        /// <summary>How the arcade title was matched: title / alias / user / normalized</summary>
        public string AcMatch { get; set; }
        public int? AcLevel { get; set; }
        public int? AcExScore { get; set; }
        public int? AcMissCount { get; set; }
        public string AcLamp { get; set; }
        public string AcDjLevel { get; set; }
        public int? AcRank { get; set; }
        /// <summary>The arcade score was changed by hand (ac_score.edited_at)</summary>
        public bool AcEdited { get; set; }
        /// <summary>Notes of the INFINITAS chart, null for arcade-only charts</summary>
        public int? Notes { get; set; }
        public string PlaySide { get; set; }
        /// <summary>Arcade version of the row (the version shown)</summary>
        public int AcVer { get; set; }
        /// <summary>Clear mark of the arcade chart, null when the arcade doesn't have the chart</summary>
        public string AcClearMark => AcLamp == null ? null : Names.LampToClearMark.GetValueOrDefault(AcLamp, AcLamp);
        /// <summary>Identifies the song on both sides (arcade-only songs have no song ID)</summary>
        public string SongKey => SongId ?? "ac:" + AcTitle;
        /// <summary>ac_split.reason (AcChartSplits): bundled / user / auto when INFINITAS and the arcade have different charts of this
        /// song and difficulty (the row is one side of the two), same when the user says they're the same; null otherwise</summary>
        public string AcSplit { get; set; }
        /// <summary>The row is one side of a chart split in two</summary>
        public bool IsSplit => AcSplit is not (null or AcChartSplits.Same);
    }

    /// <summary>Latest imported arcade score CSV of a play side</summary>
    public class AcImportInfo
    {
        /// <summary>Arcade version (series number) the file was downloaded from</summary>
        public int VersionNo { get; set; }
        public string Side { get; set; }
        public string Version { get; set; }
        public string FileName { get; set; }
        public string NewestPlay { get; set; }
        public DateTime ImportedAt { get; set; }
        public int Songs { get; set; }
        public int Charts { get; set; }
    }

    /// <summary>One song of the arcade score CSV and the INFINITAS song it was matched to</summary>
    public class AcSongMatch
    {
        public string Side { get; set; }
        public string AcTitle { get; set; }
        public string Artist { get; set; }
        public string Version { get; set; }
        public string SongId { get; set; }
        public string Match { get; set; }
        public string InfTitle { get; set; }
    }

    /// <summary>A play ended prematurely on a HARD / EX HARD gauge (ScoreDatabase.GetDeadPlays). Reach: the notes passed / the chart's notes</summary>
    public sealed record DeadPlay(string SongId, string Difficulty, string Gauge, DateTime Time, int EndNote, int Notes, int? EndMeasure)
    {
        public double Reach => (double)EndNote / Notes;
        public string EndText => $"{EndNote}/{Notes}{(EndMeasure is int m and > 0 ? $"（{m}小節）" : "")}";
    }

    /// <summary>A chart's song information that is not play data (ScoreDatabase.GetChartInfos)</summary>
    public sealed class ChartInfo
    {
        public string Artist { get; init; }
        public string Bpm { get; init; }
        public int BpmMax { get; init; }
        public int SeriesNo { get; init; }
        public string SeriesName { get; init; }
        public double? ClearRate { get; init; }
        public string AddedVersion { get; init; }
    }

    /// <summary>One play of the play table</summary>
    public class PlayRow
    {
        public string InfinitasId { get; set; }
        public DateTime Time { get; set; }
        /// <summary>played_at as stored (the key of the play, for play_comment)</summary>
        public string PlayedAt { get; set; }
        public string SongId { get; set; }
        public string Difficulty { get; set; }
        public string Title { get; set; }
        /// <summary>The player's comment on the play (play_comment), null when none</summary>
        public string Comment { get; set; }
        /// <summary>The comment on one line (line breaks as spaces), for the lists</summary>
        public string CommentLine => Comment == null ? "" : string.Join(" ", Comment.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
        public int? Level { get; set; }
        public string Lamp { get; set; }
        public string LampName => Lamp != null && Names.LampToClearMark.TryGetValue(Lamp, out var n) ? n : Lamp;
        public string Grade { get; set; }
        public int? ExScore { get; set; }
        public int? MissCount { get; set; }
        public int? PGreat { get; set; }
        public int? Great { get; set; }
        public int? Good { get; set; }
        public int? Bad { get; set; }
        public int? Poor { get; set; }
        public int? ComboBreak { get; set; }
        public int? Fast { get; set; }
        public int? Slow { get; set; }
        public int? GaugePercent { get; set; }
        public bool PrematureEnd { get; set; }
        /// <summary>Ended prematurely: the measure it ended in (the result screen's MEASURE; worked out from the kept chart for older plays), null / 0 when unknown</summary>
        public int? EndMeasure { get; set; }
        /// <summary>Ended prematurely: the notes passed (the result screen's DEAD) = PG + GR + GD + combo breaks (BAD and missed notes)</summary>
        public int? EndNote => PrematureEnd && PGreat is int pg && Great is int gr && Good is int gd && ComboBreak is int cb ? pg + gr + gd + cb : null;
        /// <summary>Where it ended: "1985/1999（73小節）", "" when played to the end</summary>
        public string EndText => EndNote is int n ? $"{n}{(Notes is int all ? "/" + all : "")}{(EndMeasure is int m and > 0 ? $"（{m}小節）" : "")}" : "";
        /// <summary>style / style2 (DP) / gauge / assist / range, without the ones that are OFF</summary>
        public string Options { get; set; }
        /// <summary>reflux / sessionTsv / screenshot / csv (made from my own official score CSV: no judges or options)</summary>
        public string Source { get; set; }
        /// <summary>The game's best just before the play, recorded by the core (null for older plays and imported session TSVs)</summary>
        public string PrevLamp { get; set; }
        public int? PrevExScore { get; set; }
        public int? PrevMissCount { get; set; }
        /// <summary>DOUBLE BATTLE (Difficulty is the SP chart played on both sides) / H-RANDOM: the game keeps no best, not compared as a personal best</summary>
        public bool Battle { get; set; }
        public bool Hran { get; set; }
        /// <summary>ALL-SCR / REGUL-SPEED (premium options): the game keeps nothing for them, not compared as a personal best</summary>
        public string Special { get; set; }
        /// <summary>The gauge percent when the play started (DAN gauge: its start percent), null for older plays</summary>
        public int? GaugeStart { get; set; }
        /// <summary>EROSION gauge: its level 1..5, null when unknown (not read from the game yet)</summary>
        public int? ErosionLevel { get; set; }
        /// <summary>The gauge option: OFF / ASSIST EASY / EASY / HARD / EX HARD, or the core's names of the SPECIAL GAUGE ("DAN 70%" / "EROSION")</summary>
        public string Gauge { get; set; }
        /// <summary>Notes of the chart (the play's, else the chart table's)</summary>
        public int? Notes { get; set; }
        /// <summary>The core's resultKind (first pb nopb failed dead quit idle), or dead / quit inferred for older plays (PlayEnd). Null when unknown</summary>
        public string ResultKind { get; set; }
        /// <summary>DOUBLE BATTLE category code (DoubleBattle.Categories), null for other plays</summary>
        public string DbCategory { get; set; }
        /// <summary>The chart's song information for the lists' extra columns (ScoreDatabase.AttachCharts), null when not read</summary>
        public ChartInfo Chart { get; set; }
        /// <summary>DOUBLE BATTLE: the lamp the game showed (Lamp is the client's, AUTO SCRATCH counted as no assist)</summary>
        public string GameLamp { get; set; }
        public string Assist { get; set; }
        /// <summary>Scratch notes, charge notes, backspin scratches of the chart (chart_notes), null when not known</summary>
        public (int scratch, int charge, int backspin)? ChartCounts { get; set; }
        /// <summary>Notes the assist option took out of judging and the notes left (AssistNotes.Of), null when none or unknown</summary>
        public AssistNotes.Result Assisted => AssistNotes.Of(this);
        /// <summary>The chart as shown: DOUBLE BATTLE as DB + the difficulty letter (DBA)</summary>
        public string DifficultyLabel => Battle && Difficulty?.Length == 3 ? "DB" + Difficulty[2] : Difficulty;
    }

    public class RivalInfo
    {
        public int Index { get; set; }
        public string InfinitasId { get; set; }
        public string DjName { get; set; }
        /// <summary>Imported from a score CSV of the KONAMI site (CSV rival, idx 100 and up), not the game's rival</summary>
        public bool Csv { get; set; }
        /// <summary>CSV rival: the newest date in the file (yyyy-MM-dd HH:mm)</summary>
        public string DataAt { get; set; }
        /// <summary>The game's rival: the dan grade of the play side of the list (grade_id, -1 = none), null when unknown (CSV rivals)</summary>
        public int? Grade { get; set; }
        /// <summary>The name as shown: CSV rivals get "［CSV］"</summary>
        public string Name => Csv ? $"{DjName}［CSV］" : DjName;
        public override string ToString() => Csv ? $"{Name}（{Names.FormatInfinitasId(InfinitasId)}、{DataAt?.Split(' ')[0] ?? "日付不明"} 時点）"
            : $"{DjName}（{(Grade is int g && g >= 0 ? Dan.Name(g) + "・" : "")}{InfinitasId}）";
    }

    public class FolderInfo
    {
        public int FolderId { get; set; }
        public string Name { get; set; }
        public string Condition { get; set; }
        public int Count { get; set; }
        /// <summary>Folder lamp: the lowest clear lamp rank of its charts (0 NO PLAY .. 7 FULL COMBO / PERFECT), null when not counted or no chart counts</summary>
        public int? Lamp { get; set; }
        /// <summary>Folder DJ LEVEL: the lowest of its charts (0 NO PLAY, 1 F .. 8 AAA, 9 AAA past MAX-, 10 MAX), null like Lamp</summary>
        public int? DjRank { get; set; }
        /// <summary>A song pack folder of a pack the player hasn't bought (shown grey with （未購入）)</summary>
        public bool NotPurchased { get; set; }
    }

    public class FolderGroupInfo
    {
        public int GroupId { get; set; }
        public string Name { get; set; }
        public List<FolderInfo> Folders { get; } = new();
        /// <summary>A group of another site's difficulty table (a plugin group): under the tree's 外部難易度表 heading</summary>
        public bool DifficultyTable { get; set; }
        /// <summary>A plugin group's key (PluginFolderGroup.Key), null for the client's groups</summary>
        public string Key { get; set; }
    }

    /// <summary>
    /// Local SQLite store of the data fetched from the core.
    /// Tables:
    ///   song         – per song (title, artist, genre, series number, unlock type / pack label)
    ///   chart        – per chart (notes, level, BPM). (song_id, difficulty) is the song⇔chart mapping
    ///   score        – per chart play data (clear lamp, DJ level, EX score, miss count, unlock state)
    ///   series       – series name per version folder number
    ///   folder_group – folder categories (Lv / series / song pack / title initial / clear mark / DJ level)
    ///   folder       – folders; condition is an SQL expression evaluated against the v_chart view
    ///   clear_rate   – clear rate per chart among every player (server statistics read from game memory)
    ///   rival / rival_score – rivals registered in the game (per play side) and their EX score / lamp per chart; idx 100 and up are the CSV rivals
    ///                  imported from the INFINITAS score CSV of the KONAMI site (with miss / play counts, InfCsvDb.cs)
    ///   score_history – each player's best per chart from the time it changed (the statistics as of a past day, ScoreHistory.cs)
    ///   favorite     – the player's favorite songs per play side (MY FAVORITE of song select), replaced by every sync (v21)
    ///   chart_notes  – notes per lane, charge notes, backspin scratches of the charts played (from the play records when a core plugin reads the chart, v18)
    ///   sp12_tier / cpi_sp – difficulty tables of other sites (SP☆12: ☆12参考表, CPI), replaced by every import (DifficultyTables.cs, v24)
    ///   ac_import / ac_song / ac_score – the arcade score CSV from the KONAMI site (latest file per arcade version and play side), songs matched to INFINITAS by title / alias
    /// </summary>
    public sealed partial class ScoreDatabase : IDisposable
    {
        public const int GroupLevel = 1, GroupSeries = 2, GroupClearMark = 3, GroupDjLevel = 4, GroupPack = 5, GroupInitial = 6, GroupFavorite = 7;
        const int SchemaVersion = 24;

        /// <summary>Arcade score CSV tables (v9: per arcade version)</summary>
        const string AcTablesSql = @"
CREATE TABLE IF NOT EXISTS ac_import (
    ac_ver       INTEGER NOT NULL,     -- arcade version (series number: 23 copula .. 33 Sparkle Shower) the file was downloaded from
    side         TEXT NOT NULL,        -- SP / DP: the latest imported score CSV of each version and side is kept
    version      TEXT,                 -- arcade version of the newest songs in the file (e.g. Sparkle Shower)
    file_name    TEXT NOT NULL,
    newest_play  TEXT,                 -- newest last play time in the file (as written by the site, yyyy-MM-dd HH:mm)
    imported_at  TEXT NOT NULL,        -- UTC, ISO 8601
    PRIMARY KEY (ac_ver, side)
);
CREATE TABLE IF NOT EXISTS ac_song (
    ac_ver       INTEGER NOT NULL,
    side         TEXT NOT NULL,
    ac_title     TEXT NOT NULL,        -- title as written in the CSV (unique within a file; LEGGENDARIA rows of older versions are folded into the song)
    version      TEXT,                 -- version the song first appeared in
    genre        TEXT,
    artist       TEXT,
    play_count   INTEGER,
    last_played  TEXT,
    series_no    INTEGER,              -- series number from the version name (for songs INFINITAS doesn't have)
    song_id      TEXT,                 -- matched INFINITAS song, null when none (matched again whenever the aliases or songs change)
    match        TEXT,                 -- title / alias / user / normalized, or duplicate (another title of the file got the song)
    PRIMARY KEY (ac_ver, side, ac_title)
);
CREATE INDEX IF NOT EXISTS ac_song_song ON ac_song (song_id);
CREATE TABLE IF NOT EXISTS ac_score (
    ac_ver       INTEGER NOT NULL,
    side         TEXT NOT NULL,
    ac_title     TEXT NOT NULL,
    difficulty   TEXT NOT NULL,        -- SPB .. DPL
    level        INTEGER NOT NULL,
    ex_score     INTEGER,              -- null when 0: the lamp was carried over from an older version without a score
    pgreat       INTEGER,
    great        INTEGER,
    miss_count   INTEGER,
    lamp         TEXT NOT NULL,        -- NP F AC EC NC HC EX FC (same codes as the core)
    dj_level     TEXT,
    edited_at    TEXT,                 -- UTC, ISO 8601: changed by hand in the client (v23), null as imported from the CSV
    PRIMARY KEY (ac_ver, side, ac_title, difficulty)
);";

        readonly SqliteConnection conn;

        /// <summary>
        /// One user of the connection at a time where it is used off the UI thread: the sync's writes, the exports, and the views
        /// reading on the thread pool (ReadAsync). A command run while another thread's transaction is open fails
        /// </summary>
        public SemaphoreSlim Gate { get; } = new(1, 1);

        /// <summary>A read on the thread pool, in turn with the other users of the connection (Gate): the UI stays responsive</summary>
        public async Task<T> ReadAsync<T>(Func<T> read)
        {
            await Gate.WaitAsync();
            try { return await Task.Run(read); }
            finally { Gate.Release(); }
        }
        /// <summary>For the plugins (PluginHost)</summary>
        internal SqliteConnection Connection => conn;

        public ScoreDatabase(string path)
        {
            conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
            conn.Open();
            Exec("PRAGMA journal_mode = WAL; PRAGMA foreign_keys = ON;");
            Migrate();
            using (var tx = conn.BeginTransaction())
            {
                AddInitialFolders(tx);
                AddFolderGroups(tx); /* New groups for existing databases (the order of the others is kept) */
                Exec($"DELETE FROM folder WHERE group_id = {GroupFavorite} AND condition <> $c", tx, ("$c", FavoriteCondition));
                AddFolder(tx, GroupFavorite, "MY FAVORITE", 0, FavoriteCondition);
                tx.Commit();
            }
            CreateViews();
            /* Other tabs (狙い目's AC再現) read the arcade scores before AC比較 matches them again: the lists may have changed */
            try { RefreshAcSplits(AcChartSplits.Load()); }
            catch (Exception e) { AppLog.Write("BeatLedger", "ac-different-charts: " + e.Message); }
        }

        #region Schema
        void Migrate()
        {
            var version = Convert.ToInt32(Scalar("PRAGMA user_version"));
            if (version >= SchemaVersion) { return; }

            using var tx = conn.BeginTransaction();
            /* v2: clear rates. CREATE IF NOT EXISTS, so it also runs for new databases */
            Exec(@"
CREATE TABLE IF NOT EXISTS clear_rate (
    song_id     TEXT NOT NULL,
    difficulty  TEXT NOT NULL,
    rate        REAL NOT NULL,          -- percent, 2 decimals
    updated_at  TEXT NOT NULL,
    PRIMARY KEY (song_id, difficulty)
);
CREATE TABLE IF NOT EXISTS rival (
    side         TEXT NOT NULL,      -- SP / DP
    idx          INTEGER NOT NULL,   -- registration order in the game; 100 and up: CSV rivals (imported from the INFINITAS score CSV of the KONAMI site, v20)
    infinitas_id TEXT NOT NULL,
    dj_name      TEXT NOT NULL,
    pref_id      INTEGER,
    grade_sp     INTEGER,
    grade_dp     INTEGER,
    updated_at   TEXT NOT NULL,
    source       TEXT,               -- null: the game's rival (replaced by every sync); csv: imported from a score CSV (kept until deleted)
    file_name    TEXT,               -- csv: the imported file
    data_at      TEXT,               -- csv: the newest date in the file (local time of the site, yyyy-MM-dd HH:mm), about when it was downloaded
    PRIMARY KEY (side, idx)
);
CREATE TABLE IF NOT EXISTS rival_score (
    side         TEXT NOT NULL,
    idx          INTEGER NOT NULL,
    song_id      TEXT NOT NULL,
    difficulty   TEXT NOT NULL,
    ex_score     INTEGER NOT NULL,
    lamp         TEXT NOT NULL,
    miss_count   INTEGER,            -- CSV rivals only (the game sends no miss count for its rivals)
    play_count   INTEGER,            -- CSV rivals only
    score_updated TEXT,              -- CSV rivals only: 最終スコア更新時刻 (local time of the site, yyyy-MM-dd HH:mm)
    last_played  TEXT,               -- CSV rivals only: 最終プレー日時
    PRIMARY KEY (side, idx, song_id, difficulty)
);
CREATE TABLE IF NOT EXISTS play (
    infinitas_id  TEXT NOT NULL,       -- player (one KONAMI ID can switch between several INFINITAS IDs)
    played_at     TEXT NOT NULL,       -- UTC, ISO 8601
    song_id       TEXT NOT NULL,
    difficulty    TEXT NOT NULL,
    title         TEXT,
    level         INTEGER,
    notes         INTEGER,
    lamp          TEXT,
    grade         TEXT,
    ex_score      INTEGER,
    miss_count    INTEGER,
    pgreat        INTEGER,
    great         INTEGER,
    good          INTEGER,
    bad           INTEGER,
    poor          INTEGER,
    combo_break   INTEGER,
    fast          INTEGER,
    slow          INTEGER,
    gauge_percent INTEGER,
    premature_end INTEGER,
    play_type     TEXT,
    style         TEXT,
    style2        TEXT,
    gauge         TEXT,
    assist        TEXT,
    range         TEXT,
    source        TEXT,              -- reflux (recorded by the core), sessionTsv (imported session TSV), screenshot (made from an old result screenshot)
    prev_lamp       TEXT,              -- the game's best just before the play (core 2026-10-31 and later), null when unknown
    prev_ex_score   INTEGER,
    prev_miss_count INTEGER,
    battle          INTEGER,           -- 1 = DOUBLE BATTLE (difficulty is the SP chart played on both sides), not kept by the game
    hran            INTEGER,           -- 1 = H-RANDOM, not kept by the game
    result_kind     TEXT,              -- core's resultKind (2026-11-15 and later): first pb nopb failed dead quit idle; dead / quit inferred for older plays ended prematurely when sure (PlayEnd)
    end_measure     INTEGER,           -- ended prematurely: the measure it ended in (the result screen's MEASURE, core 2026-11-18 and later). The note (DEAD) is PG + GR + GD + combo breaks
    special         TEXT,              -- premium options the game keeps nothing for: ALL-SCR, REGUL-SPEED or both (joined by a slash), null when none
    gauge_start     INTEGER,           -- the gauge percent when the play started (core 2026-11-28 and later; DAN gauge: its start percent)
    erosion_level   INTEGER,           -- EROSION gauge: its level 1..5 (the core's erosionlevel; not found in the game's memory yet, null until then)
    PRIMARY KEY (infinitas_id, played_at, song_id, difficulty)
);
CREATE TABLE IF NOT EXISTS score_baseline (
    infinitas_id TEXT NOT NULL,       -- every score of one player at one time, to compare the plays after it with
    song_id      TEXT NOT NULL,
    difficulty   TEXT NOT NULL,
    lamp         TEXT NOT NULL,
    ex_score     INTEGER NOT NULL,
    miss_count   INTEGER,
    taken_at     TEXT NOT NULL,       -- UTC, ISO 8601, same for every row of the player
    PRIMARY KEY (infinitas_id, song_id, difficulty)
);
CREATE INDEX IF NOT EXISTS play_chart ON play (song_id, difficulty);
CREATE TABLE IF NOT EXISTS score_history (
    infinitas_id TEXT NOT NULL,
    song_id      TEXT NOT NULL,
    difficulty   TEXT NOT NULL,
    valid_from   TEXT NOT NULL,       -- UTC (yyyy-MM-ddTHH:mm:ss.fffZ): the chart's best from this time until the next row
    unlocked     INTEGER,
    lamp         TEXT NOT NULL,       -- NP F AC EC NC HC EX FC PFC (as in score)
    ex_score     INTEGER NOT NULL,
    miss_count   INTEGER,
    source       TEXT NOT NULL,       -- baseline / snapshot (first time seen) / play (a play's time) / sync (when the client saw it) / unlock / csv (a score CSV's 最終スコア更新時刻, v20)
    PRIMARY KEY (infinitas_id, song_id, difficulty, valid_from)
);
CREATE TABLE IF NOT EXISTS chart_notes (
    song_id       TEXT NOT NULL,       -- charts played with a core plugin that reads the chart, from the play records
    difficulty    TEXT NOT NULL,
    lanes         TEXT NOT NULL,       -- notes per lane, comma separated: 1P key 1..7, 1P scratch (+ 2P the same when the chart has 2P notes)
    charge_notes  INTEGER NOT NULL,    -- charge notes on the keys (their ends are notes too)
    backspin_scratches INTEGER NOT NULL, -- backspin scratches (their ends are notes too; the starts are in the scratch lanes)
    scratch_notes INTEGER NOT NULL,    -- notes in the scratch lanes
    notes         INTEGER NOT NULL,    -- lanes + charge_notes + backspin_scratches (the game's note count)
    updated_at    TEXT NOT NULL,       -- UTC, ISO 8601: time of the play it came from
    PRIMARY KEY (song_id, difficulty)
);
CREATE TABLE IF NOT EXISTS favorite (
    play_side   TEXT NOT NULL,       -- SP / DP: the game keeps a list per play side, for every chart type of the song
    song_id     TEXT NOT NULL,
    PRIMARY KEY (play_side, song_id)
);
CREATE TABLE IF NOT EXISTS play_comment (
    infinitas_id  TEXT NOT NULL,       -- the play (same key as the play table; kept apart so a sync or a CSV import never touches it, v23)
    played_at     TEXT NOT NULL,
    song_id       TEXT NOT NULL,
    difficulty    TEXT NOT NULL,
    comment       TEXT NOT NULL,       -- the player's note on the play, written in the client
    updated_at    TEXT NOT NULL,       -- UTC, ISO 8601
    PRIMARY KEY (infinitas_id, played_at, song_id, difficulty)
);
CREATE TABLE IF NOT EXISTS sp12_tier (
    name         TEXT NOT NULL,        -- the SP☆12 reference table (☆12参考表, v24): title as in its songs.json
    chart        TEXT NOT NULL,        -- H / A / L as in songs.json
    song_id      TEXT,                 -- matched INFINITAS song and chart, null when none
    difficulty   TEXT,                 -- SPH / SPA / SPL
    normal       TEXT,                 -- 地力A / 個人差B+ ..., null when not rated yet
    normal_value REAL,                 -- the site's sort value: 地力 F 1 .. S+ 10, 個人差 half a step below (0.5 .. 9.5)
    hard         TEXT,
    hard_value   REAL,
    version      INTEGER,
    imported_at  TEXT NOT NULL,        -- UTC, ISO 8601
    PRIMARY KEY (name, chart)
);
CREATE INDEX IF NOT EXISTS sp12_tier_chart ON sp12_tier (song_id, difficulty);
CREATE TABLE IF NOT EXISTS cpi_sp (
    cpi_id       INTEGER PRIMARY KEY,  -- CPI's SP☆12 table (v24): the site's chart id (/scores/view/<id>)
    title        TEXT NOT NULL,        -- as on the page: [L] / [H] / [A] after the title for charts other than the usual one
    song_id      TEXT,                 -- matched INFINITAS song and chart, null when none
    difficulty   TEXT,                 -- SPH / SPA / SPL
    ec REAL, ec_pd REAL, ec_note TEXT, -- per lamp (ec / cl / hc / exh / fc): 適正CPI, 個人差度, the page's text when there is no value (- or inf)
    cl REAL, cl_pd REAL, cl_note TEXT,
    hc REAL, hc_pd REAL, hc_note TEXT,
    exh REAL, exh_pd REAL, exh_note TEXT,
    fc REAL, fc_pd REAL, fc_note TEXT,
    imported_at  TEXT NOT NULL         -- UTC, ISO 8601
);
CREATE INDEX IF NOT EXISTS cpi_sp_chart ON cpi_sp (song_id, difficulty);
CREATE TABLE IF NOT EXISTS sync_info (
    name       TEXT PRIMARY KEY,   -- all (every kind fetched after connecting / resync), songs, scores, clearRates, rivals, favorites, plays, downloads
    synced_at  TEXT NOT NULL       -- UTC, ISO 8601
);
" + AcTablesSql, tx);
            if (version >= 1 && version < 4)
            {
                /* v4: clear / play counts per chart */
                Exec("ALTER TABLE score ADD COLUMN clear_count INTEGER; ALTER TABLE score ADD COLUMN play_count INTEGER;", tx);
            }
            if (version >= 1 && version < 5)
            {
                /* v5: songs missing from the game's unlock data (NOT DISPLAYED), and the folders for it */
                Exec("ALTER TABLE song ADD COLUMN listed INTEGER;", tx);
                AddMarkFolders(tx);
            }
            bool HasColumn(string table, string column)
            {
                using var cmd = Command($"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}'", tx);
                return Convert.ToInt64(cmd.ExecuteScalar()) > 0;
            }
            if (version >= 1 && version < 7 && !HasColumn("play", "prev_lamp"))
            {
                /* v7: the game's best just before each play (the play table may have just been created above with the columns) */
                Exec("ALTER TABLE play ADD COLUMN prev_lamp TEXT; ALTER TABLE play ADD COLUMN prev_ex_score INTEGER; ALTER TABLE play ADD COLUMN prev_miss_count INTEGER;", tx);
            }
            if (version == 8 && !HasColumn("ac_import", "ac_ver"))
            {
                /* v9: arcade scores per arcade version (v8 kept one file per play side). The primary keys change, so the tables are made again */
                var old = new List<(string side, string name)>();
                using (var cmd = Command("SELECT side, version FROM ac_import", tx))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) { old.Add((r.GetString(0), r.IsDBNull(1) ? null : r.GetString(1))); }
                }
                var ver = "CASE side " + string.Concat(old.Select(o => $"WHEN '{o.side}' THEN {AcScoreCsv.SeriesNoOf(o.name) ?? 0} ")) + "ELSE 0 END";
                Exec("DROP VIEW IF EXISTS v_ac_chart; DROP INDEX IF EXISTS ac_song_song;" +
                     "ALTER TABLE ac_import RENAME TO ac_import_v8; ALTER TABLE ac_song RENAME TO ac_song_v8; ALTER TABLE ac_score RENAME TO ac_score_v8;", tx);
                Exec(AcTablesSql, tx);
                Exec($@"
INSERT INTO ac_import (ac_ver, side, version, file_name, newest_play, imported_at)
    SELECT {ver}, side, version, file_name, newest_play, imported_at FROM ac_import_v8;
INSERT INTO ac_song (ac_ver, side, ac_title, version, genre, artist, play_count, last_played, series_no, song_id, match)
    SELECT {ver}, side, ac_title, version, genre, artist, play_count, last_played, series_no, song_id, match FROM ac_song_v8;
INSERT INTO ac_score (ac_ver, side, ac_title, difficulty, level, ex_score, pgreat, great, miss_count, lamp, dj_level)
    SELECT {ver}, side, ac_title, difficulty, level, ex_score, pgreat, great, miss_count, lamp, dj_level FROM ac_score_v8;
DROP TABLE ac_score_v8; DROP TABLE ac_song_v8; DROP TABLE ac_import_v8;", tx);
            }
            if (version >= 1 && version < 10)
            {
                /* v10: song pack of each song (item ID from the core), song pack and title initial folders */
                if (!HasColumn("song", "pack_item_id")) { Exec("DROP VIEW IF EXISTS v_ac_chart; ALTER TABLE song ADD COLUMN pack_item_id TEXT;", tx); }
                AddFolderGroups(tx);
                AddInitialFolders(tx);
            }
            if (version >= 1 && version < 11 && !HasColumn("song", "title_reading"))
            {
                /* v11: readings of the title and artist (song select sort order) */
                Exec("ALTER TABLE song ADD COLUMN title_reading TEXT; ALTER TABLE song ADD COLUMN artist_reading TEXT;", tx);
            }
            if (version >= 1 && version < 12 && !HasColumn("play", "battle"))
            {
                /* v12: DOUBLE BATTLE / H-RANDOM plays (the game keeps no best for them) */
                Exec("ALTER TABLE play ADD COLUMN battle INTEGER; ALTER TABLE play ADD COLUMN hran INTEGER;", tx);
            }
            if (version >= 1 && version < 13 && !HasColumn("chart", "added_version"))
            {
                /* v13: when the client first saw each song and chart (the game has no release dates). Unknown for what was there before */
                Exec("DROP VIEW IF EXISTS v_ac_chart; DROP VIEW IF EXISTS v_chart; DROP VIEW IF EXISTS v_chart_base;" +
                     "DROP VIEW IF EXISTS v_rival_chart; DROP VIEW IF EXISTS v_rival_chart_base;" +
                     "ALTER TABLE song ADD COLUMN added_version TEXT; ALTER TABLE song ADD COLUMN added_at TEXT;" +
                     "ALTER TABLE chart ADD COLUMN added_version TEXT; ALTER TABLE chart ADD COLUMN added_at TEXT;", tx);
                /* The 20 LEGGENDARIA charts of 2026111100, found by comparing the exports before and after the update */
                Exec(@"UPDATE chart SET added_version = '2026111100' WHERE (song_id, difficulty) IN (VALUES
                    ('15056', 'SPL'), ('16009', 'DPL'), ('19049', 'SPL'), ('19049', 'DPL'), ('22009', 'SPL'), ('22009', 'DPL'),
                    ('25026', 'SPL'), ('25026', 'DPL'), ('25081', 'SPL'), ('25081', 'DPL'), ('27066', 'SPL'), ('27066', 'DPL'),
                    ('29001', 'SPL'), ('29001', 'DPL'), ('29044', 'SPL'), ('29044', 'DPL'), ('31053', 'SPL'), ('31053', 'DPL'),
                    ('80044', 'SPL'), ('80044', 'DPL'))", tx);
            }
            if (version >= 1 && !HasColumn("play", "result_kind"))
            {
                /* v16: kind of result from the core; dead / quit filled in for older plays ended prematurely where it is sure */
                Exec("ALTER TABLE play ADD COLUMN result_kind TEXT;", tx);
                var fill = new List<(string id, string at, string song, string diff, string kind)>();
                using (var cmd = Command("SELECT infinitas_id, played_at, song_id, difficulty, gauge, bad, poor FROM play WHERE premature_end = 1", tx))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var kind = PlayEnd.Infer(r.IsDBNull(4) ? null : r.GetString(4), NullableInt(r, 5), NullableInt(r, 6));
                        if (kind != null) { fill.Add((r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), kind)); }
                    }
                }
                foreach (var f in fill)
                {
                    Exec("UPDATE play SET result_kind = $k WHERE infinitas_id = $id AND played_at = $at AND song_id = $song AND difficulty = $diff", tx,
                        ("$k", f.kind), ("$id", f.id), ("$at", f.at), ("$song", f.song), ("$diff", f.diff));
                }
            }
            if (version >= 1 && !HasColumn("play", "end_measure"))
            {
                /* v19: the measure a play ended prematurely in (older plays: unknown; their note comes from the judges) */
                Exec("ALTER TABLE play ADD COLUMN end_measure INTEGER;", tx);
            }
            if (version >= 1 && !HasColumn("rival", "source"))
            {
                /* v20: CSV rivals (rivals imported from the INFINITAS score CSV of the KONAMI site) next to the game's */
                Exec("DROP VIEW IF EXISTS v_rival_chart; DROP VIEW IF EXISTS v_rival_chart_base;" +
                     "ALTER TABLE rival ADD COLUMN source TEXT; ALTER TABLE rival ADD COLUMN file_name TEXT; ALTER TABLE rival ADD COLUMN data_at TEXT;" +
                     "ALTER TABLE rival_score ADD COLUMN miss_count INTEGER; ALTER TABLE rival_score ADD COLUMN play_count INTEGER;" +
                     "ALTER TABLE rival_score ADD COLUMN score_updated TEXT; ALTER TABLE rival_score ADD COLUMN last_played TEXT;", tx);
            }
            if (version >= 1 && !HasColumn("play", "special"))
            {
                /* v22: premium options (ALL SCRATCH / REGUL-SPEED: not kept by the game) and the gauge at the start of the play */
                Exec("ALTER TABLE play ADD COLUMN special TEXT; ALTER TABLE play ADD COLUMN gauge_start INTEGER; ALTER TABLE play ADD COLUMN erosion_level INTEGER;", tx);
            }
            if (version >= 1 && !HasColumn("ac_score", "edited_at"))
            {
                /* v23: arcade scores changed by hand (the play comments are a new table, made above) */
                Exec("ALTER TABLE ac_score ADD COLUMN edited_at TEXT;", tx);
            }
            if (version >= 1 && version < 17)
            {
                /* v17: "idle" (left 50 notes unhit, any gauge). Easy-gauge plays taken as quit may be idle: unknown unless under 50 POOR;
                   plays from the core get their kind again on the next sync (LastPlayTime) */
                Exec(@"UPDATE play SET result_kind = NULL WHERE premature_end = 1 AND result_kind = 'quit'
                    AND gauge IN ('OFF', 'ASSIST EASY', 'EASY') AND (poor IS NULL OR poor >= 50)", tx);
            }
            if (version >= 1)
            {
                Exec($"PRAGMA user_version = {SchemaVersion}", tx);
                tx.Commit();
                return;
            }
            Exec(@"
CREATE TABLE IF NOT EXISTS song (
    song_id     TEXT PRIMARY KEY,
    title       TEXT NOT NULL,
    title2      TEXT,
    artist      TEXT,
    genre       TEXT,
    series_no   INTEGER NOT NULL,
    unlock_type TEXT,
    label       TEXT,
    updated_at  TEXT NOT NULL,
    listed      INTEGER,               -- 0 = not in the game's unlock data (not shown on song select)
    pack_item_id TEXT,                 -- song pack (unlock data music_pack_item_id, I1800001..), null if not sold in a pack
    title_reading  TEXT,               -- title reading in katakana (the game sorts song select lists by it)
    artist_reading TEXT,               -- artist reading in katakana
    added_version TEXT,                -- game version (yyyymmddnn) the client first saw the song in, null: there from the first sync
    added_at      TEXT                 -- UTC, ISO 8601, when the client first saw it
);
CREATE TABLE IF NOT EXISTS chart (
    song_id     TEXT NOT NULL REFERENCES song(song_id),
    difficulty  TEXT NOT NULL,          -- SPB .. DPL
    play_side   TEXT NOT NULL,          -- SP / DP
    chart_type  TEXT NOT NULL,          -- BEGINNER .. LEGGENDARIA
    level       INTEGER NOT NULL,
    notes       INTEGER NOT NULL,
    bpm         TEXT,
    bpm_min     INTEGER,
    bpm_max     INTEGER,
    added_version TEXT,                 -- game version (yyyymmddnn) the client first saw the chart in, null: there from the first sync
    added_at      TEXT,                 -- UTC, ISO 8601, when the client first saw it
    PRIMARY KEY (song_id, difficulty)
);
CREATE TABLE IF NOT EXISTS score (
    song_id     TEXT NOT NULL,
    difficulty  TEXT NOT NULL,
    unlocked    INTEGER NOT NULL,
    lamp        TEXT NOT NULL,          -- NP F AC EC NC HC EX FC PFC
    grade       TEXT NOT NULL,          -- NP F E D C B A AA AAA
    ex_score    INTEGER NOT NULL,
    miss_count  INTEGER,
    pgreat      INTEGER,
    great       INTEGER,
    bad         INTEGER,
    poor        INTEGER,
    updated_at  TEXT NOT NULL,
    clear_count INTEGER,
    play_count  INTEGER,
    PRIMARY KEY (song_id, difficulty),
    FOREIGN KEY (song_id, difficulty) REFERENCES chart(song_id, difficulty)
);
CREATE TABLE IF NOT EXISTS series (
    series_no   INTEGER PRIMARY KEY,
    name        TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS folder_group (
    group_id    INTEGER PRIMARY KEY,
    name        TEXT NOT NULL,
    sort_order  INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS folder (
    folder_id   INTEGER PRIMARY KEY AUTOINCREMENT,
    group_id    INTEGER NOT NULL REFERENCES folder_group(group_id),
    name        TEXT NOT NULL,
    sort_order  INTEGER NOT NULL,
    condition   TEXT NOT NULL,          -- SQL expression on v_chart
    UNIQUE (group_id, condition)
);", tx);

            AddFolderGroups(tx);
            AddInitialFolders(tx);

            for (int lv = 1; lv <= 12; lv++)
            {
                AddFolder(tx, GroupLevel, $"Lv{lv}", lv, $"level = {lv}");
            }
            AddMarkFolders(tx);
            foreach (var (no, name) in Names.DefaultSeries)
            {
                Exec("INSERT OR IGNORE INTO series (series_no, name) VALUES ($no, $name)", tx, ("$no", no), ("$name", name));
            }
            Exec($"PRAGMA user_version = {SchemaVersion}", tx);
            tx.Commit();
        }

        /// <summary>Folder groups in tree order (existing groups get the new order, their names are kept)</summary>
        void AddFolderGroups(SqliteTransaction tx)
        {
            Exec($@"INSERT INTO folder_group (group_id, name, sort_order) VALUES
({GroupLevel}, 'Lv別', 1), ({GroupSeries}, 'シリーズ別', 2), ({GroupPack}, '楽曲パック別', 3), ({GroupInitial}, '曲名の頭文字別', 4),
({GroupClearMark}, 'クリアマーク別', 5), ({GroupDjLevel}, 'DJ LEVEL別', 6), ({GroupFavorite}, 'お気に入り', 7)
ON CONFLICT (group_id) DO UPDATE SET sort_order = excluded.sort_order;", tx);
        }

        /// <summary>
        /// The MY FAVORITE folder: songs in the favorite table of the chart's play side. DOUBLE BATTLE (v_db_chart, play_side = the
        /// category, SP charts) uses the DP favorites, as the game does (DB is a DP mode)
        /// </summary>
        public const string FavoriteCondition = "(song_id, CASE play_side WHEN 'SP' THEN 'SP' ELSE 'DP' END) IN (SELECT song_id, play_side FROM favorite)";

        /// <summary>SP charts of the DP favorites: the MY FAVORITE folder of DOUBLE BATTLE (for the HTML page, whose DB charts are made from the SP ones)</summary>
        public List<(string song, string diff)> GetDbFavoriteCharts()
        {
            var list = new List<(string, string)>();
            using var cmd = Command("SELECT song_id, difficulty FROM chart WHERE play_side = 'SP' AND song_id IN (SELECT song_id FROM favorite WHERE play_side = 'DP')");
            using var r = cmd.ExecuteReader();
            while (r.Read()) { list.Add((r.GetString(0), r.GetString(1))); }
            return list;
        }

        /// <summary>Title initial folders (A-D .. other), as on song select. Run on every start: folders whose condition changed are replaced</summary>
        void AddInitialFolders(SqliteTransaction tx)
        {
            var keep = string.Join(", ", Names.InitialFolders.Select(f => "'" + f.condition.Replace("'", "''") + "'"));
            Exec($"DELETE FROM folder WHERE group_id = {GroupInitial} AND condition NOT IN ({keep})", tx);
            for (int i = 0; i < Names.InitialFolders.Length; i++)
            {
                AddFolder(tx, GroupInitial, Names.InitialFolders[i].name, i, Names.InitialFolders[i].condition);
            }
        }

        /// <summary>Clear mark and DJ LEVEL folders (sort order follows Names, existing folders are updated)</summary>
        void AddMarkFolders(SqliteTransaction tx)
        {
            for (int i = 0; i < Names.ClearMarks.Length; i++)
            {
                AddFolder(tx, GroupClearMark, Names.ClearMarks[i], i, $"clear_mark = '{Names.ClearMarks[i]}'");
            }
            for (int i = 0; i < Names.DjLevels.Length; i++)
            {
                AddFolder(tx, GroupDjLevel, Names.DjLevels[i], i, $"dj_level = '{Names.DjLevels[i]}'");
            }
        }

        void AddFolder(SqliteTransaction tx, int group, string name, int order, string condition)
        {
            Exec(@"INSERT INTO folder (group_id, name, sort_order, condition) VALUES ($g, $n, $o, $c)
                   ON CONFLICT (group_id, condition) DO UPDATE SET name = excluded.name, sort_order = excluded.sort_order",
                tx, ("$g", group), ("$n", name), ("$o", order), ("$c", condition));
        }

        /// <summary>
        /// Views are recreated on every start so display rules can change without migration.
        /// DJ POINT: EX score × (100 + clear lamp bonus + DJ level bonus) ÷ 10000, matching what the game itself shows.
        ///   lamp:  ASSIST CLEAR or lower 0 / EASY 5 / CLEAR 10 / HARD 20 / EX HARD 25 / FULL COMBO 30 / PERFECT 30
        ///   level: B or lower 0 / A 10 / AA 15 / AAA 20
        /// A song's DJ POINT is its highest chart within the play side (SP and DP are counted separately).
        /// PERFECT is 30 (not 35 as in the core's Utils.CalculateDJP): INFINITAS stores it as FULL COMBO, PERFECT is Reflux's own record.
        /// (Not bemaniwiki's EASY 10 / CLEAR 15, which doesn't match the game.)
        /// </summary>
        void CreateViews()
        {
            var lampCase = string.Join("\n        ",
                Names.LampToClearMark.Select(kv => $"WHEN sc.lamp = '{kv.Key}' THEN '{kv.Value}'"));
            Exec($@"
DROP VIEW IF EXISTS v_chart;
DROP VIEW IF EXISTS v_chart_base;
CREATE VIEW v_chart_base AS
{ChartBaseSelect(lampCase, "LEFT JOIN score sc")}

CREATE VIEW v_chart AS
SELECT b.*,
    MAX(b.dj_point) OVER w AS song_dj_point,
    CASE WHEN b.dj_point IS NOT NULL
          AND ROW_NUMBER() OVER (PARTITION BY b.song_id, b.play_side ORDER BY b.dj_point DESC, b.difficulty) = 1
         THEN 1 ELSE 0 END AS is_song_best
FROM v_chart_base b
WINDOW w AS (PARTITION BY b.song_id, b.play_side);");
            var rivalLampCase = lampCase.Replace("sc.lamp", "rs.lamp");
            Exec($@"
DROP VIEW IF EXISTS v_rival_chart;
DROP VIEW IF EXISTS v_rival_chart_base;
CREATE VIEW v_rival_chart_base AS
SELECT
    rv.idx AS rival_idx,
    c.song_id, c.difficulty, c.play_side, c.chart_type, c.level, c.notes, c.bpm, c.bpm_min, c.bpm_max,
    s.title, s.title2, s.artist, s.genre, s.series_no,
    COALESCE(se.name, 'Ver.' || s.series_no) AS series_name,
    s.unlock_type, s.label, s.pack_item_id,
    1 AS unlocked, rs.lamp, g.grade, rs.ex_score,
    rs.miss_count, NULL AS pgreat, NULL AS great, NULL AS bad, NULL AS poor,
    NULL AS clear_count, rs.play_count, c.added_version, c.added_at,
    CASE
        WHEN s.listed = 0 THEN 'NOT DISPLAYED'
        WHEN rs.lamp IS NULL THEN 'NO PLAY'
        {rivalLampCase}
        ELSE 'NO PLAY'
    END AS clear_mark,
    CASE
        WHEN s.listed = 0 THEN 'NOT DISPLAYED'
        WHEN g.grade IS NULL OR g.grade = 'NP' THEN 'NO PLAY'
        WHEN c.notes > 0 AND rs.ex_score >= c.notes * 2 THEN 'MAX'
        ELSE g.grade
    END AS dj_level,
    CASE WHEN rs.ex_score > 0 THEN
        rs.ex_score * (100
            + CASE rs.lamp WHEN 'EC' THEN 5 WHEN 'NC' THEN 10 WHEN 'HC' THEN 20 WHEN 'EX' THEN 25
                           WHEN 'FC' THEN 30 WHEN 'PFC' THEN 30 ELSE 0 END
            + CASE g.grade WHEN 'A' THEN 10 WHEN 'AA' THEN 15 WHEN 'AAA' THEN 20 ELSE 0 END) / 10000.0
    END AS dj_point,
    cr.rate AS clear_rate,
    sc.ex_score AS my_ex_score,
    CASE
        WHEN s.listed = 0 THEN 'NOT DISPLAYED'
        WHEN sc.unlocked = 0 THEN 'LOCKED'
        WHEN sc.lamp IS NULL THEN 'NO PLAY'
        {lampCase}
        ELSE 'NO PLAY'
    END AS my_clear_mark
FROM chart c
JOIN song s ON s.song_id = c.song_id
JOIN rival rv ON rv.side = c.play_side
LEFT JOIN rival_score rs ON rs.side = rv.side AND rs.idx = rv.idx AND rs.song_id = c.song_id AND rs.difficulty = c.difficulty
LEFT JOIN (SELECT r2.side, r2.idx, r2.song_id, r2.difficulty,
        CASE
            WHEN r2.ex_score = 0 THEN CASE WHEN r2.lamp = 'NP' THEN 'NP' ELSE 'F' END
            WHEN c2.notes <= 0 THEN 'F'
            WHEN r2.ex_score * 9 >= c2.notes * 2 * 8 THEN 'AAA'
            WHEN r2.ex_score * 9 >= c2.notes * 2 * 7 THEN 'AA'
            WHEN r2.ex_score * 9 >= c2.notes * 2 * 6 THEN 'A'
            WHEN r2.ex_score * 9 >= c2.notes * 2 * 5 THEN 'B'
            WHEN r2.ex_score * 9 >= c2.notes * 2 * 4 THEN 'C'
            WHEN r2.ex_score * 9 >= c2.notes * 2 * 3 THEN 'D'
            WHEN r2.ex_score * 9 >= c2.notes * 2 * 2 THEN 'E'
            ELSE 'F'
        END AS grade
    FROM rival_score r2 JOIN chart c2 ON c2.song_id = r2.song_id AND c2.difficulty = r2.difficulty) g
    ON g.side = rv.side AND g.idx = rv.idx AND g.song_id = c.song_id AND g.difficulty = c.difficulty
LEFT JOIN score sc ON sc.song_id = c.song_id AND sc.difficulty = c.difficulty
LEFT JOIN series se ON se.series_no = s.series_no
LEFT JOIN clear_rate cr ON cr.song_id = c.song_id AND cr.difficulty = c.difficulty;

CREATE VIEW v_rival_chart AS
SELECT b.*,
    MAX(b.dj_point) OVER w AS song_dj_point,
    CASE WHEN b.dj_point IS NOT NULL
          AND ROW_NUMBER() OVER (PARTITION BY b.rival_idx, b.song_id, b.play_side ORDER BY b.dj_point DESC, b.difficulty) = 1
         THEN 1 ELSE 0 END AS is_song_best
FROM v_rival_chart_base b
WINDOW w AS (PARTITION BY b.rival_idx, b.song_id, b.play_side);");
            CreateAcView();
        }

        /// <summary>
        /// The select of v_chart_base. scoreJoin joins the scores as sc: the score table (every chart), or for the statistics as of a past day
        /// the TEMP table score_at (inner join: only the charts there were then)
        /// </summary>
        static string ChartBaseSelect(string lampCase, string scoreJoin) => $@"SELECT
    c.song_id, c.difficulty, c.play_side, c.chart_type, c.level, c.notes, c.bpm, c.bpm_min, c.bpm_max,
    s.title, s.title2, s.artist, s.genre, s.series_no,
    COALESCE(se.name, 'Ver.' || s.series_no) AS series_name,
    s.unlock_type, s.label, s.pack_item_id,
    sc.unlocked, sc.lamp, sc.grade, sc.ex_score, sc.miss_count, sc.pgreat, sc.great, sc.bad, sc.poor,
    sc.clear_count, sc.play_count, c.added_version, c.added_at,
    CASE
        WHEN s.listed = 0 THEN 'NOT DISPLAYED'
        WHEN sc.unlocked = 0 THEN 'LOCKED'
        WHEN sc.lamp IS NULL THEN 'NO PLAY'
        {lampCase}
        ELSE 'NO PLAY'
    END AS clear_mark,
    CASE
        WHEN s.listed = 0 THEN 'NOT DISPLAYED'
        WHEN sc.unlocked = 0 THEN 'LOCKED'
        WHEN sc.grade IS NULL OR sc.grade = 'NP' THEN 'NO PLAY'
        WHEN c.notes > 0 AND sc.ex_score >= c.notes * 2 THEN 'MAX'
        ELSE sc.grade
    END AS dj_level,
    CASE WHEN sc.ex_score > 0 THEN
        sc.ex_score * (100
            + CASE sc.lamp WHEN 'EC' THEN 5 WHEN 'NC' THEN 10 WHEN 'HC' THEN 20 WHEN 'EX' THEN 25
                           WHEN 'FC' THEN 30 WHEN 'PFC' THEN 30 ELSE 0 END
            + CASE sc.grade WHEN 'A' THEN 10 WHEN 'AA' THEN 15 WHEN 'AAA' THEN 20 ELSE 0 END) / 10000.0
    END AS dj_point,
    cr.rate AS clear_rate
FROM chart c
JOIN song s ON s.song_id = c.song_id
{scoreJoin} ON sc.song_id = c.song_id AND sc.difficulty = c.difficulty
LEFT JOIN series se ON se.series_no = s.series_no
LEFT JOIN clear_rate cr ON cr.song_id = c.song_id AND cr.difficulty = c.difficulty;";

        /// <summary>
        /// Condition on v_chart: my result against one rival on the chart. Charts where either side is NO PLAY (or LOCKED / NOT DISPLAYED for me)
        /// are never compared, like in the game. PERFECT counts as FULL COMBO (rival lamps have no PERFECT).
        /// </summary>
        /// <param name="clear">Comparison of my clear lamp with the rival's: "&gt; " win, "&lt; " lose, "= " draw, null: any</param>
        /// <param name="score">The same for the EX score</param>
        /// <param name="or">Both given: either of them (false: both)</param>
        public static string RivalOutcomeCondition(int rival, string clear, string score, bool or)
        {
            var parts = new List<string>();
            if (clear != null) { parts.Add($"{MyLampRank} {clear}{RivalLampRank}"); }
            if (score != null) { parts.Add($"COALESCE(v_chart.ex_score, 0) {score}rs.ex_score"); }
            var cmp = parts.Count == 0 ? "" : " AND (" + string.Join(or ? " OR " : " AND ", parts) + ")";
            return $"{MyLampRank} > 0 AND {RivalPlayed(rival, cmp)}";
        }

        /* ライバル比較's DJP: my song's DJ POINT (two decimals, as the game shows it) against the rival's (TEMP table rival_song_djp) */
        const string MyDjp = "ROUND(COALESCE(v_chart.song_dj_point, 0), 2)";

        static string RivalSongDjp(int rival, string more) =>
            $"EXISTS (SELECT 1 FROM rival_song_djp d WHERE d.idx = {rival} AND d.side = v_chart.play_side AND d.song_id = v_chart.song_id AND d.djp > 0{more})";

        /// <summary>
        /// Condition on v_chart against a rival on the songs' DJ POINT: theirsOnly → the rival has one and I don't; else both have one
        /// and (cmp "&gt; " / "&lt; " / "= ", null for any) mine compared with theirs
        /// </summary>
        public static string RivalDjpCondition(int rival, bool theirsOnly, string cmp) =>
            theirsOnly ? $"{MyDjp} = 0 AND {RivalSongDjp(rival, "")}"
                : $"{MyDjp} > 0 AND {RivalSongDjp(rival, cmp == null ? "" : $" AND {MyDjp} {cmp}d.djp")}";

        /// <summary>
        /// The DJP mode's charts (DJP対象譜面 in ライバル比較): each song's chart my DJ POINT comes from, and for a song only the rival has one,
        /// the rival's chart
        /// </summary>
        public static string RivalDjpScopeCondition(int rival) =>
            $"(is_song_best = 1 OR ({MyDjp} = 0 AND (v_chart.song_id, v_chart.difficulty) IN" +
            $" (SELECT d.song_id, d.difficulty FROM rival_song_djp d WHERE d.idx = {rival} AND d.side = v_chart.play_side AND d.djp > 0)))";

        /// <summary>
        /// The TEMP table rival_song_djp: every rival's DJ POINT of each song (the highest chart of the song on the side, as v_rival_chart),
        /// remade when the rivals' scores are read; the side's are also returned for the counts
        /// </summary>
        internal RivalCompare.SongDjps RefreshRivalSongDjps(string side)
        {
            Exec(@"CREATE TEMP TABLE IF NOT EXISTS rival_song_djp (idx INTEGER, side TEXT, song_id TEXT, difficulty TEXT, djp REAL,
                       lamp TEXT, dj_level TEXT, ex_score INTEGER, notes INTEGER, PRIMARY KEY (idx, side, song_id));
                   DELETE FROM rival_song_djp;
                   INSERT OR IGNORE INTO rival_song_djp
                       SELECT rival_idx, play_side, song_id, difficulty, ROUND(song_dj_point, 2), lamp, dj_level, ex_score, notes
                       FROM v_rival_chart WHERE is_song_best = 1;");
            var map = new RivalCompare.SongDjps();
            using var cmd = Command("SELECT idx, song_id, difficulty, djp, lamp, dj_level, ex_score, notes FROM rival_song_djp WHERE side = $side");
            Bind(cmd, ("$side", side));
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                map[(r.GetInt32(0), r.GetString(1))] = new RivalCompare.SongDjp(r.GetDouble(3), r.GetString(2), r.IsDBNull(4) ? null : r.GetString(4),
                    r.IsDBNull(5) ? "NO PLAY" : r.GetString(5), r.IsDBNull(6) ? 0 : r.GetInt32(6), r.IsDBNull(7) ? 0 : r.GetInt32(7));
            }
            return map;
        }

        /// <summary>Condition on v_chart: the rival played the chart and I didn't (NO PLAY, LOCKED or NOT DISPLAYED for me)</summary>
        public static string RivalTheirsOnlyCondition(int rival) => $"{MyLampRank} = 0 AND {RivalPlayed(rival, "")}";

        static readonly string MyLampRank = $"(CASE WHEN v_chart.clear_mark IN ('LOCKED', 'NOT DISPLAYED') THEN 0 ELSE {LampRank("v_chart.lamp")} END)";
        static readonly string RivalLampRank = $"({LampRank("rs.lamp")})";

        static string RivalPlayed(int rival, string more) =>
            $"EXISTS (SELECT 1 FROM rival_score rs WHERE rs.side = v_chart.play_side AND rs.idx = {rival}" +
            $" AND rs.song_id = v_chart.song_id AND rs.difficulty = v_chart.difficulty AND {RivalLampRank} > 0{more})";

        /// <summary>Lamp code → rank for comparing INFINITAS with the arcade (PERFECT counts as FULL COMBO: the arcade CSV has no PERFECT)</summary>
        static string LampRank(string column) =>
            $"CASE {column} WHEN 'F' THEN 1 WHEN 'AC' THEN 2 WHEN 'EC' THEN 3 WHEN 'NC' THEN 4 WHEN 'HC' THEN 5 WHEN 'EX' THEN 6 WHEN 'FC' THEN 7 WHEN 'PFC' THEN 7 ELSE 0 END";

        /// <summary>
        /// v_ac_chart: every INFINITAS chart (with the arcade chart of the matched song when it has one), then the arcade charts INFINITAS doesn't have.
        /// Has the columns of v_chart_base, so folder conditions work on it; level / series_no / title of arcade-only charts come from the CSV.
        ///   in_inf / in_ac       the chart exists on that side;  inf_hidden  INFINITAS chart is LOCKED or NOT DISPLAYED
        ///   song_in_inf / song_in_ac  the song exists on that side (a chart may exist on one side only, e.g. LEGGENDARIA)
        ///   inf_rank / ac_rank   lamp rank 0 (NO PLAY, LOCKED ...) .. 7 (FULL COMBO, PERFECT)
        ///   is_song_best         the INFINITAS chart the song's DJ POINT comes from (0 for arcade-only charts)
        ///   ac_ver               arcade version: every INFINITAS chart is repeated for each imported version, so always filter by it
        ///   ac_split             ac_split.reason of the chart: bundled / user / auto = INFINITAS and the arcade have different charts, so the
        ///                        INFINITAS row has no arcade chart (in_ac 0) and the arcade chart is an arcade-only row; same = not split
        /// </summary>
        void CreateAcView()
        {
            var types = string.Join(" ", Names.ChartTypes.Select(kv => $"WHEN '{kv.Key}' THEN '{kv.Value}'"));
            Exec($@"
/* Derived from ac-different-charts(.user).tsv and the arcade scores (RefreshAcSplits): no schema version, made again when missing */
CREATE TABLE IF NOT EXISTS ac_split (
    song_id     TEXT NOT NULL,
    difficulty  TEXT NOT NULL,
    reason      TEXT NOT NULL,     -- bundled / user / auto (arcade EX over notes x 2): split; same: the user says not split
    PRIMARY KEY (song_id, difficulty)
);
DROP VIEW IF EXISTS v_ac_chart;
CREATE VIEW v_ac_chart AS
SELECT c.song_id, c.difficulty, c.play_side, c.chart_type, c.level, c.notes, c.bpm, c.bpm_min, c.bpm_max,
    c.title, c.title2, c.artist, c.genre, c.series_no, c.series_name, c.unlock_type, c.label, c.pack_item_id,
    c.unlocked, c.lamp, c.grade, c.ex_score, c.miss_count, c.pgreat, c.great, c.bad, c.poor, c.clear_count, c.play_count,
    c.clear_mark, c.dj_level, c.dj_point, c.clear_rate, c.is_song_best,
    1 AS in_inf,
    CASE WHEN c.clear_mark IN ('LOCKED', 'NOT DISPLAYED') THEN 1 ELSE 0 END AS inf_hidden,
    CASE WHEN x.ac_title IS NULL THEN 0 ELSE 1 END AS in_ac,
    1 AS song_in_inf,
    CASE WHEN a.ac_title IS NULL THEN 0 ELSE 1 END AS song_in_ac,
    CASE WHEN c.clear_mark IN ('LOCKED', 'NOT DISPLAYED') THEN 0 ELSE {LampRank("c.lamp")} END AS inf_rank,
    CASE WHEN x.ac_title IS NULL THEN NULL ELSE {LampRank("x.lamp")} END AS ac_rank,
    a.ac_title, a.version AS ac_version, a.match AS ac_match,
    x.level AS ac_level, x.ex_score AS ac_ex_score, x.pgreat AS ac_pgreat, x.great AS ac_great,
    x.miss_count AS ac_miss_count, x.lamp AS ac_lamp, x.dj_level AS ac_dj_level,
    i.ac_ver, x.edited_at AS ac_edited_at,
    CASE WHEN x0.ac_title IS NULL THEN NULL ELSE sp.reason END AS ac_split
FROM v_chart c
JOIN ac_import i ON i.side = c.play_side
LEFT JOIN ac_song a ON a.ac_ver = i.ac_ver AND a.side = c.play_side AND a.song_id = c.song_id
LEFT JOIN ac_split sp ON sp.song_id = c.song_id AND sp.difficulty = c.difficulty
LEFT JOIN ac_score x0 ON x0.ac_ver = a.ac_ver AND x0.side = a.side AND x0.ac_title = a.ac_title AND x0.difficulty = c.difficulty
LEFT JOIN ac_score x ON x.ac_ver = a.ac_ver AND x.side = a.side AND x.ac_title = a.ac_title AND x.difficulty = c.difficulty
    AND (sp.reason IS NULL OR sp.reason = 'same')
UNION ALL
SELECT a.song_id, x.difficulty, a.side, CASE substr(x.difficulty, 3, 1) {types} END, x.level, NULL, NULL, NULL, NULL,
    COALESCE(s.title, a.ac_title), s.title2, COALESCE(s.artist, a.artist), COALESCE(s.genre, a.genre),
    COALESCE(s.series_no, a.series_no, -1), COALESCE(se.name, a.version), s.unlock_type, s.label, s.pack_item_id,
    NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL,
    NULL, NULL, NULL, NULL, 0,
    0, 0, 1,
    CASE WHEN s.song_id IS NULL THEN 0 ELSE 1 END, 1,
    NULL, {LampRank("x.lamp")},
    a.ac_title, a.version, a.match,
    x.level, x.ex_score, x.pgreat, x.great, x.miss_count, x.lamp, x.dj_level,
    a.ac_ver, x.edited_at,
    CASE WHEN c2.song_id IS NULL THEN NULL ELSE sp.reason END
FROM ac_song a
JOIN ac_score x ON x.ac_ver = a.ac_ver AND x.side = a.side AND x.ac_title = a.ac_title
LEFT JOIN song s ON s.song_id = a.song_id
LEFT JOIN series se ON se.series_no = COALESCE(s.series_no, a.series_no)
LEFT JOIN chart c2 ON c2.song_id = a.song_id AND c2.difficulty = x.difficulty
LEFT JOIN ac_split sp ON sp.song_id = a.song_id AND sp.difficulty = x.difficulty AND sp.reason <> 'same'
WHERE c2.song_id IS NULL OR sp.song_id IS NOT NULL;");
        }
        #endregion

        #region Sync from core
        /// <param name="gameVersion">The core's game version (P2D:J:B:A:yyyymmddnn): songs and charts not in the database yet are recorded
        /// as added in it, except on the first sync (an empty database), where nothing is known about when they were added</param>
        public void SaveSongsAndCharts(IEnumerable<SongDto> songs, IEnumerable<ChartDto> charts, string gameVersion)
        {
            var now = DateTime.UtcNow.ToString("o");
            using var tx = conn.BeginTransaction();
            bool firstSync;
            using (var cmd = Command("SELECT NOT EXISTS (SELECT 1 FROM chart)", tx)) { firstSync = Convert.ToInt64(cmd.ExecuteScalar()) == 1; }
            var addedVersion = firstSync ? null : Names.GameVersionNumber(gameVersion) ?? "";
            var addedAt = firstSync ? null : now;
            using (var cmd = Command(@"INSERT INTO song (song_id, title, title2, artist, genre, series_no, unlock_type, label, updated_at, listed, pack_item_id, title_reading, artist_reading, added_version, added_at)
                VALUES ($id, $t, $t2, $a, $g, $s, $u, $l, $now, $listed, $pack, $tr, $ar, $av, $aa)
                ON CONFLICT (song_id) DO UPDATE SET title = excluded.title, title2 = excluded.title2, artist = excluded.artist,
                    genre = excluded.genre, series_no = excluded.series_no, unlock_type = excluded.unlock_type,
                    label = excluded.label, updated_at = excluded.updated_at, listed = excluded.listed, pack_item_id = excluded.pack_item_id,
                    title_reading = COALESCE(excluded.title_reading, song.title_reading), artist_reading = COALESCE(excluded.artist_reading, song.artist_reading)", tx))
            {
                foreach (var s in songs)
                {
                    Bind(cmd, ("$id", s.Id), ("$t", s.Title ?? ""), ("$t2", s.Title2), ("$a", s.Artist), ("$g", s.Genre),
                        ("$s", s.Folder), ("$u", s.UnlockType), ("$l", s.Label), ("$now", now),
                        ("$listed", s.Listed.HasValue ? (s.Listed.Value ? 1 : 0) : (object)null), ("$pack", s.PackItemId),
                        ("$tr", s.TitleReading), ("$ar", s.ArtistReading), ("$av", addedVersion), ("$aa", addedAt));
                    cmd.ExecuteNonQuery();
                }
            }
            using (var cmd = Command(@"INSERT INTO chart (song_id, difficulty, play_side, chart_type, level, notes, bpm, bpm_min, bpm_max, added_version, added_at)
                VALUES ($id, $d, $side, $type, $lv, $n, $bpm, $min, $max, $av, $aa)
                ON CONFLICT (song_id, difficulty) DO UPDATE SET level = excluded.level, notes = excluded.notes,
                    bpm = excluded.bpm, bpm_min = excluded.bpm_min, bpm_max = excluded.bpm_max", tx))
            {
                foreach (var c in charts)
                {
                    var (bpm, min, max) = ParseBpm(c.Bpm);
                    Bind(cmd, ("$id", c.SongId), ("$d", c.Difficulty), ("$side", c.Difficulty[..2]),
                        ("$type", Names.ChartTypes.GetValueOrDefault(c.Difficulty[2], c.Difficulty)),
                        ("$lv", c.Level), ("$n", c.Notes), ("$bpm", bpm), ("$min", min), ("$max", max), ("$av", addedVersion), ("$aa", addedAt));
                    cmd.ExecuteNonQuery();
                }
            }
            /* Make sure every series number has a name and a folder */
            Exec("INSERT OR IGNORE INTO series (series_no, name) SELECT DISTINCT series_no, 'Ver.' || series_no FROM song", tx);
            var seriesList = new List<(int no, string name)>();
            using (var cmd = Command("SELECT series_no, name FROM series WHERE series_no IN (SELECT series_no FROM song) ORDER BY series_no", tx))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) { seriesList.Add((r.GetInt32(0), r.GetString(1))); }
            }
            foreach (var (no, name) in seriesList)
            {
                AddFolder(tx, GroupSeries, name, no, $"series_no = {no}");
            }
            /* Song pack folders: every pack in Names (game order), then packs the game has but Names doesn't know yet */
            var packs = new List<string>();
            using (var cmd = Command("SELECT DISTINCT pack_item_id FROM song WHERE pack_item_id IS NOT NULL ORDER BY pack_item_id", tx))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) { packs.Add(r.GetString(0)); }
            }
            if (packs.Count > 0)
            {
                for (int i = 0; i < Names.Packs.Length; i++)
                {
                    AddFolder(tx, GroupPack, Names.Packs[i].name, i, $"pack_item_id = '{Names.Packs[i].itemId}'");
                }
                foreach (var id in packs.Where(p => !Names.Packs.Any(k => k.itemId == p)))
                {
                    AddFolder(tx, GroupPack, "楽曲パック " + id, 1000 + packs.IndexOf(id), $"pack_item_id = '{id.Replace("'", "''")}'");
                }
            }
            tx.Commit();
        }

        /// <param name="infinitasId">The core's player: the changed bests are added to score_history (null: not recorded)</param>
        public void SaveScores(IReadOnlyCollection<ScoreDto> scores, string infinitasId)
        {
            var now = DateTime.UtcNow.ToString("o");
            using var tx = conn.BeginTransaction();
            using var cmd = Command(@"INSERT INTO score (song_id, difficulty, unlocked, lamp, grade, ex_score, miss_count, pgreat, great, bad, poor, updated_at, clear_count, play_count)
                SELECT $id, $d, $u, $lamp, $grade, $ex, $miss, $pg, $gr, $bad, $poor, $now, $cc, $pc
                WHERE EXISTS (SELECT 1 FROM chart WHERE song_id = $id AND difficulty = $d)
                ON CONFLICT (song_id, difficulty) DO UPDATE SET unlocked = excluded.unlocked, lamp = excluded.lamp,
                    grade = excluded.grade, ex_score = excluded.ex_score, miss_count = excluded.miss_count,
                    pgreat = excluded.pgreat, great = excluded.great, bad = excluded.bad, poor = excluded.poor,
                    updated_at = excluded.updated_at, clear_count = excluded.clear_count, play_count = excluded.play_count", tx);
            foreach (var s in scores)
            {
                Bind(cmd, ("$id", s.SongId), ("$d", s.Difficulty), ("$u", s.Unlocked ? 1 : 0), ("$lamp", s.Lamp),
                    ("$grade", s.Grade), ("$ex", s.ExScore), ("$miss", s.MissCount), ("$pg", s.PGreat), ("$gr", s.Great),
                    ("$bad", s.Bad), ("$poor", s.Poor), ("$now", now), ("$cc", s.ClearCount), ("$pc", s.PlayCount));
                cmd.ExecuteNonQuery();
            }
            RecordHistory(scores, infinitasId, tx);
            RefineHistoryTimes(tx);
            tx.Commit();
            asOfFilled = null;
        }

        /// <summary>Replace all the game's rivals and their scores (the core sends the whole set). CSV rivals (idx 100 and up) are kept</summary>
        public void SaveRivals(IReadOnlyCollection<RivalDto> rivals, IReadOnlyCollection<RivalScoreDto> scores)
        {
            var now = DateTime.UtcNow.ToString("o");
            using var tx = conn.BeginTransaction();
            Exec($"DELETE FROM rival_score WHERE idx < {CsvRivalBase}", tx);
            Exec($"DELETE FROM rival WHERE idx < {CsvRivalBase}", tx);
            using (var cmd = Command(@"INSERT INTO rival (side, idx, infinitas_id, dj_name, pref_id, grade_sp, grade_dp, updated_at)
                VALUES ($s, $i, $id, $n, $p, $gs, $gd, $now)", tx))
            {
                foreach (var r in rivals)
                {
                    Bind(cmd, ("$s", r.Side), ("$i", r.Index), ("$id", r.InfinitasId), ("$n", r.DjName), ("$p", r.PrefId),
                        ("$gs", r.GradeSp), ("$gd", r.GradeDp), ("$now", now));
                    cmd.ExecuteNonQuery();
                }
            }
            using (var cmd = Command("INSERT OR REPLACE INTO rival_score (side, idx, song_id, difficulty, ex_score, lamp) VALUES ($s, $i, $id, $d, $ex, $l)", tx))
            {
                foreach (var s in scores)
                {
                    Bind(cmd, ("$s", s.Side), ("$i", s.Index), ("$id", s.SongId), ("$d", s.Difficulty), ("$ex", s.ExScore), ("$l", s.Lamp));
                    cmd.ExecuteNonQuery();
                }
            }
            tx.Commit();
        }

        /// <summary>Replace all clear rates (the core sends the whole set)</summary>
        /// <summary>Replace the favorites (MY FAVORITE) with the core's</summary>
        public void SaveFavorites(FavoritesDto favorites)
        {
            using var tx = conn.BeginTransaction();
            Exec("DELETE FROM favorite", tx);
            using (var cmd = Command("INSERT OR IGNORE INTO favorite (play_side, song_id) VALUES ($s, $id)", tx))
            {
                foreach (var (side, ids) in new[] { ("SP", favorites.Sp), ("DP", favorites.Dp) })
                {
                    foreach (var id in ids ?? new List<string>())
                    {
                        Bind(cmd, ("$s", side), ("$id", id));
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            tx.Commit();
        }

        public void SaveClearRates(IReadOnlyCollection<ClearRateDto> rates)
        {
            if (rates.Count == 0) { return; } /* Core couldn't read them: keep the last known rates */
            var now = DateTime.UtcNow.ToString("o");
            using var tx = conn.BeginTransaction();
            Exec("DELETE FROM clear_rate", tx);
            using var cmd = Command("INSERT INTO clear_rate (song_id, difficulty, rate, updated_at) VALUES ($id, $d, $r, $now)", tx);
            foreach (var c in rates)
            {
                Bind(cmd, ("$id", c.SongId), ("$d", c.Difficulty), ("$r", c.Rate), ("$now", now));
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }

        /// <summary>"075~150" → ("75~150", 75, 150)</summary>
        static (string text, int? min, int? max) ParseBpm(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) { return (null, null, null); }
            var parts = raw.Split('~').Select(p => int.TryParse(p, out var v) ? v : (int?)null).ToArray();
            if (parts.Length == 2 && parts[0].HasValue && parts[1].HasValue)
            {
                return ($"{parts[0]}~{parts[1]}", parts[0], parts[1]);
            }
            if (parts.Length == 1 && parts[0].HasValue)
            {
                return (parts[0].ToString(), parts[0], parts[0]);
            }
            return (raw, null, null);
        }
        #endregion

        #region Queries
        /// <param name="condition">Extra SQL expression on the view every counted chart must meet (e.g. a rival comparison filter), null for none</param>
        /// <param name="lamps">Also the folder lamps (FolderInfo.Lamp / DjRank)</param>
        /// <param name="asOf">Statistics as of a past day (my scores only), null for now</param>
        /// <param name="plugins">Also the plugins' folder groups (not for the HTML export: their data is the plugins' own)</param>
        /// <param name="counted">false: the folders only, not counted (quick: the tree's names while it is counted)</param>
        /// <param name="danPlayer">曲スコア一覧 with 段位Gクリア on (my scores only): the player whose plays make the 段位Gクリア folder, null for none</param>
        public List<FolderGroupInfo> GetFolderTree(string playSide, int? rival = null, string condition = null, bool lamps = false, AsOf asOf = null, bool plugins = true,
            bool counted = true, string danPlayer = null)
        {
            if (!counted) { return GetFolderTree(playSide, null, null, rival, plugins: plugins, counted: false, danPlayer: danPlayer); }
            var (from, filter) = Source(playSide, rival, asOf);
            if (condition != null) { filter += $" AND ({condition})"; }
            return GetFolderTree(playSide, from, filter, rival, lamps, plugins, danPlayer: danPlayer, danBefore: asOf?.Utc);
        }

        /// <summary>Folder id of the 段位Gクリア folder (not in the folder table: made by GetFolderTree)</summary>
        public const int DanClearFolderId = -3;
        public const string DanClearName = "段位Gクリア";

        /// <summary>
        /// Condition on v_chart: a chart the game shows NO PLAY / FAILED that the player survived to the end on a DAN gauge (the game keeps
        /// no lamp for it; the play has the lamp NO PLAY, a score and a miss count, like 自己ベスト更新's 段位Gクリア). DOUBLE BATTLE,
        /// H-RANDOM and the premium options aside
        /// </summary>
        public static string DanClearCondition(string infinitasId, DateTime? beforeUtc = null) =>
            $"clear_mark IN ('NO PLAY', 'FAILED') AND (song_id, difficulty) IN ({DanPlaysSelect(infinitasId, beforeUtc)})";

        /// <summary>The charts (song_id, difficulty) of the player's plays survived to the end on a DAN gauge (before a time: 統計's 時点)</summary>
        static string DanPlaysSelect(string infinitasId, DateTime? beforeUtc) =>
            "SELECT song_id, difficulty FROM play" +
            $" WHERE infinitas_id = '{(infinitasId ?? "").Replace("'", "''")}' AND COALESCE(lamp, 'NP') = 'NP' AND COALESCE(premature_end, 0) = 0" +
            " AND ex_score > 0 AND miss_count IS NOT NULL AND COALESCE(gauge, '') <> 'EROSION'" +
            " AND COALESCE(battle, 0) = 0 AND COALESCE(hran, 0) = 0 AND special IS NULL" +
            (beforeUtc is DateTime t ? $" AND played_at < '{t.ToUniversalTime():yyyy-MM-ddTHH:mm:ss.fffZ}'" : "");

        /// <summary>
        /// 統計 with 段位Gクリア on: the rows of the player's 段位Gクリア (NO PLAY / FAILED, a DAN gauge play before the day's end when
        /// as of a past day) get the clear mark 段位Gクリア (DanClearName), counted between ASSIST CLEAR and FAILED
        /// </summary>
        public void MarkDanClearMarks(IEnumerable<ChartRow> rows, string infinitasId, DateTime? beforeUtc)
        {
            var set = new HashSet<(string, string)>();
            using (var cmd = Command(DanPlaysSelect(infinitasId, beforeUtc)))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) { set.Add((r.GetString(0), r.GetString(1))); }
            }
            foreach (var row in rows)
            {
                if (row.ClearMark is "NO PLAY" or "FAILED" && set.Contains((row.SongId, row.Difficulty))) { row.ClearMark = DanClearName; }
            }
        }

        /// <summary>The charts (song id, difficulty) of the player's 段位Gクリア (DanClearCondition) on both sides</summary>
        public HashSet<(string song, string diff)> GetDanClears(string infinitasId)
        {
            using var cmd = Command($"SELECT song_id, difficulty FROM v_chart WHERE {DanClearCondition(infinitasId)}");
            using var r = cmd.ExecuteReader();
            var set = new HashSet<(string, string)>();
            while (r.Read()) { set.Add((r.GetString(0), r.GetString(1))); }
            return set;
        }


        /// <summary>
        /// 曲スコア一覧's GD: the game keeps no judge breakdown of the bests, and the PG / GR shown come from the play of the best EX
        /// (bestdetail.json) while BAD / POOR may come from another play, and POOR has the empty POORs. So the GOOD of the player's
        /// latest play of the chart with the same PG and GR (DOUBLE BATTLE and H-RANDOM aside); none when no such play is kept
        /// </summary>
        public void FillGoods(IEnumerable<ChartRow> rows, string infinitasId)
        {
            using var cmd = Command(@"SELECT song_id, difficulty, pgreat, great, good FROM play
                WHERE infinitas_id = $id AND pgreat IS NOT NULL AND great IS NOT NULL AND good IS NOT NULL
                  AND COALESCE(battle, 0) = 0 AND COALESCE(hran, 0) = 0
                ORDER BY played_at");
            Bind(cmd, ("$id", infinitasId ?? ""));
            using var r = cmd.ExecuteReader();
            var map = new Dictionary<(string, string, int, int), int>();
            while (r.Read()) { map[(r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetInt32(3))] = r.GetInt32(4); }
            foreach (var row in rows)
            {
                row.Good = row.PGreat is int pg && row.Great is int gr && map.TryGetValue((row.SongId, row.Difficulty, pg, gr), out var gd) ? gd : null;
            }
        }

        /// <summary>
        /// Song and chart information that is not play data, for lists of plays (the 自己ベスト更新 tab's extra columns), by song and
        /// difficulty: one scan of the charts, without the scores
        /// </summary>
        public Dictionary<(string song, string diff), ChartInfo> GetChartInfos()
        {
            using var cmd = Command(@"SELECT c.song_id, c.difficulty, s.artist, c.bpm, c.bpm_max, s.series_no,
                    COALESCE(se.name, 'Ver.' || s.series_no), cr.rate, c.added_version
                FROM chart c
                JOIN song s ON s.song_id = c.song_id
                LEFT JOIN series se ON se.series_no = s.series_no
                LEFT JOIN clear_rate cr ON cr.song_id = c.song_id AND cr.difficulty = c.difficulty");
            using var r = cmd.ExecuteReader();
            var map = new Dictionary<(string, string), ChartInfo>();
            while (r.Read())
            {
                map[(r.GetString(0), r.GetString(1))] = new ChartInfo
                {
                    Artist = r.IsDBNull(2) ? "" : r.GetString(2),
                    Bpm = r.IsDBNull(3) ? "" : r.GetString(3),
                    BpmMax = r.IsDBNull(4) ? 0 : r.GetInt32(4),
                    SeriesNo = r.GetInt32(5),
                    SeriesName = r.GetString(6),
                    ClearRate = r.IsDBNull(7) ? null : r.GetDouble(7),
                    AddedVersion = r.IsDBNull(8) ? null : r.GetString(8),
                };
            }
            return map;
        }

        /// <summary>Sets each play's Chart (the song information of the lists' extra columns)</summary>
        public void AttachCharts(IEnumerable<PlayRow> plays)
        {
            var infos = GetChartInfos();
            foreach (var p in plays) { p.Chart = infos.GetValueOrDefault((p.SongId, p.Difficulty)); }
        }

        /// <summary>Sets each AC comparison row's Chart (the INF chart's song information)</summary>
        public void AttachCharts(IEnumerable<AcChartRow> rows)
        {
            var infos = GetChartInfos();
            foreach (var r in rows) { r.Chart = infos.GetValueOrDefault((r.SongId, r.Difficulty)); }
        }
        /// <summary>The player of the kept scores: the core's current one, else the only one with plays (null when unknown)</summary>
        public string ScorePlayer(string current)
        {
            if (current != null) { return current; }
            var players = GetPlayers();
            return players.Count == 1 ? players[0] : null;
        }

        /// <summary>Every chart of the side as one folder (count and, with lamps, the folder lamp), for the 全曲 node of the tree</summary>
        public FolderInfo GetAllFolder(string name, string playSide, int? rival = null, string condition = null, bool lamps = false)
        {
            var (from, filter) = Source(playSide, rival, null);
            if (condition != null) { filter += $" AND ({condition})"; }
            var all = new FolderInfo { FolderId = 0, Name = name, Condition = "1 = 1" };
            CountFolders(new List<FolderInfo> { all }, playSide, from, filter, rival, lamps);
            return all;
        }

        /// <summary>
        /// Condition on the player's view (v_chart / v_rival_chart) for the charts a scope shows:
        /// "all" every chart (null), "top" each song's highest chart of the side (LEGGENDARIA if it has one, else ANOTHER ...),
        /// "djp" each song's chart with the highest DJ POINT now (is_song_best), or one difficulty ("SPA")
        /// </summary>
        public static string ChartScopeCondition(string scope, int? rival, string playSide = null)
        {
            if (scope == null || scope == "all") { return null; }
            if (scope == "djp") { return "is_song_best = 1"; } /* the chart the song's DJ POINT comes from */
            if (scope != "top") { return $"difficulty = '{scope}'"; }
            var from = DoubleBattle.IsDb(playSide) ? "v_db_chart" : Source(rival).from;
            /* The order B N H A L is the 3rd letter of the difficulty. chart has only the charts that exist (DB: the SP charts) */
            var side = DoubleBattle.IsDb(playSide) ? "'SP'" : $"{from}.play_side";
            return $"difficulty = (SELECT c2.difficulty FROM chart c2 WHERE c2.song_id = {from}.song_id AND c2.play_side = {side}" +
                   " ORDER BY instr('BNHAL', substr(c2.difficulty, 3, 1)) DESC LIMIT 1)";
        }

        /// <summary>Clear mark → folder lamp rank: 0 NO PLAY, 1 FAILED .. 7 FULL COMBO (PERFECT counts as FULL COMBO, as everywhere else)</summary>
        static readonly string LampRankOfMark =
            "CASE clear_mark WHEN 'FAILED' THEN 1 WHEN 'ASSIST CLEAR' THEN 2 WHEN 'EASY CLEAR' THEN 3 WHEN 'CLEAR' THEN 4 WHEN 'HARD CLEAR' THEN 5" +
            " WHEN 'EXHARD CLEAR' THEN 6 WHEN 'FULLCOMBO CLEAR' THEN 7 WHEN 'PERFECT CLEAR' THEN 7 ELSE 0 END";

        /// <summary>
        /// DJ LEVEL → folder rank: 0 NO PLAY, 1 F .. 7 AA, 8 AAA, 9 AAA past the half way to MAX ("MAX-", EX ≥ 17/18 of the maximum), 10 MAX
        /// </summary>
        static readonly string DjRankOfLevel =
            "CASE dj_level " + string.Concat(Names.DjLevels.Skip(3).Take(7).Select((l, i) => $"WHEN '{l}' THEN {i + 1} ")) +
            "WHEN 'AAA' THEN CASE WHEN notes > 0 AND ex_score * 18 >= notes * 2 * 17 THEN 9 ELSE 8 END WHEN 'MAX' THEN 10 ELSE 0 END";

        /// <summary>The charts a folder lamp counts: not LOCKED / NOT DISPLAYED (like the game, and the statistics without 未解禁を含める)</summary>
        const string LampCounts = "clear_mark NOT IN ('LOCKED', 'NOT DISPLAYED')";

        /// <param name="filter">"AND ..." on the view, or ""</param>
        List<FolderGroupInfo> GetFolderTree(string playSide, string from, string filter, int? rival, bool lamps = false, bool plugins = true, bool counted = true,
            string danPlayer = null, DateTime? danBefore = null)
        {
            var groups = new List<FolderGroupInfo>();
            using (var cmd = Command("SELECT group_id, name FROM folder_group ORDER BY sort_order"))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) { groups.Add(new FolderGroupInfo { GroupId = r.GetInt32(0), Name = r.GetString(1) }); }
            }
            foreach (var g in groups)
            {
                using (var cmd = Command("SELECT folder_id, name, condition FROM folder WHERE group_id = $g ORDER BY sort_order, name"))
                {
                    Bind(cmd, ("$g", g.GroupId));
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        g.Folders.Add(new FolderInfo { FolderId = r.GetInt32(0), Name = r.GetString(1), Condition = r.GetString(2) });
                    }
                }
            }
            var unpurchased = GetUnpurchasedPacks();
            foreach (var f in groups.Where(g => g.GroupId == GroupPack).SelectMany(g => g.Folders))
            {
                var m = System.Text.RegularExpressions.Regex.Match(f.Condition ?? "", @"^pack_item_id = '([^']*)'$");
                f.NotPurchased = m.Success && unpurchased.Contains(m.Groups[1].Value);
            }
            /* 段位Gクリア between FAILED and ASSIST CLEAR, its charts out of NO PLAY / FAILED */
            FolderInfo dan = null;
            if (danPlayer != null && rival == null && groups.FirstOrDefault(g => g.GroupId == GroupClearMark) is FolderGroupInfo marks)
            {
                var danCondition = DanClearCondition(danPlayer, danBefore);
                foreach (var f in marks.Folders.Where(f => f.Condition is "clear_mark = 'NO PLAY'" or "clear_mark = 'FAILED'"))
                {
                    f.Condition = $"{f.Condition} AND NOT ({danCondition})";
                }
                int at = marks.Folders.FindIndex(f => f.Condition.StartsWith("clear_mark = 'FAILED'"));
                dan = new FolderInfo { FolderId = DanClearFolderId, Name = DanClearName, Condition = danCondition };
                marks.Folders.Insert(at < 0 ? marks.Folders.Count : at + 1, dan);
            }
            if (plugins) { groups.AddRange(Plugins.PluginHost.FolderGroups(conn, playSide)); }
            if (!counted) { return groups; }
            CountFolders(groups.SelectMany(g => g.Folders).ToList(), playSide, from, filter, rival, lamps);
            if (dan != null) { dan.Lamp = null; } /* the folder lamps know no 段位Gクリア: none rather than FAILED's */
            return groups;
        }

        /// <summary>
        /// Count every folder in one scan of the view (one query per folder took seconds per tree with real data).
        /// Falls back to one query per folder when a condition is broken, which then gets -1.
        /// With lamps, also the lowest clear lamp and DJ LEVEL of each folder's charts (LOCKED / NOT DISPLAYED aside) in the same scan.
        /// </summary>
        void CountFolders(List<FolderInfo> folders, string playSide, string from, string filter, int? rival, bool lamps)
        {
            if (folders.Count == 0) { return; }
            string Columns(string condition) =>
                $"COALESCE(SUM(CASE WHEN ({condition}) THEN 1 ELSE 0 END), 0)" + (lamps
                    ? $", MIN(CASE WHEN ({condition}) AND {LampCounts} THEN {LampRankOfMark} END)" +
                      $", MIN(CASE WHEN ({condition}) AND {LampCounts} THEN {DjRankOfLevel} END)"
                    : "");
            int width = lamps ? 3 : 1;
            void Read(FolderInfo f, SqliteDataReader r, int at)
            {
                f.Count = r.GetInt32(at);
                if (!lamps) { return; }
                f.Lamp = r.IsDBNull(at + 1) ? null : r.GetInt32(at + 1);
                f.DjRank = r.IsDBNull(at + 2) ? null : r.GetInt32(at + 2);
            }
            try
            {
                var sums = string.Join(", ", folders.Select(f => Columns(f.Condition)));
                using var cmd = Command($"SELECT {sums} FROM {from} WHERE play_side = $side {filter}");
                Bind(cmd, ("$side", playSide), ("$rival", rival));
                using var r = cmd.ExecuteReader();
                r.Read();
                for (int i = 0; i < folders.Count; i++) { Read(folders[i], r, i * width); }
                return;
            }
            catch (SqliteException)
            {
                /* Some condition is broken: count one by one to find it */
            }
            foreach (var f in folders)
            {
                try
                {
                    using var cmd = Command($"SELECT {Columns(f.Condition)} FROM {from} WHERE play_side = $side {filter}");
                    Bind(cmd, ("$side", playSide), ("$rival", rival));
                    using var r = cmd.ExecuteReader();
                    r.Read();
                    Read(f, r, 0);
                }
                catch (SqliteException)
                {
                    f.Count = -1; /* Broken condition */
                }
            }
        }

        /// <summary>The view and filter for a player: v_chart for me, v_rival_chart (same columns) for a rival</summary>
        static (string from, string filter) Source(int? rival) =>
            rival == null ? ("v_chart", "") : ("v_rival_chart", "AND rival_idx = $rival");

        /// <summary>As Source, or the TEMP view v_chart_at (same columns as v_chart) filled for a past day</summary>
        (string from, string filter) Source(string playSide, int? rival, AsOf asOf)
        {
            if (DoubleBattle.IsDb(playSide))
            {
                /* DOUBLE BATTLE: my bests from the plays (no rivals) */
                FillDb(asOf);
                return ("v_db_chart", "");
            }
            if (asOf == null) { return Source(rival); }
            FillAsOf(asOf);
            return ("v_chart_at", "");
        }

        /// <param name="condition">SQL expression on v_chart, null for all charts</param>
        /// <param name="rival">Rival index of the play side, null for my own scores</param>
        /// <param name="asOf">My scores as of a past day (rival is then ignored), null for now</param>
        public List<ChartRow> GetCharts(string playSide, string condition, int? rival = null, AsOf asOf = null) =>
            QueryCharts(playSide, condition, rival, asOf, null).rows;

        /// <summary>
        /// The charts of each folder (統計's bars: a group's folders as rows) from one scan of the view, like CountFolders. The result
        /// has one list per folder in the same order; a folder with a broken condition (Count -1 from GetFolderTree) gets none.
        /// Falls back to one query per folder when the scan fails
        /// </summary>
        public List<List<ChartRow>> GetChartsInFolders(string playSide, IReadOnlyList<FolderInfo> folders, int? rival = null, AsOf asOf = null)
        {
            var result = folders.Select(_ => new List<ChartRow>()).ToList();
            var ok = Enumerable.Range(0, folders.Count).Where(i => folders[i].Count >= 0).ToList();
            if (ok.Count == 0) { return result; }
            try
            {
                var any = string.Join(" OR ", ok.Select(i => $"({folders[i].Condition})"));
                var (rows, flags) = QueryCharts(playSide, any, rival, asOf, ok.Select(i => folders[i].Condition).ToList());
                for (int n = 0; n < rows.Count; n++)
                {
                    for (int k = 0; k < ok.Count; k++) { if (flags[n][k]) { result[ok[k]].Add(rows[n]); } }
                }
                return result;
            }
            catch (SqliteException)
            {
                /* Some condition is broken: one by one */
            }
            foreach (var i in ok)
            {
                try { result[i] = GetCharts(playSide, folders[i].Condition, rival, asOf); } catch (SqliteException) { /* none */ }
            }
            return result;
        }

        /// <param name="flagConditions">With conditions, also whether each row meets each of them (one bool per condition)</param>
        (List<ChartRow> rows, List<bool[]> flags) QueryCharts(string playSide, string condition, int? rival, AsOf asOf, List<string> flagConditions)
        {
            if (asOf != null || DoubleBattle.IsDb(playSide)) { rival = null; }
            var (from, filter) = Source(playSide, rival, asOf);
            var mine = rival == null ? "NULL AS my_ex_score, NULL AS my_clear_mark" : "my_ex_score, my_clear_mark";
            var extra = flagConditions == null ? "" : string.Concat(flagConditions.Select(c => $", CASE WHEN ({c}) THEN 1 ELSE 0 END"));
            var sql = $@"SELECT song_id, difficulty, play_side, chart_type, level, notes, bpm, bpm_max, title, artist, genre,
                    series_no, series_name, clear_mark, dj_level, ex_score, miss_count, pgreat, great, bad, poor,
                    dj_point, song_dj_point, is_song_best, clear_rate, {mine}, clear_count, play_count, added_version, pack_item_id{extra}
                FROM {from} WHERE play_side = $side {filter} {(condition == null ? "" : $"AND ({condition})")}
                ORDER BY title COLLATE NOCASE, difficulty";
            using var cmd = Command(sql);
            Bind(cmd, ("$side", playSide), ("$rival", rival));
            var unpurchased = GetUnpurchasedPacks();
            using var r = cmd.ExecuteReader();
            var rows = new List<ChartRow>();
            var flags = flagConditions == null ? null : new List<bool[]>();
            while (r.Read())
            {
                if (flags != null)
                {
                    var f = new bool[flagConditions.Count];
                    for (int i = 0; i < f.Length; i++) { f[i] = r.GetInt32(31 + i) == 1; }
                    flags.Add(f);
                }
                rows.Add(new ChartRow
                {
                    SongId = r.GetString(0),
                    Difficulty = r.GetString(1),
                    PlaySide = r.GetString(2),
                    ChartType = r.GetString(3),
                    Level = r.GetInt32(4),
                    Notes = r.GetInt32(5),
                    Bpm = r.IsDBNull(6) ? "" : r.GetString(6),
                    BpmMax = r.IsDBNull(7) ? 0 : r.GetInt32(7),
                    Title = r.GetString(8),
                    Artist = r.IsDBNull(9) ? "" : r.GetString(9),
                    Genre = r.IsDBNull(10) ? "" : r.GetString(10),
                    SeriesNo = r.GetInt32(11),
                    SeriesName = r.GetString(12),
                    ClearMark = r.GetString(13),
                    DjLevel = r.GetString(14),
                    ExScore = NullableInt(r, 15),
                    MissCount = NullableInt(r, 16),
                    PGreat = NullableInt(r, 17),
                    Great = NullableInt(r, 18),
                    Bad = NullableInt(r, 19),
                    Poor = NullableInt(r, 20),
                    DjPoint = r.IsDBNull(21) ? null : r.GetDouble(21),
                    SongDjPoint = r.IsDBNull(22) ? null : r.GetDouble(22),
                    IsSongBest = r.GetInt32(23) == 1,
                    ClearRate = r.IsDBNull(24) ? null : r.GetDouble(24),
                    MyExScore = NullableInt(r, 25),
                    MyClearMark = r.IsDBNull(26) ? null : r.GetString(26),
                    ClearCount = NullableInt(r, 27),
                    PlayCount = NullableInt(r, 28),
                    AddedVersion = r.IsDBNull(29) ? null : r.GetString(29),
                    PackNotPurchased = !r.IsDBNull(30) && unpurchased.Contains(r.GetString(30)),
                });
            }
            return (rows, flags);
        }

        /// <summary>
        /// Song packs the player hasn't bought: the game keeps their songs in the unlock data with no chart unlocked (seen on 2026121600 with
        /// jubeat selection vol.2 before and after buying it). A pack counts as not bought when every chart of its songs is LOCKED
        /// </summary>
        public HashSet<string> GetUnpurchasedPacks()
        {
            var result = new HashSet<string>();
            using var cmd = Command(@"SELECT s.pack_item_id FROM song s
                JOIN chart c ON c.song_id = s.song_id
                JOIN score sc ON sc.song_id = c.song_id AND sc.difficulty = c.difficulty
                WHERE s.pack_item_id IS NOT NULL AND s.listed != 0
                GROUP BY s.pack_item_id HAVING MAX(sc.unlocked) = 0");
            using var r = cmd.ExecuteReader();
            while (r.Read()) { result.Add(r.GetString(0)); }
            return result;
        }

        public int CountCharts() => Convert.ToInt32(Scalar("SELECT COUNT(*) FROM chart"));

        /// <summary>
        /// The charts (song id, difficulty) of each folder, both play sides, from one scan of v_chart (like CountFolders).
        /// Folders with a broken condition (Count -1 from GetFolderTree) get none
        /// </summary>
        public Dictionary<int, List<(string song, string diff)>> GetFolderCharts(IReadOnlyList<FolderInfo> folders)
        {
            var result = folders.ToDictionary(f => f.FolderId, _ => new List<(string, string)>());
            var ok = folders.Where(f => f.Count >= 0).ToList();
            if (ok.Count == 0) { return result; }
            var flags = string.Join(", ", ok.Select(f => $"CASE WHEN ({f.Condition}) THEN 1 ELSE 0 END"));
            using var cmd = Command($"SELECT song_id, difficulty, {flags} FROM v_chart");
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                for (int i = 0; i < ok.Count; i++)
                {
                    if (r.GetInt32(2 + i) == 1) { result[ok[i].FolderId].Add((r.GetString(0), r.GetString(1))); }
                }
            }
            return result;
        }

        /// <summary>
        /// The charts (song id, difficulty) of each folder of one side that meet a condition (ライバル比較's bars in the tree), from one
        /// scan of v_chart; one query per folder when the scan fails, a broken folder getting none
        /// </summary>
        public Dictionary<int, List<(string song, string diff)>> GetFolderMembers(string playSide, IReadOnlyList<FolderInfo> folders, string condition)
        {
            var result = folders.ToDictionary(f => f.FolderId, _ => new List<(string, string)>());
            if (folders.Count == 0) { return result; }
            var where = "play_side = $side" + (condition != null ? $" AND ({condition})" : "");
            void Scan(IReadOnlyList<FolderInfo> some)
            {
                var flags = string.Join(", ", some.Select(f => $"CASE WHEN ({f.Condition}) THEN 1 ELSE 0 END"));
                using var cmd = Command($"SELECT song_id, difficulty, {flags} FROM v_chart WHERE {where}");
                Bind(cmd, ("$side", playSide));
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    for (int i = 0; i < some.Count; i++)
                    {
                        if (r.GetInt32(2 + i) == 1) { result[some[i].FolderId].Add((r.GetString(0), r.GetString(1))); }
                    }
                }
            }
            try { Scan(folders); return result; }
            catch (SqliteException) { foreach (var list in result.Values) { list.Clear(); } }
            foreach (var f in folders)
            {
                try { Scan(new[] { f }); }
                catch (SqliteException) { result[f.FolderId].Clear(); }
            }
            return result;
        }

        /// <summary>Remember when a kind of data was last fetched from the core</summary>
        public void SetSynced(string name, DateTime utc)
        {
            using var cmd = Command("INSERT OR REPLACE INTO sync_info (name, synced_at) VALUES ($n, $t)");
            Bind(cmd, ("$n", name), ("$t", utc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")));
            cmd.ExecuteNonQuery();
        }

        /// <summary>
        /// A fingerprint of the data last saved by a sync ("hash:songs" etc. in sync_info, the value in synced_at): the same data again
        /// (as after every start of the client or the core) is not saved again, and the views are not rebuilt for it
        /// </summary>
        public string GetSyncHash(string name)
        {
            using var cmd = Command("SELECT synced_at FROM sync_info WHERE name = $n");
            Bind(cmd, ("$n", "hash:" + name));
            return cmd.ExecuteScalar() as string;
        }

        public void SetSyncHash(string name, string hash)
        {
            using var cmd = Command("INSERT OR REPLACE INTO sync_info (name, synced_at) VALUES ($n, $t)");
            Bind(cmd, ("$n", "hash:" + name), ("$t", hash));
            cmd.ExecuteNonQuery();
        }

        /// <summary>Forget the fingerprints (全データ再取得 saves everything again)</summary>
        public void ClearSyncHashes() => Exec("DELETE FROM sync_info WHERE name LIKE 'hash:%'");

        public DateTime? GetSynced(string name)
        {
            using var cmd = Command("SELECT synced_at FROM sync_info WHERE name = $n");
            Bind(cmd, ("$n", name));
            return cmd.ExecuteScalar() is string s && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var t) ? t : null;
        }

        /// <summary>
        /// Time to fetch the plays after (UTC), null for all: the newest stored play, or just before the first play of a core that
        /// sends resultKind (2026-11-15 09:30 UTC) stored without it (synced before schema v16), so SavePlays fills the kind in, or of one
        /// that sends gaugestart (2026-11-28 04:06 UTC) stored without it (synced before schema v22).
        /// A second before it: the core compares since with the play times to the second (Newtonsoft reads them as dates)
        /// </summary>
        public DateTime? LastPlayTime()
        {
            var v = Scalar(@"SELECT COALESCE(
                (SELECT strftime('%Y-%m-%dT%H:%M:%fZ', MIN(played_at), '-1 seconds') FROM play
                    WHERE source = 'reflux' AND ((result_kind IS NULL AND played_at >= '2026-11-15T09:30:00.000Z')
                        OR (gauge_start IS NULL AND played_at >= '2026-11-28T04:06:30.000Z'))),
                (SELECT MAX(played_at) FROM play))");
            return v is string s && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var t) ? t : null;
        }

        /// <summary>The options text of a play made from the official CSV</summary>
        public const string CsvPlayOptions = "（公式CSVから・不明）";

        /// <summary>Store plays from the core, already stored ones are skipped (only a missing result kind / end measure / start gauge / erosion level / ALL-SCR / REGUL-SPEED is filled in)</summary>
        public int SavePlays(IReadOnlyCollection<PlayDto> plays)
        {
            static int? I(string s) => int.TryParse(s, out var v) ? v : null;
            int added = 0;
            using var tx = conn.BeginTransaction();
            using var cmd = Command(@"INSERT INTO play (infinitas_id, played_at, song_id, difficulty, title, level, notes, lamp, grade,
                    ex_score, miss_count, pgreat, great, good, bad, poor, combo_break, fast, slow, gauge_percent, premature_end, play_type,
                    style, style2, gauge, assist, range, source, prev_lamp, prev_ex_score, prev_miss_count, battle, hran, result_kind, end_measure,
                    special, gauge_start, erosion_level)
                VALUES ($id, $at, $song, $diff, $title, $lv, $notes, $lamp, $grade, $ex, $miss, $pg, $gr, $gd, $bd, $pr, $cb, $fast, $slow,
                    $gauge_p, $pe, $pt, $style, $style2, $gauge, $assist, $range, $src, $plamp, $pex, $pmiss, $battle, $hran, $kind, $em,
                    $special, $gstart, $elevel)
                ON CONFLICT (infinitas_id, played_at, song_id, difficulty) DO UPDATE SET
                    result_kind = COALESCE(play.result_kind, excluded.result_kind), end_measure = COALESCE(play.end_measure, excluded.end_measure),
                    gauge_start = COALESCE(play.gauge_start, excluded.gauge_start), erosion_level = COALESCE(play.erosion_level, excluded.erosion_level),
                    special = COALESCE(play.special, excluded.special)
                    WHERE (play.result_kind IS NULL AND excluded.result_kind IS NOT NULL) OR (play.end_measure IS NULL AND excluded.end_measure IS NOT NULL)
                       OR (play.gauge_start IS NULL AND excluded.gauge_start IS NOT NULL) OR (play.erosion_level IS NULL AND excluded.erosion_level IS NOT NULL)
                       OR (play.special IS NULL AND excluded.special IS NOT NULL)", tx);
            foreach (var p in plays)
            {
                if (p.Timestamp == null || p.Songid == null || p.Diff == null) { continue; }
                var at = DateTime.TryParse(p.Timestamp, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var t)
                    ? t.ToString("yyyy-MM-ddTHH:mm:ss.fffZ") : p.Timestamp;
                Bind(cmd, ("$id", p.InfinitasId ?? ""), ("$at", at), ("$song", p.Songid), ("$diff", p.Diff), ("$title", p.Title),
                    ("$lv", I(p.Level)), ("$notes", I(p.Notecount)), ("$lamp", p.Lamp), ("$grade", p.Grade), ("$ex", I(p.Exscore)),
                    ("$miss", I(p.Misscount)), ("$pg", I(p.Pgreat)), ("$gr", I(p.Great)), ("$gd", I(p.Good)), ("$bd", I(p.Bad)),
                    ("$pr", I(p.Poor)), ("$cb", I(p.Combobreak)), ("$fast", I(p.Fast)), ("$slow", I(p.Slow)), ("$gauge_p", I(p.Gaugepercent)),
                    ("$pe", p.Prematureend == "true" ? 1 : 0), ("$pt", p.Playtype), ("$style", p.Style), ("$style2", p.Style2),
                    ("$gauge", p.Gauge), ("$assist", p.Assist), ("$range", p.Range), ("$src", p.Source),
                    ("$plamp", p.PrevLamp), ("$pex", I(p.PrevExScore)), ("$pmiss", I(p.PrevMissCount)),
                    ("$battle", p.Battle == "true" ? 1 : 0), ("$hran", p.Hran == "true" ? 1 : 0), ("$em", I(p.Endmeasure) is > 0 and var em ? em : null),
                    ("$special", p.SpecialOptions), ("$gstart", I(p.Gaugestart)), ("$elevel", I(p.Erosionlevel)),
                    /* Older cores send no kind: dead / quit inferred where sure */
                    ("$kind", p.ResultKind ?? (p.Prematureend == "true" ? PlayEnd.Infer(p.Gauge, I(p.Bad), I(p.Poor)) : null)));
                added += cmd.ExecuteNonQuery();
                SaveChartNotes(tx, p, at);
            }
            if (added > 0) { RefineHistoryTimes(tx); }
            tx.Commit();
            asOfFilled = null;
            dbFilled = null;
            return added;
        }

        /// <summary>
        /// The chart's notes per lane from a play record (core 2026-11-15 and later). A DOUBLE BATTLE play has the SP chart's lanes and
        /// the other counts twice. Skipped when the counts don't add up to the play's notes
        /// </summary>
        void SaveChartNotes(SqliteTransaction tx, PlayDto p, string at)
        {
            if (string.IsNullOrEmpty(p.LaneNotes)) { return; }
            var lanes = p.LaneNotes.Split(',').Select(v => int.TryParse(v, out var n) ? n : -1).ToArray();
            if ((lanes.Length != 8 && lanes.Length != 16) || lanes.Any(v => v < 0)) { return; }
            int factor = p.Battle == "true" ? 2 : 1;
            if (!int.TryParse(p.ChargeNotes, out var cn) || !int.TryParse(p.BackspinScratches, out var bss) || !int.TryParse(p.ScratchNotes, out var scr)) { return; }
            cn /= factor; bss /= factor; scr /= factor;
            int notes = lanes.Sum() + cn + bss;
            if (int.TryParse(p.Notecount, out var playNotes) && playNotes != notes * factor) { return; }
            Exec(@"INSERT INTO chart_notes (song_id, difficulty, lanes, charge_notes, backspin_scratches, scratch_notes, notes, updated_at)
                VALUES ($song, $diff, $lanes, $cn, $bss, $scr, $notes, $at)
                ON CONFLICT (song_id, difficulty) DO UPDATE SET lanes = excluded.lanes, charge_notes = excluded.charge_notes,
                    backspin_scratches = excluded.backspin_scratches, scratch_notes = excluded.scratch_notes, notes = excluded.notes,
                    updated_at = excluded.updated_at WHERE excluded.updated_at >= chart_notes.updated_at", tx,
                ("$song", p.Songid), ("$diff", p.Diff), ("$lanes", string.Join(",", lanes)), ("$cn", cn), ("$bss", bss), ("$scr", scr),
                ("$notes", notes), ("$at", at));
        }

        /// <summary>Masters kept in the local DB (fetched from the core): songs, charts and series</summary>
        public List<MasterDto> GetLocalMasters()
        {
            static MasterColumnDto C(string key, string header, bool numeric = false) => new() { Key = key, Header = header, Numeric = numeric };
            List<object[]> Rows(string sql)
            {
                using var cmd = Command(sql);
                using var r = cmd.ExecuteReader();
                var rows = new List<object[]>();
                while (r.Read())
                {
                    var row = new object[r.FieldCount];
                    for (int i = 0; i < r.FieldCount; i++) { row[i] = r.IsDBNull(i) ? null : r.GetValue(i); }
                    rows.Add(row);
                }
                return rows;
            }
            var diffs = new[] { "SPB", "SPN", "SPH", "SPA", "SPL", "DPB", "DPN", "DPH", "DPA", "DPL" };
            var levels = string.Join(", ", diffs.Select(d => $"MAX(CASE WHEN c.difficulty = '{d}' THEN c.level END)"));
            var songs = new MasterDto
            {
                Key = "song", Name = "曲", Source = "client",
                Note = "曲名（英字）はゲームの英字タイトル（ローマ字読み・英訳など）。読みはゲームの並び替え用の表（カタカナ。選曲画面のフォルダの中はこの順）。表示 = ×はゲームの解禁データに無い曲（NOT DISPLAYED）。数字は譜面のレベル",
                Columns = new[] { C("id", "ID", true), C("title", "曲名"), C("titleReading", "曲名の読み"), C("title2", "曲名（英字）"), C("artist", "アーティスト"),
                    C("artistReading", "アーティストの読み"), C("genre", "ジャンル"),
                    C("seriesNo", "シリーズ番号", true), C("series", "登場作品"), C("unlock", "解禁種別"), C("label", "ラベル"), C("pack", "楽曲パック"), C("listed", "表示") }
                    .Concat(diffs.Select(d => C(d, d, true))).ToList(),
                LocalRows = Rows($@"SELECT s.song_id, s.title, s.title_reading, s.title2, s.artist, s.artist_reading, s.genre, s.series_no, COALESCE(se.name, 'Ver.' || s.series_no), s.unlock_type,
                        s.label, s.pack_item_id, CASE s.listed WHEN 0 THEN '×' ELSE '' END, {levels}
                    FROM song s LEFT JOIN series se ON se.series_no = s.series_no LEFT JOIN chart c ON c.song_id = s.song_id
                    GROUP BY s.song_id ORDER BY s.song_id"),
            };
            var charts = new MasterDto
            {
                Key = "chart", Name = "譜面", Source = "client",
                Note = "譜面専用の ID は無く、ゲームはどこでも「曲ID ＋ 難易度」で譜面を表す。BPM は譜面ごと（曲全体の BPM はゲームに無い）。" +
                       "鍵盤・皿・CN・BSS は、譜面を読む Reflux API Server のプラグインがあるときにプレーした譜面だけ（プレー中にゲームが読み込んだ元の譜面。RANDOM などに関係しない）。" +
                       "CN・BSS は始点を鍵盤・皿に数え、終点の分が CN・BSS の数（ノーツ数 = 鍵盤 + 皿 + CN + BSS）",
                Columns = new List<MasterColumnDto> { C("songId", "曲ID", true), C("title", "曲名"), C("difficulty", "難易度"), C("chartType", "譜面の種類"),
                    C("level", "レベル", true), C("notes", "ノーツ数", true), C("bpm", "BPM"), C("clearRate", "全国クリアレート（%）", true) }
                    .Concat(Enumerable.Range(1, 7).Select(i => C($"key{i}", $"1P鍵盤{i}", true))).Append(C("scratch", "1P皿", true))
                    .Concat(Enumerable.Range(1, 7).Select(i => C($"p2key{i}", $"2P鍵盤{i}", true))).Append(C("p2scratch", "2P皿", true))
                    .Append(C("chargeNotes", "CN", true)).Append(C("backspinScratches", "BSS", true)).ToList(),
                LocalRows = Rows(@"SELECT c.song_id, s.title, c.difficulty, c.chart_type, c.level, c.notes, c.bpm, cr.rate,
                        n.lanes, n.charge_notes, n.backspin_scratches
                    FROM chart c JOIN song s ON s.song_id = c.song_id LEFT JOIN clear_rate cr ON cr.song_id = c.song_id AND cr.difficulty = c.difficulty
                    LEFT JOIN chart_notes n ON n.song_id = c.song_id AND n.difficulty = c.difficulty
                    ORDER BY c.song_id, c.difficulty").Select(row =>
                    {
                        /* lanes text → 16 lane columns (an SP chart has no 2P lanes) */
                        var lanes = (row[8] as string)?.Split(',').Select(v => (object)long.Parse(v)).ToArray() ?? new object[0];
                        return row.Take(8).Concat(Enumerable.Range(0, 16).Select(i => i < lanes.Length ? lanes[i] : null)).Concat(row.Skip(9)).ToArray();
                    }).ToList(),
            };
            var series = new MasterDto
            {
                Key = "series", Name = "シリーズ（登場作品）", Source = "client",
                Note = "曲リストのバージョンフォルダ番号（0 = 1st style、1 = substream、2 以降 = バージョン、80 = INFINITAS）。名前はこの DB の series 表（編集できる）",
                Columns = new List<MasterColumnDto> { C("id", "ID", true), C("name", "シリーズ名"), C("songs", "曲数", true) },
                LocalRows = Rows(@"SELECT se.series_no, se.name, (SELECT COUNT(*) FROM song s WHERE s.series_no = se.series_no) FROM series se ORDER BY se.series_no"),
            };
            var packNames = string.Join(" ", Names.Packs.Select((p, i) => $"SELECT {i + 1} AS no, '{p.itemId}' AS item, '{p.name.Replace("'", "''")}' AS name, '{p.image}' AS image UNION ALL"));
            var packs = new MasterDto
            {
                Key = "pack", Name = "楽曲パック", Source = "client",
                Note = "商品ID はゲームの解禁データの music_pack_item_id（パックで売っている曲だけにある）。No と名前は選曲画面の楽曲パックフォルダの並び（実機で確認）。ラベルは customtypes.txt（Reflux本家同梱、2026-03 以降のパックは無い）",
                Columns = new List<MasterColumnDto> { C("no", "No", true), C("item", "商品ID"), C("name", "名前"), C("image", "フォルダの画像名"), C("songs", "曲数", true), C("labels", "ラベル") },
                LocalRows = Rows($@"WITH n AS ({packNames} SELECT NULL, NULL, NULL, NULL WHERE 0),
                    p AS (SELECT item FROM n UNION SELECT pack_item_id FROM song WHERE pack_item_id IS NOT NULL)
                    SELECT n.no, p.item, COALESCE(n.name, '（名前なし）'), n.image,
                        (SELECT COUNT(*) FROM song s WHERE s.pack_item_id = p.item),
                        (SELECT group_concat(DISTINCT s.label) FROM song s WHERE s.pack_item_id = p.item AND s.label IS NOT NULL)
                    FROM p LEFT JOIN n ON n.item = p.item ORDER BY n.no IS NULL, n.no, p.item"),
            };
            return new List<MasterDto> { songs, charts, series, packs };
        }

        public List<string> GetPlayers()
        {
            using var cmd = Command("SELECT DISTINCT infinitas_id FROM play WHERE infinitas_id <> '' ORDER BY infinitas_id");
            using var r = cmd.ExecuteReader();
            var list = new List<string>();
            while (r.Read()) { list.Add(r.GetString(0)); }
            return list;
        }

        /// <summary>
        /// Fewest combo breaks by chart among one player's plays. The game keeps no combo break in its best, so only plays Reflux recorded have it.
        /// Plays ended early, DOUBLE BATTLE and H-RANDOM are left out
        /// </summary>
        public Dictionary<(string song, string diff), int> GetBestComboBreaks(string infinitasId)
        {
            using var cmd = Command(@"SELECT song_id, difficulty, MIN(combo_break) FROM play
                WHERE infinitas_id = $id AND combo_break IS NOT NULL AND COALESCE(premature_end, 0) = 0
                  AND COALESCE(battle, 0) = 0 AND COALESCE(hran, 0) = 0 AND special IS NULL
                GROUP BY song_id, difficulty");
            Bind(cmd, ("$id", infinitasId ?? ""));
            using var r = cmd.ExecuteReader();
            var map = new Dictionary<(string, string), int>();
            while (r.Read()) { map[(r.GetString(0), r.GetString(1))] = r.GetInt32(2); }
            return map;
        }

        /// <summary>
        /// 狙い目 (途中落ち): the player's plays that ended prematurely on a HARD / EX HARD gauge with no assist, with the notes passed
        /// (PG + GR + GD + combo breaks, the result screen's DEAD) and the chart's notes. DOUBLE BATTLE and H-RANDOM aside
        /// </summary>
        public List<DeadPlay> GetDeadPlays(string infinitasId)
        {
            using var cmd = Command(@"SELECT song_id, difficulty, gauge, played_at, pgreat + great + good + combo_break,
                    COALESCE(notes, (SELECT c.notes FROM chart c WHERE c.song_id = play.song_id AND c.difficulty = play.difficulty)), end_measure
                FROM play
                WHERE infinitas_id = $id AND premature_end = 1 AND gauge IN ('HARD', 'EX HARD') AND COALESCE(assist, 'OFF') = 'OFF'
                  AND COALESCE(battle, 0) = 0 AND COALESCE(hran, 0) = 0 AND special IS NULL
                  AND pgreat IS NOT NULL AND great IS NOT NULL AND good IS NOT NULL AND combo_break IS NOT NULL");
            Bind(cmd, ("$id", infinitasId ?? ""));
            using var r = cmd.ExecuteReader();
            var list = new List<DeadPlay>();
            while (r.Read())
            {
                if (r.IsDBNull(5) || r.GetInt32(5) <= 0) { continue; }
                list.Add(new DeadPlay(r.GetString(0), r.GetString(1), r.GetString(2),
                    DateTime.Parse(r.GetString(3), null, System.Globalization.DateTimeStyles.RoundtripKind).ToLocalTime(),
                    r.GetInt32(4), r.GetInt32(5), r.IsDBNull(6) ? null : r.GetInt32(6)));
            }
            return list;
        }

        /// <summary>Plays, newest first. Every filter is optional</summary>
        public List<PlayRow> GetPlays(string infinitasId, DateTime? fromUtc, string playSide, string titleLike, string songId, string difficulty,
            DateTime? toUtc = null, string dbCategory = null)
        {
            var where = new List<string>();
            /* DOUBLE BATTLE shown or not (client.json ShowDoubleBattle): hidden everywhere, the HTML export too */
            if (!DoubleBattle.Show) { where.Add("COALESCE(battle, 0) = 0"); }
            if (infinitasId != null) { where.Add("infinitas_id = $id"); }
            if (fromUtc.HasValue) { where.Add("played_at >= $from"); }
            if (toUtc.HasValue) { where.Add("played_at < $to"); }
            if (playSide == "DB") { where.Add("battle = 1"); }
            else if (DoubleBattle.IsDb(playSide)) { where.Add($"{DoubleBattle.CategorySql()} = $side"); }
            else if (playSide != null) { where.Add("substr(difficulty, 1, 2) = $side AND COALESCE(battle, 0) = 0"); }
            if (!string.IsNullOrWhiteSpace(titleLike)) { where.Add("title LIKE $title"); }
            /* A chart's history: DOUBLE BATTLE is a different chart from the SP one it is stored under */
            if (songId != null)
            {
                where.Add("song_id = $song AND difficulty = $diff");
                where.Add(dbCategory == null ? "COALESCE(battle, 0) = 0" : $"{DoubleBattle.CategorySql()} = $cat");
            }
            using var cmd = Command($@"SELECT infinitas_id, played_at, song_id, difficulty, title, level, lamp, grade, ex_score, miss_count,
                    pgreat, great, good, bad, poor, combo_break, fast, slow, gauge_percent, premature_end, style, style2, gauge, assist, range,
                    prev_lamp, prev_ex_score, prev_miss_count, battle, hran,
                    COALESCE(notes, (SELECT c.notes FROM chart c WHERE c.song_id = play.song_id AND c.difficulty = play.difficulty)), result_kind,
                    {DoubleBattle.CategorySql()}, {DoubleBattle.LampSql()}, {DoubleBattle.MissSql()},
                    (SELECT n.scratch_notes || ',' || n.charge_notes || ',' || n.backspin_scratches FROM chart_notes n
                        WHERE n.song_id = play.song_id AND n.difficulty = play.difficulty), end_measure, source, special, gauge_start, erosion_level,
                    (SELECT pc.comment FROM play_comment pc WHERE pc.infinitas_id = play.infinitas_id AND pc.played_at = play.played_at
                        AND pc.song_id = play.song_id AND pc.difficulty = play.difficulty)
                FROM play {(where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "")} ORDER BY played_at DESC");
            Bind(cmd, ("$id", infinitasId), ("$from", fromUtc?.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")),
                ("$to", toUtc?.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")), ("$side", playSide),
                ("$title", $"%{titleLike}%"), ("$song", songId), ("$diff", difficulty), ("$cat", dbCategory));
            using var r = cmd.ExecuteReader();
            var rows = new List<PlayRow>();
            while (r.Read())
            {
                rows.Add(new PlayRow
                {
                    InfinitasId = r.GetString(0),
                    Time = DateTime.Parse(r.GetString(1), null, System.Globalization.DateTimeStyles.AdjustToUniversal),
                    SongId = r.GetString(2),
                    Difficulty = r.GetString(3),
                    Title = r.IsDBNull(4) ? "" : r.GetString(4),
                    Level = NullableInt(r, 5),
                    Lamp = r.IsDBNull(6) ? null : r.GetString(6),
                    Grade = r.IsDBNull(7) ? null : r.GetString(7),
                    ExScore = NullableInt(r, 8),
                    MissCount = NullableInt(r, 9),
                    PGreat = NullableInt(r, 10),
                    Great = NullableInt(r, 11),
                    Good = NullableInt(r, 12),
                    Bad = NullableInt(r, 13),
                    Poor = NullableInt(r, 14),
                    ComboBreak = NullableInt(r, 15),
                    Fast = NullableInt(r, 16),
                    Slow = NullableInt(r, 17),
                    GaugePercent = NullableInt(r, 18),
                    PrematureEnd = !r.IsDBNull(19) && r.GetInt32(19) == 1,
                    Options = string.Join(" / ", new[] { 20, 21, 22, 23, 24 }.Select(i => r.IsDBNull(i) ? null : r.GetString(i))
                        .Where(v => !string.IsNullOrEmpty(v) && v != "OFF")) is var o && o.Length > 0 ? o : "なし",
                    PrevLamp = r.IsDBNull(25) ? null : r.GetString(25),
                    PrevExScore = NullableInt(r, 26),
                    PrevMissCount = NullableInt(r, 27),
                    Battle = !r.IsDBNull(28) && r.GetInt32(28) == 1,
                    Hran = !r.IsDBNull(29) && r.GetInt32(29) == 1,
                    Notes = NullableInt(r, 30),
                    ResultKind = r.IsDBNull(31) ? null : r.GetString(31),
                    Assist = r.IsDBNull(23) ? null : r.GetString(23),
                    ChartCounts = AssistNotes.ParseCounts(r.IsDBNull(35) ? null : r.GetString(35)),
                    EndMeasure = NullableInt(r, 36),
                    Source = r.IsDBNull(37) ? null : r.GetString(37),
                    Special = r.IsDBNull(38) ? null : r.GetString(38),
                    Gauge = r.IsDBNull(22) ? null : r.GetString(22),
                    GaugeStart = NullableInt(r, 39),
                    ErosionLevel = NullableInt(r, 40),
                    PlayedAt = r.GetString(1),
                    Comment = r.IsDBNull(41) ? null : r.GetString(41),
                });
                /* ALL-SCR / REGUL-SPEED after the other options, like the option screen */
                if (rows[^1].Special != null) { rows[^1].Options = rows[^1].Options == "なし" ? rows[^1].Special : rows[^1].Options + " / " + rows[^1].Special; }
                /* From the official CSV: only the time, EX score, lamp and miss count are known */
                if (rows[^1].Source == "csv") { rows[^1].Options = CsvPlayOptions; }
                if (rows[^1].Battle)
                {
                    var b = rows[^1];
                    b.Options = b.Options == "なし" ? "BATTLE" : "BATTLE / " + b.Options;
                    /* DB: the category, the lamp with AUTO SCRATCH as no assist, BAD + POOR as the miss count (DoubleBattle) */
                    b.DbCategory = r.IsDBNull(32) ? null : r.GetString(32);
                    b.GameLamp = b.Lamp;
                    b.Lamp = r.IsDBNull(33) ? b.Lamp : r.GetString(33);
                    b.MissCount = NullableInt(r, 34);
                }
            }
            return rows;
        }

        /// <summary>The baseline of every player: scores by (player, song, difficulty) and the time each player's baseline was taken</summary>
        public (Dictionary<(string id, string song, string diff), (string lamp, int ex, int? miss)> scores, Dictionary<string, DateTime> takenAt) GetBaselines()
        {
            var scores = new Dictionary<(string, string, string), (string, int, int?)>();
            var takenAt = new Dictionary<string, DateTime>();
            using var cmd = Command("SELECT infinitas_id, song_id, difficulty, lamp, ex_score, miss_count, taken_at FROM score_baseline");
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                scores[(r.GetString(0), r.GetString(1), r.GetString(2))] = (r.GetString(3), r.GetInt32(4), NullableInt(r, 5));
                takenAt[r.GetString(0)] = DateTime.Parse(r.GetString(6), null, System.Globalization.DateTimeStyles.AdjustToUniversal);
            }
            return (scores, takenAt);
        }

        /// <summary>
        /// Read the score table of another client database (an older copy of beat-ledger.db or reflux-client.db) without storing anything.
        /// The time is the newest updated_at (scores are written all together on every sync). Null when it has no scores
        /// </summary>
        public static (List<(string song, string diff, string lamp, int ex, int? miss)> rows, DateTime takenAt)? ReadBaselineFile(string path)
        {
            using var other = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            other.Open();
            using var cmd = other.CreateCommand();
            cmd.CommandText = "SELECT song_id, difficulty, lamp, ex_score, miss_count, updated_at FROM score";
            using var r = cmd.ExecuteReader();
            var rows = new List<(string, string, string, int, int?)>();
            DateTime newest = DateTime.MinValue;
            while (r.Read())
            {
                rows.Add((r.GetString(0), r.GetString(1), r.IsDBNull(2) ? "NP" : r.GetString(2), r.IsDBNull(3) ? 0 : r.GetInt32(3), NullableInt(r, 4)));
                if (!r.IsDBNull(5) && DateTime.TryParse(r.GetString(5), null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var t) && t > newest)
                {
                    newest = t;
                }
            }
            return rows.Count == 0 || newest == DateTime.MinValue ? null : (rows, newest);
        }

        /// <summary>Replace the player's baseline</summary>
        public void SaveBaseline(string infinitasId, IEnumerable<(string song, string diff, string lamp, int ex, int? miss)> rows, DateTime takenAtUtc)
        {
            using var tx = conn.BeginTransaction();
            Exec("DELETE FROM score_baseline WHERE infinitas_id = $id", tx, ("$id", infinitasId));
            using var cmd = Command(@"INSERT OR REPLACE INTO score_baseline (infinitas_id, song_id, difficulty, lamp, ex_score, miss_count, taken_at)
                VALUES ($id, $song, $diff, $lamp, $ex, $miss, $at)", tx);
            var at = takenAtUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
            foreach (var (song, diff, lamp, ex, miss) in rows)
            {
                Bind(cmd, ("$id", infinitasId), ("$song", song), ("$diff", diff), ("$lamp", lamp), ("$ex", ex), ("$miss", miss), ("$at", at));
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }

        public void DeleteBaseline(string infinitasId) => Exec("DELETE FROM score_baseline WHERE infinitas_id = $id", null, ("$id", infinitasId));

        public List<RivalInfo> GetRivals(string playSide)
        {
            using var cmd = Command("SELECT idx, infinitas_id, dj_name, source, data_at, CASE WHEN $side = 'DP' THEN grade_dp ELSE grade_sp END FROM rival WHERE side = $side ORDER BY idx");
            Bind(cmd, ("$side", playSide));
            using var r = cmd.ExecuteReader();
            var list = new List<RivalInfo>();
            while (r.Read())
            {
                list.Add(new RivalInfo
                {
                    Index = r.GetInt32(0), InfinitasId = r.GetString(1), DjName = r.GetString(2),
                    Csv = !r.IsDBNull(3) && r.GetString(3) == "csv", DataAt = r.IsDBNull(4) ? null : r.GetString(4),
                    Grade = r.IsDBNull(5) || (!r.IsDBNull(3) && r.GetString(3) == "csv") ? null : r.GetInt32(5),
                });
            }
            return list;
        }

        /// <summary>All rival scores of a play side by chart</summary>
        public Dictionary<(string song, string diff), Dictionary<int, (int ex, string lamp)>> GetRivalScores(string playSide)
        {
            using var cmd = Command("SELECT song_id, difficulty, idx, ex_score, lamp FROM rival_score WHERE side = $side");
            Bind(cmd, ("$side", playSide));
            using var r = cmd.ExecuteReader();
            var map = new Dictionary<(string, string), Dictionary<int, (int, string)>>();
            while (r.Read())
            {
                var key = (r.GetString(0), r.GetString(1));
                if (!map.TryGetValue(key, out var d)) { map[key] = d = new Dictionary<int, (int, string)>(); }
                d[r.GetInt32(2)] = (r.GetInt32(3), r.GetString(4));
            }
            return map;
        }
        #endregion

        #region Arcade score CSV
        /// <summary>Every INFINITAS song (id, title), for matching arcade titles</summary>
        public List<(string id, string title)> GetSongTitles()
        {
            using var cmd = Command("SELECT song_id, title FROM song");
            using var r = cmd.ExecuteReader();
            var list = new List<(string, string)>();
            while (r.Read()) { list.Add((r.GetString(0), r.GetString(1))); }
            return list;
        }

        /// <summary>Replace the arcade scores of the file's version and play side with the file</summary>
        /// <param name="keepEdits">The charts changed by hand (AcScoreEdit) stay as they are instead of the file's</param>
        public void SaveAcScores(AcScoreFile file, MusicAliasResolver resolver, bool keepEdits = false)
        {
            if (file.VersionNo is not int ver) { throw new InvalidDataException($"AC のバージョンが分かりません（{file.Version}）"); }
            using (var tx = conn.BeginTransaction())
            {
                if (keepEdits) { KeepAcEdits(tx, ver, file.Side); }
                Exec("DELETE FROM ac_score WHERE ac_ver = $ver AND side = $s", tx, ("$ver", ver), ("$s", file.Side));
                Exec("DELETE FROM ac_song WHERE ac_ver = $ver AND side = $s", tx, ("$ver", ver), ("$s", file.Side));
                Exec(@"INSERT OR REPLACE INTO ac_import (ac_ver, side, version, file_name, newest_play, imported_at) VALUES ($ver, $s, $v, $f, $n, $at)", tx,
                    ("$ver", ver), ("$s", file.Side), ("$v", file.Version), ("$f", Path.GetFileName(file.Path)),
                    ("$n", file.NewestPlay?.ToString("yyyy-MM-dd HH:mm")), ("$at", DateTime.UtcNow.ToString("o")));
                using (var song = Command(@"INSERT INTO ac_song (ac_ver, side, ac_title, version, genre, artist, play_count, last_played, series_no, song_id, match)
                    VALUES ($ver, $s, $t, $v, $g, $a, $pc, $lp, $no, NULL, NULL)", tx))
                using (var chart = Command(@"INSERT INTO ac_score (ac_ver, side, ac_title, difficulty, level, ex_score, pgreat, great, miss_count, lamp, dj_level)
                    VALUES ($ver, $s, $t, $d, $lv, $ex, $pg, $gr, $miss, $lamp, $dj)", tx))
                {
                    foreach (var s in file.Songs)
                    {
                        Bind(song, ("$ver", ver), ("$s", file.Side), ("$t", s.Title), ("$v", s.Version), ("$g", s.Genre), ("$a", s.Artist), ("$pc", s.PlayCount),
                            ("$lp", s.LastPlayed?.ToString("yyyy-MM-dd HH:mm")), ("$no", AcScoreCsv.SeriesNoOf(s.Version)));
                        song.ExecuteNonQuery();
                        foreach (var c in s.Charts)
                        {
                            Bind(chart, ("$ver", ver), ("$s", file.Side), ("$t", s.Title), ("$d", c.Difficulty), ("$lv", c.Level), ("$ex", c.ExScore), ("$pg", c.PGreat),
                                ("$gr", c.Great), ("$miss", c.MissCount), ("$lamp", c.Lamp), ("$dj", c.DjLevel));
                            chart.ExecuteNonQuery();
                        }
                    }
                }
                if (keepEdits) { RestoreAcEdits(tx); }
                tx.Commit();
            }
            ResolveAcSongs(resolver);
        }

        /// <summary>Remove the arcade scores of one version (both play sides)</summary>
        public void DeleteAcVersion(int ver)
        {
            using var tx = conn.BeginTransaction();
            foreach (var table in new[] { "ac_score", "ac_song", "ac_import" })
            {
                Exec($"DELETE FROM {table} WHERE ac_ver = $ver", tx, ("$ver", ver));
            }
            tx.Commit();
        }

        /// <summary>Which match wins when two titles of one file get the same INFINITAS song</summary>
        static int MatchPriority(string how) => how switch
        {
            MusicAliasResolver.ByTitle => 0,
            MusicAliasResolver.ByUserAlias => 1,
            MusicAliasResolver.ByAlias => 2,
            _ => 3,
        };

        /// <summary>
        /// Match every stored arcade title again (after the aliases, the option or the INFINITAS songs changed). Returns the rows that changed.
        /// When two titles of one file get the same song, the better match keeps it and the other becomes an arcade-only song (match = duplicate),
        /// so the view never shows an INFINITAS chart twice.
        /// </summary>
        public int ResolveAcSongs(MusicAliasResolver resolver)
        {
            var rows = new List<(int ver, string side, string title, string oldId, string oldHow, string id, string how)>();
            using (var cmd = Command("SELECT ac_ver, side, ac_title, song_id, match FROM ac_song"))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    var title = r.GetString(2);
                    var (id, how) = resolver.Resolve(title);
                    rows.Add((r.GetInt32(0), r.GetString(1), title, r.IsDBNull(3) ? null : r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), id, how));
                }
            }
            var winners = rows.Where(x => x.id != null).GroupBy(x => (x.ver, x.side, x.id))
                .ToDictionary(g => g.Key, g => g.OrderBy(x => MatchPriority(x.how)).ThenBy(x => x.title, StringComparer.Ordinal).First().title);
            int changed = 0;
            using var tx = conn.BeginTransaction();
            using var upd = Command("UPDATE ac_song SET song_id = $id, match = $m WHERE ac_ver = $ver AND side = $s AND ac_title = $t", tx);
            foreach (var x in rows)
            {
                var (id, how) = (x.id, x.how);
                if (id != null && winners[(x.ver, x.side, id)] != x.title) { (id, how) = (null, AcDuplicate); }
                if (id == x.oldId && how == x.oldHow) { continue; }
                Bind(upd, ("$id", id), ("$m", how), ("$ver", x.ver), ("$s", x.side), ("$t", x.title));
                upd.ExecuteNonQuery();
                changed++;
            }
            tx.Commit();
            return changed;
        }

        /// <summary>
        /// Rebuild ac_split from the lists (AcChartSplits) and the arcade scores: an arcade EX over the INFINITAS chart's maximum (notes × 2)
        /// in any version can't be the same chart. Run after ResolveAcSongs, which decides the song of each arcade title
        /// </summary>
        public void RefreshAcSplits(AcChartSplits lists)
        {
            var charts = new List<(string, string)>();
            var overMax = new HashSet<(string, string)>();
            using (var cmd = Command(@"SELECT a.song_id, x.difficulty, MAX(CASE WHEN x.ex_score > c.notes * 2 THEN 1 ELSE 0 END)
                FROM ac_song a JOIN ac_score x ON x.ac_ver = a.ac_ver AND x.side = a.side AND x.ac_title = a.ac_title
                JOIN chart c ON c.song_id = a.song_id AND c.difficulty = x.difficulty
                WHERE a.song_id IS NOT NULL GROUP BY a.song_id, x.difficulty"))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    charts.Add((r.GetString(0), r.GetString(1)));
                    if (r.GetInt32(2) == 1) { overMax.Add((r.GetString(0), r.GetString(1))); }
                }
            }
            var splits = lists.Resolve(charts, overMax);
            using var tx = conn.BeginTransaction();
            Exec("DELETE FROM ac_split", tx);
            using (var ins = Command("INSERT INTO ac_split (song_id, difficulty, reason) VALUES ($id, $d, $r)", tx))
            {
                foreach (var ((id, d), reason) in splits)
                {
                    Bind(ins, ("$id", id), ("$d", d), ("$r", reason));
                    ins.ExecuteNonQuery();
                }
            }
            tx.Commit();
        }

        /// <summary>ac_song.match of a title whose song another title of the same file got</summary>
        public const string AcDuplicate = "duplicate";

        /// <summary>Imported files, newest version first</summary>
        public List<AcImportInfo> GetAcImports()
        {
            using var cmd = Command(@"SELECT i.ac_ver, i.side, i.version, i.file_name, i.newest_play, i.imported_at,
                    (SELECT COUNT(*) FROM ac_song s WHERE s.ac_ver = i.ac_ver AND s.side = i.side),
                    (SELECT COUNT(*) FROM ac_score x WHERE x.ac_ver = i.ac_ver AND x.side = i.side)
                FROM ac_import i ORDER BY i.ac_ver DESC, i.side DESC");
            using var r = cmd.ExecuteReader();
            var list = new List<AcImportInfo>();
            while (r.Read())
            {
                list.Add(new AcImportInfo
                {
                    VersionNo = r.GetInt32(0), Side = r.GetString(1), Version = r.IsDBNull(2) ? null : r.GetString(2), FileName = r.GetString(3),
                    NewestPlay = r.IsDBNull(4) ? null : r.GetString(4),
                    ImportedAt = DateTime.Parse(r.GetString(5), null, System.Globalization.DateTimeStyles.AdjustToUniversal),
                    Songs = r.GetInt32(6), Charts = r.GetInt32(7),
                });
            }
            return list;
        }

        /// <summary>Every arcade song with its match (both play sides, every version: aliases don't depend on the version)</summary>
        public List<AcSongMatch> GetAcSongMatches()
        {
            using var cmd = Command(@"SELECT a.side, a.ac_title, MAX(a.artist), MAX(a.version), a.song_id, a.match, s.title
                FROM ac_song a LEFT JOIN song s ON s.song_id = a.song_id
                GROUP BY a.side, a.ac_title, a.song_id, a.match
                ORDER BY a.side DESC, a.ac_title COLLATE NOCASE");
            using var r = cmd.ExecuteReader();
            var list = new List<AcSongMatch>();
            while (r.Read())
            {
                list.Add(new AcSongMatch
                {
                    Side = r.GetString(0), AcTitle = r.GetString(1), Artist = r.IsDBNull(2) ? "" : r.GetString(2),
                    Version = r.IsDBNull(3) ? "" : r.GetString(3), SongId = r.IsDBNull(4) ? null : r.GetString(4),
                    Match = r.IsDBNull(5) ? null : r.GetString(5), InfTitle = r.IsDBNull(6) ? null : r.GetString(6),
                });
            }
            return list;
        }

        /// <summary>INFINITAS songs (id, title, artist, series) no arcade title (of either play side) was matched to</summary>
        public List<(string id, string title, string artist, string series)> GetInfOnlySongs()
        {
            using var cmd = Command(@"SELECT s.song_id, s.title, s.artist, COALESCE(se.name, 'Ver.' || s.series_no) FROM song s
                LEFT JOIN series se ON se.series_no = s.series_no
                WHERE NOT EXISTS (SELECT 1 FROM ac_song a WHERE a.song_id = s.song_id) ORDER BY s.song_id");
            using var r = cmd.ExecuteReader();
            var list = new List<(string, string, string, string)>();
            while (r.Read()) { list.Add((r.GetString(0), r.GetString(1), r.IsDBNull(2) ? "" : r.GetString(2), r.GetString(3))); }
            return list;
        }

        /// <summary>Folder tree counted on v_ac_chart of one arcade version with a preset filter ("AND ..." or "")</summary>
        /// <summary>
        /// Chart scope on v_ac_chart ("AND ...", "" for every chart): "top" each song's highest chart on either side
        /// (an arcade-only LEGGENDARIA too), "djp" the INFINITAS chart the song's DJ POINT comes from, or one difficulty ("SPA")
        /// </summary>
        public static string AcChartScopeCondition(string scope)
        {
            if (scope == null || scope == "all") { return ""; }
            if (scope == "djp") { return "AND is_song_best = 1"; }
            if (scope != "top") { return $"AND difficulty = '{scope}'"; }
            return "AND difficulty = (SELECT d FROM (" +
                   "SELECT c2.difficulty AS d FROM chart c2 WHERE c2.song_id = v_ac_chart.song_id AND c2.play_side = v_ac_chart.play_side " +
                   "UNION SELECT x2.difficulty FROM ac_score x2 WHERE x2.ac_ver = v_ac_chart.ac_ver AND x2.side = v_ac_chart.play_side AND x2.ac_title = v_ac_chart.ac_title) " +
                   "ORDER BY instr('BNHAL', substr(d, 3, 1)) DESC LIMIT 1)";
        }

        public List<FolderGroupInfo> GetAcFolderTree(string playSide, int acVer, string filter) =>
            GetFolderTree(playSide, "v_ac_chart", $"AND ac_ver = {acVer} {filter}", null);

        /// <param name="acVer">Arcade version (series number)</param>
        /// <param name="condition">Folder condition (SQL expression on v_chart columns), null for all</param>
        /// <param name="filter">"AND ..." preset filter, or ""</param>
        public List<AcChartRow> GetAcCharts(string playSide, int acVer, string condition, string filter)
        {
            using var cmd = Command($@"SELECT song_id, difficulty, chart_type, title, artist, series_no, series_name, in_inf, inf_hidden, in_ac,
                    song_in_inf, song_in_ac, level, clear_mark, dj_level, ex_score, miss_count, inf_rank,
                    ac_title, ac_version, ac_match, ac_level, ac_ex_score, ac_miss_count, ac_lamp, ac_dj_level, ac_rank, ac_edited_at, notes, play_side, ac_split
                FROM v_ac_chart WHERE play_side = $side AND ac_ver = $ver {filter} {(condition == null ? "" : $"AND ({condition})")}
                ORDER BY title COLLATE NOCASE, difficulty");
            Bind(cmd, ("$side", playSide), ("$ver", acVer));
            using var r = cmd.ExecuteReader();
            var rows = new List<AcChartRow>();
            string S(int i) => r.IsDBNull(i) ? null : r.GetString(i);
            while (r.Read())
            {
                rows.Add(new AcChartRow
                {
                    SongId = S(0), Difficulty = r.GetString(1), ChartType = S(2) ?? "", Title = S(3) ?? "", Artist = S(4) ?? "",
                    SeriesNo = r.IsDBNull(5) ? -1 : r.GetInt32(5), SeriesName = S(6) ?? "",
                    InInf = r.GetInt32(7) == 1, InfHidden = r.GetInt32(8) == 1, InAc = r.GetInt32(9) == 1,
                    SongInInf = r.GetInt32(10) == 1, SongInAc = r.GetInt32(11) == 1,
                    Level = NullableInt(r, 12), ClearMark = S(13), DjLevel = S(14), ExScore = NullableInt(r, 15), MissCount = NullableInt(r, 16),
                    InfRank = NullableInt(r, 17),
                    AcTitle = S(18), AcVersion = S(19), AcMatch = S(20), AcLevel = NullableInt(r, 21), AcExScore = NullableInt(r, 22),
                    AcMissCount = NullableInt(r, 23), AcLamp = S(24), AcDjLevel = S(25), AcRank = NullableInt(r, 26),
                    AcEdited = !r.IsDBNull(27), Notes = NullableInt(r, 28), PlaySide = S(29), AcVer = acVer, AcSplit = S(30),
                });
            }
            return rows;
        }
        /// <summary>
        /// Arcade scores of the INFINITAS songs, one row per arcade version and chart (only the AcChartRow arcade columns, SongId, Difficulty,
        /// PlaySide and AcVer are set). Lighter than v_ac_chart, which repeats every INFINITAS chart per version
        /// </summary>
        /// <param name="acVer">Arcade version, null for all imported versions</param>
        public List<AcChartRow> GetAcScoresOfInfSongs(string playSide, int? acVer)
        {
            using var cmd = Command($@"SELECT a.song_id, x.difficulty, a.ac_ver, a.ac_title, a.version, a.match, x.level, x.ex_score, x.miss_count, x.lamp,
                    x.dj_level, {LampRank("x.lamp")}, x.edited_at
                FROM ac_song a
                JOIN ac_import i ON i.ac_ver = a.ac_ver AND i.side = a.side
                JOIN ac_score x ON x.ac_ver = a.ac_ver AND x.side = a.side AND x.ac_title = a.ac_title
                WHERE a.side = $side AND a.song_id IS NOT NULL {(acVer == null ? "" : "AND a.ac_ver = $ver")}
                    AND EXISTS (SELECT 1 FROM chart c WHERE c.song_id = a.song_id AND c.difficulty = x.difficulty)
                    AND NOT EXISTS (SELECT 1 FROM ac_split sp WHERE sp.song_id = a.song_id AND sp.difficulty = x.difficulty AND sp.reason <> 'same')");
            Bind(cmd, ("$side", playSide), ("$ver", acVer ?? 0));
            using var r = cmd.ExecuteReader();
            var rows = new List<AcChartRow>();
            string S(int i) => r.IsDBNull(i) ? null : r.GetString(i);
            while (r.Read())
            {
                rows.Add(new AcChartRow
                {
                    SongId = r.GetString(0), Difficulty = r.GetString(1), PlaySide = playSide, AcVer = r.GetInt32(2), InInf = true, InAc = true,
                    AcTitle = S(3), AcVersion = S(4), AcMatch = S(5), AcLevel = NullableInt(r, 6), AcExScore = NullableInt(r, 7),
                    AcMissCount = NullableInt(r, 8), AcLamp = S(9), AcDjLevel = S(10), AcRank = NullableInt(r, 11), AcEdited = !r.IsDBNull(12),
                });
            }
            return rows;
        }

        /// <summary>One arcade chart of v_ac_chart for the HTML export; FolderIds only for charts INFINITAS doesn't have</summary>
        public sealed record AcExportRow(string Side, string SongId, string Difficulty, bool InInf, string Title, int SeriesNo, string SeriesName,
            string AcTitle, string AcMatch, int? AcLevel, int? AcExScore, int? AcMissCount, string AcLamp, string AcDjLevel, List<int> FolderIds);

        /// <summary>
        /// Every arcade chart of one arcade version (both play sides), with the folders (of <paramref name="folders"/>) each arcade-only chart is in.
        /// Folders whose condition doesn't work on v_ac_chart are left out
        /// </summary>
        public List<AcExportRow> GetAcExportRows(int acVer, IReadOnlyList<FolderInfo> folders)
        {
            var ok = new List<FolderInfo>();
            foreach (var f in folders.Where(f => f.Count >= 0))
            {
                try
                {
                    using var test = Command($"SELECT 1 FROM v_ac_chart WHERE ({f.Condition}) LIMIT 0");
                    test.ExecuteNonQuery();
                    ok.Add(f);
                }
                catch (SqliteException) { /* Uses a column only v_chart has */ }
            }
            var rows = new List<AcExportRow>();
            /* The folders only matter for the arcade-only charts: a second query, so the conditions run on those only (half the time) */
            foreach (var inInf in new[] { 1, 0 })
            {
                var flags = inInf == 1 ? "" : string.Concat(ok.Select(f => $", CASE WHEN ({f.Condition}) THEN 1 ELSE 0 END"));
                using var cmd = Command($@"SELECT play_side, song_id, difficulty, in_inf, title, series_no, series_name, ac_title, ac_match,
                        ac_level, ac_ex_score, ac_miss_count, ac_lamp, ac_dj_level{flags}
                    FROM v_ac_chart WHERE ac_ver = $ver AND in_ac = 1 AND in_inf = {inInf} ORDER BY play_side, ac_title, difficulty");
                Bind(cmd, ("$ver", acVer));
                using var r = cmd.ExecuteReader();
                string S(int i) => r.IsDBNull(i) ? null : r.GetString(i);
                while (r.Read())
                {
                    var ids = new List<int>();
                    if (inInf == 0) { for (int i = 0; i < ok.Count; i++) { if (r.GetInt32(14 + i) == 1) { ids.Add(ok[i].FolderId); } } }
                    rows.Add(new AcExportRow(r.GetString(0), S(1), r.GetString(2), r.GetInt32(3) == 1, S(4) ?? "", r.IsDBNull(5) ? -1 : r.GetInt32(5), S(6) ?? "",
                        S(7), S(8), NullableInt(r, 9), NullableInt(r, 10), NullableInt(r, 11), S(12), S(13), ids));
                }
            }
            return rows;
        }
        #endregion

        #region Helpers
        static int? NullableInt(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt32(i);

        SqliteCommand Command(string sql, SqliteTransaction tx = null)
        {
            var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            cmd.Transaction = tx;
            return cmd;
        }

        static void Bind(SqliteCommand cmd, params (string name, object value)[] args)
        {
            foreach (var (name, value) in args)
            {
                if (cmd.Parameters.Contains(name))
                {
                    cmd.Parameters[name].Value = value ?? DBNull.Value;
                }
                else
                {
                    cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
                }
            }
        }

        /// <returns>Rows changed</returns>
        int Exec(string sql, SqliteTransaction tx = null, params (string name, object value)[] args)
        {
            using var cmd = Command(sql, tx);
            Bind(cmd, args);
            return cmd.ExecuteNonQuery();
        }

        object Scalar(string sql)
        {
            using var cmd = Command(sql);
            return cmd.ExecuteScalar();
        }
        #endregion

        public void Dispose() => conn.Dispose();
    }
}
