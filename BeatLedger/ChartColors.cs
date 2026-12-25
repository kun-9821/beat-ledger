namespace BeatLedger
{
    /// <summary>
    /// Text colors of the chart types (BEGINNER green, NORMAL blue, HYPER yellow, ANOTHER red, LEGGENDARIA purple, as the
    /// difficulty colors of the game and the score sites), darkened to be read on the white of the lists. Used for the chart and
    /// Lv columns, and the title of a LEGGENDARIA
    /// </summary>
    static class ChartColors
    {
        public static readonly Color Beginner = Color.FromArgb(60, 160, 30);
        public static readonly Color Normal = Color.FromArgb(25, 125, 225);
        public static readonly Color Hyper = Color.FromArgb(200, 140, 0);
        public static readonly Color Another = Color.FromArgb(220, 30, 40);
        public static readonly Color Leggendaria = Color.FromArgb(125, 25, 140);

        /// <summary>The color of a chart type ("HYPER") or a chart label ("SPH", "DBA"); null when unknown</summary>
        public static Color? Of(string chart)
        {
            if (string.IsNullOrEmpty(chart)) { return null; }
            char k = chart.Length <= 3 ? chart[^1] : chart[0];
            return k switch
            {
                'B' => Beginner,
                'N' => Normal,
                'H' => Hyper,
                'A' => Another,
                'L' => Leggendaria,
                _ => null,
            };
        }

        /// <summary>The chart and Lv columns colored by the chart type (the title only for a LEGGENDARIA)</summary>
        public static bool Colored(string header, Color color) =>
            header == "譜面" || header == "Lv" || header == "INF Lv" || header == "AC Lv" || (header == "曲名" && color == Leggendaria);

        /// <summary>Colors the cell of a chart / Lv / title column with the chart's color (the item then keeps the styles of its cells)</summary>
        public static void Paint(ListViewItem item, ListViewItem.ListViewSubItem sub, string header, string chart, bool lamps = true)
        {
            if (Of(chart) is Color color && Colored(header, color))
            {
                item.UseItemStyleForSubItems = false;
                sub.ForeColor = color;
            }
            else if (lamps && LampHeaders.Contains(header) && Lamp(sub.Text) is Color lamp)
            {
                item.UseItemStyleForSubItems = false;
                sub.ForeColor = lamp;
            }
        }

        /// <summary>The clear mark columns, colored by the clear mark (not in the personal best tab, which paints the cells)</summary>
        static readonly HashSet<string> LampHeaders = new() { "クリアマーク", "INF クリアマーク", "AC クリアマーク", "ACのクリアマーク", "クリアランプ" };

        /// <summary>
        /// Text color of a clear mark: the colors the personal best tab paints the raised lamps with, deepened to be read as text;
        /// null for NO PLAY and the like
        /// </summary>
        public static Color? Lamp(string clearMark) => ColumnLayout.FullClearMark(clearMark) switch
        {
            "FAILED" => Color.FromArgb(120, 120, 120),
            "ASSIST CLEAR" => Color.FromArgb(135, 75, 210),
            "EASY CLEAR" => Color.FromArgb(55, 150, 40),
            "CLEAR" => Color.FromArgb(30, 110, 230),
            "HARD CLEAR" => Color.FromArgb(215, 45, 45),
            "EXHARD CLEAR" => Color.FromArgb(190, 145, 0),
            "FULLCOMBO CLEAR" or "PERFECT CLEAR" => Color.FromArgb(0, 155, 165),
            _ => null,
        };
    }
}
