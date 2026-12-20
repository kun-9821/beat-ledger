namespace BeatLedger
{
    /// <summary>
    /// Where client.json, beat-ledger.db and the other data live: %LOCALAPPDATA%\BeatLedger, or next to the exe when that
    /// folder already has them (a portable copy). The first start without data takes over the data of the former Reflux
    /// INFINITAS Score Manager (client.json, reflux-client.db, music-alias.user.tsv, plugins\, screenshots\) by copying it from
    /// the exe's folder, %LOCALAPPDATA%\RefluxScoreManager or C:\RefluxScoreManager; the old folder is left as it was.
    /// Another folder: datafolder.txt in the exe's folder or in %LOCALAPPDATA%\BeatLedger (HomeDirectory) holds its path,
    /// written by the menu's データフォルダを変更... (DataFolderChange).
    /// </summary>
    public static class AppPaths
    {
        public const string DatabaseFile = "beat-ledger.db";
        static readonly string[] DataFiles = { "client.json", DatabaseFile };
        public static readonly string ExeDirectory = AppContext.BaseDirectory;
        public static readonly string LocalAppDataDirectory =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BeatLedger");

        static string dataDirectory;
        public static string DataDirectory => dataDirectory ??= Choose();

        public static string Data(string fileName) => Path.Combine(DataDirectory, fileName);
        public static string DatabasePath => Data(DatabaseFile);

        /// <summary>Folder the former Score Manager's data was copied from at this start, null when nothing was taken over</summary>
        public static string TakenOverFrom { get; private set; }
        /// <summary>Why taking over failed (the new folder starts empty), null when it didn't</summary>
        public static string TakeOverError { get; private set; }

        public const string PointerFileName = "datafolder.txt";
        /// <summary>Where the data is unless datafolder.txt says otherwise, and where datafolder.txt is: the exe's folder (a portable copy) or %LOCALAPPDATA%\BeatLedger</summary>
        public static string HomeDirectory { get; private set; }
        /// <summary>The folder datafolder.txt names (as written there when it cannot be resolved), null without datafolder.txt</summary>
        public static string PointerTarget { get; private set; }
        /// <summary>Why the folder datafolder.txt names cannot be used (the data is then in HomeDirectory), null when it can or there is none</summary>
        public static string PointerError { get; private set; }

        public static bool HasData(string dir) => DataFiles.Any(f => File.Exists(Path.Combine(dir, f)));

        static string Choose()
        {
            if (File.Exists(Path.Combine(ExeDirectory, PointerFileName)) || HasData(ExeDirectory))
            {
                HomeDirectory = ExeDirectory;
                return FromPointer(ExeDirectory) ?? ExeDirectory;
            }
            Directory.CreateDirectory(LocalAppDataDirectory);
            HomeDirectory = LocalAppDataDirectory;
            if (File.Exists(Path.Combine(LocalAppDataDirectory, PointerFileName)))
            {
                /* Not taking over the former Score Manager's data when the folder named is not there */
                return FromPointer(LocalAppDataDirectory) ?? LocalAppDataDirectory;
            }
            if (!HasData(LocalAppDataDirectory)) { TakeOver(LocalAppDataDirectory); }
            return LocalAppDataDirectory;
        }

        /// <summary>The folder datafolder.txt in home names (its first line; environment variables expanded, relative to home), null when none or unusable</summary>
        static string FromPointer(string home)
        {
            var file = Path.Combine(home, PointerFileName);
            if (!File.Exists(file)) { return null; }
            try
            {
                var line = File.ReadAllLines(file).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
                if (line == null) { return null; }
                PointerTarget = line;
                var dir = Path.GetFullPath(Path.Combine(home, Environment.ExpandEnvironmentVariables(line)));
                PointerTarget = dir;
                Directory.CreateDirectory(dir);
                return dir;
            }
            catch (Exception e)
            {
                PointerError = e.Message;
                return null;
            }
        }

        #region The former Reflux INFINITAS Score Manager
        static readonly string[] OldDataFiles = { "client.json", "reflux-client.db" };

        static void TakeOver(string to)
        {
            var candidates = new[]
            {
                ExeDirectory,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RefluxScoreManager"),
                @"C:\RefluxScoreManager",
            };
            var from = candidates.FirstOrDefault(d => OldDataFiles.Any(f => File.Exists(Path.Combine(d, f))));
            if (from == null) { return; }
            try
            {
                foreach (var (name, newName) in new[]
                {
                    ("client.json", "client.json"),
                    ("reflux-client.db", DatabaseFile),
                    ("reflux-client.db-wal", DatabaseFile + "-wal"),
                    ("music-alias.user.tsv", "music-alias.user.tsv"),
                })
                {
                    var src = Path.Combine(from, name);
                    if (File.Exists(src)) { File.Copy(src, Path.Combine(to, newName), false); }
                }
                foreach (var dir in new[] { "plugins", "screenshots" })
                {
                    CopyFolder(Path.Combine(from, dir), Path.Combine(to, dir));
                }
                TakenOverFrom = from;
            }
            catch (Exception e)
            {
                TakeOverError = e.Message;
            }
        }

        /// <summary>Data folders only: no exe or dll (plugins\ of the old data folder holds settings, the plugin dlls sit next to the exe)</summary>
        internal static void CopyFolder(string from, string to)
        {
            if (!Directory.Exists(from)) { return; }
            Directory.CreateDirectory(to);
            foreach (var file in Directory.GetFiles(from))
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".dll" || ext == ".exe" || ext == ".pdb") { continue; }
                var dest = Path.Combine(to, Path.GetFileName(file));
                if (!File.Exists(dest)) { File.Copy(file, dest); }
            }
            foreach (var dir in Directory.GetDirectories(from)) { CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir))); }
        }
        #endregion
    }
}
