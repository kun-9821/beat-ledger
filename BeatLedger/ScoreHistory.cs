using Microsoft.Data.Sqlite;

namespace BeatLedger
{
    /// <summary>The statistics as of the end of a past day: my scores (one player's) then</summary>
    /// <param name="Utc">The end of the day (the next day 00:00 local), UTC</param>
    /// <param name="Day">The local day</param>
    public sealed record AsOf(string Player, DateTime Utc, DateTime Day);

    /// <summary>
    /// score_history: each player's best per chart from the time it changed, for the statistics as of a past day.
    ///
    /// Rows are added when the scores are synced: a chart whose lamp / EX score / miss count / unlock state differs from the player's
    /// latest row gets a row at the time of the sync (the game's best is the truth; plays Reflux missed are caught too). When the plays
    /// arrive, a synced change moves to the time of the play that made it (RefineHistoryTimes), so a day without the client open is right.
    /// The first time a player is synced, the history is filled from the player's baseline (score_baseline, every chart at that time)
    /// and the plays after it; without a baseline it starts at that sync. Days before the first row can't be shown.
    /// Clear / play counts are not kept (they change with every play).
    /// </summary>
    public sealed partial class ScoreDatabase
    {
        const string TimeFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        static readonly string[] LampOrder = { "NP", "F", "AC", "EC", "NC", "HC", "EX", "FC", "PFC" };
        static int LampRankOf(string lamp) => Math.Max(0, Array.IndexOf(LampOrder, lamp ?? "NP"));

        record struct Best(int? Unlocked, string Lamp, int Ex, int? Miss)
        {
            public bool SameScore(Best o) => Lamp == o.Lamp && Ex == o.Ex && Miss == o.Miss;
        }

        static Best BestOf(ScoreDto s) => new(s.Unlocked ? 1 : 0, s.Lamp ?? "NP", s.ExScore, s.MissCount);

        /// <summary>Key of the as-of day TEMP table score_at was last filled for, null when the history changed since</summary>
        AsOf asOfFilled;

        void RecordHistory(IReadOnlyCollection<ScoreDto> scores, string infinitasId, SqliteTransaction tx)
        {
            if (string.IsNullOrEmpty(infinitasId)) { return; }
            /* Nothing played at all: the core hasn't really read the player (would look like every best was lost) */
            if (!scores.Any(s => s.Lamp != null && s.Lamp != "NP")) { return; }

            var charts = new HashSet<(string, string)>();
            using (var cmd = Command("SELECT song_id, difficulty FROM chart", tx))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) { charts.Add((r.GetString(0), r.GetString(1))); }
            }
            var incoming = scores.Where(s => charts.Contains((s.SongId, s.Difficulty)))
                .GroupBy(s => (s.SongId, s.Difficulty)).ToDictionary(g => g.Key, g => BestOf(g.Last()));

            var latest = LatestBests(infinitasId, tx);
            var now = DateTime.UtcNow.ToString(TimeFormat);
            using var insert = InsertHistoryCommand(tx);
            void Add((string song, string diff) key, string at, Best b, string source)
            {
                Bind(insert, ("$id", infinitasId), ("$song", key.song), ("$diff", key.diff), ("$at", at), ("$u", b.Unlocked),
                    ("$lamp", b.Lamp), ("$ex", b.Ex), ("$miss", b.Miss), ("$src", source));
                insert.ExecuteNonQuery();
            }

