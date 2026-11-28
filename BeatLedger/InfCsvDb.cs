using Microsoft.Data.Sqlite;

namespace BeatLedger
{
    /// <summary>
    /// The INFINITAS score CSV of the KONAMI site in the database:
    ///   CSV rivals   – another player's CSV as a rival (rival / rival_score with idx 100 and up, source = csv), next to the game's rivals
    ///   own CSV      – my CSV fills the score history before it started and adds the plays of the score updates (source = csv in both)
    ///   export       – my scores and the game's rivals' in the same CSV format (InfCsvExport)
    /// </summary>
    public sealed partial class ScoreDatabase
    {
        /// <summary>First rival index of the CSV rivals (the game's rivals are 0 .. 4)</summary>
        public const int CsvRivalBase = 100;

        /// <summary>The site's dates are Japan time</summary>
        static DateTime SiteToUtc(DateTime local) => DateTime.SpecifyKind(local.AddHours(-9), DateTimeKind.Utc);

        static string SiteTime(DateTime? t) => t?.ToString("yyyy-MM-dd HH:mm");

        HashSet<(string, string)> ChartKeys(SqliteTransaction tx)
        {
            var set = new HashSet<(string, string)>();
            using var cmd = Command("SELECT song_id, difficulty FROM chart", tx);
            using var r = cmd.ExecuteReader();
            while (r.Read()) { set.Add((r.GetString(0), r.GetString(1))); }
            return set;
        }

        /// <summary>Every song for matching the titles of a score CSV (InfCsvMatcher)</summary>
        public List<(string id, string title, string artist, int series)> GetSongsForMatch()
        {
            var list = new List<(string, string, string, int)>();
            using var cmd = Command("SELECT song_id, title, artist, series_no FROM song");
            using var r = cmd.ExecuteReader();
            while (r.Read()) { list.Add((r.GetString(0), r.GetString(1), r.IsDBNull(2) ? "" : r.GetString(2), r.GetInt32(3))); }
            return list;
        }

        #region CSV rivals
        /// <summary>The CSV rival of the file's player and play side, null when not imported yet</summary>
        public RivalInfo FindCsvRival(string side, string infinitasId) =>
            GetRivals(side).FirstOrDefault(r => r.Csv && r.InfinitasId == infinitasId);

        /// <summary>The DJ NAME the game's rivals or an earlier CSV import gave the player, null when unknown</summary>
        public string KnownDjName(string infinitasId) =>
            Scalar2("SELECT dj_name FROM rival WHERE infinitas_id = $id ORDER BY CASE WHEN source IS NULL THEN 0 ELSE 1 END, updated_at DESC LIMIT 1", ("$id", infinitasId)) as string;

        object Scalar2(string sql, params (string name, object value)[] args)
        {
            using var cmd = Command(sql);
            Bind(cmd, args);
            return cmd.ExecuteScalar();
        }

