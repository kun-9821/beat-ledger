namespace BeatLedger
{
    /// <summary>
    /// Writes my scores and the game's rivals' as the KONAMI site's INFINITAS score CSV (C-xxxx-xxxx-xxxx_sp_score.csv / _dp_score.csv),
    /// for tools that read that file (a phone app reading it from a shared Google Drive file, for example). The files are written in place
    /// with the site's names, only when their content changed (a synced folder keeps the files and their share links). Dates are "---"
    /// (the game keeps none); rivals have no miss count ("---") nor play count (0). Titles and artists are written as the site writes them
    /// (InfCsvNames: "，" for ",", and inf-csv-names.tsv for the songs the site writes otherwise). CSV rivals are not written (they came from a CSV)
    /// </summary>
    public static class InfCsvExport
    {
        public sealed record FileResult(string Path, string Who, int Songs, bool Written);

        public static string DefaultDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BeatLedger", "csv");

        /// <param name="selfId">Whose scores the score table has (the file name), null to skip my own files</param>
        public static List<FileResult> Run(ScoreDatabase db, string folder, string selfId, bool rivals)
        {
            Directory.CreateDirectory(folder);
            var results = new List<FileResult>();
            void Write(string infinitasId, string side, int? rivalIdx, string who)
            {
                var rows = db.GetCsvExportRows(side, rivalIdx);
                var bytes = InfScoreCsv.Write(rows);
                var path = Path.Combine(folder, InfScoreCsv.FileName(infinitasId, side));
                bool same = File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes);
                if (!same)
                {
                    /* Replace the file in one step (a sync client never sees half a file) */
                    var temp = path + ".tmp";
                    File.WriteAllBytes(temp, bytes);
                    File.Move(temp, path, true);
                }
                results.Add(new FileResult(path, who, rows.Count(r => r.Charts.Values.Any(InfScoreCsv.Played)), !same));
            }
            foreach (var side in new[] { "SP", "DP" })
            {
                if (selfId != null) { Write(selfId, side, null, $"自分 {side}"); }
                if (!rivals) { continue; }
                foreach (var rv in db.GetRivals(side).Where(r => !r.Csv))
                {
                    Write(rv.InfinitasId, side, rv.Index, $"{side} ライバル{rv.Index + 1} {rv.DjName}");
                }
            }
            return results;
        }

        public static string Describe(List<FileResult> results, string folder) =>
            $"公式CSV形式で書き出しました（{results.Count(r => r.Written)} ファイルを更新、{results.Count(r => !r.Written)} ファイルは変化なし）: {folder}\n" +
            string.Join("\n", results.Select(r => $"  {Path.GetFileName(r.Path)}  {r.Who}  {r.Songs} 曲{(r.Written ? "" : "（変化なし）")}"));
    }
}
