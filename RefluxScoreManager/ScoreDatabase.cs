using Microsoft.Data.Sqlite;

namespace Reflux.ScoreManager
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
        /// <summary>Rival views only: my own EX score and clear mark of the chart</summary>
        public int? MyExScore { get; set; }
        public string MyClearMark { get; set; }
        /// <summary>Rival comparison only: (EX score, lamp code) by rival index</summary>
        public Dictionary<int, (int ex, string lamp)> Rivals { get; set; }
    }

    /// <summary>One play of the play table</summary>
    public class PlayRow
    {
        public string InfinitasId { get; set; }
        public DateTime Time { get; set; }
        public string SongId { get; set; }
        public string Difficulty { get; set; }
        public string Title { get; set; }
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
        /// <summary>style / style2 (DP) / gauge / assist / range, without the ones that are OFF</summary>
        public string Options { get; set; }
        /// <summary>The game's best just before the play, recorded by the core (null for older plays and imported session TSVs)</summary>
        public string PrevLamp { get; set; }
        public int? PrevExScore { get; set; }
        public int? PrevMissCount { get; set; }
    }

    public class RivalInfo
    {
        public int Index { get; set; }
        public string InfinitasId { get; set; }
        public string DjName { get; set; }
        public override string ToString() => $"{DjName}（{InfinitasId}）";
    }

    public class FolderInfo
    {
        public int FolderId { get; set; }
        public string Name { get; set; }
        public string Condition { get; set; }
        public int Count { get; set; }
    }

    public class FolderGroupInfo
    {
        public int GroupId { get; set; }
        public string Name { get; set; }
        public List<FolderInfo> Folders { get; } = new();
    }

    /// <summary>
    /// Local SQLite store of the data fetched from the core.
    /// Tables:
    ///   song         – per song (title, artist, genre, series number, unlock type / pack label)
    ///   chart        – per chart (notes, level, BPM). (song_id, difficulty) is the song⇔chart mapping
    ///   score        – per chart play data (clear lamp, DJ level, EX score, miss count, unlock state)
    ///   series       – series name per version folder number
    ///   folder_group – folder categories (Lv / series / clear mark / DJ level)
    ///   folder       – folders; condition is an SQL expression evaluated against the v_chart view
    ///   clear_rate   – clear rate per chart among every player (server statistics read from game memory)
    ///   rival / rival_score – rivals registered in the game (per play side) and their EX score / lamp per chart
    /// </summary>
    public sealed class ScoreDatabase : IDisposable
    {
        public const int GroupLevel = 1, GroupSeries = 2, GroupClearMark = 3, GroupDjLevel = 4;
        const int SchemaVersion = 7;

        readonly SqliteConnection conn;

        public ScoreDatabase(string path)
        {
            conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
            conn.Open();
            Exec("PRAGMA journal_mode = WAL; PRAGMA foreign_keys = ON;");
            Migrate();
            CreateViews();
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
    idx          INTEGER NOT NULL,   -- registration order in the game
    infinitas_id TEXT NOT NULL,
    dj_name      TEXT NOT NULL,
    pref_id      INTEGER,
    grade_sp     INTEGER,
    grade_dp     INTEGER,
    updated_at   TEXT NOT NULL,
    PRIMARY KEY (side, idx)
);
CREATE TABLE IF NOT EXISTS rival_score (
    side         TEXT NOT NULL,
    idx          INTEGER NOT NULL,
    song_id      TEXT NOT NULL,
    difficulty   TEXT NOT NULL,
    ex_score     INTEGER NOT NULL,
    lamp         TEXT NOT NULL,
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
    source        TEXT,
    prev_lamp       TEXT,              -- the game's best just before the play (core 2026-10-31 and later), null when unknown
    prev_ex_score   INTEGER,
    prev_miss_count INTEGER,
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
CREATE TABLE IF NOT EXISTS sync_info (
    name       TEXT PRIMARY KEY,   -- all (every kind fetched after connecting / resync), songs, scores, clearRates, rivals, plays
    synced_at  TEXT NOT NULL       -- UTC, ISO 8601
);", tx);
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
    listed      INTEGER                -- 0 = not in the game's unlock data (not shown on song select)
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

            Exec($@"INSERT OR IGNORE INTO folder_group VALUES
({GroupLevel}, 'Lv別', 1), ({GroupSeries}, 'シリーズ別', 2), ({GroupClearMark}, 'クリアマーク別', 3), ({GroupDjLevel}, 'DJ LEVEL別', 4);", tx);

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
        /// (bemaniwiki's EASY 10 / CLEAR 15 is wrong according to the user.)
        /// </summary>
        void CreateViews()
        {
            var lampCase = string.Join("\n        ",
                Names.LampToClearMark.Select(kv => $"WHEN sc.lamp = '{kv.Key}' THEN '{kv.Value}'"));
            Exec($@"
DROP VIEW IF EXISTS v_chart;
DROP VIEW IF EXISTS v_chart_base;
CREATE VIEW v_chart_base AS
SELECT
    c.song_id, c.difficulty, c.play_side, c.chart_type, c.level, c.notes, c.bpm, c.bpm_min, c.bpm_max,
    s.title, s.title2, s.artist, s.genre, s.series_no,
    COALESCE(se.name, 'Ver.' || s.series_no) AS series_name,
    s.unlock_type, s.label,
    sc.unlocked, sc.lamp, sc.grade, sc.ex_score, sc.miss_count, sc.pgreat, sc.great, sc.bad, sc.poor,
    sc.clear_count, sc.play_count,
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
LEFT JOIN score sc ON sc.song_id = c.song_id AND sc.difficulty = c.difficulty
LEFT JOIN series se ON se.series_no = s.series_no
LEFT JOIN clear_rate cr ON cr.song_id = c.song_id AND cr.difficulty = c.difficulty;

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
    s.unlock_type, s.label,
    1 AS unlocked, rs.lamp, g.grade, rs.ex_score,
    NULL AS miss_count, NULL AS pgreat, NULL AS great, NULL AS bad, NULL AS poor,
    NULL AS clear_count, NULL AS play_count,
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
        }
        #endregion

        #region Sync from core
        public void SaveSongsAndCharts(IEnumerable<SongDto> songs, IEnumerable<ChartDto> charts)
        {
            var now = DateTime.UtcNow.ToString("o");
            using var tx = conn.BeginTransaction();
            using (var cmd = Command(@"INSERT INTO song (song_id, title, title2, artist, genre, series_no, unlock_type, label, updated_at, listed)
                VALUES ($id, $t, $t2, $a, $g, $s, $u, $l, $now, $listed)
                ON CONFLICT (song_id) DO UPDATE SET title = excluded.title, title2 = excluded.title2, artist = excluded.artist,
                    genre = excluded.genre, series_no = excluded.series_no, unlock_type = excluded.unlock_type,
                    label = excluded.label, updated_at = excluded.updated_at, listed = excluded.listed", tx))
            {
                foreach (var s in songs)
                {
                    Bind(cmd, ("$id", s.Id), ("$t", s.Title ?? ""), ("$t2", s.Title2), ("$a", s.Artist), ("$g", s.Genre),
                        ("$s", s.Folder), ("$u", s.UnlockType), ("$l", s.Label), ("$now", now),
                        ("$listed", s.Listed.HasValue ? (s.Listed.Value ? 1 : 0) : (object)null));
                    cmd.ExecuteNonQuery();
                }
            }
            using (var cmd = Command(@"INSERT INTO chart (song_id, difficulty, play_side, chart_type, level, notes, bpm, bpm_min, bpm_max)
                VALUES ($id, $d, $side, $type, $lv, $n, $bpm, $min, $max)
                ON CONFLICT (song_id, difficulty) DO UPDATE SET level = excluded.level, notes = excluded.notes,
                    bpm = excluded.bpm, bpm_min = excluded.bpm_min, bpm_max = excluded.bpm_max", tx))
            {
                foreach (var c in charts)
                {
                    var (bpm, min, max) = ParseBpm(c.Bpm);
                    Bind(cmd, ("$id", c.SongId), ("$d", c.Difficulty), ("$side", c.Difficulty[..2]),
                        ("$type", Names.ChartTypes.GetValueOrDefault(c.Difficulty[2], c.Difficulty)),
                        ("$lv", c.Level), ("$n", c.Notes), ("$bpm", bpm), ("$min", min), ("$max", max));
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
            tx.Commit();
        }

        public void SaveScores(IEnumerable<ScoreDto> scores)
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
            tx.Commit();
        }

        /// <summary>Replace all rivals and their scores (the core sends the whole set)</summary>
        public void SaveRivals(IReadOnlyCollection<RivalDto> rivals, IReadOnlyCollection<RivalScoreDto> scores)
        {
            var now = DateTime.UtcNow.ToString("o");
            using var tx = conn.BeginTransaction();
            Exec("DELETE FROM rival_score", tx);
            Exec("DELETE FROM rival", tx);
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
        public List<FolderGroupInfo> GetFolderTree(string playSide, int? rival = null)
        {
            var (from, filter) = Source(rival);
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
            CountFolders(groups.SelectMany(g => g.Folders).ToList(), playSide, from, filter, rival);
            return groups;
        }

        /// <summary>
        /// Count every folder in one scan of the view (one query per folder took seconds per tree with real data).
        /// Falls back to one query per folder when a condition is broken, which then gets -1.
        /// </summary>
        void CountFolders(List<FolderInfo> folders, string playSide, string from, string filter, int? rival)
        {
            if (folders.Count == 0) { return; }
            try
            {
                var sums = string.Join(", ", folders.Select(f => $"COALESCE(SUM(CASE WHEN ({f.Condition}) THEN 1 ELSE 0 END), 0)"));
                using var cmd = Command($"SELECT {sums} FROM {from} WHERE play_side = $side {filter}");
                Bind(cmd, ("$side", playSide), ("$rival", rival));
                using var r = cmd.ExecuteReader();
                r.Read();
                for (int i = 0; i < folders.Count; i++) { folders[i].Count = r.GetInt32(i); }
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
                    using var cmd = Command($"SELECT COUNT(*) FROM {from} WHERE play_side = $side {filter} AND ({f.Condition})");
                    Bind(cmd, ("$side", playSide), ("$rival", rival));
                    f.Count = Convert.ToInt32(cmd.ExecuteScalar());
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

        /// <param name="condition">SQL expression on v_chart, null for all charts</param>
        /// <param name="rival">Rival index of the play side, null for my own scores</param>
        public List<ChartRow> GetCharts(string playSide, string condition, int? rival = null)
        {
            var (from, filter) = Source(rival);
            var mine = rival == null ? "NULL AS my_ex_score, NULL AS my_clear_mark" : "my_ex_score, my_clear_mark";
            var sql = $@"SELECT song_id, difficulty, play_side, chart_type, level, notes, bpm, bpm_max, title, artist, genre,
                    series_no, series_name, clear_mark, dj_level, ex_score, miss_count, pgreat, great, bad, poor,
                    dj_point, song_dj_point, is_song_best, clear_rate, {mine}, clear_count, play_count
                FROM {from} WHERE play_side = $side {filter} {(condition == null ? "" : $"AND ({condition})")}
                ORDER BY title COLLATE NOCASE, difficulty";
            using var cmd = Command(sql);
            Bind(cmd, ("$side", playSide), ("$rival", rival));
            using var r = cmd.ExecuteReader();
            var rows = new List<ChartRow>();
            while (r.Read())
            {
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
                });
            }
            return rows;
        }

        public int CountCharts() => Convert.ToInt32(Scalar("SELECT COUNT(*) FROM chart"));

        /// <summary>Remember when a kind of data was last fetched from the core</summary>
        public void SetSynced(string name, DateTime utc)
        {
            using var cmd = Command("INSERT OR REPLACE INTO sync_info (name, synced_at) VALUES ($n, $t)");
            Bind(cmd, ("$n", name), ("$t", utc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")));
            cmd.ExecuteNonQuery();
        }

        public DateTime? GetSynced(string name)
        {
            using var cmd = Command("SELECT synced_at FROM sync_info WHERE name = $n");
            Bind(cmd, ("$n", name));
            return cmd.ExecuteScalar() is string s && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var t) ? t : null;
        }

        /// <summary>Time of the newest stored play (UTC), null when there is none</summary>
        public DateTime? LastPlayTime()
        {
            var v = Scalar("SELECT MAX(played_at) FROM play");
            return v is string s && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var t) ? t : null;
        }

        /// <summary>Store plays from the core, already stored ones are skipped</summary>
        public int SavePlays(IReadOnlyCollection<PlayDto> plays)
        {
            static int? I(string s) => int.TryParse(s, out var v) ? v : null;
            int added = 0;
            using var tx = conn.BeginTransaction();
            using var cmd = Command(@"INSERT OR IGNORE INTO play (infinitas_id, played_at, song_id, difficulty, title, level, notes, lamp, grade,
                    ex_score, miss_count, pgreat, great, good, bad, poor, combo_break, fast, slow, gauge_percent, premature_end, play_type,
                    style, style2, gauge, assist, range, source, prev_lamp, prev_ex_score, prev_miss_count)
                VALUES ($id, $at, $song, $diff, $title, $lv, $notes, $lamp, $grade, $ex, $miss, $pg, $gr, $gd, $bd, $pr, $cb, $fast, $slow,
                    $gauge_p, $pe, $pt, $style, $style2, $gauge, $assist, $range, $src, $plamp, $pex, $pmiss)", tx);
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
                    ("$plamp", p.PrevLamp), ("$pex", I(p.PrevExScore)), ("$pmiss", I(p.PrevMissCount)));
                added += cmd.ExecuteNonQuery();
            }
            tx.Commit();
            return added;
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
                Note = "曲名（英字）はゲームの英字タイトル（ローマ字読み・英訳など。選曲画面の並び順用と推定）。表示 = ×はゲームの解禁データに無い曲（NOT DISPLAYED）。数字は譜面のレベル",
                Columns = new[] { C("id", "ID", true), C("title", "曲名"), C("title2", "曲名（英字）"), C("artist", "アーティスト"), C("genre", "ジャンル"),
                    C("seriesNo", "シリーズ番号", true), C("series", "登場作品"), C("unlock", "解禁種別"), C("label", "ラベル"), C("listed", "表示") }
                    .Concat(diffs.Select(d => C(d, d, true))).ToList(),
                LocalRows = Rows($@"SELECT s.song_id, s.title, s.title2, s.artist, s.genre, s.series_no, COALESCE(se.name, 'Ver.' || s.series_no), s.unlock_type,
                        s.label, CASE s.listed WHEN 0 THEN '×' ELSE '' END, {levels}
                    FROM song s LEFT JOIN series se ON se.series_no = s.series_no LEFT JOIN chart c ON c.song_id = s.song_id
                    GROUP BY s.song_id ORDER BY s.song_id"),
            };
            var charts = new MasterDto
            {
                Key = "chart", Name = "譜面", Source = "client",
                Note = "譜面専用の ID は無く、ゲームはどこでも「曲ID ＋ 難易度」で譜面を表す。BPM は譜面ごと（曲全体の BPM はゲームに無い）",
                Columns = new List<MasterColumnDto> { C("songId", "曲ID", true), C("title", "曲名"), C("difficulty", "難易度"), C("chartType", "譜面の種類"),
                    C("level", "レベル", true), C("notes", "ノーツ数", true), C("bpm", "BPM"), C("clearRate", "全国クリアレート（%）", true) },
                LocalRows = Rows(@"SELECT c.song_id, s.title, c.difficulty, c.chart_type, c.level, c.notes, c.bpm, cr.rate
                    FROM chart c JOIN song s ON s.song_id = c.song_id LEFT JOIN clear_rate cr ON cr.song_id = c.song_id AND cr.difficulty = c.difficulty
                    ORDER BY c.song_id, c.difficulty"),
            };
            var series = new MasterDto
            {
                Key = "series", Name = "シリーズ（登場作品）", Source = "client",
                Note = "曲リストのバージョンフォルダ番号（0 = 1st style、1 = substream、2 以降 = バージョン、80 = INFINITAS）。名前はこの DB の series 表（編集できる）",
                Columns = new List<MasterColumnDto> { C("id", "ID", true), C("name", "シリーズ名"), C("songs", "曲数", true) },
                LocalRows = Rows(@"SELECT se.series_no, se.name, (SELECT COUNT(*) FROM song s WHERE s.series_no = se.series_no) FROM series se ORDER BY se.series_no"),
            };
            return new List<MasterDto> { songs, charts, series };
        }

        public List<string> GetPlayers()
        {
            using var cmd = Command("SELECT DISTINCT infinitas_id FROM play WHERE infinitas_id <> '' ORDER BY infinitas_id");
            using var r = cmd.ExecuteReader();
            var list = new List<string>();
            while (r.Read()) { list.Add(r.GetString(0)); }
            return list;
        }

        /// <summary>Plays, newest first. Every filter is optional</summary>
        public List<PlayRow> GetPlays(string infinitasId, DateTime? fromUtc, string playSide, string titleLike, string songId, string difficulty)
        {
            var where = new List<string>();
            if (infinitasId != null) { where.Add("infinitas_id = $id"); }
            if (fromUtc.HasValue) { where.Add("played_at >= $from"); }
            if (playSide != null) { where.Add("substr(difficulty, 1, 2) = $side"); }
            if (!string.IsNullOrWhiteSpace(titleLike)) { where.Add("title LIKE $title"); }
            if (songId != null) { where.Add("song_id = $song AND difficulty = $diff"); }
            using var cmd = Command($@"SELECT infinitas_id, played_at, song_id, difficulty, title, level, lamp, grade, ex_score, miss_count,
                    pgreat, great, good, bad, poor, combo_break, fast, slow, gauge_percent, premature_end, style, style2, gauge, assist, range,
                    prev_lamp, prev_ex_score, prev_miss_count
                FROM play {(where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "")} ORDER BY played_at DESC");
            Bind(cmd, ("$id", infinitasId), ("$from", fromUtc?.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")), ("$side", playSide),
                ("$title", $"%{titleLike}%"), ("$song", songId), ("$diff", difficulty));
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
                });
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
        /// Read the score table of another client database (an older copy of reflux-client.db) without storing anything.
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
            using var cmd = Command("SELECT idx, infinitas_id, dj_name FROM rival WHERE side = $side ORDER BY idx");
            Bind(cmd, ("$side", playSide));
            using var r = cmd.ExecuteReader();
            var list = new List<RivalInfo>();
            while (r.Read()) { list.Add(new RivalInfo { Index = r.GetInt32(0), InfinitasId = r.GetString(1), DjName = r.GetString(2) }); }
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

        void Exec(string sql, SqliteTransaction tx = null, params (string name, object value)[] args)
        {
            using var cmd = Command(sql, tx);
            Bind(cmd, args);
            cmd.ExecuteNonQuery();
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
