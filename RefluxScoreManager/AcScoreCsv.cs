using System.Globalization;
using System.Text;

namespace Reflux.ScoreManager
{
    /// <summary>One chart of the arcade score CSV</summary>
    public sealed class AcChart
    {
        public string Difficulty { get; init; }   /* SPB .. DPL */
        public int Level { get; init; }
        /// <summary>EX score, null when 0 (charts not played in this version keep only the lamp carried over from older versions)</summary>
        public int? ExScore { get; init; }
        public int? PGreat { get; init; }
        public int? Great { get; init; }
        public int? MissCount { get; init; }
        public string Lamp { get; init; }         /* NP F AC EC NC HC EX FC, same codes as the core */
        public string DjLevel { get; init; }      /* null for "---" */
    }

    /// <summary>One song (row) of the arcade score CSV</summary>
    public sealed class AcSong
    {
        public string Version { get; init; }
        public string Title { get; init; }
        public string Genre { get; init; }
        public string Artist { get; init; }
        public int PlayCount { get; init; }
        public DateTime? LastPlayed { get; init; }
        public List<AcChart> Charts { get; } = new();
    }

    public sealed class AcScoreFile
    {
        public string Path { get; init; }
        public string Side { get; init; }       /* SP / DP */
        /// <summary>Version of the newest songs in the file = the arcade version the file was downloaded from, e.g. "Sparkle Shower"</summary>
        public string Version { get; init; }
        /// <summary>Series number of that version (23 copula .. 33 Sparkle Shower), null when unknown</summary>
        public int? VersionNo { get; init; }
        public DateTime? NewestPlay { get; init; }
        public List<AcSong> Songs { get; init; }
        public List<string> Warnings { get; } = new();
    }

    /// <summary>
    /// Score CSV of beatmania IIDX (arcade) downloaded from the KONAMI site: one file per play side (…_sp_score.csv / …_dp_score.csv),
    /// UTF-8 with BOM, one row per song with BEGINNER .. LEGGENDARIA side by side. Columns are found by their header names.
    /// The site only keeps characters of Shift_JIS (CP932), so titles may differ from INFINITAS (♡ dropped, é → e ...): see music-alias.tsv.
    /// Older versions have fewer columns: copula has no DJ LEVEL, copula .. Rootage have no BEGINNER / LEGGENDARIA columns
    /// and list LEGGENDARIA as songs of their own ("Title†" / "Title†LEGGENDARIA" with the chart in the ANOTHER columns),
    /// which are folded into the song as its LEGGENDARIA chart.
    /// </summary>
    public static class AcScoreCsv
    {
        static readonly (char code, string header)[] ChartTypes =
        {
            ('B', "BEGINNER"), ('N', "NORMAL"), ('H', "HYPER"), ('A', "ANOTHER"), ('L', "LEGGENDARIA"),
        };

        /// <summary>Clear type in the CSV → lamp code of the core</summary>
        public static readonly Dictionary<string, string> Lamps = new()
        {
            ["NO PLAY"] = "NP", ["FAILED"] = "F", ["ASSIST CLEAR"] = "AC", ["EASY CLEAR"] = "EC", ["CLEAR"] = "NC",
            ["HARD CLEAR"] = "HC", ["EX HARD CLEAR"] = "EX", ["FULLCOMBO CLEAR"] = "FC",
        };

        /// <summary>SP / DP from the file name (…_sp_score.csv), null when it doesn't tell</summary>
        public static string SideFromFileName(string path)
        {
            var name = System.IO.Path.GetFileName(path).ToLowerInvariant();
            if (name.Contains("_sp_") || name.StartsWith("sp_") || name.Contains("_sp.")) { return "SP"; }
            if (name.Contains("_dp_") || name.StartsWith("dp_") || name.Contains("_dp.")) { return "DP"; }
            return null;
        }

