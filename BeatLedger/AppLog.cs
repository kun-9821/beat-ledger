namespace BeatLedger
{
    /// <summary>
    /// The window's log: logs\BeatLedger_yyyyMM.log in the data folder (a file per month, never deleted by the client), one line per
    /// message: "yyyy/MM/dd HH:mm:ss [source] message". For what the status bar cannot keep: accesses to other sites, the plugins'
    /// errors and their own messages (IClientHost.Log). The command line keeps its export-pb.log
    /// </summary>
    public static class AppLog
    {
        static readonly object gate = new();

        public static string Directory => Path.Combine(AppPaths.DataDirectory, "logs");

        public static void Write(string source, string message)
        {
            var now = DateTime.Now;
            var lines = string.Concat((message ?? "").Replace("\r\n", "\n").Split('\n').Select(l => $"{now:yyyy/MM/dd HH:mm:ss} [{source}] {l}\r\n"));
            try
            {
                lock (gate)
                {
                    System.IO.Directory.CreateDirectory(Directory);
                    File.AppendAllText(Path.Combine(Directory, $"BeatLedger_{now:yyyyMM}.log"), lines);
                }
            }
            catch (Exception) { /* a log that cannot be written must not stop the client */ }
        }
    }
}
