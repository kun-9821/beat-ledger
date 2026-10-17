using Microsoft.Data.Sqlite;

namespace Reflux.Client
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
    /// </summary>
    public sealed class ScoreDatabase : IDisposable
    {
        public const int GroupLevel = 1, GroupSeries = 2, GroupClearMark = 3, GroupDjLevel = 4;
        const int SchemaVersion = 2;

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
);", tx);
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
    updated_at  TEXT NOT NULL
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
            for (int i = 0; i < Names.ClearMarks.Length; i++)
            {
                AddFolder(tx, GroupClearMark, Names.ClearMarks[i], i, $"clear_mark = '{Names.ClearMarks[i]}'");
            }
            for (int i = 0; i < Names.DjLevels.Length; i++)
            {
                AddFolder(tx, GroupDjLevel, Names.DjLevels[i], i, $"dj_level = '{Names.DjLevels[i]}'");
            }
            foreach (var (no, name) in Names.DefaultSeries)
            {
                Exec("INSERT OR IGNORE INTO series (series_no, name) VALUES ($no, $name)", tx, ("$no", no), ("$name", name));
            }
            Exec($"PRAGMA user_version = {SchemaVersion}", tx);
            tx.Commit();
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
    CASE
        WHEN sc.unlocked = 0 THEN 'LOCKED'
        WHEN sc.lamp IS NULL THEN 'NO PLAY'
        {lampCase}
        ELSE 'NO PLAY'
    END AS clear_mark,
    CASE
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
        }
        #endregion

        #region Sync from core
        public void SaveSongsAndCharts(IEnumerable<SongDto> songs, IEnumerable<ChartDto> charts)
        {
            var now = DateTime.UtcNow.ToString("o");
            using var tx = conn.BeginTransaction();
            using (var cmd = Command(@"INSERT INTO song (song_id, title, title2, artist, genre, series_no, unlock_type, label, updated_at)
                VALUES ($id, $t, $t2, $a, $g, $s, $u, $l, $now)
                ON CONFLICT (song_id) DO UPDATE SET title = excluded.title, title2 = excluded.title2, artist = excluded.artist,
                    genre = excluded.genre, series_no = excluded.series_no, unlock_type = excluded.unlock_type,
                    label = excluded.label, updated_at = excluded.updated_at", tx))
            {
                foreach (var s in songs)
                {
                    Bind(cmd, ("$id", s.Id), ("$t", s.Title ?? ""), ("$t2", s.Title2), ("$a", s.Artist), ("$g", s.Genre),
                        ("$s", s.Folder), ("$u", s.UnlockType), ("$l", s.Label), ("$now", now));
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
            using var cmd = Command(@"INSERT INTO score (song_id, difficulty, unlocked, lamp, grade, ex_score, miss_count, pgreat, great, bad, poor, updated_at)
                SELECT $id, $d, $u, $lamp, $grade, $ex, $miss, $pg, $gr, $bad, $poor, $now
                WHERE EXISTS (SELECT 1 FROM chart WHERE song_id = $id AND difficulty = $d)
                ON CONFLICT (song_id, difficulty) DO UPDATE SET unlocked = excluded.unlocked, lamp = excluded.lamp,
                    grade = excluded.grade, ex_score = excluded.ex_score, miss_count = excluded.miss_count,
                    pgreat = excluded.pgreat, great = excluded.great, bad = excluded.bad, poor = excluded.poor,
                    updated_at = excluded.updated_at", tx);
            foreach (var s in scores)
            {
                Bind(cmd, ("$id", s.SongId), ("$d", s.Difficulty), ("$u", s.Unlocked ? 1 : 0), ("$lamp", s.Lamp),
                    ("$grade", s.Grade), ("$ex", s.ExScore), ("$miss", s.MissCount), ("$pg", s.PGreat), ("$gr", s.Great),
                    ("$bad", s.Bad), ("$poor", s.Poor), ("$now", now));
                cmd.ExecuteNonQuery();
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
        public List<FolderGroupInfo> GetFolderTree(string playSide)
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
                foreach (var f in g.Folders)
                {
                    try
                    {
                        using var cmd = Command($"SELECT COUNT(*) FROM v_chart WHERE play_side = $side AND ({f.Condition})");
                        Bind(cmd, ("$side", playSide));
                        f.Count = Convert.ToInt32(cmd.ExecuteScalar());
                    }
                    catch (SqliteException)
                    {
                        f.Count = -1; /* Broken condition */
                    }
                }
            }
            return groups;
        }

        /// <param name="condition">SQL expression on v_chart, null for all charts</param>
        public List<ChartRow> GetCharts(string playSide, string condition)
        {
            var sql = $@"SELECT song_id, difficulty, play_side, chart_type, level, notes, bpm, bpm_max, title, artist, genre,
                    series_no, series_name, clear_mark, dj_level, ex_score, miss_count, pgreat, great, bad, poor,
                    dj_point, song_dj_point, is_song_best, clear_rate
                FROM v_chart WHERE play_side = $side {(condition == null ? "" : $"AND ({condition})")}
                ORDER BY title COLLATE NOCASE, difficulty";
            using var cmd = Command(sql);
            Bind(cmd, ("$side", playSide));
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
                });
            }
            return rows;
        }

        public int CountCharts() => Convert.ToInt32(Scalar("SELECT COUNT(*) FROM chart"));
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