        public static AcScoreFile Read(string path, string side)
        {
            var lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length == 0) { throw new InvalidDataException("空のファイルです"); }
            var header = SplitLine(lines[0].TrimStart('﻿'));
            int Col(string name)
            {
                int i = Array.IndexOf(header, name);
                if (i < 0) { throw new InvalidDataException($"列「{name}」がありません（KONAMI のスコア CSV ではないかもしれません）"); }
                return i;
            }
            int cVersion = Col("バージョン"), cTitle = Col("タイトル"), cGenre = Col("ジャンル"), cArtist = Col("アーティスト"),
                cPlays = Col("プレー回数"), cLast = Col("最終プレー日時");
            /* Chart types and DJ LEVEL the file doesn't have (older versions) are skipped */
            var chartCols = ChartTypes.Where(t => Array.IndexOf(header, $"{t.header} 難易度") >= 0)
                /* "EXスコア" up to Rootage, "スコア" from CastHour */
                .Select(t => (t.code, level: Col($"{t.header} 難易度"),
                    score: Array.IndexOf(header, $"{t.header} EXスコア") is int ex and >= 0 ? ex : Col($"{t.header} スコア"),
                    pg: Col($"{t.header} PGreat"), gr: Col($"{t.header} Great"), miss: Col($"{t.header} ミスカウント"),
                    lamp: Col($"{t.header} クリアタイプ"), dj: Array.IndexOf(header, $"{t.header} DJ LEVEL"))).ToArray();
            if (chartCols.Length == 0) { throw new InvalidDataException("譜面の列（NORMAL 難易度 など）がありません（KONAMI のスコア CSV ではないかもしれません）"); }

            var rows = new List<(int line, AcSong song)>();
            var warnings = new List<string>();
            DateTime? newest = null;
            for (int n = 1; n < lines.Length; n++)
            {
                if (lines[n].Length == 0) { continue; }
                var c = SplitLine(lines[n]);
                if (c.Length < header.Length) { warnings.Add($"{n + 1} 行目: 列が足りません"); continue; }
                var last = DateTime.TryParseExact(c[cLast], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : (DateTime?)null;
                if (last > newest || newest == null) { newest = last ?? newest; }
                var song = new AcSong
                {
                    /* Some versions write a space after the title ("COLOSSEUM "), which INFINITAS doesn't have */
                    Version = c[cVersion], Title = c[cTitle].Trim(), Genre = c[cGenre], Artist = c[cArtist],
                    PlayCount = Int(c[cPlays]) ?? 0, LastPlayed = last,
                };
                foreach (var k in chartCols)
                {
                    int level = Int(c[k.level]) ?? 0;
                    if (level <= 0) { continue; } /* The chart doesn't exist */
                    if (!Lamps.TryGetValue(c[k.lamp], out var lamp))
                    {
                        warnings.Add($"{n + 1} 行目: 知らないクリアタイプ「{c[k.lamp]}」（{song.Title}）。NO PLAY として読みます");
                        lamp = "NP";
                    }
                    int score = Int(c[k.score]) ?? 0;
                    var miss = Int(c[k.miss]);
                    var dj = k.dj < 0 ? "" : c[k.dj];
                    song.Charts.Add(new AcChart
                    {
                        Difficulty = $"{side}{k.code}",
                        Level = level,
                        ExScore = score > 0 ? score : null,
                        PGreat = score > 0 ? Int(c[k.pg]) : null,
                        Great = score > 0 ? Int(c[k.gr]) : null,
                        MissCount = miss >= 0 ? miss : null, /* copula writes -1 for none */
                        Lamp = lamp,
                        DjLevel = dj == "---" || dj.Length == 0 ? null : dj,
                    });
                }
                rows.Add((n + 1, song));
            }

            var songs = FoldLeggendaria(rows, side, warnings);
            var file = new AcScoreFile
            {
                Path = path, Side = side, NewestPlay = newest, Songs = songs,
                /* Songs are listed by version, the newest last */
                Version = songs.LastOrDefault()?.Version,
                VersionNo = songs.Select(s => SeriesNoOf(s.Version)).Where(v => v is >= 0 and < 80).Max(),
            };
            file.Warnings.AddRange(warnings);
            return file;
        }

        const string LeggendariaSuffix = "†LEGGENDARIA";

        /// <summary>Title without spaces, to find the song of "Close the World feat.a☆ru†LEGGENDARIA" (the song is "Close the World feat. a☆ru")</summary>
        static string Loose(string title) => new(title.Where(ch => !char.IsWhiteSpace(ch)).ToArray());

