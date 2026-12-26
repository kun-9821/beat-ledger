namespace BeatLedger
{
    /// <summary>
    /// DOUBLE BATTLE (DB): the SP chart on both sides. The game keeps no best for it, so the client makes one per category from the plays
    /// (docs/DB部門分類.md):
    ///  - 皿有DB: without AUTO SCRATCH (any random)
    ///  - with AUTO SCRATCH: DBM系 when either side is fixed (OFF / MIRROR, and SYNCHRONIZE / SYMMETRY RANDOM for now),
    ///    DBSR both S-RANDOM, DBHR both H-RANDOM, DBR系 the other randoms (RANDOM / R-RANDOM / S-RANDOM / H-RANDOM mixed)
    /// Lamp: AUTO SCRATCH is no assist in DB (the game shows ASSIST CLEAR, the client makes the lamp from the gauge and the combo);
    /// another assist (5KEYS, LEGACY NOTE, KEY ASSIST, ANY KEY) makes a clear ASSIST CLEAR. INFINITAS has one assist setting, so
    /// AUTO SCRATCH never comes with another one. Miss count: BAD + POOR of a play to the end (the game shows none for DB).
    /// The categories are worked out in SQL from the play's options on every read, so a change of the rules applies to past plays too.
    /// </summary>
    public static class DoubleBattle
    {
        /// <summary>Category codes (the play side of the DB charts in v_db_chart) and names, in tab order</summary>
        public static readonly (string code, string name)[] Categories =
        {
            ("DBSC", "皿有DB"), ("DBM", "DBM系"), ("DBR", "DBR系"), ("DBHR", "DBHR"), ("DBSR", "DBSR"),
        };

        /// <summary>client.json の ShowDoubleBattle: DB tabs, DB plays in the history and the PB updates (the HTML export sets it while it reads, by its own DB part)</summary>
        public static bool Show { get; set; }

        public static bool IsDb(string playSide) => playSide != null && Categories.Any(c => c.code == playSide);

        public static string Name(string code) => Categories.FirstOrDefault(c => c.code == code).name ?? code;

        /// <summary>A side's random with H-RANDOM: older plays may have S-RANDOM with the hran flag (the switch turns S-RANDOM into H-RANDOM)</summary>
        static string Side(string column, string p) => $"(CASE WHEN {p}{column} = 'S-RANDOM' AND COALESCE({p}hran, 0) = 1 THEN 'H-RANDOM' ELSE {p}{column} END)";

        const string Fixed = "('OFF', 'MIRROR', 'SYNCHRONIZE RANDOM', 'SYMMETRY RANDOM')";

        /// <summary>SQL: the category code of a play (columns of the play table, with the prefix), null when not DOUBLE BATTLE</summary>
        public static string CategorySql(string p = "") => $@"(CASE
    WHEN COALESCE({p}battle, 0) = 0 THEN NULL
    WHEN COALESCE({p}assist, 'OFF') <> 'AUTO SCRATCH' THEN 'DBSC'
    WHEN {Side("style", p)} IN {Fixed} OR {Side("style2", p)} IN {Fixed} OR {p}style IS NULL OR {p}style2 IS NULL THEN 'DBM'
    WHEN {Side("style", p)} = 'S-RANDOM' AND {Side("style2", p)} = 'S-RANDOM' THEN 'DBSR'
    WHEN {Side("style", p)} = 'H-RANDOM' AND {Side("style2", p)} = 'H-RANDOM' THEN 'DBHR'
    ELSE 'DBR' END)";

        /// <summary>
        /// SQL: the lamp of a DB play. Ended prematurely or FAILED: F. Another assist than AUTO SCRATCH: AC. AUTO SCRATCH: the game's
        /// ASSIST CLEAR becomes FULL COMBO without a combo break, else the gauge's clear
        /// </summary>
        public static string LampSql(string p = "") => $@"(CASE
    WHEN COALESCE({p}premature_end, 0) = 1 OR {p}lamp IS NULL OR {p}lamp IN ('NP', 'F') THEN 'F'
    WHEN COALESCE({p}assist, 'OFF') NOT IN ('OFF', 'AUTO SCRATCH') THEN 'AC'
    WHEN {p}assist = 'AUTO SCRATCH' AND {p}lamp = 'AC' THEN
        CASE WHEN {p}combo_break = 0 THEN 'FC'
             ELSE CASE {p}gauge WHEN 'OFF' THEN 'NC' WHEN 'EASY' THEN 'EC' WHEN 'HARD' THEN 'HC' WHEN 'EX HARD' THEN 'EX' ELSE 'AC' END END
    ELSE {p}lamp END)";

        /// <summary>SQL: the miss count of a DB play, BAD + POOR of a play to the end</summary>
        public static string MissSql(string p = "") =>
            $"(CASE WHEN COALESCE({p}premature_end, 0) = 0 AND {p}bad IS NOT NULL AND {p}poor IS NOT NULL THEN {p}bad + {p}poor END)";

        /// <summary>The table of the rules, for the dialog: random of each side (either way round) → category, with AUTO SCRATCH</summary>
        public static readonly string[] Randoms = { "正規", "MIRROR", "RANDOM", "R-RANDOM", "S-RANDOM", "H-RANDOM", "SYNC-RAN", "SYMM-RAN" };

        /// <summary>Category of two sides' randoms with AUTO SCRATCH (names as in Randoms), null when the game can't make it</summary>
        public static string CategoryOf(string a, string b)
        {
            if (a == "SYNC-RAN" || b == "SYNC-RAN" || a == "SYMM-RAN" || b == "SYMM-RAN")
            {
                /* SYNCHRONIZE / SYMMETRY RANDOM are one setting for both sides */
                return a == b ? "DBM" : null;
            }
            if ((a == "S-RANDOM" && b == "H-RANDOM") || (a == "H-RANDOM" && b == "S-RANDOM")) { return null; } /* H-RANDOM is one switch */
            if (a == "正規" || b == "正規" || a == "MIRROR" || b == "MIRROR") { return "DBM"; }
            if (a == "S-RANDOM" && b == "S-RANDOM") { return "DBSR"; }
            if (a == "H-RANDOM" && b == "H-RANDOM") { return "DBHR"; }
            return "DBR";
        }
    }
}
