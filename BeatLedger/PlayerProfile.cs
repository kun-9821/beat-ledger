using System.ComponentModel;

namespace BeatLedger
{
    /// <summary>The player's prefecture and dan grades as last read by the core (client.json's Profiles, by INFINITAS ID)</summary>
    public class PlayerProfile
    {
        /// <summary>pref_id (1-47 = JIS code), null when unknown</summary>
        public int? PrefId { get; set; }
        /// <summary>grade_id (0 = 七級 .. 18 = 皆伝, -1 = none), null when unknown</summary>
        public int? GradeSp { get; set; }
        public int? GradeDp { get; set; }
        public int? Grade(bool dp) => dp ? GradeDp : GradeSp;
    }

    /// <summary>Dan grades and prefectures: names (as the game's tables, GET /api/masters) and the colors of the dan chips</summary>
    public static class Dan
    {
        /// <summary>grade_id 0..18</summary>
        public static readonly string[] Names =
        {
            "七級", "六級", "五級", "四級", "三級", "二級", "一級", "初段", "二段", "三段", "四段", "五段", "六段", "七段", "八段", "九段", "十段", "中伝", "皆伝",
        };

        /// <summary>The dan's name, "なし" for -1, null when unknown</summary>
        public static string Name(int? grade) => grade switch
        {
            null => null,
            -1 => "なし",
            int g when g >= 0 && g < Names.Length => Names[g],
            int g => $"段位 {g}",
        };

        /// <summary>"SP皆伝", null when unknown or none</summary>
        public static string Label(string side, int? grade) => grade is int g && g >= 0 ? side + Name(g) : null;

        /// <summary>The chip's colors: 皆伝 gold, 中伝 silver, 初段〜十段 blue, 級 green, none grey</summary>
        public static (Color back, Color fore) Colors(int? grade) => grade switch
        {
            18 => (Color.FromArgb(234, 196, 72), Color.FromArgb(70, 48, 0)),
            17 => (Color.FromArgb(196, 202, 210), Color.FromArgb(40, 44, 52)),
            int g when g >= 7 && g <= 16 => (Color.FromArgb(52, 104, 196), Color.White),
            int g when g >= 0 && g <= 6 => (Color.FromArgb(62, 148, 86), Color.White),
            _ => (Color.FromArgb(232, 232, 232), Color.FromArgb(128, 128, 128)),
        };

        /// <summary>pref_id 0..53 (0 = not set, 48- = outside Japan)</summary>
        public static readonly string[] Prefs =
        {
            "未設定", "北海道", "青森県", "岩手県", "宮城県", "秋田県", "山形県", "福島県", "茨城県", "栃木県", "群馬県", "埼玉県", "千葉県", "東京都", "神奈川県",
            "新潟県", "富山県", "石川県", "福井県", "山梨県", "長野県", "岐阜県", "静岡県", "愛知県", "三重県", "滋賀県", "京都府", "大阪府", "兵庫県", "奈良県",
            "和歌山県", "鳥取県", "島根県", "岡山県", "広島県", "山口県", "徳島県", "香川県", "愛媛県", "高知県", "福岡県", "佐賀県", "長崎県", "熊本県", "大分県",
            "宮崎県", "鹿児島県", "沖縄県", "香港", "韓国", "台湾", "アメリカ", "ヨーロッパ", "海外",
        };

        /// <summary>The prefecture's name, null when unknown or not set</summary>
        public static string Pref(int? prefId) => prefId is int p && p > 0 && p < Prefs.Length ? Prefs[p] : null;

        /// <summary>Paints a dan chip with its text centered; returns its width</summary>
        public static int DrawChip(Graphics g, Font font, string text, int? grade, int x, int y, int height, int pad)
        {
            var size = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding);
            var r = new Rectangle(x, y, size.Width + pad * 2, height);
            var (back, fore) = Colors(grade);
            using (var b = new SolidBrush(back)) { g.FillRectangle(b, r); }
            TextRenderer.DrawText(g, text, font, r, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return r.Width;
        }
    }

