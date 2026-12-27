namespace BeatLedger
{
    public class ScreenshotDto
    {
        public string Key { get; set; }
        public string File { get; set; }
        public long Size { get; set; }
    }

    /// <summary>
    /// Result screen screenshots (taken on the game PC by Reflux API Manager, served by the core). A screenshot is found by
    /// its play: &lt;play time UTC yyyyMMddTHHmmssZ&gt;_&lt;song id&gt;_&lt;difficulty&gt;. Viewed ones are kept in the data folder
    /// (screenshots\), so they still open when the game PC is off.
    /// </summary>
    public static class ScreenshotStore
    {
        public static Func<ApiClient> Client { get; set; }
        /// <summary>The client's settings (MaskRivalNames), set by MainForm</summary>
        public static ClientSettings Settings { get; set; }
        /// <summary>Keys the core has (refreshed by MainForm)</summary>
        public static HashSet<string> Available { get; private set; } = new();
        /// <summary>The core's file of each key in Available (name and size), to tell when the local copy is out of date</summary>
        static Dictionary<string, ScreenshotDto> coreFiles = new();
        static string Folder => Path.Combine(AppPaths.DataDirectory, "screenshots");

        public static string KeyOf(PlayRow r) => $"{r.Time.ToUniversalTime():yyyyMMdd'T'HHmmss'Z'}_{r.SongId}_{r.Difficulty}";

        static string LocalFile(string key) =>
            new[] { ".png", ".jpg", ".jpeg" }.Select(e => Path.Combine(Folder, key + e)).FirstOrDefault(File.Exists);

        public static bool Has(PlayRow r)
        {
            var key = KeyOf(r);
            return Available.Contains(key) || LocalFile(key) != null;
        }

        /// <summary>True when the list changed</summary>
        public static bool SetAvailable(IEnumerable<ScreenshotDto> list)
        {
            var keys = list.Select(s => s.Key).ToHashSet();
            AvailableKnown = true;
            coreFiles = list.GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.First());
            if (keys.SetEquals(Available)) { return false; }
            Available = keys;
            return true;
        }

        /// <summary>The image of a play: the local copy, or downloaded from the core (and kept). null when there is none</summary>
        public static async Task<Image> LoadAsync(PlayRow r)
        {
            var local = await GetFileAsync(r);
            /* Load through a copy in memory so the file isn't kept locked */
            return local == null ? null : Image.FromStream(new MemoryStream(await File.ReadAllBytesAsync(local)));
        }

        /// <summary>The local file of a play's image, downloaded from the core (and kept) when needed. null when there is none</summary>
        public static async Task<string> GetFileAsync(PlayRow r)
        {
            var key = KeyOf(r);
            var local = LocalFile(key);
            if (local != null && !IsStale(key, local)) { return local; }
            var client = Client?.Invoke();
            if (client == null) { return local; }
            byte[] bytes; string contentType;
            try { (bytes, contentType) = await client.GetScreenshotAsync(key); }
            catch when (local != null) { return local; }
            if (bytes == null) { return local; }
            Directory.CreateDirectory(Folder);
            var path = local ?? Path.Combine(Folder, key + (contentType == "image/jpeg" ? ".jpg" : ".png"));
            /* Through a temporary file, so a failed write keeps the old copy */
            var tmp = path + ".tmp";
            await File.WriteAllBytesAsync(tmp, bytes);
            File.Move(tmp, path, true);
            return path;
        }

        /// <summary>
        /// True when the core has the same file (same extension) with another size: it was changed on the game PC (recompressed,
        /// taken again), so the copy is fetched again. A copy converted here (PNG -> JPEG) has another extension and is kept
        /// </summary>
        static bool IsStale(string key, string local)
        {
            if (!coreFiles.TryGetValue(key, out var f) || string.IsNullOrEmpty(f.File)) { return false; }
            if (!string.Equals(Path.GetExtension(f.File), Path.GetExtension(local), StringComparison.OrdinalIgnoreCase)) { return false; }
            return new FileInfo(local).Length != f.Size;
        }

        public static string LocalPathOf(PlayRow r) => LocalFile(KeyOf(r));

        /// <summary>True once the list of the core's images was received (then a play neither the core nor the cache has an image of has none)</summary>
        public static bool AvailableKnown { get; private set; }

        /// <summary>
        /// Delete the image of a play on the game PC (through the core) and in the local cache. The core has to be reachable,
        /// else the image would come back from it. The HTML export drops it on its next run.
        /// </summary>
        public static async Task DeleteAsync(PlayRow r)
        {
            var key = KeyOf(r);
            var client = Client?.Invoke() ?? throw new InvalidOperationException("Reflux API Server に接続していません");
            await client.DeleteScreenshotAsync(key);
            foreach (var e in new[] { ".png", ".jpg", ".jpeg" })
            {
                var path = Path.Combine(Folder, key + e);
                if (File.Exists(path)) { File.Delete(path); }
            }
            Available = new HashSet<string>(Available.Where(k => k != key));
            coreFiles.Remove(key);
        }

        /// <summary>
        /// Keep the images that wait in the game PC's pending folder for the plays without one, then refresh the list of images.
        /// Tells how it went. True when any was kept
        /// </summary>
        public static bool KeepPending(IWin32Window owner, IEnumerable<PlayRow> plays)
        {
            var rows = plays.Where(r => !Has(r)).Distinct().ToList();
            if (rows.Count == 0) { return false; }
            int kept = 0, missing = 0;
            try
            {
                var client = Client?.Invoke() ?? throw new InvalidOperationException("Reflux API Server に接続していません");
                /* Small requests: waiting on the UI thread keeps the callers simple */
                foreach (var r in rows)
                {
                    if (Task.Run(() => client.KeepScreenshotAsync(KeyOf(r))).GetAwaiter().GetResult()) { kept++; } else { missing++; }
                }
                if (kept > 0) { SetAvailable(Task.Run(() => client.GetScreenshotsAsync()).GetAwaiter().GetResult()); }
            }
            catch (Exception e)
            {
                MessageBox.Show(owner, (kept > 0 ? $"{kept} 件を残したところで止まりました。\n" : "") +
                    "残せませんでした: " + (e is InvalidOperationException ? e.Message : e.GetBaseException().Message),
                    "保留中のリザルト画像", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return kept > 0;
            }
            if (missing > 0)
            {
                MessageBox.Show(owner, (kept > 0 ? $"{kept} 件を残しました。\n" : "") +
                    $"{missing} 件は保留にありませんでした。\n\n" +
                    "・保留の期限（Reflux API Manager の設定、初期値 1 日）を過ぎて消えた\n" +
                    "・撮っていない（撮影がオフ、クイックリトライ など）\n" +
                    "・Reflux API Server・Reflux API Manager が保留に対応していない古い版",
                    "保留中のリザルト画像", MessageBoxButtons.OK, kept > 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            return kept > 0;
        }

        /// <summary>Ask, then delete the image of a play. True when it was deleted</summary>
        public static bool ConfirmDelete(IWin32Window owner, PlayRow r) => ConfirmDelete(owner, new[] { r });

        /// <summary>
        /// Ask, then delete the images of the plays that have one (the others are left out). True when any was deleted
        /// </summary>
        public static bool ConfirmDelete(IWin32Window owner, IEnumerable<PlayRow> plays)
        {
            var rows = plays.Where(Has).Distinct().ToList();
            if (rows.Count == 0) { return false; }
            const int Shown = 10;
            var lines = string.Join("\n", rows.Take(Shown).Select(r => $"{r.Title} [{r.Difficulty}]　{r.Time.ToLocalTime():yyyy/MM/dd HH:mm}"));
            if (rows.Count > Shown) { lines += $"\n…ほか {rows.Count - Shown} 件"; }
            if (MessageBox.Show(owner,
                    (rows.Count == 1 ? "このプレーのリザルト画像を削除します。" : $"選んだ {rows.Count} 件のプレーのリザルト画像を削除します。") + $"\n\n{lines}\n\n" +
                    "・ゲームPCの画像と、このPCに保存した画像の両方を消します。\n・元に戻せません。\n\nよろしいですか？",
                    "リザルト画像の削除", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK)
            {
                return false;
            }
            int done = 0;
            try
            {
                /* Small requests: waiting on the UI thread keeps the callers simple */
                foreach (var r in rows)
                {
                    Task.Run(() => DeleteAsync(r)).GetAwaiter().GetResult();
                    done++;
                }
                return true;
            }
            catch (Exception e)
            {
                MessageBox.Show(owner, (rows.Count > 1 ? $"{done} 件を消したところで止まりました。\n" : "") +
                    "削除できませんでした: " + (e is InvalidOperationException ? e.Message : e.GetBaseException().Message),
                    "リザルト画像の削除", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return done > 0;
            }
        }
    }

    /// <summary>The result screen of one play</summary>
    public sealed class ScreenshotDialog : Form
    {
        readonly PictureBox picture = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
        readonly Label message = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font(SystemFonts.DefaultFont.FontFamily, 11f) };
        readonly Button btnCopy = new() { Text = "クリップボードにコピー", AutoSize = true, Enabled = false };
        readonly Button btnSave = new() { Text = "名前を付けて保存...", AutoSize = true, Enabled = false };
        readonly Button btnFolder = new() { Text = "保存フォルダを開く", AutoSize = true, Enabled = false };
        readonly Button btnDelete = new() { Text = "この画像を削除...", AutoSize = true, Enabled = false, Margin = new Padding(24, 3, 3, 3) };
        /// <summary>The image was deleted from this dialog</summary>
        public bool Deleted { get; private set; }
        /// <summary>The play's comment was changed from this dialog (play.Comment is the new one)</summary>
        public bool CommentChanged { get; private set; }
        readonly Button btnComment = new() { Text = "コメントを編集...", AutoSize = true, Margin = new Padding(12, 3, 3, 3) };
        /// <summary>The play's comment above the image, hidden when there is none</summary>
        readonly WrapLabel comment = new()
        {
            Dock = DockStyle.Top, Padding = new Padding(8, 6, 8, 6), BackColor = Color.FromArgb(0xFF, 0xF8, 0xDC),
            Font = new Font(SystemFonts.DefaultFont.FontFamily, 11f), Cursor = Cursors.Hand,
        };
        readonly CheckBox chkMask = new() { Text = "ライバルの DJ NAME を隠す", AutoSize = true, Margin = new Padding(12, 7, 3, 3) };
        readonly Label lblMask = new() { AutoSize = true, Margin = new Padding(3, 8, 3, 3), ForeColor = Color.Firebrick };
        readonly PlayRow play;
        ResultMask.Status maskStatus;
        Image original;
        /// <summary>The image with the rivals' names hidden; null until needed or when no rival panel was found</summary>
        Bitmap masked;
        bool maskTried;

        public ScreenshotDialog(PlayRow play)
        {
            this.play = play;
            Text = $"リザルト画面: {play.Title} [{play.Difficulty}]　{play.Time.ToLocalTime():yyyy/MM/dd HH:mm}　{play.LampName}　{ColumnLayout.ExShort} {play.ExScore}";
            Width = 1300;
            Height = 800;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape) { Close(); }
                else if (e.KeyData == (Keys.Control | Keys.C) && btnCopy.Enabled) { CopyToClipboard(); e.Handled = true; }
                else if (e.KeyCode == Keys.F2 && btnComment.Enabled) { EditComment(); e.Handled = true; }
            };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(4) };
            bar.Controls.Add(btnCopy);
            bar.Controls.Add(btnSave);
            bar.Controls.Add(btnFolder);
            bar.Controls.Add(chkMask);
            bar.Controls.Add(btnComment);
            bar.Controls.Add(btnDelete);
            bar.Controls.Add(lblMask);
            message.Text = "読み込み中...";
            Controls.Add(message);
            Controls.Add(comment);
            Controls.Add(bar);
            ShowComment();
            btnComment.Enabled = PlayComments.Database != null && play.PlayedAt != null;
            btnComment.Click += (_, _) => EditComment();
            comment.Click += (_, _) => EditComment();
            new ToolTip().SetToolTip(comment, "クリックでコメントを編集（F2）");

            chkMask.Checked = ScreenshotStore.Settings?.MaskRivalNames ?? true;
            chkMask.CheckedChanged += (_, _) =>
            {
                var settings = ScreenshotStore.Settings;
                if (settings != null)
                {
                    settings.MaskRivalNames = chkMask.Checked;
                    try { settings.Save(); } catch { /* the choice still applies until the client is closed */ }
                }
                ShowImage();
            };
            btnCopy.Click += (_, _) => CopyToClipboard();
            btnSave.Click += (_, _) => SaveAs();
            btnFolder.Click += (_, _) =>
            {
                var src = ScreenshotStore.LocalPathOf(play);
                if (src != null) { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{src}\""); }
            };
            btnDelete.Click += (_, _) =>
            {
                if (!ScreenshotStore.ConfirmDelete(this, play)) { return; }
                Deleted = true;
                Close();
            };
            Shown += async (_, _) => await LoadImage();
        }

        void EditComment()
        {
            if (!PlayComments.Edit(this, play)) { return; }
            CommentChanged = true;
            ShowComment();
        }

        void ShowComment()
        {
            comment.Text = play.Comment ?? "";
            comment.Visible = play.Comment != null;
        }

        /// <summary>What is shown, copied and saved: the masked image when the check is on and the rival panel was found</summary>
        Image Current
        {
            get
            {
                if (original == null || !chkMask.Checked) { return original; }
                if (!maskTried)
                {
                    maskTried = true;
                    try { masked = ResultMask.Apply(original, out maskStatus); } catch { masked = null; maskStatus = ResultMask.Status.NotFound; }
                }
                return masked ?? original;
            }
        }

        void ShowImage()
        {
            picture.Image = Current;
            lblMask.Text = !chkMask.Checked || original == null || masked != null ? ""
                : maskStatus == ResultMask.Status.Radar ? "RADAR の表示なので、隠す名前はありません"
                : ResultMask.MaybeUnsupported(maskStatus, play) ? ResultMask.UnsupportedMessage
                : "ライバル欄の無い画面なので、そのまま表示しています";
        }

        void CopyToClipboard()
        {
            var image = Current;
            if (image == null) { return; }
            try { Clipboard.SetImage(image); }
            catch (Exception e) { MessageBox.Show(this, "コピーできませんでした: " + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void SaveAs()
        {
            if (original == null) { return; }
            var src = ScreenshotStore.LocalPathOf(play);
            bool useMasked = Current == masked && masked != null;
            var ext = useMasked ? ".png" : Path.GetExtension(src);
            using var d = new SaveFileDialog
            {
                FileName = $"{play.Time.ToLocalTime():yyyyMMdd_HHmmss}_{string.Concat(play.Title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c))}_{play.Difficulty}{ext}",
                Filter = "画像|*.png;*.jpg",
            };
            if (d.ShowDialog(this) != DialogResult.OK) { return; }
            try
            {
                if (useMasked)
                {
                    var jpeg = Path.GetExtension(d.FileName).ToLowerInvariant() is ".jpg" or ".jpeg";
                    masked.Save(d.FileName, jpeg ? System.Drawing.Imaging.ImageFormat.Jpeg : System.Drawing.Imaging.ImageFormat.Png);
                }
                else if (src != null) { File.Copy(src, d.FileName, true); }
            }
            catch (Exception e) { MessageBox.Show(this, "保存できませんでした: " + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        async Task LoadImage()
        {
            try
            {
                var image = await ScreenshotStore.LoadAsync(play);
                if (image == null)
                {
                    message.Text = "このプレーのスクリーンショットはありません。\n\nゲームPCの Reflux API Manager の設定で「リザルト画面でスクリーンショットを撮る」をオンにすると、\nそれ以降のプレーで撮られます。";
                    return;
                }
                original = image;
                ShowImage();
                Controls.Remove(message);
                Controls.Add(picture);
                picture.BringToFront();
                btnCopy.Enabled = btnSave.Enabled = btnFolder.Enabled = btnDelete.Enabled = true;
            }
            catch (Exception e)
            {
                message.Text = "読み込めませんでした: " + e.Message;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            picture.Image = null;
            masked?.Dispose();
            original?.Dispose();
            base.OnFormClosed(e);
        }
    }
}
