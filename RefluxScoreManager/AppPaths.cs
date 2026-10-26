namespace Reflux.ScoreManager
{
    /// <summary>
    /// Where client.json and reflux-client.db live. Normally next to the exe (the folder can be copied or zipped as a whole);
    /// when that folder isn't writable (e.g. under Program Files), %LOCALAPPDATA%\RefluxScoreManager instead.
    /// Existing data wins: a folder that already has the files keeps being used.
    /// </summary>
    public static class AppPaths
    {
        static readonly string[] DataFiles = { "client.json", "reflux-client.db" };
        public static readonly string ExeDirectory = AppContext.BaseDirectory;
        public static readonly string LocalAppDataDirectory =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RefluxScoreManager");

        static string dataDirectory;
        public static string DataDirectory => dataDirectory ??= Choose();

        public static string Data(string fileName) => Path.Combine(DataDirectory, fileName);

        static bool HasData(string dir) => DataFiles.Any(f => File.Exists(Path.Combine(dir, f)));

        static string Choose()
        {
            if (HasData(ExeDirectory)) { return ExeDirectory; }
            if (HasData(LocalAppDataDirectory)) { return LocalAppDataDirectory; }
            if (IsWritable(ExeDirectory)) { return ExeDirectory; }
            Directory.CreateDirectory(LocalAppDataDirectory);
            return LocalAppDataDirectory;
        }

        static bool IsWritable(string dir)
        {
            try
            {
                var probe = Path.Combine(dir, $".write-test-{Guid.NewGuid():N}");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
