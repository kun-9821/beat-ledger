namespace Reflux.ScoreManager
{
    public class ScreenshotDto
    {
        public string Key { get; set; }
        public string File { get; set; }
        public long Size { get; set; }
    }

    /// <summary>
    /// Result screen screenshots (taken on the game PC by RefluxAPIServerMonitor, served by the core). A screenshot is found by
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
            if (local != null) { return local; }
            var client = Client?.Invoke();
            if (client == null) { return null; }
            var (bytes, contentType) = await client.GetScreenshotAsync(key);
            if (bytes == null) { return null; }
            Directory.CreateDirectory(Folder);
            local = Path.Combine(Folder, key + (contentType == "image/jpeg" ? ".jpg" : ".png"));
            await File.WriteAllBytesAsync(local, bytes);
            return local;
        }

        public static string LocalPathOf(PlayRow r) => LocalFile(KeyOf(r));
    }

    /// <summary>The result screen of one play</summary>
    public sealed class ScreenshotDialog : Form
    {
        readonly PictureBox picture = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
        readonly Label message = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font(SystemFonts.DefaultFont.FontFamily, 11f) };
        readonly Button btnCopy = new() { Text = "クリップボードにコピー", AutoSize = true, Enabled = false };
        readonly Button btnSave = new() { Text = "名前を付けて保存...", AutoSize = true, Enabled = false };
        readonly Button btnFolder = new() { Text = "保存フォルダを開く", AutoSize = true, Enabled = false };
        readonly CheckBox chkMask = new() { Text = "ライバルの DJ NAME を隠す", AutoSize = true, Margin = new Padding(12, 7, 3, 3) };
        readonly Label lblMask = new() { AutoSize = true, Margin = new Padding(3, 8, 3, 3), ForeColor = Color.Firebrick };
        readonly PlayRow play;
        Image original;
        /// <summary>The image with the rivals' names hidden; null until needed or when no rival panel was found</summary>
        Bitmap masked;
        bool maskTried;

        public ScreenshotDialog(PlayRow play)
        {
            this.play = play;
            Text = $"リザルト画面: {play.Title} [{play.Difficulty}]　{play.Time.ToLocalTime():yyyy/MM/dd HH:mm}　{play.LampName}　EX {play.ExScore}";
            Width = 1300;
            Height = 800;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape) { Close(); }
                else if (e.KeyData == (Keys.Control | Keys.C) && btnCopy.Enabled) { CopyToClipboard(); e.Handled = true; }
            };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(4) };
            bar.Controls.Add(btnCopy);
            bar.Controls.Add(btnSave);
            bar.Controls.Add(btnFolder);
            bar.Controls.Add(chkMask);
            bar.Controls.Add(lblMask);
            message.Text = "読み込み中...";
            Controls.Add(message);
            Controls.Add(bar);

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
            Shown += async (_, _) => await LoadImage();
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
                    try { masked = ResultMask.Apply(original); } catch { masked = null; }
                }
                return masked ?? original;
            }
        }

        void ShowImage()
        {
            picture.Image = Current;
            lblMask.Text = chkMask.Checked && original != null && masked == null ? "ライバル欄が見つからないため、そのまま表示しています" : "";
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
                    message.Text = "このプレーのスクリーンショットはありません。\n\nゲームPCの Reflux API Server Monitor の設定で「リザルト画面でスクリーンショットを撮る」をオンにすると、\nそれ以降のプレーで撮られます。";
                    return;
                }
                original = image;
                ShowImage();
                Controls.Remove(message);
                Controls.Add(picture);
                picture.BringToFront();
                btnCopy.Enabled = btnSave.Enabled = btnFolder.Enabled = true;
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
