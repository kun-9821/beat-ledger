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
        /// <summary>Version of the newest songs in the file (the CSV lists songs by version), e.g. "Sparkle Shower"</summary>
        public string Version { get; init; }
        public DateTime? NewestPlay { get; init; }
        public List<AcSong> Songs { get; init; }
        public List<string> Warnings { get; } = new();
    }

    /// <summary>
    /// Score CSV of beatmania IIDX (arcade) downloaded from the KONAMI site: one file per play side (…_sp_score.csv / …_dp_score.csv),
    /// UTF-8 with BOM, one row per song with BEGINNER .. LEGGENDARIA side by side. Columns are found by their header names.
    /// The site only keeps characters of Shift_JIS (CP932), so titles may differ from INFINITAS (♡ dropped, é → e ...): see music-alias.tsv.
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
            var chartCols = ChartTypes.Select(t => (t.code, level: Col($"{t.header} 難易度"), score: Col($"{t.header} スコア"),
                pg: Col($"{t.header} PGreat"), gr: Col($"{t.header} Great"), miss: Col($"{t.header} ミスカウント"),
                lamp: Col($"{t.header} クリアタイプ"), dj: Col($"{t.header} DJ LEVEL"))).ToArray();

            var songs = new List<AcSong>();
            var warnings = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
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
                    Version = c[cVersion], Title = c[cTitle], Genre = c[cGenre], Artist = c[cArtist],
                    PlayCount = Int(c[cPlays]) ?? 0, LastPlayed = last,
                };
                if (!seen.Add(song.Title)) { warnings.Add($"{n + 1} 行目: 同じタイトルの曲が2回あります（{song.Title}）。後の行は読みません"); continue; }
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
                    song.Charts.Add(new AcChart
                    {
                        Difficulty = $"{side}{k.code}",
                        Level = level,
                        ExScore = score > 0 ? score : null,
                        PGreat = score > 0 ? Int(c[k.pg]) : null,
                        Great = score > 0 ? Int(c[k.gr]) : null,
                        MissCount = Int(c[k.miss]),
                        Lamp = lamp,
                        DjLevel = c[k.dj] == "---" || c[k.dj].Length == 0 ? null : c[k.dj],
                    });
                }
                songs.Add(song);
            }
            var file = new AcScoreFile { Path = path, Side = side, Version = songs.LastOrDefault()?.Version, NewestPlay = newest, Songs = songs };
            file.Warnings.AddRange(warnings);
            return file;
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
