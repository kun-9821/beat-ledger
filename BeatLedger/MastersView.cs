using System.Text.Json;

namespace BeatLedger
{
    /// <summary>One master table, from the core (GET /api/masters) or from the local DB (songs, charts, series)</summary>
    public class MasterDto
    {
        public string Key { get; set; }
        public string Name { get; set; }
        /// <summary>exe = read from the game image, reflux = Reflux's own definition, client = local DB</summary>
        public string Source { get; set; }
        public string Address { get; set; }
        public string Note { get; set; }
        public string Warning { get; set; }
        public List<MasterColumnDto> Columns { get; set; } = new();
        public List<Dictionary<string, JsonElement>> Rows { get; set; } = new();
        /// <summary>Rows of local masters (Rows is for the core's JSON)</summary>
        public List<object[]> LocalRows { get; set; }
    }

    public class MasterColumnDto
    {
        public string Key { get; set; }
        public string Header { get; set; }
        public bool Numeric { get; set; }
    }

    public class MastersResponse
    {
        public string GameVersion { get; set; }
        public DateTime ReadAt { get; set; }
        public List<MasterDto> Masters { get; set; }
    }

    /// <summary>
    /// Master and constant tables: masters list on the left, the table on the right. Core masters are read again from the
    /// game on demand (they can change with an INFINITAS update), songs / charts / series come from the local DB.
    /// </summary>
    public sealed class MastersView : UserControl
    {
        readonly Func<ApiClient> getClient;
        readonly ListBox masters = new() { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly ListView table = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        readonly Label info = new() { Dock = DockStyle.Top, AutoSize = true, MaximumSize = new Size(1400, 0), Padding = new Padding(4) };
        readonly Label warning = new() { Dock = DockStyle.Top, AutoSize = true, ForeColor = Color.Firebrick, Padding = new Padding(4, 0, 4, 4) };
        readonly TextBox search = new() { Width = 220, PlaceholderText = "絞り込み（全列）" };
        readonly Button btnReload = new() { Text = "Reflux API Server から読み直す", AutoSize = true };
        readonly Label readAt = new() { AutoSize = true, Padding = new Padding(8, 6, 0, 0) };
        readonly Label count = new() { AutoSize = true, Padding = new Padding(8, 6, 0, 0) };
        ScoreDatabase db;
        List<MasterDto> coreMasters = new();
        int sortColumn = -1;
        bool sortDescending;

        record Item(MasterDto Master)
        {
            public override string ToString() => Master.Name + Master.Source switch
            {
                "exe" => "（ゲーム）",
                "client" => "（取得済みデータ）",
                _ => "（Reflux）",
            } + (Master.Warning != null ? " ⚠" : "");
        }

        public MastersView(Func<ApiClient> getClient)
        {
            this.getClient = getClient;
            Dock = DockStyle.Fill;
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(table, true);
            TableCopy.Attach(table);

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            /* SplitterDistance only sticks once the control has its real size */
            split.HandleCreated += (_, _) => BeginInvoke(() => split.SplitterDistance = 280);
            split.Panel1.Controls.Add(masters);
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
            top.Controls.AddRange(new Control[] { btnReload, readAt, search, count });
            split.Panel2.Controls.Add(table);
            split.Panel2.Controls.Add(warning);
            split.Panel2.Controls.Add(info);
            split.Panel2.Controls.Add(top);
            Controls.Add(split);

            masters.SelectedIndexChanged += (_, _) => { sortColumn = -1; search.Text = ""; ShowTable(); };
            /* Each master table has its own column widths (they share headers such as 名前) */
            UiLayout.SetSubKey(table, () => (masters.SelectedItem as Item)?.Master.Key ?? "");
            search.TextChanged += (_, _) => ShowTable();
            btnReload.Click += async (_, _) => await LoadFromCore();
            table.ColumnClick += (_, e) =>
            {
                sortDescending = sortColumn == e.Column && !sortDescending;
                sortColumn = e.Column;
                ShowTable();
            };
            readAt.Text = "Reflux API Server のマスターは未取得";
        }

        public void SetDatabase(ScoreDatabase database) => db = database;

        /// <summary>Read the core's masters (when the tab is opened and by the button) and refresh the list</summary>
        public async Task LoadFromCore()
        {
            var client = getClient();
            if (client != null)
            {
                try
                {
                    var res = await client.GetMastersAsync();
                    coreMasters = res.Masters ?? new();
                    readAt.Text = $"ゲーム {res.GameVersion ?? "-"} から {res.ReadAt.ToLocalTime():yyyy/MM/dd HH:mm:ss} に取得";
                }
                catch (Exception e)
                {
                    readAt.Text = $"Reflux API Server から取得できません: {e.Message}（Reflux API Server が古い版だと、この機能はありません）";
                }
            }
            else
            {
                readAt.Text = "Reflux に接続していません（取得済みデータの表だけ表示）";
            }
            RefreshList();
        }

        void RefreshList()
        {
            var keep = (masters.SelectedItem as Item)?.Master.Key;
            var all = new List<MasterDto>();
            if (db != null) { all.AddRange(db.GetLocalMasters()); all.AddRange(Plugins.PluginHost.Masters(db)); }
            all.AddRange(coreMasters);
            masters.BeginUpdate();
            masters.Items.Clear();
            foreach (var m in all) { masters.Items.Add(new Item(m)); }
            masters.EndUpdate();
            var select = masters.Items.Cast<Item>().FirstOrDefault(i => i.Master.Key == keep) ?? masters.Items.Cast<Item>().FirstOrDefault();
            if (select != null) { masters.SelectedItem = select; }
        }

        /// <summary>Every master table, one sheet each, for Excel. Reads the core's masters first when they aren't loaded yet</summary>
        public async Task<List<ExcelSheet>> ExportSheets()
        {
            if (coreMasters.Count == 0) { await LoadFromCore(); }
            var all = new List<MasterDto>();
            if (db != null) { all.AddRange(db.GetLocalMasters()); all.AddRange(Plugins.PluginHost.Masters(db)); }
            all.AddRange(coreMasters);
            return all.Select(m => new ExcelSheet(m.Name, m.Columns.Select(c => c.Header), m.Columns.Select(c => c.Numeric),
                (m.LocalRows ?? m.Rows.Select(r => m.Columns.Select(c => (object)(r.TryGetValue(c.Key, out var v) ? CellText(v) : "")).ToArray()).ToList())
                    .Select(r => r.Select(v => v?.ToString() ?? "").ToArray()))
            {
                Caption = string.Join("　", new[] { m.Note, m.Warning != null ? "警告: " + m.Warning : null }.Where(t => !string.IsNullOrEmpty(t))),
            }).ToList();
        }

        static string CellText(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => "",
            JsonValueKind.String => e.GetString(),
            _ => e.ToString(),
        };

        void ShowTable()
        {
            if (!(masters.SelectedItem is Item item)) { return; }
            var m = item.Master;
            info.Text = string.Join("\n", new[]
            {
                m.Source switch
                {
                    "exe" => $"ゲームの exe の中の表から読んだ値（{m.Address}）。名前は画像名から Reflux が付けたもの",
                    "client" => "Reflux API Server から取得して手元の DB にためたデータ",
                    _ => "Reflux 側の定義（ゲームの中に表が無いか、まだ見つけていないもの）",
                },
                m.Note,
            }.Where(s => !string.IsNullOrEmpty(s)));
            warning.Text = m.Warning ?? "";
            warning.Visible = m.Warning != null;

            var rows = m.LocalRows ?? m.Rows.Select(r => m.Columns.Select(c => (object)(r.TryGetValue(c.Key, out var v) ? CellText(v) : "")).ToArray()).ToList();
            var filter = search.Text.Trim();
            if (filter.Length > 0)
            {
                rows = rows.Where(r => r.Any(v => v?.ToString()?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true)).ToList();
            }
            if (sortColumn >= 0 && sortColumn < m.Columns.Count)
            {
                int ci = sortColumn;
                bool numeric = m.Columns[ci].Numeric;
                Comparison<object[]> cmp = numeric
                    ? (a, b) => (double.TryParse(a[ci]?.ToString(), out var x) ? x : double.MinValue).CompareTo(double.TryParse(b[ci]?.ToString(), out var y) ? y : double.MinValue)
                    : (a, b) => string.Compare(a[ci]?.ToString(), b[ci]?.ToString(), StringComparison.CurrentCultureIgnoreCase);
                rows = rows.ToList();
                rows.Sort((a, b) => sortDescending ? cmp(b, a) : cmp(a, b));
            }

            table.BeginUpdate();
            table.Items.Clear();
            table.Columns.Clear();
            foreach (var c in m.Columns)
            {
                int width = c.Numeric ? 70 : c.Key is "title" or "title2" or "artist" ? 260 : 140;
                table.Columns.Add(c.Header, UiLayout.Width(table, c.Header, width), c.Numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left);
            }
            table.Items.AddRange(rows.Select(r =>
            {
                var it = new ListViewItem(r[0]?.ToString() ?? "");
                for (int i = 1; i < r.Length; i++) { it.SubItems.Add(r[i]?.ToString() ?? ""); }
                return it;
            }).ToArray());
            /* Fit the columns to their contents (and headers) for the small tables, keep it fast for songs / charts */
            if (rows.Count <= 300)
            {
                foreach (ColumnHeader h in table.Columns) { h.Width = -2; }
                /* -2 stretches the last column to the right edge: a right aligned (numeric) one then shows its header and values far
                   right, out of sight. Fit it to its contents and header instead */
                if (table.Columns.Count > 1 && table.Columns[^1] is { TextAlign: HorizontalAlignment.Right } last)
                {
                    last.Width = -1;
                    last.Width = Math.Max(last.Width, TextRenderer.MeasureText(last.Text, table.Font).Width + 16);
                }
            }
            table.EndUpdate();
            count.Text = $"{rows.Count} 件";
        }
    }
}