            if (latest.Count == 0)
            {
                latest = Backfill(infinitasId, incoming, tx, Add);
                if (latest == null)
                {
                    foreach (var (key, b) in incoming) { Add(key, now, b, "snapshot"); }
                    return;
                }
            }
            foreach (var (key, b) in incoming)
            {
                if (!latest.TryGetValue(key, out var last)) { Add(key, now, b, "snapshot"); }
                else if (!b.SameScore(last)) { Add(key, now, b, "sync"); }
                else if (b.Unlocked != last.Unlocked) { Add(key, now, b, "unlock"); }
            }
        }

        SqliteCommand InsertHistoryCommand(SqliteTransaction tx) => Command(
            @"INSERT OR REPLACE INTO score_history (infinitas_id, song_id, difficulty, valid_from, unlocked, lamp, ex_score, miss_count, source)
              VALUES ($id, $song, $diff, $at, $u, $lamp, $ex, $miss, $src)", tx);

        /// <summary>The player's latest history row per chart</summary>
        Dictionary<(string, string), Best> LatestBests(string infinitasId, SqliteTransaction tx)
        {
            var result = new Dictionary<(string, string), Best>();
            using var cmd = Command(@"SELECT song_id, difficulty, unlocked, lamp, ex_score, miss_count FROM (
                    SELECT *, ROW_NUMBER() OVER (PARTITION BY song_id, difficulty ORDER BY valid_from DESC) AS rn
                    FROM score_history WHERE infinitas_id = $id) WHERE rn = 1", tx);
            Bind(cmd, ("$id", infinitasId));
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                result[(r.GetString(0), r.GetString(1))] = new Best(r.IsDBNull(2) ? null : r.GetInt32(2), r.GetString(3), r.GetInt32(4), r.IsDBNull(5) ? null : r.GetInt32(5));
            }
            return result;
        }

        /// <summary>
        /// A player's first history: every chart as in the baseline (charts missing from it were unplayed; unlock states as now, they
        /// aren't in the baseline), then the bests the plays after it made. Returns the bests after the plays, null without a baseline
        /// </summary>
        Dictionary<(string, string), Best> Backfill(string infinitasId, Dictionary<(string, string), Best> incoming, SqliteTransaction tx,
            Action<(string, string), string, Best, string> add)
        {
            string takenAt = null;
            var baseline = new Dictionary<(string, string), Best>();
            using (var cmd = Command("SELECT song_id, difficulty, lamp, ex_score, miss_count, taken_at FROM score_baseline WHERE infinitas_id = $id", tx))
            {
                Bind(cmd, ("$id", infinitasId));
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    baseline[(r.GetString(0), r.GetString(1))] = new Best(null, r.GetString(2), r.GetInt32(3), r.IsDBNull(4) ? null : r.GetInt32(4));
                    takenAt = r.GetString(5);
                }
            }
            if (takenAt == null) { return null; }
            takenAt = DateTime.Parse(takenAt, null, System.Globalization.DateTimeStyles.AdjustToUniversal).ToString(TimeFormat);

            var state = new Dictionary<(string, string), Best>();
            foreach (var (key, now) in incoming)
            {
                var b = baseline.TryGetValue(key, out var v) ? v with { Unlocked = now.Unlocked } : new Best(now.Unlocked, "NP", 0, null);
                state[key] = b;
                add(key, takenAt, b, "baseline");
            }

            using (var cmd = Command(@"SELECT played_at, song_id, difficulty, lamp, ex_score, miss_count, premature_end, prev_lamp, prev_ex_score, prev_miss_count
                    FROM play WHERE infinitas_id = $id AND played_at > $t AND COALESCE(battle, 0) = 0 AND COALESCE(hran, 0) = 0 AND special IS NULL
                    ORDER BY played_at", tx))
            {
                Bind(cmd, ("$id", infinitasId), ("$t", takenAt));
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var key = (r.GetString(1), r.GetString(2));
                    if (!state.TryGetValue(key, out var before)) { continue; }
                    var b = before;
                    if (!r.IsDBNull(7))
                    {
                        /* The game's best just before the play: also catches plays Reflux missed */
                        b = b with { Lamp = r.GetString(7), Ex = r.IsDBNull(8) ? 0 : r.GetInt32(8), Miss = r.IsDBNull(9) ? null : r.GetInt32(9) };
                    }
                    b = WithPlay(b, r.IsDBNull(3) ? null : r.GetString(3), r.IsDBNull(4) ? null : r.GetInt32(4),
                        r.IsDBNull(5) ? null : r.GetInt32(5), !r.IsDBNull(6) && r.GetInt32(6) == 1);
                    if (!b.SameScore(before))
                    {
                        state[key] = b;
                        add(key, r.GetString(0), b, "play");
                    }
                }
            }
            return state;
        }

        /// <summary>The best after a play, as the game keeps it (a play ended prematurely has no miss count)</summary>
        static Best WithPlay(Best b, string lamp, int? ex, int? miss, bool premature) => b with
        {
            Lamp = LampRankOf(lamp) > LampRankOf(b.Lamp) ? lamp : b.Lamp,
            Ex = Math.Max(b.Ex, ex ?? 0),
            Miss = !premature && miss.HasValue && (!b.Miss.HasValue || miss < b.Miss) ? miss : b.Miss,
        };

        /// <summary>
        /// Synced changes (source = sync) move to the time of the play that made them: among the plays of the chart after the previous row,
        /// the first one with the new lamp, EX score or miss count, else the last one. Without such a play (not fetched yet, or a play
        /// Reflux missed) the row stays at the sync time and is tried again when plays come
        /// </summary>
        void RefineHistoryTimes(SqliteTransaction tx)
        {
            var rows = new List<(long rowid, string id, string song, string diff, string at, Best now, string prevAt, Best prev)>();
            using (var cmd = Command(@"SELECT h.rowid, h.infinitas_id, h.song_id, h.difficulty, h.valid_from, h.lamp, h.ex_score, h.miss_count,
                    p.valid_from, p.lamp, p.ex_score, p.miss_count
                FROM score_history h
                JOIN score_history p ON p.infinitas_id = h.infinitas_id AND p.song_id = h.song_id AND p.difficulty = h.difficulty
                    AND p.valid_from = (SELECT MAX(q.valid_from) FROM score_history q WHERE q.infinitas_id = h.infinitas_id
                        AND q.song_id = h.song_id AND q.difficulty = h.difficulty AND q.valid_from < h.valid_from)
                WHERE h.source = 'sync'", tx))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    rows.Add((r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
                        new Best(null, r.GetString(5), r.GetInt32(6), r.IsDBNull(7) ? null : r.GetInt32(7)), r.GetString(8),
                        new Best(null, r.GetString(9), r.GetInt32(10), r.IsDBNull(11) ? null : r.GetInt32(11))));
                }
            }
            if (rows.Count == 0) { return; }

            using var plays = Command(@"SELECT played_at, lamp, ex_score, miss_count, premature_end FROM play
                WHERE infinitas_id = $id AND song_id = $song AND difficulty = $diff AND played_at > $from AND played_at <= $to
                    AND COALESCE(battle, 0) = 0 AND COALESCE(hran, 0) = 0 AND special IS NULL
                ORDER BY played_at", tx);
            using var update = Command("UPDATE OR IGNORE score_history SET valid_from = $at, source = 'play' WHERE rowid = $r", tx);
            foreach (var h in rows)
            {
                Bind(plays, ("$id", h.id), ("$song", h.song), ("$diff", h.diff), ("$from", h.prevAt), ("$to", h.at));
                string first = null, last = null;
                using (var r = plays.ExecuteReader())
                {
                    while (r.Read())
                    {
                        last = r.GetString(0);
                        if (first != null) { continue; }
                        var lamp = r.IsDBNull(1) ? null : r.GetString(1);
                        int? ex = r.IsDBNull(2) ? null : r.GetInt32(2), miss = r.IsDBNull(3) ? null : r.GetInt32(3);
                        bool premature = !r.IsDBNull(4) && r.GetInt32(4) == 1;
                        if ((h.now.Lamp != h.prev.Lamp && lamp == h.now.Lamp) || (h.now.Ex != h.prev.Ex && ex == h.now.Ex)
                            || (h.now.Miss != h.prev.Miss && !premature && miss == h.now.Miss))
                        {
                            first = last;
                        }
                    }
                }
                var at = first ?? last;
                if (at == null) { continue; }
                Bind(update, ("$at", at), ("$r", h.rowid));
                update.ExecuteNonQuery();
            }
        }

        /// <summary>The player to show the history of: the given one when it has history, else the one synced last</summary>
        public string HistoryPlayer(string preferred)
        {
            if (!string.IsNullOrEmpty(preferred))
            {
                using var cmd = Command("SELECT EXISTS (SELECT 1 FROM score_history WHERE infinitas_id = $id)");
                Bind(cmd, ("$id", preferred));
                if (Convert.ToInt64(cmd.ExecuteScalar()) == 1) { return preferred; }
            }
            return Scalar("SELECT infinitas_id FROM score_history ORDER BY valid_from DESC LIMIT 1") as string;
        }

        /// <summary>When the player's history starts (UTC), null without history</summary>
        public DateTime? HistoryStart(string infinitasId)
        {
            using var cmd = Command("SELECT MIN(valid_from) FROM score_history WHERE infinitas_id = $id");
            Bind(cmd, ("$id", infinitasId));
            return cmd.ExecuteScalar() is string s ? DateTime.Parse(s, null, System.Globalization.DateTimeStyles.AdjustToUniversal) : null;
        }

        /// <summary>
        /// Fill the TEMP table score_at with the player's bests at the time (the latest history row of each chart up to then), for the
        /// TEMP view v_chart_at. Only the charts there were then (by the added version's date, or when the client first saw the chart).
        /// Charts without a row then (not seen yet) are NO PLAY as long as the core knows them, with today's unlock state, like a chart
        /// without a history row. Grades come from the EX score like the rivals'; clear / play counts are unknown (null)
        /// </summary>
        void FillAsOf(AsOf asOf)
        {
            if (asOf == asOfFilled) { return; }
            var lampCase = string.Join("\n        ", Names.LampToClearMark.Select(kv => $"WHEN sc.lamp = '{kv.Key}' THEN '{kv.Value}'"));
            Exec($@"
CREATE TEMP TABLE IF NOT EXISTS score_at (
    song_id TEXT NOT NULL, difficulty TEXT NOT NULL, unlocked INTEGER, lamp TEXT, grade TEXT, ex_score INTEGER, miss_count INTEGER,
    pgreat INTEGER, great INTEGER, bad INTEGER, poor INTEGER, clear_count INTEGER, play_count INTEGER,
    PRIMARY KEY (song_id, difficulty));
CREATE TEMP VIEW IF NOT EXISTS v_chart_at_base AS
{ChartBaseSelect(lampCase, "JOIN temp.score_at sc")}
CREATE TEMP VIEW IF NOT EXISTS v_chart_at AS
SELECT b.*,
    MAX(b.dj_point) OVER w AS song_dj_point,
    CASE WHEN b.dj_point IS NOT NULL
          AND ROW_NUMBER() OVER (PARTITION BY b.song_id, b.play_side ORDER BY b.dj_point DESC, b.difficulty) = 1
         THEN 1 ELSE 0 END AS is_song_best
FROM v_chart_at_base b
WINDOW w AS (PARTITION BY b.song_id, b.play_side);");

            var grade = string.Concat(new[] { "AAA", "AA", "A", "B", "C", "D", "E" }.Select((g, i) => $"WHEN h.ex_score * 9 >= c.notes * 2 * {8 - i} THEN '{g}' "));
            /* One statement each, no transaction: reads on the UI thread don't take the DB lock the writes take */
            Exec("DELETE FROM temp.score_at");
            Exec($@"
INSERT INTO temp.score_at (song_id, difficulty, unlocked, lamp, grade, ex_score, miss_count)
SELECT c.song_id, c.difficulty,
    COALESCE(h.unlocked, cur.unlocked),
    CASE WHEN h.song_id IS NOT NULL THEN h.lamp WHEN cur.song_id IS NOT NULL THEN 'NP' END,
    CASE WHEN h.song_id IS NULL THEN CASE WHEN cur.song_id IS NOT NULL THEN 'NP' END
         WHEN h.ex_score = 0 THEN CASE WHEN h.lamp = 'NP' THEN 'NP' ELSE 'F' END
         WHEN c.notes <= 0 THEN 'F'
         {grade}ELSE 'F' END,
    CASE WHEN h.song_id IS NOT NULL THEN h.ex_score WHEN cur.song_id IS NOT NULL THEN 0 END,
    h.miss_count
FROM chart c
LEFT JOIN (SELECT song_id, difficulty, unlocked, lamp, ex_score, miss_count,
        ROW_NUMBER() OVER (PARTITION BY song_id, difficulty ORDER BY valid_from DESC) AS rn
    FROM score_history WHERE infinitas_id = $id AND valid_from < $t) h
    ON h.song_id = c.song_id AND h.difficulty = c.difficulty AND h.rn = 1
LEFT JOIN score cur ON cur.song_id = c.song_id AND cur.difficulty = c.difficulty
WHERE CASE WHEN COALESCE(c.added_version, '') <> '' THEN substr(c.added_version, 1, 8) <= $day
           ELSE c.added_at IS NULL OR c.added_at < $t END", null,
                ("$id", asOf.Player), ("$t", asOf.Utc.ToString(TimeFormat)), ("$day", asOf.Day.ToString("yyyyMMdd")));
            asOfFilled = asOf;
        }
    }
}
