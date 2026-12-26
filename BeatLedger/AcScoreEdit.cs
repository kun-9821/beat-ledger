using Microsoft.Data.Sqlite;

namespace BeatLedger
{
    public sealed partial class ScoreDatabase
    {
        /// <summary>
        /// Write an arcade score by hand (ac_score.edited_at is set). A chart the arcade file didn't have is added; when the file had no song
        /// matched to the INFINITAS song, a song named by the INFINITAS title is added (it then matches by the title). PGREAT / GREAT are
        /// cleared when the EX score changed (they would no longer add up)
        /// </summary>
        public void SaveAcScoreEdit(AcChartRow row, int level, string lamp, int? exScore, int? missCount, string djLevel)
        {
            using var tx = conn.BeginTransaction();
            var acTitle = row.AcTitle;
            if (acTitle == null)
            {
                if (row.SongId == null) { throw new InvalidOperationException("曲が分かりません"); }
                string title, artist, genre;
                int? seriesNo;
                using (var cmd = Command("SELECT title, artist, genre, series_no FROM song WHERE song_id = $id", tx))
                {
                    Bind(cmd, ("$id", row.SongId));
                    using var r = cmd.ExecuteReader();
                    if (!r.Read()) { throw new InvalidOperationException("INF の曲が見つかりません"); }
                    title = r.GetString(0);
                    artist = r.IsDBNull(1) ? null : r.GetString(1);
                    genre = r.IsDBNull(2) ? null : r.GetString(2);
                    seriesNo = r.IsDBNull(3) ? null : r.GetInt32(3);
                }
                using (var cmd = Command("SELECT song_id FROM ac_song WHERE ac_ver = $ver AND side = $s AND ac_title = $t", tx))
                {
                    Bind(cmd, ("$ver", row.AcVer), ("$s", row.PlaySide), ("$t", title));
                    if (cmd.ExecuteScalar() is object other && (other as string) != row.SongId)
                    {
                        throw new InvalidOperationException($"AC の CSV に同じ曲名「{title}」の別の曲があるため、追加できません（曲の照合を確認してください）");
                    }
                }
                Exec(@"INSERT OR IGNORE INTO ac_song (ac_ver, side, ac_title, version, genre, artist, play_count, last_played, series_no, song_id, match)
                    VALUES ($ver, $s, $t, NULL, $g, $a, NULL, NULL, $no, $id, $m)", tx,
                    ("$ver", row.AcVer), ("$s", row.PlaySide), ("$t", title), ("$g", genre), ("$a", artist), ("$no", seriesNo),
                    ("$id", row.SongId), ("$m", MusicAliasResolver.ByTitle));
                acTitle = title;
            }
            Exec(@"INSERT INTO ac_score (ac_ver, side, ac_title, difficulty, level, ex_score, pgreat, great, miss_count, lamp, dj_level, edited_at)
                VALUES ($ver, $s, $t, $d, $lv, $ex, NULL, NULL, $miss, $lamp, $dj, $now)
                ON CONFLICT (ac_ver, side, ac_title, difficulty) DO UPDATE SET level = excluded.level,
                    pgreat = CASE WHEN ac_score.ex_score IS excluded.ex_score THEN ac_score.pgreat END,
                    great = CASE WHEN ac_score.ex_score IS excluded.ex_score THEN ac_score.great END,
                    ex_score = excluded.ex_score, miss_count = excluded.miss_count, lamp = excluded.lamp, dj_level = excluded.dj_level,
                    edited_at = excluded.edited_at", tx,
                ("$ver", row.AcVer), ("$s", row.PlaySide), ("$t", acTitle), ("$d", row.Difficulty), ("$lv", level),
                ("$ex", exScore is > 0 ? exScore : null), ("$miss", missCount), ("$lamp", lamp), ("$dj", djLevel), ("$now", DateTime.UtcNow.ToString("o")));
            tx.Commit();
        }

        /// <summary>Remove one arcade chart (it is then "AC に無い"); importing the CSV again brings it back</summary>
        public void DeleteAcScore(AcChartRow row)
        {
            Exec("DELETE FROM ac_score WHERE ac_ver = $ver AND side = $s AND ac_title = $t AND difficulty = $d", null,
                ("$ver", row.AcVer), ("$s", row.PlaySide), ("$t", row.AcTitle), ("$d", row.Difficulty));
        }

