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
            var key = KeyOf(r);
            var local = LocalFile(key);
            if (local == null)
            {
                var client = Client?.Invoke();
                if (client == null) { return null; }
                var (bytes, contentType) = await client.GetScreenshotAsync(key);
                if (bytes == null) { return null; }
                Directory.CreateDirectory(Folder);
                local = Path.Combine(Folder, key + (contentType == "image/jpeg" ? ".jpg" : ".png"));
                await File.WriteAllBytesAsync(local, bytes);
            }
            /* Load through a copy in memory so the file isn't kept locked */
            return Image.FromStream(new MemoryStream(await File.ReadAllBytesAsync(local)));
        }

        public static string LocalPathOf(PlayRow r) => LocalFile(KeyOf(r));
    }

    /// <summary>The result screen of one play</summary>
    public sealed class ScreenshotDialog : Form
    {
        readonly PictureBox picture = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
        readonly Label message = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font(SystemFonts.DefaultFont.FontFamily, 11f) };
        readonly Button btnSave = new() { Text = "名前を付けて保存...", AutoSize = true, Enabled = false };
        readonly Button btnFolder = new() { Text = "保存フォルダを開く", AutoSize = true, Enabled = false };
        readonly PlayRow play;

        public ScreenshotDialog(PlayRow play)
        {
            this.play = play;
            Text = $"リザルト画面: {play.Title} [{play.Difficulty}]　{play.Time.ToLocalTime():yyyy/MM/dd HH:mm}　{play.LampName}　EX {play.ExScore}";
            Width = 1300;
            Height = 800;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { Close(); } };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(4) };
            bar.Controls.Add(btnSave);
            bar.Controls.Add(btnFolder);
            message.Text = "読み込み中...";
            Controls.Add(message);
            Controls.Add(bar);

            btnSave.Click += (_, _) =>
            {
                if (picture.Image == null) { return; }
                var src = ScreenshotStore.LocalPathOf(play);
                using var d = new SaveFileDialog
                {
                    FileName = $"{play.Time.ToLocalTime():yyyyMMdd_HHmmss}_{string.Concat(play.Title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c))}_{play.Difficulty}{Path.GetExtension(src)}",
                    Filter = "画像|*.png;*.jpg",
                };
                if (d.ShowDialog(this) == DialogResult.OK && src != null) { File.Copy(src, d.FileName, true); }
            };
            btnFolder.Click += (_, _) =>
            {
                var src = ScreenshotStore.LocalPathOf(play);
                if (src != null) { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{src}\""); }
            };
            Shown += async (_, _) => await Load();
        }

        async Task Load()
        {
            try
            {
                var image = await ScreenshotStore.LoadAsync(play);
                if (image == null)
                {
                    message.Text = "このプレーのスクリーンショットはありません。\n\nゲームPCの Reflux API Server Monitor の設定で「リザルト画面でスクリーンショットを撮る」をオンにすると、\nそれ以降のプレーで撮られます。";
                    return;
                }
                picture.Image = image;
                Controls.Remove(message);
                Controls.Add(picture);
                picture.BringToFront();
                btnSave.Enabled = btnFolder.Enabled = true;
            }
            catch (Exception e)
            {
                message.Text = "読み込めませんでした: " + e.Message;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            picture.Image?.Dispose();
            base.OnFormClosed(e);
        }
    }
}
