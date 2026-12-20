namespace BeatLedger
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Plugins.PluginHost.Load();
            StartupTiming.Mark("プラグインの読み込み");
            /* With arguments: a command without the window (CommandLine) */
            if (args.Length > 0) { return CommandLine.Run(args); }
            ApplicationConfiguration.Initialize();
            /* datafolder.txt names a folder that cannot be used (a drive not there): not silently a new, empty data folder */
            if (AppPaths.DataDirectory != null && AppPaths.PointerError != null
                && MessageBox.Show($"データフォルダ {AppPaths.PointerTarget} が使えません。\n{AppPaths.PointerError}\n\n"
                    + $"既定のデータフォルダ（{AppPaths.HomeDirectory}）で起動しますか？\n"
                    + $"（データフォルダの指定は {Path.Combine(AppPaths.HomeDirectory, AppPaths.PointerFileName)} にあります）",
                    "Beat Ledger", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return 1;
            }
            Application.Run(new MainForm());
            return 0;
        }
    }
}
