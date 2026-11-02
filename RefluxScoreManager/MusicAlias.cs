using System.Text;
using System.Text.RegularExpressions;

namespace Reflux.ScoreManager
{
    /// <summary>
    /// Matches song titles from other sources (the KONAMI score CSV of the arcade version) to INFINITAS songs.
    /// Order: the INFINITAS title exactly → an alias exactly → (only when enabled) both after mechanical normalization.
    /// Aliases are tab separated files "song_id &lt;TAB&gt; alias [&lt;TAB&gt; memo]":
    ///   music-alias.tsv       next to the exe, shipped with the client (maintained in the repository)
    ///   music-alias.user.tsv  in the data folder, added by the user (the matching window writes here)
    /// </summary>
    public sealed class MusicAliasResolver
    {
        public const string BundledFileName = "music-alias.tsv";
        public const string UserFileName = "music-alias.user.tsv";

        public static string BundledPath => Path.Combine(AppPaths.ExeDirectory, BundledFileName);
        public static string UserPath => AppPaths.Data(UserFileName);

        /// <summary>How a title was matched (stored in ac_song.match)</summary>
        public const string ByTitle = "title", ByAlias = "alias", ByUserAlias = "user", ByNormalized = "normalized";

        readonly Dictionary<string, string> titles = new(StringComparer.Ordinal);
        readonly Dictionary<string, (string songId, string how)> aliases = new(StringComparer.Ordinal);
        readonly Dictionary<string, string> normalized = new(StringComparer.Ordinal);
        readonly bool normalize;

        /// <summary>Problems found while reading the alias files (unknown song IDs, broken lines)</summary>
        public List<string> Warnings { get; } = new();
        public int BundledCount { get; private set; }
        public int UserCount { get; private set; }

        /// <param name="songs">Every INFINITAS song (id, title)</param>
        public MusicAliasResolver(IEnumerable<(string id, string title)> songs, bool normalize)
        {
            this.normalize = normalize;
            var dupTitles = new HashSet<string>(StringComparer.Ordinal);
            var dupNorm = new HashSet<string>(StringComparer.Ordinal);
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (id, title) in songs)
            {
                known.Add(id);
                if (string.IsNullOrEmpty(title)) { continue; }
                if (!titles.TryAdd(title, id)) { dupTitles.Add(title); }
                var n = TitleNormalizer.Normalize(title);
                if (!normalized.TryAdd(n, id) && normalized[n] != id) { dupNorm.Add(n); }
            }
            /* A title shared by two songs can't decide the song: such titles need an alias */
            foreach (var t in dupTitles) { titles.Remove(t); }
            foreach (var n in dupNorm) { normalized.Remove(n); }

            BundledCount = Load(BundledPath, ByAlias, known);
            UserCount = Load(UserPath, ByUserAlias, known); /* The user's file wins over the bundled one */
        }

        int Load(string path, string how, HashSet<string> known)
        {
            if (!File.Exists(path)) { return 0; }
            int count = 0, lineNo = 0;
            foreach (var line in File.ReadLines(path, Encoding.UTF8))
            {
                lineNo++;
                if (line.Length == 0 || line[0] == '#' || line.StartsWith("song_id\t", StringComparison.Ordinal)) { continue; }
                var cols = line.TrimStart('﻿').Split('\t');
                if (cols.Length < 2 || cols[0].Length != 5 || cols[1].Length == 0)
                {
                    Warnings.Add($"{Path.GetFileName(path)} {lineNo} 行目: 形式が違います");
                    continue;
                }
                if (!known.Contains(cols[0]))
                {
                    Warnings.Add($"{Path.GetFileName(path)} {lineNo} 行目: 曲ID {cols[0]} は INFINITAS の曲にありません");
                    continue;
                }
                aliases[cols[1]] = (cols[0], how);
                if (normalize) { normalized.TryAdd(TitleNormalizer.Normalize(cols[1]), cols[0]); }
                count++;
            }
            return count;
        }

        /// <summary>INFINITAS song ID and how it was matched, (null, null) when the title isn't an INFINITAS song</summary>
        public (string songId, string how) Resolve(string title)
        {
            if (string.IsNullOrEmpty(title)) { return (null, null); }
            if (titles.TryGetValue(title, out var id)) { return (id, ByTitle); }
            if (aliases.TryGetValue(title, out var a)) { return a; }
            if (normalize && normalized.TryGetValue(TitleNormalizer.Normalize(title), out id)) { return (id, ByNormalized); }
            return (null, null);
        }

        /// <summary>Add a line to the user's alias file (created with a header when missing)</summary>
        public static void AppendUserAlias(string songId, string alias, string memo)
        {
            if (alias.Contains('\t') || alias.Contains('\n')) { throw new ArgumentException("別名にタブや改行は使えません"); }
            var path = UserPath;
            var sb = new StringBuilder();
            if (!File.Exists(path))
            {
                sb.Append("# Reflux INFINITAS Score Manager - music aliases added by the user (read together with music-alias.tsv, this file wins)\n");
                sb.Append("# Columns (tab separated): song_id <TAB> alias <TAB> memo. Titles are compared exactly. UTF-8.\n");
                sb.Append("song_id\talias\tmemo\n");
            }
            else if (new FileInfo(path).Length > 0 && !File.ReadAllText(path, Encoding.UTF8).EndsWith('\n'))
            {
                sb.Append('\n');
            }
            sb.Append(songId).Append('\t').Append(alias).Append('\t').Append((memo ?? "").Replace('\t', ' ')).Append('\n');
            File.AppendAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        /// <summary>Remove the user's alias lines for a title</summary>
        public static int RemoveUserAlias(string alias)
        {
            var path = UserPath;
            if (!File.Exists(path)) { return 0; }
            var lines = File.ReadAllLines(path, Encoding.UTF8).ToList();
            int removed = lines.RemoveAll(l => l.Length > 0 && l[0] != '#' && l.Split('\t') is var c && c.Length >= 2 && c[1] == alias);
            if (removed > 0) { File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false)); }
            return removed;
        }
    }

    /// <summary>
    /// Mechanical title normalization: same replacements as MusicNameNormalizer of bmiidx-ea-retriever
    /// (full-width alphanumerics and spaces, wave dash, dashes, ellipsis, quotes). Only used when the option is on.
    /// </summary>
    public static class TitleNormalizer
    {
        static readonly Regex Spaces = new(@"\s+");

        static readonly (string from, string to)[] Replacements =
        {
            ("　", " "), ("，", ","), ("〜", "～"), ("☆", "★"), ("♡", "♥"), ("“", "\""), ("”", "\""),
            ("／", "/"), ("－", "-"), ("−", "-"), ("–", "-"), ("—", "-"), ("...", "…"), ("・・・", "…"), ("’", "'"),
        };

        public static string Normalize(string raw)
        {
            if (raw == null) { return ""; }
            var sb = new StringBuilder(raw.Trim());
            for (int i = 0; i < sb.Length; i++)
            {
                char c = sb[i];
                if ((c >= '０' && c <= '９') || (c >= 'Ａ' && c <= 'Ｚ') || (c >= 'ａ' && c <= 'ｚ')) { sb[i] = (char)(c - 0xFEE0); }
            }
            var s = sb.ToString();
            foreach (var (from, to) in Replacements) { s = s.Replace(from, to); }
            return Spaces.Replace(s, " ").Trim();
        }
    }
}