        /// <summary>
        /// Import a score CSV as a CSV rival: replaces the earlier import of the same player and play side (keeps its index), else adds one.
        /// Only songs matched to INFINITAS and charts INFINITAS has are stored. Returns the charts stored
        /// </summary>
        public int ImportCsvRival(InfCsvFile file, string infinitasId, string djName)
        {
            using var tx = conn.BeginTransaction();
            int idx;
            using (var cmd = Command("SELECT idx FROM rival WHERE side = $s AND source = 'csv' AND infinitas_id = $id", tx))
            {
                Bind(cmd, ("$s", file.Side), ("$id", infinitasId));
                idx = cmd.ExecuteScalar() is long found ? (int)found : -1;
            }
            if (idx < 0)
            {
                using var cmd = Command("SELECT MAX(idx) FROM rival WHERE side = $s", tx);
                Bind(cmd, ("$s", file.Side));
                var max = cmd.ExecuteScalar() is long m ? (int)m : -1;
                idx = Math.Max(CsvRivalBase - 1, max) + 1;
            }
            Exec("DELETE FROM rival_score WHERE side = $s AND idx = $i", tx, ("$s", file.Side), ("$i", idx));
            Exec(@"INSERT OR REPLACE INTO rival (side, idx, infinitas_id, dj_name, pref_id, grade_sp, grade_dp, updated_at, source, file_name, data_at)
                   VALUES ($s, $i, $id, $n, NULL, NULL, NULL, $now, 'csv', $f, $at)", tx,
                ("$s", file.Side), ("$i", idx), ("$id", infinitasId), ("$n", djName), ("$now", DateTime.UtcNow.ToString("o")),
                ("$f", Path.GetFileName(file.Path)), ("$at", SiteTime(file.Newest)));
            var charts = ChartKeys(tx);
            int stored = 0;
            using (var cmd = Command(@"INSERT OR REPLACE INTO rival_score (side, idx, song_id, difficulty, ex_score, lamp, miss_count, play_count, score_updated, last_played)
                    VALUES ($s, $i, $song, $d, $ex, $l, $miss, $plays, $upd, $last)", tx))
            {
                foreach (var song in file.Songs.Where(s => s.SongId != null))
                {
                    foreach (var c in song.Charts.Where(c => charts.Contains((song.SongId, c.Difficulty))))
                    {
                        Bind(cmd, ("$s", file.Side), ("$i", idx), ("$song", song.SongId), ("$d", c.Difficulty), ("$ex", c.ExScore), ("$l", c.Lamp),
                            ("$miss", c.MissCount), ("$plays", c.PlayCount), ("$upd", SiteTime(c.ScoreUpdated)), ("$last", SiteTime(c.LastPlayed)));
                        cmd.ExecuteNonQuery();
                        stored++;
                    }
                }
            }
            tx.Commit();
            return stored;
        }

        public void DeleteCsvRival(string side, int idx)
        {
            if (idx < CsvRivalBase) { throw new ArgumentException("ゲームのライバルは消せません"); }
            using var tx = conn.BeginTransaction();
            Exec("DELETE FROM rival_score WHERE side = $s AND idx = $i", tx, ("$s", side), ("$i", idx));
            Exec("DELETE FROM rival WHERE side = $s AND idx = $i", tx, ("$s", side), ("$i", idx));
            tx.Commit();
        }
        #endregion

        #region My own CSV: the history before it started
        /// <summary>What importing my own CSV did</summary>
        public sealed class OwnCsvResult
        {
            /// <summary>History rows added at the CSV's 最終スコア更新時刻</summary>
            public int Added;
            /// <summary>Updated after the history started (the history has it already), or already imported</summary>
            public int Covered;
            /// <summary>The chart has no history yet (not synced) or INFINITAS doesn't have it</summary>
            public int NoHistory;
            /// <summary>Doesn't fit the history (the CSV has a better EX score than the history had then, or the history had it unplayed)</summary>
            public int Inconsistent;
            /// <summary>Played charts without a 最終スコア更新時刻</summary>
            public int NoDate;
            public DateTime? HistoryStartBefore, HistoryStartAfter;
            /// <summary>Plays added to the play history at the 最終スコア更新時刻 (source = csv)</summary>
            public int PlaysAdded;
            /// <summary>The play history has that play already (same EX score within 10 minutes), or imported before</summary>
            public int PlaysKnown;
            /// <summary>Doesn't fit what is known after that time (a better EX score than the best right after it)</summary>
            public int PlaysInconsistent;
        }

        /// <summary>
        /// My own score CSV fills the score history (the statistics as of a past day) before it started: a chart whose 最終スコア更新時刻 is before
        /// its first history row gets a row at that time. The EX score was the CSV's from then; the lamp and miss count are taken from that first
        /// row when the EX score is the same (the CSV is newer than the history start: nothing changed since), else from the CSV (an older CSV).
        /// The lamp may have improved after the score update (a later play with a lower score): the site keeps no time for that, so it counts
        /// from the score update. Before that time the chart counts as unplayed (the site keeps no older bests). Importing again adds nothing new
        /// </summary>
        public OwnCsvResult ImportOwnCsv(InfCsvFile file, string infinitasId)
        {
            var result = new OwnCsvResult { HistoryStartBefore = HistoryStart(infinitasId) };
            using var tx = conn.BeginTransaction();
            var first = new Dictionary<(string, string), (string at, Best best)>();
            using (var cmd = Command(@"SELECT song_id, difficulty, valid_from, unlocked, lamp, ex_score, miss_count FROM (
                    SELECT *, ROW_NUMBER() OVER (PARTITION BY song_id, difficulty ORDER BY valid_from) AS rn
                    FROM score_history WHERE infinitas_id = $id) WHERE rn = 1", tx))
            {
                Bind(cmd, ("$id", infinitasId));
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    first[(r.GetString(0), r.GetString(1))] = (r.GetString(2),
                        new Best(r.IsDBNull(3) ? null : r.GetInt32(3), r.GetString(4), r.GetInt32(5), r.IsDBNull(6) ? null : r.GetInt32(6)));
                }
            }
            using var insert = InsertHistoryCommand(tx);
            insert.CommandText = insert.CommandText.Replace("INSERT OR REPLACE", "INSERT OR IGNORE");
            foreach (var song in file.Songs.Where(s => s.SongId != null))
            {
                foreach (var c in song.Charts)
                {
                    var key = (song.SongId, c.Difficulty);
                    if (c.ScoreUpdated == null) { result.NoDate++; continue; }
                    if (!first.TryGetValue(key, out var f)) { result.NoHistory++; continue; }
                    var at = SiteToUtc(c.ScoreUpdated.Value).ToString(TimeFormat);
                    if (string.CompareOrdinal(at, f.at) >= 0) { result.Covered++; continue; }
                    Best b;
                    if (f.best.Ex == c.ExScore && f.best.Lamp != "NP") { b = f.best; }
                    else if (c.ExScore < f.best.Ex)
                    {
                        /* An older CSV: its lamp can't be better than the later one */
                        var lamp = LampRankOf(c.Lamp) <= LampRankOf(f.best.Lamp) ? c.Lamp : f.best.Lamp;
                        b = new Best(f.best.Unlocked, lamp, c.ExScore, c.MissCount);
                    }
                    else { result.Inconsistent++; continue; }
                    Bind(insert, ("$id", infinitasId), ("$song", song.SongId), ("$diff", c.Difficulty), ("$at", at), ("$u", b.Unlocked),
                        ("$lamp", b.Lamp), ("$ex", b.Ex), ("$miss", b.Miss), ("$src", "csv"));
                    if (insert.ExecuteNonQuery() > 0) { result.Added++; } else { result.Covered++; }
                }
            }
            ImportOwnCsvPlays(file, infinitasId, tx, result);
            tx.Commit();
            asOfFilled = null;
            dbFilled = null;
            result.HistoryStartAfter = HistoryStart(infinitasId);
            return result;
        }

        /// <summary>
        /// My own score CSV as plays in the play history: each chart's 最終スコア更新時刻 is the play that made its best EX score. Skipped when
        /// the history has that play (same chart and EX score within 10 minutes: Reflux recorded it, or it was made from a result screenshot).
        /// Otherwise a play with source = csv: the CSV's EX score, and the lamp / miss count of the first best known after that time
        /// (the score history's next row, or the game's best recorded just before the next play), but never better than the CSV's
        /// (the bests when it was downloaded). The site keeps no time for the lamp and miss count, so they count from the score update.
        /// No judges, options or gauge. Before such a play the chart was unplayed as far as the history knows (a first record)
        /// </summary>
        void ImportOwnCsvPlays(InfCsvFile file, string infinitasId, SqliteTransaction tx, OwnCsvResult result)
        {
            var plays = new Dictionary<(string, string), List<(DateTime at, int? ex, Best? prev)>>();
            using (var cmd = Command(@"SELECT song_id, difficulty, played_at, ex_score, prev_lamp, prev_ex_score, prev_miss_count FROM play
                    WHERE infinitas_id = $id AND COALESCE(battle, 0) = 0 AND COALESCE(hran, 0) = 0 AND special IS NULL", tx))
            {
                Bind(cmd, ("$id", infinitasId));
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var key = (r.GetString(0), r.GetString(1));
                    if (!plays.TryGetValue(key, out var list)) { plays[key] = list = new(); }
                    Best? prev = r.IsDBNull(4) || r.IsDBNull(5) ? null : new Best(null, r.GetString(4), r.GetInt32(5), r.IsDBNull(6) ? null : r.GetInt32(6));
                    list.Add((ParseTime(r.GetString(2)), r.IsDBNull(3) ? null : r.GetInt32(3), prev));
                }
            }
            var history = new Dictionary<(string, string), List<(DateTime at, Best best)>>();
            using (var cmd = Command("SELECT song_id, difficulty, valid_from, lamp, ex_score, miss_count FROM score_history WHERE infinitas_id = $id", tx))
            {
                Bind(cmd, ("$id", infinitasId));
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var key = (r.GetString(0), r.GetString(1));
                    if (!history.TryGetValue(key, out var list)) { history[key] = list = new(); }
                    list.Add((ParseTime(r.GetString(2)), new Best(null, r.GetString(3), r.GetInt32(4), r.IsDBNull(5) ? null : r.GetInt32(5))));
                }
            }
            var charts = new Dictionary<(string, string), (string title, int? level, int? notes)>();
            using (var cmd = Command("SELECT c.song_id, c.difficulty, s.title, c.level, c.notes FROM chart c JOIN song s ON s.song_id = c.song_id", tx))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    charts[(r.GetString(0), r.GetString(1))] = (r.IsDBNull(2) ? null : r.GetString(2), r.IsDBNull(3) ? null : r.GetInt32(3),
                        r.IsDBNull(4) ? null : r.GetInt32(4));
                }
            }

            using var insert = Command(@"INSERT OR IGNORE INTO play (infinitas_id, played_at, song_id, difficulty, title, level, notes, lamp, grade,
                    ex_score, miss_count, premature_end, play_type, source)
                VALUES ($id, $at, $song, $diff, $title, $lv, $notes, $lamp, $grade, $ex, $miss, 0, $pt, 'csv')", tx);
            foreach (var song in file.Songs.Where(s => s.SongId != null))
            {
                foreach (var c in song.Charts)
                {
                    var key = (song.SongId, c.Difficulty);
                    if (c.ScoreUpdated == null || c.ExScore <= 0 || !charts.TryGetValue(key, out var chart)) { continue; }
                    var at = SiteToUtc(c.ScoreUpdated.Value);
                    var chartPlays = plays.TryGetValue(key, out var pl) ? pl : new();
                    if (chartPlays.Any(p => p.ex == c.ExScore && Math.Abs((p.at - at).TotalMinutes) <= 10)) { result.PlaysKnown++; continue; }

                    /* The first best known after the score update: the history's next row or the game's best before the next play */
                    Best? after = null;
                    DateTime afterAt = DateTime.MaxValue;
                    if (history.TryGetValue(key, out var hl))
                    {
                        foreach (var h in hl.Where(h => h.at >= at && h.at < afterAt)) { after = h.best; afterAt = h.at; }
                    }
                    foreach (var p in chartPlays.Where(p => p.prev != null && p.at > at && p.at < afterAt)) { after = p.prev; afterAt = p.at; }
                    var lamp = c.Lamp;
                    var miss = c.MissCount;
                    if (after is Best a)
                    {
                        if (c.ExScore > a.Ex) { result.PlaysInconsistent++; continue; }
                        if (LampRankOf(a.Lamp) < LampRankOf(lamp)) { lamp = a.Lamp; }
                        if (a.Miss.HasValue && (!miss.HasValue || a.Miss > miss)) { miss = a.Miss; }
                    }
                    if (lamp == "NP") { lamp = "F"; }   /* a score without a clear lamp is a failed play */
                    Bind(insert, ("$id", infinitasId), ("$at", at.ToString(TimeFormat)), ("$song", song.SongId), ("$diff", c.Difficulty),
                        ("$title", chart.title), ("$lv", chart.level), ("$notes", chart.notes), ("$lamp", lamp),
                        ("$grade", PbUpdates.GradeOf(c.ExScore, chart.notes)), ("$ex", c.ExScore), ("$miss", miss), ("$pt", file.Side));
                    if (insert.ExecuteNonQuery() > 0) { result.PlaysAdded++; } else { result.PlaysKnown++; }
                }
            }
            if (result.PlaysAdded > 0) { RefineHistoryTimes(tx); }
        }

