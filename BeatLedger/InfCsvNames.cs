using System.Text;


namespace BeatLedger
{
    /// <summary>
    /// Titles and artists as the INFINITAS score CSV of the KONAMI site writes them. The site writes "，" for "," everywhere, and for some songs
    /// something else than the game (spaces, quotes, characters, even the genre as the artist): those are in inf-csv-names.tsv next to the exe
    /// (song_id, title, artist, memo; the same file is built into the core for GET /api/export/csv)
    /// </summary>
    public static class InfCsvNames
    {
        public const string FileName = "inf-csv-names.tsv";
        static Dictionary<string, (string title, string artist)> names;

        static Dictionary<string, (string title, string artist)> Names
        {
            get
            {
                if (names != null) { return names; }
                var map = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
                var path = Path.Combine(AppPaths.ExeDirectory, FileName);
                if (File.Exists(path))
                {
                    foreach (var line in File.ReadLines(path, Encoding.UTF8))
                    {
                        if (line.Length == 0 || line[0] == '#' || line.StartsWith("song_id\t", StringComparison.Ordinal)) { continue; }
                        var c = line.TrimStart('﻿').Split('\t');
                        if (c.Length >= 3 && c[0].Length == 5) { map[c[0]] = (c[1], c[2]); }
                    }
                }
                return names = map;
            }
        }

        public static string Title(string songId, string gameTitle) =>
            Names.TryGetValue(songId, out var n) ? n.title : InfScoreCsv.Field(gameTitle);

        public static string Artist(string songId, string gameArtist) =>
            Names.TryGetValue(songId, out var n) ? n.artist : InfScoreCsv.Field(gameArtist);
    }

    /// <summary>
    /// Matches the rows of an INFINITAS score CSV to INFINITAS songs: the title as the site writes it (InfCsvNames; the artist decides between
    /// songs with the same title), then without the spaces at the ends, then the aliases of AC比較 (music-alias.tsv, music-alias.user.tsv)
    /// and the mechanically normalized title, which must be of the same version
    /// </summary>
    public sealed class InfCsvMatcher
    {
        readonly Dictionary<string, List<(string id, string artist)>> bySiteTitle = new(StringComparer.Ordinal);
        readonly Dictionary<string, int> series = new(StringComparer.Ordinal);
        readonly MusicAliasResolver aliases;

        /// <summary>Problems of the alias files</summary>
        public List<string> Warnings => aliases.Warnings;

        public InfCsvMatcher(IEnumerable<(string id, string title, string artist, int series)> songs)
        {
            var list = songs.ToList();
            foreach (var s in list)
            {
                var title = InfCsvNames.Title(s.id, s.title);
                if (!bySiteTitle.TryGetValue(title, out var l)) { bySiteTitle[title] = l = new(); }
                l.Add((s.id, InfCsvNames.Artist(s.id, s.artist)));
                series[s.id] = s.series;
            }
            aliases = new MusicAliasResolver(list.Select(s => (s.id, s.title)), normalize: true);
        }

        public void Resolve(InfCsvSong song)
        {
            foreach (var t in new[] { song.Title, song.Title.Trim() }.Distinct())
            {
                if (!bySiteTitle.TryGetValue(t, out var c)) { continue; }
                if (c.Count > 1) { c = c.Where(x => x.artist == song.Artist).ToList(); }
                if (c.Count != 1) { continue; }
                song.SongId = c[0].id;
                song.Match = MusicAliasResolver.ByTitle;
                return;
            }
            foreach (var t in new[] { song.Title, song.Title.Trim(), song.Title.Replace('，', ',').Trim() }.Distinct())
            {
                var (id, how) = aliases.Resolve(t);
                if (id == null) { continue; }
                if (how == MusicAliasResolver.ByNormalized && !SameVersion(song.Version, series.GetValueOrDefault(id, -1))) { continue; }
                song.SongId = id;
                song.Match = how;
                return;
            }
        }

        static bool SameVersion(string version, int seriesNo) =>
            seriesNo == 80 ? version == "INFINITAS" : AcScoreCsv.SeriesNoOf(version) is int v && (v == seriesNo || (v == 0 && seriesNo == 1));
    }
}
