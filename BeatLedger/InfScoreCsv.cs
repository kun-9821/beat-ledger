using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BeatLedger
{
    /// <summary>One chart of an INFINITAS score CSV</summary>
    public sealed class InfCsvChart
    {
        public string Difficulty { get; init; }  /* SPB .. DPL */
        public int ExScore { get; init; }
        public int? MissCount { get; init; }
        public string Lamp { get; init; }        /* NP F AC EC NC HC EX FC, same codes as the core */
        public int? PlayCount { get; init; }
        /// <summary>最終スコア更新時刻 / 最終プレー日時 as written (local time of the site, minutes), null for "---"</summary>
        public DateTime? ScoreUpdated { get; init; }
        public DateTime? LastPlayed { get; init; }
    }

    /// <summary>One row (song) of an INFINITAS score CSV, with the INFINITAS song it was matched to</summary>
    public sealed class InfCsvSong
    {
        public int Line { get; init; }
        public string Version { get; init; }
        public string Title { get; init; }
        public string Artist { get; init; }
        public List<InfCsvChart> Charts { get; } = new();
        public string SongId { get; set; }
        public string Match { get; set; }
    }

    public sealed class InfCsvFile
    {
        public string Path { get; init; }
        public string Side { get; init; }         /* SP / DP */
        /// <summary>INFINITAS ID from the file name (C123456789012 as stored), null when the name doesn't have it</summary>
        public string InfinitasId { get; init; }
        public List<InfCsvSong> Songs { get; init; }
        public List<string> Warnings { get; } = new();
        /// <summary>The newest date in the file (about when it was downloaded)</summary>
        public DateTime? Newest => Songs.SelectMany(s => s.Charts).SelectMany(c => new[] { c.ScoreUpdated, c.LastPlayed }).Max();
        public IEnumerable<InfCsvSong> Unmatched => Songs.Where(s => s.SongId == null);
    }

    /// <summary>
    /// The INFINITAS score CSV of the KONAMI site (C-xxxx-xxxx-xxxx_sp_score.csv / …_dp_score.csv), read and written.
    /// UTF-8 with BOM, LF, the header ends with a comma, fields are never quoted ("，" for "," in titles; titles also lose their double quotes).
    /// One row per song with at least one played chart, by version then by the title in lower case; per chart: スコア, 最終スコア更新時刻,
    /// ミスカウント, クリアタイプ, プレー回数, 最終プレー日時 ("---" when none). No genre, level nor PGREAT / GREAT (unlike the arcade CSV).
    /// The same shape as the core's GET /api/export/csv (reflux-api Api/CsvExport.cs).
    /// </summary>
    public static class InfScoreCsv
    {
        public static readonly (char code, string header)[] ChartTypes =
        {
            ('B', "BEGINNER"), ('N', "NORMAL"), ('H', "HYPER"), ('A', "ANOTHER"), ('L', "LEGGENDARIA"),
        };

        static readonly Regex IdInName = new(@"C-?(\d{4})-?(\d{4})-?(\d{4})", RegexOptions.IgnoreCase);

        /// <summary>The INFINITAS ID in a file name (C-6170-6736-1181_dp_score.csv → C617067361181), null when none</summary>
        public static string IdFromFileName(string path)
        {
            var m = IdInName.Match(System.IO.Path.GetFileName(path));
            return m.Success ? $"C{m.Groups[1].Value}{m.Groups[2].Value}{m.Groups[3].Value}" : null;
        }

        /// <summary>Whether the file looks like the INFINITAS score CSV (the arcade one has ジャンル and 難易度 columns)</summary>
        public static bool IsInfCsv(string path)
        {
            using var reader = new StreamReader(path, Encoding.UTF8);
            var header = reader.ReadLine() ?? "";
            return header.Contains("最終スコア更新時刻") && !header.Contains("ジャンル");
        }

        public static InfCsvFile Read(string path, string side, InfCsvMatcher matcher)
        {
            var lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length == 0) { throw new InvalidDataException("空のファイルです"); }
            var header = lines[0].TrimStart('﻿').Split(',');
            int Col(string name)
            {
                int i = Array.IndexOf(header, name);
                if (i < 0) { throw new InvalidDataException($"列「{name}」がありません（KONAMI の INFINITAS のスコア CSV ではないかもしれません）"); }
                return i;
            }
            if (Array.IndexOf(header, "ジャンル") >= 0)
            {
                throw new InvalidDataException("アーケード（AC）のスコア CSV です。AC比較タブで取り込んでください");
            }
            int cVersion = Col("バージョン"), cTitle = Col("タイトル"), cArtist = Col("アーティスト");
            var chartCols = ChartTypes.Where(t => Array.IndexOf(header, $"{t.header} スコア") >= 0)
                .Select(t => (t.code, score: Col($"{t.header} スコア"), updated: Col($"{t.header} 最終スコア更新時刻"), miss: Col($"{t.header} ミスカウント"),
                    lamp: Col($"{t.header} クリアタイプ"), plays: Col($"{t.header} プレー回数"), last: Col($"{t.header} 最終プレー日時"))).ToArray();
            if (chartCols.Length == 0) { throw new InvalidDataException("譜面の列（NORMAL スコア など）がありません（KONAMI の INFINITAS のスコア CSV ではないかもしれません）"); }
            int needed = new[] { cVersion, cTitle, cArtist }.Concat(chartCols.SelectMany(k => new[] { k.score, k.updated, k.miss, k.lamp, k.plays, k.last })).Max() + 1;

            var file = new InfCsvFile { Path = path, Side = side, InfinitasId = IdFromFileName(path), Songs = new List<InfCsvSong>() };
            var seen = new Dictionary<string, InfCsvSong>();
            for (int n = 1; n < lines.Length; n++)
            {
                if (lines[n].Length == 0) { continue; }
                var c = lines[n].Split(',');
                if (c.Length < needed) { file.Warnings.Add($"{n + 1} 行目: 列が足りません"); continue; }
                var song = new InfCsvSong { Line = n + 1, Version = c[cVersion], Title = c[cTitle], Artist = c[cArtist] };
                foreach (var k in chartCols)
                {
                    if (!AcScoreCsv.Lamps.TryGetValue(c[k.lamp], out var lamp))
                    {
                        file.Warnings.Add($"{n + 1} 行目: 知らないクリアタイプ「{c[k.lamp]}」（{song.Title}）。NO PLAY として読みます");
                        lamp = "NP";
                    }
                    int ex = Int(c[k.score]) ?? 0;
                    if (lamp == "NP" && ex == 0) { continue; }
                    song.Charts.Add(new InfCsvChart
                    {
                        Difficulty = $"{side}{k.code}", ExScore = ex, MissCount = Int(c[k.miss]) is int m && m >= 0 ? m : null, Lamp = lamp,
                        PlayCount = Int(c[k.plays]), ScoreUpdated = Time(c[k.updated]), LastPlayed = Time(c[k.last]),
                    });
                }
                matcher.Resolve(song);
                if (song.SongId != null && seen.TryGetValue(song.SongId, out var other))
                {
                    file.Warnings.Add($"{song.Line} 行目: 「{song.Title}」は {other.Line} 行目の「{other.Title}」と同じ曲になりました。後の行は読みません");
                    continue;
                }
                if (song.SongId != null) { seen[song.SongId] = song; }
                file.Songs.Add(song);
            }
            return file;
        }

        static int? Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

        static DateTime? Time(string s) =>
            DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;

        #region Writing
        /// <summary>One song to write (title and artist as the site writes them, InfCsvNames): the chart codes (B N H A L) with EX score, miss count (null: "---"), lamp code, play count (null: 0)</summary>
        public sealed record Row(string SongId, int SeriesNo, string Title, string Artist, Dictionary<char, (int ex, int? miss, string lamp, int? plays)> Charts);

        static readonly Dictionary<string, string> ClearTypes = AcScoreCsv.Lamps.ToDictionary(kv => kv.Value, kv => kv.Key);

        /// <summary>Version name as the site writes it ("1st&amp;substream", "2nd style", "IIDX RED" .. "Sparkle Shower", "INFINITAS")</summary>
        public static string VersionName(int seriesNo)
        {
            if (seriesNo <= 1) { return "1st&substream"; }
            if (seriesNo == 80) { return "INFINITAS"; }
            var name = Names.DefaultSeries.FirstOrDefault(s => s.no == seriesNo).name;
            if (name == null) { return $"Ver.{seriesNo}"; }
            var m = Regex.Match(name, @"^\d+ (.+)$"); /* "11 IIDX RED" → "IIDX RED" */
            return m.Success ? m.Groups[1].Value : name;
        }

        /// <summary>A field as the site writes it: no line breaks, "，" for ","</summary>
        public static string Field(string s) => (s ?? "").Replace("\r", "").Replace("\n", " ").Replace(",", "，");


        public static bool Played((int ex, int? miss, string lamp, int? plays) c) => (c.lamp != null && c.lamp != "NP") || c.ex > 0;

        /// <summary>The file's bytes (UTF-8 with BOM). Songs without a played chart are left out. Dates are always "---" (the game keeps none)</summary>
        public static byte[] Write(IEnumerable<Row> rows)
        {
            var sb = new StringBuilder("バージョン,タイトル,アーティスト,");
            foreach (var (_, h) in ChartTypes)
            {
                sb.Append($"{h} スコア,{h} 最終スコア更新時刻,{h} ミスカウント,{h} クリアタイプ,{h} プレー回数,{h} 最終プレー日時,");
            }
            sb.Append('\n');
            var sorted = rows.Where(r => r.Charts.Values.Any(Played))
                .OrderBy(r => r.SeriesNo <= 1 ? 0 : r.SeriesNo)
                .ThenBy(r => r.Title.ToLowerInvariant(), StringComparer.Ordinal)
                .ThenBy(r => r.SongId, StringComparer.Ordinal);
            foreach (var r in sorted)
            {
                sb.Append(VersionName(r.SeriesNo)).Append(',').Append(r.Title).Append(',').Append(r.Artist);
                foreach (var (code, _) in ChartTypes)
                {
                    if (!r.Charts.TryGetValue(code, out var c) || !Played(c))
                    {
                        sb.Append(",0,---,---,NO PLAY,0,---");
                        continue;
                    }
                    var clear = ClearTypes.GetValueOrDefault(c.lamp == "PFC" ? "FC" : c.lamp ?? "NP", "NO PLAY");
                    sb.Append($",{c.ex},---,{c.miss?.ToString(CultureInfo.InvariantCulture) ?? "---"},{clear},{c.plays ?? 0},---");
                }
                sb.Append('\n');
            }
            var utf8 = new UTF8Encoding(true);
            return utf8.GetPreamble().Concat(utf8.GetBytes(sb.ToString())).ToArray();
        }

        /// <summary>The site's file name: C-6170-6736-1181_sp_score.csv</summary>
        public static string FileName(string infinitasId, string side) => $"{Names.FormatInfinitasId(infinitasId)}_{side.ToLowerInvariant()}_score.csv";
        #endregion
    }
}