    /// <summary>
    /// The player's badge at the right of the status row: DJ NAME, the SP / DP dan chips and the prefecture (small, grey).
    /// Hovering shows the INFINITAS ID, a click copies it
    /// </summary>
    sealed class PlayerBadge : Control
    {
        readonly ToolTip tip = new() { InitialDelay = 300 };
        string djName, infinitasId;
        PlayerProfile profile;

        public PlayerBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Margin = new Padding(12, 3, 3, 3);
            Visible = false;
        }

        Font Bold => new(Font, FontStyle.Bold);
        int Px(float v) => (int)Math.Round(v * DeviceDpi / 96f);

        /// <summary>Shows the player (hidden without a DJ NAME)</summary>
        public void Set(string name, string id, PlayerProfile p)
        {
            if (name == djName && id == infinitasId && Same(p, profile)) { return; }
            djName = name; infinitasId = id; profile = p;
            Visible = !string.IsNullOrEmpty(name);
            Size = Measure();
            var lines = new List<string> { $"DJ {name}" };
            if (id != null) { lines.Add($"INFINITAS ID: {Names.FormatInfinitasId(id)}（クリックでコピー）"); }
            lines.Add($"SP 段位: {Dan.Name(p?.GradeSp) ?? "不明"}　DP 段位: {Dan.Name(p?.GradeDp) ?? "不明"}");
            if (Dan.Pref(p?.PrefId) is string pref) { lines.Add($"所属: {pref}"); }
            tip.SetToolTip(this, string.Join("\n", lines));
            Invalidate();
        }

        static bool Same(PlayerProfile a, PlayerProfile b) =>
            a?.PrefId == b?.PrefId && a?.GradeSp == b?.GradeSp && a?.GradeDp == b?.GradeDp;

        IEnumerable<(string text, int? grade)> Chips()
        {
            if (profile?.GradeSp is int sp && sp >= 0) { yield return (Dan.Label("SP", sp), sp); }
            if (profile?.GradeDp is int dp && dp >= 0) { yield return (Dan.Label("DP", dp), dp); }
        }

        Size Measure()
        {
            if (string.IsNullOrEmpty(djName)) { return Size.Empty; }
            using var bold = Bold;
            int w = TextRenderer.MeasureText(djName, bold).Width;
            foreach (var (text, _) in Chips()) { w += Px(6) + TextRenderer.MeasureText(text, bold, Size.Empty, TextFormatFlags.NoPadding).Width + Px(12); }
            if (Dan.Pref(profile?.PrefId) is string pref) { w += Px(6) + TextRenderer.MeasureText(pref, Font).Width; }
            return new Size(w + Px(2), Math.Max(Px(22), Font.Height + Px(8)));
        }

        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Size = Measure(); }
        /* The DPI is known only once the handle exists (before, the chips are measured at 100%, and the prefecture was cut at 150%) */
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Size = Measure(); }
        protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Size = Measure(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (string.IsNullOrEmpty(djName)) { return; }
            var g = e.Graphics;
            using var bold = Bold;
            int x = 0;
            var all = new Rectangle(0, 0, Width, Height);
            var w = TextRenderer.MeasureText(djName, bold).Width;
            TextRenderer.DrawText(g, djName, bold, new Rectangle(x, 0, w, Height), ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            x += w;
            int chipH = Height - Px(6);
            foreach (var (text, grade) in Chips())
            {
                x += Px(6);
                x += Dan.DrawChip(g, bold, text, grade, x, (Height - chipH) / 2, chipH, Px(6));
            }
            if (Dan.Pref(profile?.PrefId) is string pref)
            {
                x += Px(6);
                TextRenderer.DrawText(g, pref, Font, new Rectangle(x, 0, Width - x, Height), SystemColors.GrayText, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (infinitasId == null) { return; }
            try { Clipboard.SetText(Names.FormatInfinitasId(infinitasId)); } catch (System.Runtime.InteropServices.ExternalException) { return; }
            tip.Show($"INFINITAS ID {Names.FormatInfinitasId(infinitasId)} をコピーしました", this, 0, Height, 1500);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { tip.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
