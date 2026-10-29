using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace Reflux.ScoreManager
{
    /// <summary>One table: the texts as shown on screen. Numeric columns are written as numbers, dates as dates</summary>
    public sealed class ExcelSheet
    {
        public string Name { get; }
        public string[] Headers { get; }
        /// <summary>Right aligned (numeric) columns: their texts are turned into numbers / percentages when they parse</summary>
        public bool[] Numeric { get; }
        public List<string[]> Rows { get; }
        /// <summary>A line above the table (e.g. the folder the statistics are for), optional</summary>
        public string Caption { get; init; }

        public ExcelSheet(string name, IEnumerable<string> headers, IEnumerable<bool> numeric, IEnumerable<string[]> rows)
        {
            Name = name;
            Headers = headers.ToArray();
            Numeric = numeric.ToArray();
            Rows = rows.ToList();
        }
    }

    /// <summary>One workbook: an information sheet first, then one sheet per table</summary>
    public sealed class ExcelBook
    {
        public string Name { get; init; }
        public List<(string Key, string Value)> Info { get; } = new();
        public List<ExcelSheet> Sheets { get; } = new();
    }

    public static class ExcelExport
    {
        static readonly Regex Int = new(@"^-?\d+$");
        static readonly Regex Grouped = new(@"^-?\d{1,3}(,\d{3})+$");
        static readonly Regex Dec = new(@"^-?\d+\.\d+$");
        static readonly Regex Pct = new(@"^-?\d+(\.\d+)?%$");
        static readonly string[] DateFormats = { "yyyy/MM/dd HH:mm:ss", "yyyy/MM/dd HH:mm", "yyyy/MM/dd", "MM/dd HH:mm" };

        /// <summary>Text shown on screen to a typed cell value</summary>
        static XLCellValue Value(string text, bool numeric, out string format)
        {
            format = null;
            if (string.IsNullOrEmpty(text)) { return Blank.Value; }
            if (numeric)
            {
                var t = text.TrimEnd('*'); /* DJ POINT marks the song's best chart with * (the next column has the song value) */
                /* IDs such as song 01000 keep their leading zeros as text */
                if (t.Length > 1 && t[0] == '0' && char.IsDigit(t[1])) { return text; }
                if (Grouped.IsMatch(t) && long.TryParse(t.Replace(",", ""), out var g)) { format = "#,##0"; return g; }
                if (Int.IsMatch(t) && long.TryParse(t, out var l)) { return l; }
                if (Dec.IsMatch(t) && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) { format = "0.00"; return d; }
                if (Pct.IsMatch(t) && double.TryParse(t.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var p)) { format = "0.00%"; return p / 100; }
            }
            if (text.Length >= 10 && char.IsDigit(text[0]) && DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            {
                format = text.Length > 10 ? "yyyy/mm/dd hh:mm" : "yyyy/mm/dd";
                return dt;
            }
            return text;
        }

        static string SheetName(string name, HashSet<string> used)
        {
            var s = Regex.Replace(name, @"[\[\]:*?/\\]", "_");
            if (s.Length > 31) { s = s.Substring(0, 31); }
            var unique = s;
            for (int i = 2; !used.Add(unique.ToLowerInvariant()); i++)
            {
                var suffix = $"({i})";
                unique = (s.Length + suffix.Length > 31 ? s.Substring(0, 31 - suffix.Length) : s) + suffix;
            }
            return unique;
        }

        /// <summary>Write the workbook (call from a background thread: the data is already collected)</summary>
        public static void Write(ExcelBook book, string path)
        {
            using var wb = new XLWorkbook();
            var used = new HashSet<string>();

            var info = wb.AddWorksheet(SheetName("情報", used));
            info.Cell(1, 1).Value = book.Name;
            info.Cell(1, 1).Style.Font.Bold = true;
            info.Cell(1, 1).Style.Font.FontSize = 14;
            int row = 3;
            foreach (var (k, v) in book.Info)
            {
                info.Cell(row, 1).Value = k;
                info.Cell(row, 1).Style.Font.FontColor = XLColor.Gray;
                info.Cell(row, 2).Value = v;
                row++;
            }
            row++;
            info.Cell(row, 1).Value = "シート";
            info.Cell(row, 1).Style.Font.FontColor = XLColor.Gray;
            foreach (var s in book.Sheets)
            {
                info.Cell(row, 2).Value = $"{s.Name}（{s.Rows.Count} 行）";
                row++;
            }
            info.Column(1).Width = 22;
            info.Column(2).Width = 60;

            foreach (var sheet in book.Sheets)
            {
                var ws = wb.AddWorksheet(SheetName(sheet.Name, used));
                int top = 1;
                if (!string.IsNullOrEmpty(sheet.Caption))
                {
                    ws.Cell(1, 1).Value = sheet.Caption;
                    ws.Cell(1, 1).Style.Font.Bold = true;
                    top = 3;
                }
                int cols = sheet.Headers.Length;
                for (int c = 0; c < cols; c++) { ws.Cell(top, c + 1).Value = sheet.Headers[c]; }
                var header = ws.Range(top, 1, top, Math.Max(1, cols));
                header.Style.Font.Bold = true;
                header.Style.Fill.BackgroundColor = XLColor.FromArgb(0xE8, 0xE8, 0xE8);
                header.Style.Alignment.WrapText = true;
                header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                header.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

                for (int r = 0; r < sheet.Rows.Count; r++)
                {
                    var values = sheet.Rows[r];
                    for (int c = 0; c < cols && c < values.Length; c++)
                    {
                        var cell = ws.Cell(top + 1 + r, c + 1);
                        cell.Value = Value(values[c], c < sheet.Numeric.Length && sheet.Numeric[c], out var format);
                        if (format != null) { cell.Style.NumberFormat.Format = format; }
                    }
                }
                for (int c = 0; c < cols; c++)
                {
                    if (c < sheet.Numeric.Length && sheet.Numeric[c]) { ws.Column(c + 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right; }
                }
                if (cols > 0 && sheet.Rows.Count > 0) { ws.Range(top, 1, top + sheet.Rows.Count, cols).SetAutoFilter(); }
                ws.SheetView.Freeze(top, 1);

                /* Width from the header and the first rows (measuring every row of a big sheet is slow), within limits */
                for (int c = 0; c < cols; c++)
                {
                    int len = Width(sheet.Headers[c]);
                    foreach (var r in sheet.Rows.Take(300)) { if (c < r.Length) { len = Math.Max(len, Width(r[c])); } }
                    ws.Column(c + 1).Width = Math.Max(6, Math.Min(50, len + 2));
                }

                ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
                ws.PageSetup.FitToPages(1, 0);
                ws.PageSetup.SetRowsToRepeatAtTop(top, top);
            }
            wb.SaveAs(path);
        }

        /// <summary>Approximate column width in characters (full-width characters count double)</summary>
        static int Width(string s) => string.IsNullOrEmpty(s) ? 0 : s.Sum(ch => ch > 0xFF ? 2 : 1);

        /// <summary>A file name made of the book name (characters Windows doesn't accept are replaced)</summary>
        public static string FileName(string bookName) =>
            string.Concat(bookName.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch)) + ".xlsx";
    }
}
