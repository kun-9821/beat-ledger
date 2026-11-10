namespace Reflux.ScoreManager
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            /* With arguments: a command without the window (CommandLine) */
            if (args.Length > 0) { return CommandLine.Run(args); }
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
            return 0;
        }
    }
}
