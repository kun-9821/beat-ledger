namespace BeatLedger
{
    /// <summary>
    /// The folder trees' two sections: when a tree has groups of other sites' difficulty tables (FolderGroupInfo.DifficultyTable),
    /// a gray heading row "── INFINITAS ──" on top and "── 外部難易度表 ──" before the first table group, at the root level (no
    /// indent). A heading selects like any node but shows nothing (IsHeading). Trees without table groups get no headings
    /// </summary>
    public static class TreeSections
    {
        static readonly object HeadingTag = new();

        public static bool IsHeading(TreeNode node) => node?.Tag == HeadingTag;

        /// <summary>A song pack folder of a pack not bought: （未購入） after the name and grey (still selectable, to see its songs)</summary>
        public static void MarkNotPurchased(TreeNode node, FolderInfo f)
        {
            if (f == null || !f.NotPurchased) { return; }
            node.Text = node.Text.StartsWith(f.Name) ? f.Name + "（未購入）" + node.Text.Substring(f.Name.Length) : node.Text + "（未購入）";
            node.ForeColor = System.Drawing.SystemColors.GrayText;
            node.ToolTipText = "未購入の楽曲パック（パックの曲の譜面がすべて未解禁）";
        }

        /// <summary>
        /// Condition of a group node: the charts of any of its folders (a difficulty table's group: every chart of the table), null
        /// when it has no folder (then every chart)
        /// </summary>
        public static string GroupCondition(TreeNode node)
        {
            var conditions = node.Nodes.Cast<TreeNode>().Select(n => n.Tag).OfType<FolderInfo>().Where(f => f.Count >= 0)
                .Select(f => $"({f.Condition})").ToList();
            return conditions.Count == 0 ? null : string.Join(" OR ", conditions);
        }

        /// <summary>The title of a group node's list: its folders together, or every chart</summary>
        public static string GroupTitle(TreeNode node) => GroupCondition(node) == null ? $"{node.Text}（全譜面）" : $"{node.Text}（全フォルダ）";

        static TreeNode Heading(string text, string name) =>
            new($"── {text} ──") { Name = name, Tag = HeadingTag, ForeColor = SystemColors.GrayText };

        /// <summary>Adds the group nodes made by make, with the headings when some group is a difficulty table; top: nodes put before
        /// the groups (全曲), after the INFINITAS heading</summary>
        public static void AddGroups(TreeView tree, IEnumerable<FolderGroupInfo> groups, Func<FolderGroupInfo, TreeNode> make, params TreeNode[] top)
        {
            var list = groups.ToList();
            bool sections = list.Any(g => g.DifficultyTable);
            if (sections) { tree.Nodes.Add(Heading("INFINITAS", "sec-inf")); }
            foreach (var n in top) { tree.Nodes.Add(n); }
            bool tablesStarted = false;
            foreach (var g in list)
            {
                if (sections && g.DifficultyTable && !tablesStarted)
                {
                    tree.Nodes.Add(Heading("外部難易度表", "sec-tables"));
                    tablesStarted = true;
                }
                var node = make(g);
                if (node != null) { tree.Nodes.Add(node); }
            }
        }
    }
}
