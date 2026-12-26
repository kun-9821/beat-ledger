namespace BeatLedger
{
    public sealed partial class ScoreDatabase
    {
        /// <summary>Write the comment of a play (play_comment); null or blank removes it</summary>
        public void SetPlayComment(PlayRow play, string comment)
        {
            comment = PlayComments.Normalize(comment);
            if (comment == null)
            {
                Exec("DELETE FROM play_comment WHERE infinitas_id = $id AND played_at = $at AND song_id = $song AND difficulty = $diff", null,
                    ("$id", play.InfinitasId), ("$at", play.PlayedAt), ("$song", play.SongId), ("$diff", play.Difficulty));
                return;
            }
            Exec(@"INSERT INTO play_comment (infinitas_id, played_at, song_id, difficulty, comment, updated_at) VALUES ($id, $at, $song, $diff, $c, $now)
                ON CONFLICT (infinitas_id, played_at, song_id, difficulty) DO UPDATE SET comment = excluded.comment, updated_at = excluded.updated_at", null,
                ("$id", play.InfinitasId), ("$at", play.PlayedAt), ("$song", play.SongId), ("$diff", play.Difficulty),
                ("$c", comment), ("$now", DateTime.UtcNow.ToString("o")));
        }
    }

    /// <summary>
    /// The player's comments on plays (感想など), written afterwards in the play history, the personal best updates and the result screen
    /// dialog. Kept in play_comment (not the play table), shown in those lists and the HTML export
    /// </summary>
    public static class PlayComments
    {
        /// <summary>The database the comments are written to (set by MainForm)</summary>
        public static ScoreDatabase Database { get; set; }

        public const int MaxLength = 2000;

        /// <summary>Trimmed, line breaks as \n; null when blank</summary>
        public static string Normalize(string comment)
        {
            if (comment == null) { return null; }
            comment = comment.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            return comment.Length == 0 ? null : comment.Length > MaxLength ? comment[..MaxLength] : comment;
        }

        /// <summary>Ask for the comment of a play and save it. True when it changed (play.Comment is then the new one)</summary>
        public static bool Edit(IWin32Window owner, PlayRow play)
        {
            if (Database == null || play?.PlayedAt == null) { return false; }
            using var dialog = new PlayCommentDialog(play);
            if (dialog.ShowDialog(owner) != DialogResult.OK) { return false; }
            var comment = Normalize(dialog.Comment);
            if (comment == play.Comment) { return false; }
            try
            {
                Database.SetPlayComment(play, comment);
            }
            catch (Exception e)
            {
                MessageBox.Show(owner, "コメントを保存できませんでした: " + e.Message, "コメント", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            play.Comment = comment;
            return true;
        }
    }

    /// <summary>Edits the comment of one play (several lines; Ctrl+Enter = OK)</summary>
    public sealed class PlayCommentDialog : Form
    {
        readonly TextBox text = new()
        {
            Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, MaxLength = PlayComments.MaxLength,
            Font = new Font(SystemFonts.DefaultFont.FontFamily, 10.5f),
        };

        public string Comment => text.Text;

        public PlayCommentDialog(PlayRow play)
        {
            Text = "プレーのコメント";
            Width = 560;
            Height = 300;
            MinimumSize = new Size(360, 220);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = MaximizeBox = false;
            KeyPreview = true;

            var head = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = 40, Padding = new Padding(6, 6, 6, 0),
                Text = $"{play.Title} [{play.DifficultyLabel}]　{play.Time.ToLocalTime():yyyy/MM/dd HH:mm}\n" +
                       $"{play.LampName}　{ColumnLayout.ExShort} {play.ExScore?.ToString() ?? "-"}　ミス {play.MissCount?.ToString() ?? "-"}",
            };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
            var clear = new Button { Text = "コメントを消す", AutoSize = true, Margin = new Padding(3, 3, 24, 3) };
            clear.Click += (_, _) => { text.Text = ""; DialogResult = DialogResult.OK; };
            var hint = new Label { Text = "Ctrl+Enter で OK。HTML 書き出しにも出ます", AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(0, 8, 0, 0) };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(4) };
            bar.Controls.AddRange(new Control[] { cancel, ok, clear, hint });
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 4, 6, 0) };
            body.Controls.Add(text);
            Controls.Add(body);
            Controls.Add(bar);
            Controls.Add(head);
            AcceptButton = null; /* Enter is a new line */
            CancelButton = cancel;
            text.Text = (play.Comment ?? "").Replace("\n", "\r\n");
            KeyDown += (_, e) =>
            {
                if (e.KeyData == (Keys.Control | Keys.Enter)) { DialogResult = DialogResult.OK; e.Handled = e.SuppressKeyPress = true; }
            };
            Shown += (_, _) => { text.Focus(); text.SelectionStart = text.TextLength; };
        }
    }
}
