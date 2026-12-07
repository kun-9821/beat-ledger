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
            Application.Run(new MainForm());
            return 0;
        }
    }
}
