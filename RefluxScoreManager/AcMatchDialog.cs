namespace Reflux.ScoreManager
{
    /// <summary>
    /// How the arcade titles were matched to INFINITAS songs: arcade songs nothing matched (with a way to add an alias to music-alias.user.tsv),
    /// songs matched by an alias or by normalization, INFINITAS songs no arcade title matched, and warnings of the alias files.
    /// Rows copy as TSV (Ctrl+C); the alias tab copies as "song_id, alias, memo" lines usable in music-alias.tsv.
    /// </summary>
    public sealed class AcMatchDialog : Form
    {
        readonly ScoreDatabase db;
        readonly Func<MusicAliasResolver> resolverFactory;
        readonly ListView acOnly = NewList(("AC の曲名", 280), ("アーティスト", 200), ("バージョン", 120), ("SP/DP", 60));
        readonly ListView aliased = NewList(("曲ID", 60), ("AC の曲名", 260), ("INF の曲名", 260), ("照合", 130), ("SP/DP", 60));
        readonly ListView infOnly = NewList(("曲ID", 60), ("INF の曲名", 280), ("アーティスト", 200), ("登場作品", 140));
        readonly ListView warnings = NewList(("内容", 900));
        readonly TextBox search = new() { Width = 260 };
        readonly ListBox candidates = new() { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly Label info = new() { Dock = DockStyle.Top, Height = 40, Padding = new Padding(4, 4, 4, 0) };
        readonly TabControl tabs = new() { Dock = DockStyle.Fill };
        List<(string id, string title, string artist, string series)> infOnlySongs = new();

        /// <summary>The user's aliases were changed (the caller matches again and redraws)</summary>
        public bool Changed { get; private set; }

        record Candidate(string Id, string Title, string Artist, string Series)
        {
            public override string ToString() => $"{Id}  {Title}  / {Artist}（{Series}）";
        }

        public AcMatchDialog(ScoreDatabase db, Func<MusicAliasResolver> resolverFactory)
        {
            this.db = db;
            this.resolverFactory = resolverFactory;
            Text = "AC の曲と INF の曲の照合";
            Width = 1100;
            Height = 780;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;

            /* AC-only tab: the list, and below it the INF songs to attach the selected title to */
            var assign = new Button { Text = "選んだ AC の曲を、この INF の曲の別名として登録", AutoSize = true };
            assign.Click += (_, _) => Assign();
            candidates.DoubleClick += (_, _) => Assign();
            search.TextChanged += (_, _) => FillCandidates();
            acOnly.SelectedIndexChanged += (_, _) =>
            {
                if (acOnly.SelectedItems.Count == 1 && acOnly.SelectedItems[0].Tag is AcSongMatch m && search.Text.Length == 0) { FillCandidates(m.AcTitle); }
            };
            var searchBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false };
            searchBar.Controls.Add(new Label { Text = "INF の曲を検索（曲名・アーティストの一部。空欄なら選んだ AC の曲名に近い順）:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            searchBar.Controls.Add(search);
            searchBar.Controls.Add(assign);
            var lower = new Panel { Dock = DockStyle.Fill };
            lower.Controls.Add(candidates);
            lower.Controls.Add(searchBar);
            lower.Controls.Add(new Label
            {
                Dock = DockStyle.Top, Height = 34, ForeColor = SystemColors.GrayText,
                Text = "候補は、まだ AC の曲と結びついていない INF の曲です。登録すると music-alias.user.tsv（データの保存先）に1行足して、照合し直します。\n" +
                       "AC にしか無い曲（INF に収録されていない曲）は、ここに残っていて正常です。",
            });
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            split.Panel1.Controls.Add(acOnly);
            split.Panel2.Controls.Add(lower);
            HandleCreated += (_, _) => split.SplitterDistance = 330;
            tabs.TabPages.Add(Page("AC だけの曲（照合できなかった曲）", split));

            var removeUser = new Button { Text = "選んだ行の別名（ユーザー）を削除", AutoSize = true };
            removeUser.Click += (_, _) => RemoveUserAliases();
            var addUser = new Button { Text = "選んだ「機械的な正規化」の行を、別名（ユーザー）として登録", AutoSize = true };
            addUser.Click += (_, _) => AddNormalizedAsAliases();
            var aliasBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
            aliasBar.Controls.AddRange(new Control[] { removeUser, addUser });
            var aliasPanel = new Panel { Dock = DockStyle.Fill };
            aliasPanel.Controls.Add(aliased);
            aliasPanel.Controls.Add(aliasBar);
            aliasPanel.Controls.Add(new Label
            {
                Dock = DockStyle.Top, Height = 22, ForeColor = SystemColors.GrayText,
                Text = "曲名が INF と違うのに同じ曲とみなした曲。Ctrl+C でコピーすると、そのまま music-alias.tsv の行（曲ID・別名・メモ）として使えます。",
            });
            tabs.TabPages.Add(Page("別名・正規化で照合した曲", aliasPanel));
            tabs.TabPages.Add(Page("INF だけの曲", infOnly));
            tabs.TabPages.Add(Page("別名ファイルの警告", warnings));

            var openFolder = new Button { Text = "別名ファイルのフォルダを開く", AutoSize = true };
            openFolder.Click += (_, _) =>
            {
                var path = File.Exists(MusicAliasResolver.UserPath) ? MusicAliasResolver.UserPath : MusicAliasResolver.BundledPath;
                System.Diagnostics.Process.Start("explorer.exe", File.Exists(path) ? $"/select,\"{path}\"" : $"\"{AppPaths.DataDirectory}\"");
            };
            var close = new Button { Text = "閉じる", AutoSize = true, DialogResult = DialogResult.OK };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            bottom.Controls.AddRange(new Control[] { close, openFolder });
            CancelButton = close;

            Controls.Add(tabs);
            Controls.Add(info);
            Controls.Add(bottom);
            Fill();
        }

        static TabPage Page(string title, Control content)
        {
            var page = new TabPage(title);
            content.Dock = DockStyle.Fill;
            page.Controls.Add(content);
            return page;
        }

        static ListView NewList(params (string header, int width)[] cols)
        {
            var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, HideSelection = false };
            foreach (var (h, w) in cols) { list.Columns.Add(h, w); }
            TableCopy.Attach(list);
            return list;
        }

        static string MatchJa(string m) => m switch
        {
            MusicAliasResolver.ByAlias => "別名（同梱）",
            MusicAliasResolver.ByUserAlias => "別名（ユーザー）",
            MusicAliasResolver.ByNormalized => "機械的な正規化",
            ScoreDatabase.AcDuplicate => "重複（INF の同じ曲に別の AC の曲名）",
            _ => m,
        };

        /// <summary>Same title on both sides → one row "SP/DP"</summary>
        static IEnumerable<(AcSongMatch m, string sides)> BySong(IEnumerable<AcSongMatch> rows) =>
            rows.GroupBy(r => r.AcTitle).Select(g => (g.First(), string.Join("/", g.Select(x => x.Side).Distinct())));

        void Fill()
        {
            var resolver = resolverFactory();
            Changed |= db.ResolveAcSongs(resolver) > 0;
            var matches = db.GetAcSongMatches();
            infOnlySongs = db.GetInfOnlySongs();

            Refill(acOnly, BySong(matches.Where(m => m.SongId == null)).Select(x =>
                Item(x.m, x.m.AcTitle, x.m.Artist, x.m.Version, x.sides)));
            Refill(aliased, BySong(matches.Where(m => m.SongId != null && m.Match != MusicAliasResolver.ByTitle)).OrderBy(x => x.m.SongId).Select(x =>
                Item(x.m, x.m.SongId, x.m.AcTitle, x.m.InfTitle, MatchJa(x.m.Match), x.sides)));
            Refill(infOnly, infOnlySongs.Select(s => Item(null, s.id, s.title, s.artist, s.series)));
            Refill(warnings, resolver.Warnings.Select(w => Item(null, w)));

            var acTitles = matches.Select(m => m.AcTitle).Distinct().Count();
            info.Text = $"同梱の別名 {resolver.BundledCount} 件（{MusicAliasResolver.BundledPath}）、ユーザーの別名 {resolver.UserCount} 件（{MusicAliasResolver.UserPath}）\n" +
                        $"AC の曲 {acTitles:N0}（取り込んだどれかのバージョンの SP・DP のどちらかにある曲）: INF と照合できた {acTitles - acOnly.Items.Count:N0} 曲のうち曲名が違う {aliased.Items.Count} 曲、照合できなかった {acOnly.Items.Count} 曲。" +
                        $"INF だけの曲 {infOnly.Items.Count} 曲";
            tabs.TabPages[0].Text = $"AC だけの曲（照合できなかった曲） {acOnly.Items.Count}";
            tabs.TabPages[1].Text = $"別名・正規化で照合した曲 {aliased.Items.Count}";
            tabs.TabPages[2].Text = $"INF だけの曲 {infOnly.Items.Count}";
            tabs.TabPages[3].Text = $"別名ファイルの警告 {warnings.Items.Count}";
            FillCandidates();
        }

        static ListViewItem Item(object tag, params string[] texts)
        {
            var item = new ListViewItem(texts[0]) { Tag = tag };
            foreach (var t in texts.Skip(1)) { item.SubItems.Add(t ?? ""); }
            return item;
        }

        static void Refill(ListView list, IEnumerable<ListViewItem> items)
        {
            list.BeginUpdate();
            list.Items.Clear();
            list.Items.AddRange(items.ToArray());
            list.EndUpdate();
        }

        /// <summary>INF songs without an arcade title: by the search text, or by similarity to the selected arcade title</summary>
        void FillCandidates(string similarTo = null)
        {
            IEnumerable<(string id, string title, string artist, string series)> list = infOnlySongs;
            var q = search.Text.Trim();
            if (q.Length > 0)
            {
                list = list.Where(s => s.title.Contains(q, StringComparison.OrdinalIgnoreCase) || s.artist.Contains(q, StringComparison.OrdinalIgnoreCase));
            }
            else if (similarTo != null)
            {
                var key = Key(similarTo);
                list = list.OrderByDescending(s => Similarity(key, Key(s.title)));
            }
            candidates.BeginUpdate();
            candidates.Items.Clear();
            candidates.Items.AddRange(list.Take(200).Select(s => (object)new Candidate(s.id, s.title, s.artist, s.series)).ToArray());
            candidates.EndUpdate();
            if (candidates.Items.Count > 0) { candidates.SelectedIndex = 0; }
        }

        /// <summary>Letters and digits only, lower case, accents removed: a rough key for ordering the candidates (never matches by itself)</summary>
        static string Key(string s)
        {
            var d = (s ?? "").Normalize(System.Text.NormalizationForm.FormKD);
            return new string(d.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        }

        /// <summary>Share of character bigrams in common (Dice coefficient)</summary>
        static double Similarity(string a, string b)
        {
            if (a.Length < 2 || b.Length < 2) { return a == b ? 1 : 0; }
            var ba = Enumerable.Range(0, a.Length - 1).Select(i => a.Substring(i, 2)).ToList();
            var bb = Enumerable.Range(0, b.Length - 1).Select(i => b.Substring(i, 2)).ToList();
            int common = 0;
            var rest = bb.ToList();
            foreach (var g in ba) { if (rest.Remove(g)) { common++; } }
            return 2.0 * common / (ba.Count + bb.Count);
        }

        void Assign()
        {
            if (acOnly.SelectedItems.Count != 1 || acOnly.SelectedItems[0].Tag is not AcSongMatch m || candidates.SelectedItem is not Candidate c)
            {
                MessageBox.Show(this, "上の一覧で AC の曲を1つ、下の一覧で INF の曲を1つ選んでください。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var answer = MessageBox.Show(this, $"AC の「{m.AcTitle}」（{m.Artist}）を、\nINF の「{c.Title}」（{c.Artist}、曲ID {c.Id}）と同じ曲として登録しますか？",
                Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (answer != DialogResult.OK) { return; }
            Write(() => MusicAliasResolver.AppendUserAlias(c.Id, m.AcTitle, c.Title));
        }

        void RemoveUserAliases()
        {
            var titles = aliased.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag as AcSongMatch)
                .Where(m => m?.Match == MusicAliasResolver.ByUserAlias).Select(m => m.AcTitle).ToList();
            if (titles.Count == 0)
            {
                MessageBox.Show(this, "「別名（ユーザー）」の行を選んでください（同梱の別名は music-alias.tsv を直接直します）。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Write(() => titles.ForEach(t => MusicAliasResolver.RemoveUserAlias(t)));
        }

        void AddNormalizedAsAliases()
        {
            var rows = aliased.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag as AcSongMatch)
                .Where(m => m?.Match == MusicAliasResolver.ByNormalized).ToList();
            if (rows.Count == 0)
            {
                MessageBox.Show(this, "「機械的な正規化」の行を選んでください。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Write(() => rows.ForEach(m => MusicAliasResolver.AppendUserAlias(m.SongId, m.AcTitle, m.InfTitle)));
        }

        void Write(Action change)
        {
            try
            {
                change();
                Changed = true;
                search.Text = "";
                Fill();
            }
            catch (Exception e)
            {
                MessageBox.Show(this, e.Message, "別名ファイルに書き込めませんでした", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
