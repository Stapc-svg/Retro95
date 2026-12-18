// Retro95 - the 1995 look: grey 3D bevels, navy title bars, the system font, menus drawn the old way, and settings.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Retro95
{
    internal static class Look
    {
        /// <summary>Whole-number scale for the screen's DPI (1 at 100-125 %, 2 at 150-249 %...), so pixel art stays sharp.</summary>
        public static int S = 1;
        public static int P(int v) { return v * S; }

        // a Desktop Theme or color scheme (Display Properties) can change these: see LoadScheme
        public static Color Face = Color.FromArgb(192, 192, 192);
        public static Color Light = Color.FromArgb(223, 223, 223);
        public static readonly Color White = Color.White;
        public static Color Shadow = Color.FromArgb(128, 128, 128);
        public static readonly Color Dark = Color.Black;
        public static Color Navy = Color.FromArgb(0, 0, 128);              // active title bar (and selections)
        public static Color NavyLight = Color.FromArgb(16, 132, 208);      // its gradient end
        public static Color TitleOff = Color.FromArgb(128, 128, 128);      // inactive title bar
        public static Color TitleOffLight = Color.FromArgb(192, 192, 192);
        public static Color TitleOffText = Color.FromArgb(192, 192, 192);
        public static readonly Color Teal = Color.FromArgb(0, 128, 128);
        public static readonly Color InfoBack = Color.FromArgb(255, 255, 225);

        static Font ui, bold, mono;
        public static Font UI { get { if (ui == null) ui = MakeFont("Microsoft Sans Serif", 11, FontStyle.Regular); return ui; } }
        public static Font Bold { get { if (bold == null) bold = MakeFont("Microsoft Sans Serif", 11, FontStyle.Bold); return bold; } }
        public static Font Mono { get { if (mono == null) mono = MakeFont("Lucida Console", 12, FontStyle.Regular); return mono; } }
        public static Font MakeFont(string name, int px, FontStyle style)
        {
            try { return new Font(name, px * S, style, GraphicsUnit.Pixel); }
            catch { return new Font(FontFamily.GenericSansSerif, px * S, style, GraphicsUnit.Pixel); }
        }

        public static void Init()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                    S = Math.Max(1, (int)Math.Round(g.DpiX / 96f + 0.01f, MidpointRounding.AwayFromZero));
            }
            catch { S = 1; }
            string forced = Environment.GetEnvironmentVariable("RETRO95_SCALE");
            int f; if (forced != null && int.TryParse(forced, out f) && f >= 1 && f <= 4) S = f;
        }

        /// <summary>Reads the color scheme saved by Display Properties or a Desktop Theme ("Scheme" = "face,light,shadow,title,title2,off,off2,offtext").</summary>
        public static void LoadScheme()
        {
            var parts = Prefs.Get("Scheme", "").Split(',');
            Color[] c = new Color[8];
            Color[] def = { Color.FromArgb(192, 192, 192), Color.FromArgb(223, 223, 223), Color.FromArgb(128, 128, 128), Color.FromArgb(0, 0, 128),
                            Color.FromArgb(16, 132, 208), Color.FromArgb(128, 128, 128), Color.FromArgb(192, 192, 192), Color.FromArgb(192, 192, 192) };
            for (int i = 0; i < 8; i++)
            {
                c[i] = def[i];
                if (i < parts.Length && parts[i].Trim().Length > 0) try { c[i] = ColorTranslator.FromHtml(parts[i].Trim()); } catch { }
            }
            Skin.Id = Prefs.Get("Skin", "95");
            Face = c[0]; Light = c[1]; Shadow = c[2]; Navy = c[3]; NavyLight = c[4]; TitleOff = c[5]; TitleOffLight = c[6]; TitleOffText = c[7];
        }
        public static string SchemeText(Color face, Color light, Color shadow, Color title, Color title2, Color off, Color off2, Color offText)
        {
            return string.Join(",", new[] { face, light, shadow, title, title2, off, off2, offText }.Select(x => ColorTranslator.ToHtml(x)).ToArray());
        }

        /// <summary>Fills a title bar: the active or inactive color, or a gradient (Display Properties > Appearance).</summary>
        public static void FillTitle(Graphics g, Rectangle t, bool on)
        {
            if (t.Width <= 0 || t.Height <= 0) return;
            if (Skin.Modern) { Skin.Title(g, t, on); return; }
            if (Prefs.Get("Gradient", false))
                using (var b = new LinearGradientBrush(t, on ? Navy : TitleOff, on ? NavyLight : TitleOffLight, 0f)) g.FillRectangle(b, t);
            else
                using (var b = new SolidBrush(on ? Navy : TitleOff)) g.FillRectangle(b, t);
        }
        public static Color TitleText(bool on) { return Skin.Modern ? Skin.TitleText(on) : on ? Color.White : TitleOffText; }

        /// <summary>After the scheme changes: controls still painted in the old grey get the new one.</summary>
        public static void Recolor(Control c, Color oldFace)
        {
            if (c.BackColor.ToArgb() == oldFace.ToArgb()) c.BackColor = Face;
            foreach (Control k in c.Controls) Recolor(k, oldFace);
        }

        static void HLine(Graphics g, Color c, int x1, int x2, int y) { using (var b = new SolidBrush(c)) g.FillRectangle(b, x1, y, x2 - x1 + 1, S); }
        static void VLine(Graphics g, Color c, int x, int y1, int y2) { using (var b = new SolidBrush(c)) g.FillRectangle(b, x, y1, S, y2 - y1 + 1); }

        /// <summary>One bevel ring: tl on the top and left, br on the bottom and right (S pixels thick).</summary>
        public static void Ring(Graphics g, Rectangle r, Color tl, Color br) { Ring(g, r, tl, br, S); }
        public static void Ring(Graphics g, Rectangle r, Color tl, Color br, int s)
        {
            using (var b1 = new SolidBrush(tl)) { g.FillRectangle(b1, r.X, r.Y, r.Width - s, s); g.FillRectangle(b1, r.X, r.Y, s, r.Height - s); }
            using (var b2 = new SolidBrush(br)) { g.FillRectangle(b2, r.X, r.Bottom - s, r.Width, s); g.FillRectangle(b2, r.Right - s, r.Y, s, r.Height); }
        }
        /// <summary>A raised button or window edge.</summary>
        public static void Raised(Graphics g, Rectangle r)
        {
            Ring(g, r, White, Dark);
            r.Inflate(-S, -S); Ring(g, r, Light, Shadow);
        }
        public static void Raised(Graphics g, Rectangle r, int s)
        {
            Ring(g, r, White, Dark, s);
            r.Inflate(-s, -s); Ring(g, r, Light, Shadow, s);
        }
        public static void Pressed(Graphics g, Rectangle r, int s)
        {
            Ring(g, r, Dark, White, s);
            r.Inflate(-s, -s); Ring(g, r, Shadow, Light, s);
        }
        /// <summary>A raised window frame (lighter on the outside, like 1995 windows).</summary>
        public static void Frame(Graphics g, Rectangle r)
        {
            Ring(g, r, Light, Dark);
            r.Inflate(-S, -S); Ring(g, r, White, Shadow);
        }
        /// <summary>A pushed-in button.</summary>
        public static void Pressed(Graphics g, Rectangle r)
        {
            Ring(g, r, Dark, White);
            r.Inflate(-S, -S); Ring(g, r, Shadow, Light);
        }
        /// <summary>A sunken text field or list box edge.</summary>
        public static void Sunken(Graphics g, Rectangle r)
        {
            Ring(g, r, Shadow, White);
            r.Inflate(-S, -S); Ring(g, r, Dark, Light);
        }
        /// <summary>A thin sunken edge (status bar panes, the clock).</summary>
        public static void Thin(Graphics g, Rectangle r) { Ring(g, r, Shadow, White); }
        public static void ThinRaised(Graphics g, Rectangle r) { Ring(g, r, White, Shadow); }
        /// <summary>An etched groove (separators, group boxes).</summary>
        public static void EtchH(Graphics g, int x1, int x2, int y) { HLine(g, Shadow, x1, x2, y); HLine(g, White, x1, x2, y + S); }
        public static void EtchV(Graphics g, int x, int y1, int y2) { VLine(g, Shadow, x, y1, y2); VLine(g, White, x + S, y1, y2); }

        /// <summary>The dotted focus rectangle.</summary>
        public static void Focus(Graphics g, Rectangle r)
        {
            using (var p = new Pen(Color.Black) { DashStyle = DashStyle.Dot }) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
        }

        /// <summary>A 50 % grey checkerboard, the 1995 way to show "selected" or "disabled".</summary>
        public static Brush Dither(Color a, Color b) { return new HatchBrush(HatchStyle.Percent50, a, b); }

        public static void Text(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags flags)
        {
            Text95.Draw(g, s, f, c, r, flags | TextFormatFlags.NoPrefix);
        }
        /// <summary>Disabled text: white, then grey one pixel up and left.</summary>
        public static void Etched(Graphics g, string s, Font f, Rectangle r, TextFormatFlags flags)
        {
            var r2 = r; r2.Offset(S, S);
            Text95.Draw(g, s, f, White, r2, flags);
            Text95.Draw(g, s, f, Shadow, r, flags);
        }

        /// <summary>A little black triangle (menus, combo boxes, scroll arrows).</summary>
        public static void Arrow(Graphics g, Color c, int cx, int cy, int size, char dir)
        {
            using (var b = new SolidBrush(c))
                for (int i = 0; i < size; i++)
                {
                    int len = (size - i) * 2 - 1;
                    switch (dir)
                    {
                        case 'd': g.FillRectangle(b, cx - (len / 2) * S, cy + (i - size / 2) * S, len * S, S); break;
                        case 'u': g.FillRectangle(b, cx - (len / 2) * S, cy - (i - size / 2) * S, len * S, S); break;
                        case 'r': g.FillRectangle(b, cx + (i - size / 2) * S, cy - (len / 2) * S, S, len * S); break;
                        case 'l': g.FillRectangle(b, cx - (i - size / 2) * S, cy - (len / 2) * S, S, len * S); break;
                    }
                }
        }

        /// <summary>The classic check mark.</summary>
        public static void Check(Graphics g, Color c, int x, int y)
        {
            int[] top = { 2, 3, 4, 3, 2, 1, 0 };
            using (var b = new SolidBrush(c))
                for (int i = 0; i < 7; i++) g.FillRectangle(b, x + i * S, y + top[i] * S, S, 3 * S);
        }

        public static void Bullet(Graphics g, Color c, int cx, int cy)
        {
            using (var b = new SolidBrush(c)) { g.FillRectangle(b, cx - 2 * S, cy - S, 4 * S, 2 * S); g.FillRectangle(b, cx - S, cy - 2 * S, 2 * S, 4 * S); }
        }

        /// <summary>Gives a control and everything in it the 1995 font and colors.</summary>
        public static void Apply(Control c)
        {
            c.Font = UI;
            foreach (Control k in c.Controls) Apply(k);
        }

        public static ToolStripRenderer Renderer = new Renderer95();
    }

    /// <summary>Menus and toolbars drawn the 1995 way: grey, navy highlight, raised edges.</summary>
    internal class Renderer95 : ToolStripRenderer
    {
        protected override void InitializeItem(ToolStripItem item) { base.InitializeItem(item); }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(Look.Face)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is ToolStripDropDown) Look.Frame(e.Graphics, new Rectangle(Point.Empty, e.ToolStrip.Size));
            else if (e.ToolStrip is StatusStrip) { }
            else if (!(e.ToolStrip is MenuStrip)) Look.ThinRaised(e.Graphics, new Rectangle(Point.Empty, e.ToolStrip.Size));
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var r = new Rectangle(Point.Empty, e.Item.Size);
            bool top = e.Item.IsOnDropDown == false;
            if (top) r.Inflate(0, -Look.S);
            else r.Inflate(-Look.P(3) + Look.S, 0);
            if ((e.Item.Selected || e.Item.Pressed) && (e.Item.Enabled || !top))
                using (var b = new SolidBrush(Look.Navy)) e.Graphics.FillRectangle(b, r);
            else
                using (var b = new SolidBrush(Look.Face)) e.Graphics.FillRectangle(b, r);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            bool hot = (e.Item.Selected || e.Item.Pressed) && e.Item is ToolStripMenuItem;
            var flags = e.TextFormat;
            if (!e.Item.Enabled)
            {
                if (hot) Text95.Draw(e.Graphics, e.Text, e.TextFont, Look.Shadow, e.TextRectangle, flags);
                else
                {
                    var r2 = e.TextRectangle; r2.Offset(Look.S, Look.S);
                    Text95.Draw(e.Graphics, e.Text, e.TextFont, Look.White, r2, flags);
                    Text95.Draw(e.Graphics, e.Text, e.TextFont, Look.Shadow, e.TextRectangle, flags);
                }
                return;
            }
            Text95.Draw(e.Graphics, e.Text, e.TextFont, hot ? Color.White : Color.Black, e.TextRectangle, flags);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            bool hot = e.Item != null && (e.Item.Selected || e.Item.Pressed) && e.Item.Enabled;
            var r = e.ArrowRectangle;
            char d = e.Direction == ArrowDirection.Down ? 'd' : e.Direction == ArrowDirection.Up ? 'u' : e.Direction == ArrowDirection.Left ? 'l' : 'r';
            Look.Arrow(e.Graphics, hot ? Color.White : (e.Item != null && !e.Item.Enabled ? Look.Shadow : Color.Black), r.X + r.Width / 2, r.Y + r.Height / 2, 4, d);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            bool hot = e.Item.Selected && e.Item.Enabled;
            var r = e.ImageRectangle;
            var mi = e.Item as ToolStripMenuItem;
            Color c = hot ? Color.White : Color.Black;
            if (mi != null && mi.Tag is string && (string)mi.Tag == "radio") Look.Bullet(e.Graphics, c, r.X + r.Width / 2, r.Y + r.Height / 2);
            else Look.Check(e.Graphics, c, r.X + r.Width / 2 - Look.P(3), r.Y + r.Height / 2 - Look.P(4));
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            var s = e.Item.Size;
            if (e.Vertical) Look.EtchV(e.Graphics, s.Width / 2 - Look.S, Look.P(2), s.Height - Look.P(3));
            else Look.EtchH(e.Graphics, Look.P(2), s.Width - Look.P(3), s.Height / 2 - Look.S);
        }
        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var r = new Rectangle(Point.Empty, e.Item.Size);
            var bt = e.Item as ToolStripButton;
            bool on = bt != null && bt.Checked;
            using (var b = new SolidBrush(Look.Face)) e.Graphics.FillRectangle(b, r);
            if (e.Item.Pressed || on)
            {
                if (on && !e.Item.Pressed) using (var d = Look.Dither(Look.White, Look.Face)) e.Graphics.FillRectangle(d, Rectangle.Inflate(r, -Look.S, -Look.S));
                Look.Thin(e.Graphics, r);
            }
            else if (e.Item.Selected && e.Item.Enabled) Look.ThinRaised(e.Graphics, r);
        }
        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e) { OnRenderButtonBackground(e); }
        protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e) { OnRenderButtonBackground(e); }
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            if (e.Image == null) return;
            var r = e.ImageRectangle;
            if (e.Item.Pressed && !e.Item.IsOnDropDown) r.Offset(Look.S, Look.S);
            var old = e.Graphics.InterpolationMode;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            if (!e.Item.Enabled) ControlPaint.DrawImageDisabled(e.Graphics, e.Image, r.X, r.Y, Look.Face);
            else e.Graphics.DrawImage(e.Image, r);
            e.Graphics.InterpolationMode = old;
        }
        // status bars draw their own grip (StatusStrip95): the space Windows Forms gives it here is too narrow
        protected override void OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs e) { }

        /// <summary>The 1995 size grip: three diagonal ridges (white, grey, grey) in the bottom-right 12 x 12 pixels.</summary>
        public static void Grip(Graphics g, Size sz)
        {
            int k = Look.S;
            int ox = sz.Width - 13 * k, oy = sz.Height - 13 * k;
            using (var wb = new SolidBrush(Look.White)) using (var sb = new SolidBrush(Look.Shadow))
                for (int y = 0; y < 12; y++)
                    for (int x = 0; x < 12; x++)
                    {
                        int d = x + y - 11;
                        if (d < 0) continue;
                        int m = d % 4;
                        if (m == 3) continue;
                        g.FillRectangle(m == 0 ? wb : sb, ox + x * k, oy + y * k, k, k);
                    }
        }
    }

    /// <summary>Remembered choices, kept in %APPDATA%\Retro95\settings.ini.</summary>
    internal static class Prefs
    {
        static readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Retro95"); } }
        static string FilePath { get { return Path.Combine(Folder, "settings.ini"); } }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) values[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
            }
            catch { }
        }
        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var lines = new List<string>();
                foreach (var kv in values) lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllLines(FilePath, lines.ToArray());
            }
            catch { }
        }
        public static string Get(string key, string def) { string v; return values.TryGetValue(key, out v) ? v : def; }
        public static bool Get(string key, bool def) { string v; return values.TryGetValue(key, out v) && v.Length > 0 ? v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) : def; }
        public static int Get(string key, int def) { string v; int n; return values.TryGetValue(key, out v) && int.TryParse(v, out n) ? n : def; }
        public static void Set(string key, string v) { Load(); values[key] = v ?? ""; Save(); }
        public static void Set(string key, bool v) { Set(key, v ? "1" : "0"); }
        public static void Set(string key, int v) { Set(key, v.ToString()); }

        public static Color DesktopColor
        {
            get { try { return ColorTranslator.FromHtml(Get("DesktopColor", "#008080")); } catch { return Look.Teal; } }
            set { Set("DesktopColor", ColorTranslator.ToHtml(value)); }
        }
    }
}
