using System.Text;

namespace BeatLedger
{
    /// <summary>
    /// The AC比較 tab of the static site: the arcade scores already in the database (imported on the client's AC比較 tab), compared with INFINITAS.
    ///   data\ac.js        the imported arcade versions and the file of each (small, loaded with the page)
    ///   data\ac-NN.js     the arcade charts of one version (NN = series number), loaded when the version is chosen
    /// The page puts each version's charts beside the INFINITAS charts of charts.js / scores.js, as the client's v_ac_chart does.
    /// </summary>
    public static partial class HtmlExport
    {
        /// <summary>Arcade lamp codes, index = rank (NO PLAY 0 .. FULL COMBO 7: the arcade CSV has no PERFECT)</summary>
        static readonly string[] AcLamps = { "NP", "F", "AC", "EC", "NC", "HC", "EX", "FC" };
        /// <summary>How an arcade title was matched; index 0 (by the INFINITAS title) is not written</summary>
        static readonly string[] AcMatches =
        {
            MusicAliasResolver.ByTitle, MusicAliasResolver.ByAlias, MusicAliasResolver.ByUserAlias, MusicAliasResolver.ByNormalized, ScoreDatabase.AcDuplicate,
        };
        static readonly System.Text.RegularExpressions.Regex AcFileName = new(@"^ac-\d+\.js$");

        static string AcVersionName(int no) => Names.DefaultSeries.FirstOrDefault(s => s.no == no).name ?? $"Ver.{no}";