        /// <summary>
        /// Rows of older versions that are a LEGGENDARIA chart ("Title†LEGGENDARIA", or "Title†" when the file has "Title" too) become the LEGGENDARIA chart
        /// of that song (a song of its own when the file doesn't have it). Titles with † that aren't LEGGENDARIA (perditus†paradisus) stay as they are.
        /// Also drops a second row with the same title.
        /// </summary>
        static List<AcSong> FoldLeggendaria(List<(int line, AcSong song)> rows, string side, List<string> warnings)
        {
            var byTitle = new Dictionary<string, AcSong>(StringComparer.Ordinal);
            var byLoose = new Dictionary<string, AcSong>(StringComparer.Ordinal);
            var legs = new List<(int line, AcSong song, string baseTitle)>();
            var songs = new List<AcSong>();
            var allLoose = rows.Select(r => Loose(r.song.Title)).ToHashSet(StringComparer.Ordinal);
            foreach (var (line, song) in rows)
            {
                string baseTitle = null;
                if (song.Title.EndsWith(LeggendariaSuffix, StringComparison.Ordinal))
                {
                    baseTitle = song.Title[..^LeggendariaSuffix.Length].TrimEnd();
                }
                else if (song.Title.EndsWith('†') && allLoose.Contains(Loose(song.Title[..^1])))
                {
                    baseTitle = song.Title[..^1].TrimEnd();
                }
                if (baseTitle != null) { legs.Add((line, song, baseTitle)); continue; }
                if (byTitle.ContainsKey(song.Title)) { warnings.Add($"{line} 行目: 同じタイトルの曲が2回あります（{song.Title}）。後の行は読みません"); continue; }
                byTitle[song.Title] = song;
                byLoose.TryAdd(Loose(song.Title), song);
                songs.Add(song);
            }
            foreach (var (line, leg, baseTitle) in legs)
            {
                /* The chart is in the ANOTHER columns (the highest chart if not) */
                var chart = leg.Charts.FirstOrDefault(c => c.Difficulty == side + "A") ?? leg.Charts.OrderByDescending(c => c.Level).FirstOrDefault();
                if (chart == null) { continue; }
                var l = new AcChart
                {
                    Difficulty = side + "L", Level = chart.Level, ExScore = chart.ExScore, PGreat = chart.PGreat, Great = chart.Great,
                    MissCount = chart.MissCount, Lamp = chart.Lamp, DjLevel = chart.DjLevel,
                };
                if (!byTitle.TryGetValue(baseTitle, out var song) && !byLoose.TryGetValue(Loose(baseTitle), out song))
                {
                    song = new AcSong { Version = leg.Version, Title = baseTitle, Genre = leg.Genre, Artist = leg.Artist, PlayCount = 0, LastPlayed = null };
                    byTitle[baseTitle] = song;
                    byLoose.TryAdd(Loose(baseTitle), song);
                    songs.Add(song);
                }
                if (song.Charts.Any(c => c.Difficulty == l.Difficulty))
                {
                    warnings.Add($"{line} 行目: {song.Title} の LEGGENDARIA が2つあります（{leg.Title}）。後の行は読みません");
                    continue;
                }
                song.Charts.Add(l);
            }
            return songs;
        }

        static int? Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

        /// <summary>
        /// One CSV line. A field is quoted only when it starts with a quote ("a, b" and "" inside it);
        /// the site doesn't quote its fields, so quotes inside a title (You'll say "Now!") are plain characters
        /// </summary>
        static string[] SplitLine(string line)
        {
            var cols = new List<string>();
            var sb = new StringBuilder();
            bool quoted = false, fieldStart = true;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (quoted)
                {
                    if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else if (ch == '"') { quoted = false; }
                    else { sb.Append(ch); }
                }
                else if (ch == '"' && fieldStart) { quoted = true; fieldStart = false; }
                else if (ch == ',') { cols.Add(sb.ToString()); sb.Clear(); fieldStart = true; }
                else { sb.Append(ch); fieldStart = false; }
            }
            cols.Add(sb.ToString());
            return cols.ToArray();
        }

        /// <summary>
        /// Series number (version folder number of INFINITAS) of an arcade version name, for songs INFINITAS doesn't have.
        /// "1st&amp;substream" → 0, "10th style" → 10, "Sparkle Shower" → 33 (by the series names), null when unknown
        /// </summary>
        public static int? SeriesNoOf(string version)
        {
            if (string.IsNullOrEmpty(version)) { return null; }
            if (version.StartsWith("1st", StringComparison.OrdinalIgnoreCase)) { return 0; }
            foreach (var (no, name) in Names.DefaultSeries)
            {
                if (name.Equals(version, StringComparison.OrdinalIgnoreCase) || name.EndsWith(" " + version, StringComparison.OrdinalIgnoreCase)) { return no; }
            }
            return null;
        }
    }
}
