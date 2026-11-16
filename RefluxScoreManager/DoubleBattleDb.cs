namespace Reflux.ScoreManager
{
    /// <summary>
    /// The DOUBLE BATTLE bests (DoubleBattle): TEMP table db_score is filled from one player's DB plays (up to a time for the statistics
    /// as of a past day), and TEMP view v_db_chart has the columns of v_chart with every SP chart once per category (play_side = category
    /// code, notes = twice the SP notes). The folder conditions, counts and folder lamps work on it as on v_chart.
    /// No DJ POINT, clear rate or rivals for DB.
    /// </summary>
    public sealed partial class ScoreDatabase
    {
        /// <summary>Player and time db_score was last filled for, null when the plays changed since</summary>
        (string player, DateTime? until)? dbFilled;

        /// <summary>The player of the DB bests while set (the HTML export's player), else the core's</summary>
        public string DoubleBattlePlayer { get; set; }

        /// <summary>The player whose DB bests are shown: the core's, or else the one who played DB last</summary>
        string DbPlayer(AsOf asOf) =>
            asOf?.Player ?? DoubleBattlePlayer ?? CurrentPlayer.InfinitasId ?? Scalar("SELECT infinitas_id FROM play WHERE battle = 1 ORDER BY played_at DESC LIMIT 1") as string;

        void FillDb(AsOf asOf)
        {
            var key = (DbPlayer(asOf), asOf?.Utc);
            if (dbFilled == key) { return; }
            var lampCase = string.Join("\n        ", Names.LampToClearMark.Select(kv => $"WHEN sc.lamp = '{kv.Key}' THEN '{kv.Value}'"));
            var categories = string.Join(" UNION ALL ", DoubleBattle.Categories.Select(c => $"SELECT '{c.code}' AS code"));
            Exec($@"
CREATE TEMP TABLE IF NOT EXISTS db_score (
    side TEXT NOT NULL, song_id TEXT NOT NULL, difficulty TEXT NOT NULL, lamp TEXT, grade TEXT, ex_score INTEGER, miss_count INTEGER,
    pgreat INTEGER, great INTEGER, bad INTEGER, poor INTEGER, clear_count INTEGER, play_count INTEGER,
    PRIMARY KEY (side, song_id, difficulty));
CREATE TEMP VIEW IF NOT EXISTS v_db_chart AS
SELECT
    c.song_id, c.difficulty, k.code AS play_side, c.chart_type, c.level, c.notes * 2 AS notes, c.bpm, c.bpm_min, c.bpm_max,
    s.title, s.title2, s.artist, s.genre, s.series_no,
    COALESCE(se.name, 'Ver.' || s.series_no) AS series_name,
    s.unlock_type, s.label, s.pack_item_id,
    sp.unlocked, sc.lamp, sc.grade, sc.ex_score, sc.miss_count, sc.pgreat, sc.great, sc.bad, sc.poor,
    sc.clear_count, sc.play_count, c.added_version, c.added_at,
    CASE
        WHEN s.listed = 0 THEN 'NOT DISPLAYED'
        WHEN sp.unlocked = 0 THEN 'LOCKED'
        WHEN sc.lamp IS NULL THEN 'NO PLAY'
        {lampCase}
        ELSE 'NO PLAY'
    END AS clear_mark,
    CASE
        WHEN s.listed = 0 THEN 'NOT DISPLAYED'
        WHEN sp.unlocked = 0 THEN 'LOCKED'
        WHEN sc.grade IS NULL THEN 'NO PLAY'
        WHEN c.notes > 0 AND sc.ex_score >= c.notes * 4 THEN 'MAX'
        ELSE sc.grade
    END AS dj_level,
    NULL AS dj_point, NULL AS clear_rate, NULL AS song_dj_point, 0 AS is_song_best
FROM chart c
JOIN song s ON s.song_id = c.song_id
CROSS JOIN ({categories}) k
LEFT JOIN temp.db_score sc ON sc.side = k.code AND sc.song_id = c.song_id AND sc.difficulty = c.difficulty
LEFT JOIN score sp ON sp.song_id = c.song_id AND sp.difficulty = c.difficulty
LEFT JOIN series se ON se.series_no = s.series_no
WHERE c.play_side = 'SP';");

            /* The k-th DJ LEVEL from F needs k/9 of the max: DB notes (twice the SP notes) × 2 */
            var grade = string.Concat(new[] { "AAA", "AA", "A", "B", "C", "D", "E" }.Select((g, i) => $"WHEN b.ex_score * 9 >= c.notes * 4 * {8 - i} THEN '{g}' "));
            var rank = "CASE dlamp WHEN 'F' THEN 1 WHEN 'AC' THEN 2 WHEN 'EC' THEN 3 WHEN 'NC' THEN 4 WHEN 'HC' THEN 5 WHEN 'EX' THEN 6 WHEN 'FC' THEN 7 WHEN 'PFC' THEN 8 ELSE 0 END";
            var unrank = "CASE b.lamp_rank WHEN 1 THEN 'F' WHEN 2 THEN 'AC' WHEN 3 THEN 'EC' WHEN 4 THEN 'NC' WHEN 5 THEN 'HC' WHEN 6 THEN 'EX' WHEN 7 THEN 'FC' WHEN 8 THEN 'PFC' ELSE 'NP' END";
            /* One statement each, no transaction: reads on the UI thread don't take the DB lock the writes take */
            Exec("DELETE FROM temp.db_score");
            Exec($@"
INSERT INTO temp.db_score (side, song_id, difficulty, lamp, grade, ex_score, miss_count, pgreat, great, bad, poor, clear_count, play_count)
SELECT b.side, b.song_id, b.difficulty, {unrank},
    CASE WHEN b.ex_score = 0 OR c.notes <= 0 THEN 'F' {grade}ELSE 'F' END,
    b.ex_score, b.miss_count, b.pgreat, b.great, b.bad, b.poor, b.clear_count, b.play_count
FROM (
    SELECT side, song_id, difficulty,
        MAX({rank}) AS lamp_rank,
        MAX(COALESCE(ex_score, 0)) AS ex_score,
        MIN(miss) AS miss_count,
        MAX(CASE WHEN rn = 1 THEN pgreat END) AS pgreat, MAX(CASE WHEN rn = 1 THEN great END) AS great,
        MAX(CASE WHEN rn = 1 THEN bad END) AS bad, MAX(CASE WHEN rn = 1 THEN poor END) AS poor,
        SUM(CASE WHEN dlamp NOT IN ('F', 'NP') THEN 1 ELSE 0 END) AS clear_count,
        COUNT(*) AS play_count
    FROM (
        SELECT d.*, ROW_NUMBER() OVER (PARTITION BY side, song_id, difficulty ORDER BY COALESCE(ex_score, 0) DESC, played_at) AS rn
        FROM (
            SELECT {DoubleBattle.CategorySql()} AS side, song_id, difficulty, {DoubleBattle.LampSql()} AS dlamp, ex_score,
                {DoubleBattle.MissSql()} AS miss, pgreat, great, bad, poor, played_at
            FROM play WHERE battle = 1 AND infinitas_id = $id AND ($t IS NULL OR played_at < $t)) d) r
    GROUP BY side, song_id, difficulty) b
JOIN chart c ON c.song_id = b.song_id AND c.difficulty = b.difficulty", null,
                ("$id", key.Item1 ?? ""), ("$t", asOf?.Utc.ToString(TimeFormat)));
            dbFilled = key;
        }
    }
}
