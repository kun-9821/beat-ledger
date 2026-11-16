namespace Reflux.ScoreManager
{
    /// <summary>
    /// The DOUBLE BATTLE categories (DoubleBattle) for the user: the table of the two sides' randoms with AUTO SCRATCH, and the rules
    /// in words (opened from the DB部門の表 link at the top of the main window)
    /// </summary>
    public sealed class DoubleBattleRulesDialog : Form
    {
        static readonly Dictionary<string, Color> Colors = new()
        {
            ["DBM"] = Color.FromArgb(0xDD, 0xEB, 0xF7),
            ["DBR"] = Color.FromArgb(0xFF, 0xE8, 0xCC),
            ["DBHR"] = Color.FromArgb(0xF8, 0xD7, 0xDA),
            ["DBSR"] = Color.FromArgb(0xE2, 0xEF, 0xDA),
        };

        public DoubleBattleRulesDialog()
        {
            Text = "DOUBLE BATTLE の部門";
            Width = 900;
            Height = 620;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = MaximizeBox = false;
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { Close(); } };

            var head = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = 70, Padding = new Padding(8, 8, 8, 0),
                Text = "ゲームは DOUBLE BATTLE のスコアを保存しないので、プレー履歴から部門ごとに自己ベストを作ります。\n" +
                       "■ 皿有DB: AUTO SCRATCH なし（乱は問わない）\n" +
                       "■ AUTO SCRATCH あり: 左右の乱で下の表のとおり（左右を入れ替えても同じ）",
            };

            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, RowHeadersWidth = 110, SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = SystemColors.Window,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            };
            grid.TopLeftHeaderCell.Value = "左 ＼ 右";
            foreach (var r in DoubleBattle.Randoms) { grid.Columns.Add(r, r); }
            foreach (DataGridViewColumn c in grid.Columns) { c.SortMode = DataGridViewColumnSortMode.NotSortable; }
            foreach (var a in DoubleBattle.Randoms)
            {
                int i = grid.Rows.Add();
                var row = grid.Rows[i];
                row.HeaderCell.Value = a;
                row.Height = 30;
                for (int j = 0; j < DoubleBattle.Randoms.Length; j++)
                {
                    var code = DoubleBattle.CategoryOf(a, DoubleBattle.Randoms[j]);
                    var cell = row.Cells[j];
                    cell.Value = code == null ? "（無し）" : DoubleBattle.Name(code);
                    cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    if (code != null && Colors.TryGetValue(code, out var color)) { cell.Style.BackColor = color; }
                    else { cell.Style.ForeColor = SystemColors.GrayText; }
                }
            }
            grid.HandleCreated += (_, _) => grid.ClearSelection();

            var foot = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = false, Height = 150, Padding = new Padding(8, 6, 8, 0),
                Text = "・SYNC-RAN（SYNCHRONIZE RANDOM）・SYMM-RAN（SYMMETRY RANDOM）は左右共通の設定。考え方は DBR系ですが、左右が同じか対称で\n" +
                       "　見た目の難しさがかなり下がるので、仮に DBM系に入れています\n" +
                       "・S-RANDOM と H-RANDOM は混ざりません（H-RANDOM は左右共通のスイッチで、S-RANDOM の側が H-RANDOM になる）\n" +
                       "・クリアランプ: DB では AUTO SCRATCH をアシストにしません（ゲームは ASSIST CLEAR と出しますが、ゲージとコンボから\n" +
                       "　EASY・CLEAR・HARD・EX HARD・FULL COMBO を付けます）。ほかのアシスト（5KEYS・LEGACY NOTE・KEY ASSIST・ANY KEY）が\n" +
                       "　付いたプレーは、部門はそのままで ASSIST CLEAR にします\n" +
                       "・ミスカウント: 最後までプレーした BAD + POOR（ゲームは DB のミスカウントを出しません）\n" +
                       "・ノーツ数は SP の2倍（DJ LEVEL もこれで計算）。DJ POINT・全国クリアレート・ライバルはありません",
            };

            Controls.Add(grid);
            Controls.Add(foot);
            Controls.Add(head);
        }
    }
}
