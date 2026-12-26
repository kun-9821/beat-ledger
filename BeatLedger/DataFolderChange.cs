using System.Diagnostics;
using System.Text;
using Microsoft.Data.Sqlite;

namespace BeatLedger
{
    /// <summary>
    /// ヘルプ > データフォルダを変更...: picks another folder for client.json, beat-ledger.db and the rest, then restarts.
    /// Ask (with the window open) chooses the folder and whether to copy the current data; Apply (after the window closed and the
    /// database is closed) copies, writes datafolder.txt in AppPaths.HomeDirectory (removes it to go back there) and starts the exe again.
    /// The current folder is left as it was.
    /// </summary>
    public static class DataFolderChange
    {
        public sealed record Plan(string Target, bool Copy);

        /// <summary>Files of the data folder kept next to the exe (a portable copy, where the exe's own files must not be copied)</summary>
        static readonly string[] PortableFiles = { "client.json", AppPaths.DatabaseFile, AppPaths.DatabaseFile + "-wal", AppPaths.DatabaseFile + "-shm", "music-alias.user.tsv", AcChartSplits.UserFileName, "export-pb.log" };
        static readonly string[] PortableFolders = { "logs", "screenshots", "plugins" };

        static string Normalize(string dir) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir));
        static bool Same(string a, string b) => string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
        static bool IsUnder(string dir, string parent) =>
            Normalize(dir).StartsWith(Normalize(parent) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        public static Plan Ask(IWin32Window owner)
        {
            var current = AppPaths.DataDirectory;
            using var dialog = new FolderBrowserDialog
            {
                Description = "データフォルダにするフォルダを選んでください（client.json・beat-ledger.db・リザルト画像などを置きます）",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true,
                SelectedPath = current,
            };
            if (dialog.ShowDialog(owner) != DialogResult.OK || string.IsNullOrEmpty(dialog.SelectedPath)) { return null; }
            var target = Normalize(dialog.SelectedPath);
            if (Same(target, current))
            {
                MessageBox.Show(owner, "今のデータフォルダと同じです。", "データフォルダを変更", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }
            if (IsUnder(target, current))
            {
                MessageBox.Show(owner, $"今のデータフォルダの中のフォルダは選べません。\n{current}", "データフォルダを変更", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            try
            {
                var probe = Path.Combine(target, $".beatledger-write-test-{Environment.ProcessId}");
                File.WriteAllText(probe, "");
                File.Delete(probe);
            }
            catch (Exception e)
            {
                MessageBox.Show(owner, $"このフォルダには書き込めません。\n{target}\n{e.Message}", "データフォルダを変更", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            var page = new TaskDialogPage
            {
                Caption = "データフォルダを変更",
                AllowCancel = true,
                Footnote = new TaskDialogFootnote($"今のデータフォルダ: {current}\nBeat Ledger を再起動します。今のフォルダのデータは消しません。"),
            };
            var copy = new TaskDialogCommandLinkButton("今のデータをコピーして移る", "client.json・beat-ledger.db・リザルト画像・ログなどをコピーします");
            var empty = new TaskDialogCommandLinkButton("空のデータで始める", "接続先などの設定も初期状態からになります");
            var use = new TaskDialogCommandLinkButton("このフォルダのデータを使う", "今のデータはコピーしません");
            if (AppPaths.HasData(target))
            {
                page.Heading = "選んだフォルダには Beat Ledger のデータがあります";
                page.Text = $"{target}\nこのデータで再起動します。";
                page.Icon = TaskDialogIcon.Information;
                page.Buttons.Add(use);
            }
            else
            {
                page.Heading = "データフォルダをここに変えます";
                page.Text = target;
                page.Buttons.Add(copy);
                page.Buttons.Add(empty);
            }
            page.Buttons.Add(TaskDialogButton.Cancel);
            var result = TaskDialog.ShowDialog(owner, page);
            return result == copy ? new Plan(target, true)
                : result == empty || result == use ? new Plan(target, false)
                : null;
        }

        /// <summary>After the window closed and the database was disposed: copies, switches and starts the exe again (also when it failed, in the old folder)</summary>
        public static void Apply(Plan plan)
        {
            var from = AppPaths.DataDirectory;
            string error = null;
            if (plan.Copy)
            {
                SqliteConnection.ClearAllPools(); /* the pooled connection holds the file (and checkpoints the WAL when it goes) */
                using var progress = new Form
                {
                    Text = "データフォルダを変更",
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    ControlBox = false,
                    StartPosition = FormStartPosition.CenterScreen,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ShowInTaskbar = true,
                };
                var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(12) };
                panel.Controls.Add(new Label { Text = $"データをコピーしています...\n{from}\n→ {plan.Target}", AutoSize = true });
                panel.Controls.Add(new ProgressBar { Style = ProgressBarStyle.Marquee, Width = 420, Margin = new Padding(3, 10, 3, 3) });
                progress.Controls.Add(panel);
                progress.Shown += async (_, _) =>
                {
                    try { await Task.Run(() => CopyData(from, plan.Target)); }
                    catch (Exception e) { error = e.Message; }
                    progress.Close();
                };
                progress.ShowDialog();
            }
            if (error == null)
            {
                try { WritePointer(plan.Target); }
                catch (Exception e) { error = e.Message; }
            }
            if (error == null)
            {
                AppLog.Write("client", $"データフォルダを {plan.Target} に変更しました（{(plan.Copy ? "データをコピー" : "コピーなし")}）");
            }
            else
            {
                AppLog.Write("client", $"データフォルダを {plan.Target} に変更できませんでした: {error}");
                MessageBox.Show($"データフォルダを変更できませんでした。\n{error}\n\n今のデータフォルダ（{from}）のまま起動します。"
                    + (plan.Copy ? $"\n途中までコピーしたものが {plan.Target} に残っていることがあります。" : ""),
                    "データフォルダを変更", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, WorkingDirectory = AppPaths.ExeDirectory }); }
            catch (Exception e) { MessageBox.Show($"Beat Ledger を起動し直せませんでした。手で起動してください。\n{e.Message}", "データフォルダを変更"); }
        }

        /// <summary>
        /// All of a folder of its own (%LOCALAPPDATA%\BeatLedger or one chosen here; not datafolder.txt), the data files and folders only
        /// when it is the exe's folder. Files already in the target are kept; no exe or dll (AppPaths.CopyFolder)
        /// </summary>
        static void CopyData(string from, string to)
        {
            Directory.CreateDirectory(to);
            var portable = Same(from, AppPaths.ExeDirectory);
            var files = portable ? PortableFiles.Select(f => Path.Combine(from, f)).Where(File.Exists)
                : Directory.GetFiles(from).Where(f => !string.Equals(Path.GetFileName(f), AppPaths.PointerFileName, StringComparison.OrdinalIgnoreCase));
            foreach (var file in files)
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".dll" || ext == ".exe" || ext == ".pdb") { continue; }
                var dest = Path.Combine(to, Path.GetFileName(file));
                if (!File.Exists(dest)) { File.Copy(file, dest); }
            }
            var folders = portable ? PortableFolders.Select(d => Path.Combine(from, d)) : Directory.GetDirectories(from);
            foreach (var dir in folders) { AppPaths.CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir))); }
        }

        /// <summary>datafolder.txt in the home folder; removed when the target is the home folder itself</summary>
        static void WritePointer(string target)
        {
            var file = Path.Combine(AppPaths.HomeDirectory, AppPaths.PointerFileName);
            if (Same(target, AppPaths.HomeDirectory)) { File.Delete(file); return; }
            File.WriteAllText(file, target + "\r\n", new UTF8Encoding(false));
        }
    }
}