        /// <summary>Adds data/ac.js and data/ac-NN.js to <paramref name="files"/>; returns the names of the version files</summary>
        static HashSet<string> AcData(ScoreDatabase db, List<ChartRow> charts, List<FolderGroupInfo> groups, Dictionary<string, string> files,
            HashSet<string> parts)
        {
            /* Only the sides exported (HtmlExport.PartCodes); a version with neither is left out */
            var sides = Sides.Where(parts.Contains).ToArray();
            var chartIndex = ChartIndex(charts);
            var infTitles = charts.GroupBy(c => c.SongId).ToDictionary(g => g.Key, g => g.First().Title);
            var knownSeries = charts.Select(c => c.SeriesNo).ToHashSet();
            var folders = groups.SelectMany(g => g.Folders).ToList();
            var imports = db.GetAcImports();
            var names = new HashSet<string>();
            var versions = new List<object>();
            foreach (var v in imports.Where(i => sides.Contains(i.Side)).GroupBy(i => i.VersionNo).OrderByDescending(g => g.Key))
            {
                var rows = db.GetAcExportRows(v.Key, folders).Where(r => sides.Contains(r.Side)).ToList();
                var sb = new StringBuilder("window.RSM_AC_DATA = window.RSM_AC_DATA || {};\nwindow.RSM_AC_DATA[").Append(v.Key).Append("] = {\n");
                var series = rows.Where(r => !r.InInf && !knownSeries.Contains(r.SeriesNo)).GroupBy(r => r.SeriesNo)
                    .OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => g.First().SeriesName);
                sb.Append("\"series\": ").Append(Line(series)).Append(",\n");
                for (int s = 0; s < sides.Length; s++)
                {
                    var side = sides[s];
                    var sideRows = rows.Where(r => r.Side == side).ToList();
                    sb.Append('"').Append(side).Append("\": {\n");
                    /* Arcade charts INFINITAS has too: [chart index (charts.js), level, EX (null for 0), miss, lamp (AcLamps), DJ LEVEL (djLevels),
                       arcade title when not the INFINITAS one, match (AcMatches) when not by the title] */
                    AppendRows(sb, "inf", sideRows.Where(r => r.InInf && chartIndex.ContainsKey((r.SongId, r.Difficulty)))
                        .Select(r => (i: chartIndex[(r.SongId, r.Difficulty)], r)).OrderBy(x => x.i)
                        .Select(x => Row(x.i, x.r.AcLevel, AcEx(x.r), x.r.AcMissCount, AcLampIndex(x.r), AcDjLevel(x.r),
                            x.r.AcTitle == infTitles.GetValueOrDefault(x.r.SongId) ? null : x.r.AcTitle, AcMatchIndex(x.r))).ToList());
                    /* Arcade-only charts (the index is the position): [song id (null for songs INFINITAS doesn't have), chart type (chartTypes),
                       level, EX, miss, lamp, DJ LEVEL, series number, arcade title when not the INFINITAS one, match] */
                    var only = sideRows.Where(r => !r.InInf).ToList();
                    AppendRows(sb, "only", only.Select(r => Row(r.SongId, Array.IndexOf(Names.ChartTypeOrder, Names.ChartTypes.GetValueOrDefault(r.Difficulty[2])),
                        r.AcLevel, AcEx(r), r.AcMissCount, AcLampIndex(r), AcDjLevel(r), r.SeriesNo,
                        r.SongId != null && r.AcTitle == infTitles.GetValueOrDefault(r.SongId) ? null : r.AcTitle, AcMatchIndex(r))).ToList());
                    /* Folders of the arcade-only charts: folder id → gaps of their indexes (Gaps); the INFINITAS charts use charts.js / scores.js */
                    var byFolder = only.SelectMany((r, k) => r.FolderIds.Select(id => (id, k))).GroupBy(x => x.id).OrderBy(g => g.Key)
                        .ToDictionary(g => g.Key.ToString(), g => Gaps(g.Select(x => x.k)));
                    sb.Append("\"folders\": ").Append(Line(byFolder)).Append('\n');
                    sb.Append(s + 1 < sides.Length ? "},\n" : "}\n");
                }
                var name = $"ac-{v.Key}.js";
                var content = sb.Append("};\n").ToString();
                files["data/" + name] = content;
                names.Add(name);
                versions.Add(new
                {
                    no = v.Key, name = AcVersionName(v.Key), file = $"data/{name}?v={Hash(content)}",
                    files = v.OrderByDescending(i => i.Side).ToDictionary(i => i.Side, i => new { songs = i.Songs, charts = i.Charts, newestPlay = i.NewestPlay == null || i.NewestPlay.Length < 10 ? i.NewestPlay : i.NewestPlay[..10] }),
                });
            }
            var index = new StringBuilder("window.RSM_AC = {\n");
            index.Append("\"lamps\": ").Append(Line(AcLamps)).Append(",\n");
            index.Append("\"matches\": ").Append(Line(AcMatches)).Append(",\n");
            AppendRows(index, "versions", versions.Select(Line).ToList(), last: true);
            files["data/ac.js"] = index.Append("};\n").ToString();
            return names;
        }

        /// <summary>EX score, null when 0 (the lamp was carried over from an older version without a score)</summary>
        static int? AcEx(ScoreDatabase.AcExportRow r) => r.AcExScore > 0 ? r.AcExScore : null;

        static int AcLampIndex(ScoreDatabase.AcExportRow r) => Math.Max(0, Array.IndexOf(AcLamps, r.AcLamp));

        static int? AcDjLevel(ScoreDatabase.AcExportRow r) => r.AcDjLevel == null ? null : Array.IndexOf(Names.DjLevels, r.AcDjLevel) is int i and >= 0 ? i : null;

        static int? AcMatchIndex(ScoreDatabase.AcExportRow r) => Array.IndexOf(AcMatches, r.AcMatch) is int i and > 0 ? i : null;

        /// <summary>Version files of arcade versions no longer in the database</summary>
        static void DeleteOldAcFiles(string dataDir, HashSet<string> keep)
        {
            if (!Directory.Exists(dataDir)) { return; }
            foreach (var file in Directory.GetFiles(dataDir, "ac-*.js"))
            {
                var name = Path.GetFileName(file);
                if (AcFileName.IsMatch(name) && !keep.Contains(name)) { File.Delete(file); }
            }
        }
    }
}