        static DateTime ParseTime(string s) =>
            DateTime.Parse(s, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal);

        /// <summary>Remove the rows my own CSVs added to the score history and the plays they added (returns both counts together)</summary>
        public int DeleteOwnCsvHistory(string infinitasId)
        {
            using var tx = conn.BeginTransaction();
            int n = Exec("DELETE FROM score_history WHERE infinitas_id = $id AND source = 'csv'", tx, ("$id", infinitasId));
            n += Exec("DELETE FROM play WHERE infinitas_id = $id AND source = 'csv'", tx, ("$id", infinitasId));
            tx.Commit();
            asOfFilled = null;
            dbFilled = null;
            return n;
        }

        /// <summary>Players with score history, for choosing whose CSV it is</summary>
        public List<string> GetHistoryPlayers()
        {
            var list = new List<string>();
            using var cmd = Command("SELECT DISTINCT infinitas_id FROM score_history ORDER BY infinitas_id");
            using var r = cmd.ExecuteReader();
            while (r.Read()) { list.Add(r.GetString(0)); }
            return list;
        }
        #endregion

        #region Export
        /// <summary>
        /// Rows for the CSV of my scores (the score table: the player the core read last) or of one rival (rivalIdx), one play side,
        /// with the title and artist as the site writes them
        /// </summary>
        public List<InfScoreCsv.Row> GetCsvExportRows(string side, int? rivalIdx)
        {
            var sql = rivalIdx == null
                ? @"SELECT s.song_id, s.series_no, s.title, s.artist, c.difficulty, sc.ex_score, sc.miss_count, sc.lamp, sc.play_count
                    FROM score sc JOIN chart c ON c.song_id = sc.song_id AND c.difficulty = sc.difficulty JOIN song s ON s.song_id = c.song_id
                    WHERE c.play_side = $side"
                : @"SELECT s.song_id, s.series_no, s.title, s.artist, c.difficulty, rs.ex_score, rs.miss_count, rs.lamp, rs.play_count
                    FROM rival_score rs JOIN chart c ON c.song_id = rs.song_id AND c.difficulty = rs.difficulty JOIN song s ON s.song_id = c.song_id
                    WHERE c.play_side = $side AND rs.side = $side AND rs.idx = $idx";
            using var cmd = Command(sql);
            Bind(cmd, ("$side", side), ("$idx", rivalIdx));
            using var r = cmd.ExecuteReader();
            var rows = new Dictionary<string, InfScoreCsv.Row>();
            while (r.Read())
            {
                var id = r.GetString(0);
                if (!rows.TryGetValue(id, out var row))
                {
                    rows[id] = row = new InfScoreCsv.Row(id, r.GetInt32(1), InfCsvNames.Title(id, r.GetString(2)), InfCsvNames.Artist(id, r.IsDBNull(3) ? "" : r.GetString(3)), new());
                }
                row.Charts[r.GetString(4)[2]] = (r.GetInt32(5), NullableInt(r, 6), r.GetString(7), NullableInt(r, 8));
            }
            return rows.Values.ToList();
        }

        /// <summary>Whose scores the score table has: the core's player of the last sync (the newest history row), null when unknown</summary>
        public string ScorePlayer() =>
            Scalar("SELECT infinitas_id FROM score_history WHERE source IN ('sync', 'snapshot', 'baseline', 'unlock', 'play') ORDER BY valid_from DESC LIMIT 1") as string;
        #endregion
    }
}