        /// <summary>Arcade charts of a version and side changed by hand</summary>
        public int CountAcEdits(int ver, string side)
        {
            using var cmd = Command("SELECT COUNT(*) FROM ac_score WHERE ac_ver = $ver AND side = $s AND edited_at IS NOT NULL");
            Bind(cmd, ("$ver", ver), ("$s", side));
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        /// <summary>
        /// Before an import replaces a version and side: the charts changed by hand and their songs (SQL that puts them back after the import).
        /// The songs go back only when the file doesn't have them; the charts replace the file's
        /// </summary>
        void KeepAcEdits(SqliteTransaction tx, int ver, string side)
        {
            Exec(@"CREATE TEMP TABLE IF NOT EXISTS ac_keep_score AS SELECT * FROM ac_score WHERE 0;
                CREATE TEMP TABLE IF NOT EXISTS ac_keep_song AS SELECT * FROM ac_song WHERE 0;
                DELETE FROM ac_keep_score; DELETE FROM ac_keep_song;", tx);
            Exec("INSERT INTO ac_keep_score SELECT * FROM ac_score WHERE ac_ver = $ver AND side = $s AND edited_at IS NOT NULL", tx, ("$ver", ver), ("$s", side));
            Exec(@"INSERT INTO ac_keep_song SELECT * FROM ac_song a WHERE a.ac_ver = $ver AND a.side = $s
                AND EXISTS (SELECT 1 FROM ac_keep_score k WHERE k.ac_title = a.ac_title)", tx, ("$ver", ver), ("$s", side));
        }

        void RestoreAcEdits(SqliteTransaction tx)
        {
            Exec(@"INSERT OR IGNORE INTO ac_song SELECT * FROM ac_keep_song;
                INSERT OR REPLACE INTO ac_score SELECT * FROM ac_keep_score;
                DROP TABLE ac_keep_score; DROP TABLE ac_keep_song;", tx);
        }
    }

    /// <summary>
    /// Edits the arcade score of one chart by hand (AC比較): for keeping the arcade scores up to date without the arcade's premium
    /// service (no more score CSV). Opened from the chart list of AC比較 (double-click, Enter, F2, right-click)
    /// </summary>
    public sealed class AcScoreEditDialog : Form
    {
        static readonly string[] LampCodes = { "NP", "F", "AC", "EC", "NC", "HC", "EX", "FC" };
        static readonly string[] Grades = { "F", "E", "D", "C", "B", "A", "AA", "AAA" };
        const string Auto = "自動（" + ColumnLayout.ExShort + " とノーツ数から）", NoGrade = "なし（---）";

        readonly NumericUpDown level = new() { Minimum = 1, Maximum = 12, Width = 60 };
        readonly ComboBox lamp = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        readonly TextBox ex = new() { Width = 80 };
        readonly TextBox miss = new() { Width = 80 };
        readonly ComboBox grade = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        readonly Label gradeNote = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(0, 6, 0, 0) };
        readonly AcChartRow row;

        public int Level => (int)level.Value;
        public string Lamp => LampCodes[lamp.SelectedIndex];
        public int? ExScore => int.TryParse(ex.Text.Trim(), out var v) && v > 0 ? v : null;
        public int? MissCount => int.TryParse(miss.Text.Trim(), out var v) && v >= 0 ? v : null;
        public string DjLevel => (grade.SelectedItem as string) switch
        {
            Auto => AutoGrade(),
            NoGrade => null,
            var g => g,
        };
        /// <summary>The user chose to remove the arcade chart</summary>
        public bool DeleteRequested { get; private set; }

        /// <summary>DJ LEVEL from the EX score and the notes of the INFINITAS chart (EX × 9 ≥ max × k, as v_chart)</summary>
        string AutoGrade()
        {
            if (ExScore is not int score || row.Notes is not int notes || notes <= 0) { return null; }
            for (int k = 8; k >= 2; k--)
            {
                if (score * 9 >= notes * 2 * k) { return Grades[k - 1]; }
            }
            return "F";
        }

        public AcScoreEditDialog(AcChartRow row, string versionName)
        {
            this.row = row;
            Text = "AC のスコアを編集";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(8);

            foreach (var c in LampCodes) { lamp.Items.Add(Names.LampToClearMark[c]); }
            lamp.SelectedIndex = Math.Max(0, Array.IndexOf(LampCodes, row.AcLamp ?? "NP"));
            level.Value = Math.Clamp(row.AcLevel ?? row.Level ?? 1, 1, 12);
            ex.Text = row.AcExScore?.ToString() ?? "";
            miss.Text = row.AcExScore > 0 || !row.InAc ? row.AcMissCount?.ToString() ?? "" : "";
            if (row.Notes is int) { grade.Items.Add(Auto); }
            grade.Items.Add(NoGrade);
            grade.Items.AddRange(Grades.Reverse().ToArray());
            var autoNow = AutoGrade();
            grade.SelectedItem = row.Notes is int && (row.AcDjLevel == autoNow || !row.InAc) ? Auto : row.AcDjLevel ?? NoGrade;
            void ShowAuto() => gradeNote.Text = grade.SelectedItem as string == Auto ? (AutoGrade() ?? "---") : "";
            ex.TextChanged += (_, _) => ShowAuto();
            grade.SelectedIndexChanged += (_, _) => ShowAuto();
            ShowAuto();

            var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 4) };
            void Add(string label, params Control[] controls)
            {
                table.Controls.Add(new Label { Text = label, AutoSize = true, Padding = new Padding(0, 6, 8, 0) });
                var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
                flow.Controls.AddRange(controls);
                table.Controls.Add(flow);
            }
            Add("AC の Lv:", level);
            Add("クリアランプ:", lamp);
            Add("EXスコア:", ex, new Label { Text = row.Notes is int n ? $"（最大 {n * 2}。空欄 = このバージョンで未プレー）" : "（空欄 = このバージョンで未プレー）", AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(0, 6, 0, 0) });
            Add("ミスカウント:", miss, new Label { Text = "（空欄 = 不明）", AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(0, 6, 0, 0) });
            Add("DJ LEVEL:", grade, gradeNote);

            var head = new Label
            {
                AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 6), MaximumSize = new Size(520, 0),
                Text = $"{row.Title} [{row.Difficulty}]　AC {versionName}" + (row.AcTitle != null && row.AcTitle != row.Title ? $"（AC の曲名: {row.AcTitle}）" : "") +
                       (row.InInf ? $"\nINF: {row.ClearMark}　{ColumnLayout.ExShort} {(row.ExScore > 0 ? row.ExScore.ToString() : "-")}　ミス {(row.ExScore > 0 ? row.MissCount?.ToString() ?? "-" : "-")}" : "") +
                       (row.InAc ? "" : "\nAC の CSV に無い譜面です。保存すると AC の譜面として追加します。") +
                       (row.AcEdited ? "\n（手で編集した譜面です。CSV を取り込み直すときに残すかどうかを選べます）" : ""),
            };
            var ok = new Button { Text = "保存", AutoSize = true };
            var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
            var delete = new Button { Text = "AC の譜面を削除...", AutoSize = true, Margin = new Padding(3, 3, 24, 3), Enabled = row.InAc };
            ok.Click += (_, _) => { if (ValidateInput(out var error)) { DialogResult = DialogResult.OK; } else { MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); } };
            delete.Click += (_, _) =>
            {
                if (MessageBox.Show(this, "この譜面の AC のスコアを削除します（「AC に無い」譜面になります）。\nCSV を取り込み直すと元に戻ります。よろしいですか？", Text,
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) { return; }
                DeleteRequested = true;
                DialogResult = DialogResult.OK;
            };
            var bar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft };
            bar.Controls.AddRange(new Control[] { cancel, ok, delete });
            Controls.Add(table);
            Controls.Add(head);
            Controls.Add(bar);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        bool ValidateInput(out string error)
        {
            error = null;
            var exText = ex.Text.Trim();
            if (exText.Length > 0 && (!int.TryParse(exText, out var score) || score < 0 || (row.Notes is int n && score > n * 2)))
            {
                error = row.Notes is int max ? $"EXスコアは 0〜{max * 2} の数で入れてください" : "EXスコアは 0 以上の数で入れてください";
                return false;
            }
            var missText = miss.Text.Trim();
            if (missText.Length > 0 && (!int.TryParse(missText, out var m) || m < 0))
            {
                error = "ミスカウントは 0 以上の数で入れてください";
                return false;
            }
            return true;
        }
    }
}
