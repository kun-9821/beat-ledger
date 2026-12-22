namespace BeatLedger
{
    /// <summary>
    /// Remembers the main window's position and size (and so its display), the splitter positions of the tabs and the column widths of the tables
    /// in client.json, and restores them on the next start.
    /// Splitters and tables are keyed by their place in the window (tab page names and control types); the SP / DP / DOUBLE BATTLE sub tabs
    /// are left out of the key, so they share one layout. A column is keyed by its header; only widths that differ from the default are kept.
    /// Tables that rebuild their columns take the width from <see cref="Width"/>
    /// </summary>
    public static class UiLayout
    {
        static ClientSettings settings;
        static Form root;
        /// <summary>Default column widths given to Width, to drop a remembered width that is back to the default</summary>
        static readonly Dictionary<(string, string), int> defaults = new();
        /// <summary>Splitters restored this session: moves before that are the views' own initial positions</summary>
        static readonly HashSet<SplitContainer> ready = new();
        /// <summary>Extra key part of a table showing different contents (MastersView: the table name)</summary>
        static readonly Dictionary<Control, Func<string>> subKeys = new();

        /// <summary>Call at the end of the form's constructor; extraRoots are pages not in the window yet (shown later)</summary>
        public static void Attach(Form form, ClientSettings clientSettings, IEnumerable<Control> extraRoots)
        {
            root = form;
            settings = clientSettings;
            settings.Splitters ??= new();
            settings.ColumnWidths ??= new();
            Hook(form);
            foreach (var c in extraRoots.Where(c => !form.Contains(c))) { Hook(c); }

            if (settings.Window is { } w && Visible(w))
            {
                var bounds = new Rectangle(w.X, w.Y, w.Width, w.Height);
                form.StartPosition = FormStartPosition.Manual;
                form.Bounds = bounds;
                /* Set again once the window exists: created on a display of another DPI it is scaled */
                form.Load += (_, _) =>
                {
                    form.Bounds = bounds;
                    if (w.Maximized) { form.WindowState = FormWindowState.Maximized; }
                };
            }
            form.FormClosing += (_, _) =>
            {
                var b = form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
                settings.Window = new WindowBounds
                {
                    X = b.X, Y = b.Y, Width = b.Width, Height = b.Height, Maximized = form.WindowState == FormWindowState.Maximized,
                };
                try { settings.Save(); } catch { /* the layout is not worth an error at closing */ }
            };
        }

        /// <summary>The title bar is on a display now (displays can be removed or rearranged since)</summary>
        static bool Visible(WindowBounds w)
        {
            if (w.Width < 400 || w.Height < 300) { return false; }
            var title = new Rectangle(w.X, w.Y, w.Width, 30);
            return Screen.AllScreens.Any(s =>
            {
                var r = Rectangle.Intersect(s.WorkingArea, title);
                return r.Width >= 100 && r.Height >= 10;
            });
        }

        /// <summary>Gives a table that shows different contents (with different columns of the same name) its own widths per content</summary>
        public static void SetSubKey(Control table, Func<string> subKey) => subKeys[table] = subKey;

        /// <summary>Width of a column being added: the remembered one, or the default</summary>
        /// <summary>The key a list column's width is kept by: its Name when set (a heading whose text changes, such as 差（NAME）), else its text</summary>
        static string HeaderKey(ColumnHeader h) => string.IsNullOrEmpty(h.Name) ? h.Text : h.Name;

        public static int Width(Control table, string header, int defaultWidth)
        {
            var key = Key(table);
            if (key == null) { return defaultWidth; }
            defaults[(key, header)] = defaultWidth;
            return settings.ColumnWidths.TryGetValue(key, out var widths) && widths.TryGetValue(header, out var w) && w > 0 ? w : defaultWidth;
        }

        static void Hook(Control c)
        {
            switch (c)
            {
                case SplitContainer split:
                    split.HandleCreated += (_, _) => split.BeginInvoke(() =>
                    {
                        /* After the view's own initial position (set when its handle is created) */
                        if (Key(split) is { } key && settings.Splitters.TryGetValue(key, out var d))
                        {
                            try { split.SplitterDistance = d; } catch { /* out of the current range */ }
                        }
                        ready.Add(split);
                    });
                    split.SplitterMoved += (_, _) =>
                    {
                        if (ready.Contains(split) && Key(split) is { } key) { settings.Splitters[key] = split.SplitterDistance; }
                    };
                    break;
                case ListView list:
                    foreach (ColumnHeader h in list.Columns) { NoteDefault(list, HeaderKey(h), h.Width); }
                    list.HandleCreated += (_, _) => Restore(list, list.Columns.Cast<ColumnHeader>().Select(h => (HeaderKey(h), (Action<int>)(w => h.Width = w))));
                    list.ColumnWidthChanged += (_, e) =>
                    {
                        if (e.ColumnIndex < list.Columns.Count) { Remember(list, HeaderKey(list.Columns[e.ColumnIndex]), list.Columns[e.ColumnIndex].Width); }
                    };
                    break;
                case DataGridView grid:
                    foreach (DataGridViewColumn col in grid.Columns) { NoteDefault(grid, col.HeaderText, col.Width); }
                    grid.HandleCreated += (_, _) => Restore(grid, grid.Columns.Cast<DataGridViewColumn>().Select(col => (col.HeaderText, (Action<int>)(w => col.Width = w))));
                    grid.ColumnWidthChanged += (_, e) => Remember(grid, e.Column.HeaderText, e.Column.Width);
                    break;
            }
            foreach (Control child in c.Controls) { Hook(child); }
        }

        /// <summary>Columns added before the table was in the window (in the views' constructors) get their widths when it is shown</summary>
        static void Restore(Control table, IEnumerable<(string header, Action<int> set)> columns)
        {
            var key = Key(table);
            if (key == null || !settings.ColumnWidths.TryGetValue(key, out var widths)) { return; }
            foreach (var (header, set) in columns.ToList())
            {
                if (widths.TryGetValue(header, out var w) && w > 0) { set(w); }
            }
        }

        /// <summary>Width of a column made in a view's constructor (before the table was in the window, so not through Width)</summary>
        static void NoteDefault(Control table, string header, int width)
        {
            if (Key(table) is { } key) { defaults.TryAdd((key, header), width); }
        }

        static void Remember(Control table, string header, int width)
        {
            var key = Key(table);
            if (key == null || string.IsNullOrEmpty(header)) { return; }
            /* A table not in the window at the start (DOUBLE BATTLE): the first width seen is its own, when its handle is made */
            if (defaults.TryAdd((key, header), width)) { return; }
            if (!settings.ColumnWidths.TryGetValue(key, out var widths)) { settings.ColumnWidths[key] = widths = new(); }
            if (defaults.TryGetValue((key, header), out var d) && d == width) { widths.Remove(header); }
            else { widths[header] = width; }
            if (widths.Count == 0) { settings.ColumnWidths.Remove(key); }
        }

        static bool SideTab(string text) => text is "SP" or "DP" || DoubleBattle.Categories.Any(c => c.name == text);

        /// <summary>Place of the control in the window ("曲スコア一覧/TabControl0/ScoreListView0/SplitContainer0"), null when it isn't in the window</summary>
        static string Key(Control c)
        {
            var parts = new List<string>();
            var x = c;
            for (; x != null && x != root; x = x.Parent)
            {
                if (x is TabPage page)
                {
                    if (!SideTab(page.Text)) { parts.Add(page.Text); }
                    continue;
                }
                int index = x.Parent == null ? 0 : x.Parent.Controls.Cast<Control>().Where(o => o.GetType() == x.GetType()).ToList().IndexOf(x);
                parts.Add(x.GetType().Name + index);
            }
            if (x == null) { return null; }
            parts.Reverse();
            var key = string.Join("/", parts);
            return subKeys.TryGetValue(c, out var sub) ? $"{key}:{sub()}" : key;
        }
    }
}
