// Retro95 - the little pictures of the 1995 settings tabs: keys, the mouse, the jack-in-the-box, the plug.
// All drawn in code, in 1995 pixels.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Retro95
{
    internal static class Art
    {
        static Font tiny;
        /// <summary>A small font for the words on keys.</summary>
        public static Font Tiny { get { if (tiny == null) tiny = new Font("Arial", Look.P(8), GraphicsUnit.Pixel); return tiny; } }
        /// <summary>A keyboard key (grey cap, dark sides) with a label on it, in 1995 pixels.</summary>
        public static void Key(Graphics g, Rectangle r, string label, Font f)
        {
            int s = Look.S;
            using (var b = new SolidBrush(Color.FromArgb(128, 128, 128))) g.FillRectangle(b, r);
            var top = new Rectangle(r.X + 2 * s, r.Y + s, r.Width - 4 * s, r.Height - 4 * s);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, top);
            using (var p = new Pen(Color.White, s)) { g.DrawLine(p, top.X, top.Y, top.Right - s, top.Y); g.DrawLine(p, top.X, top.Y, top.X, top.Bottom - s); }
            using (var p = new Pen(Color.Black, s)) g.DrawRectangle(p, r.X, r.Y, r.Width - s, r.Height - s);
            if (!string.IsNullOrEmpty(label))
                TextRenderer.DrawText(g, label, f, top, Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        /// <summary>A picture box with a drawing of its own.</summary>
        public static Control Picture(int w, int h, Action<Graphics, Rectangle> draw)
        {
            var c = new ArtBox(draw) { Size = new Size(Look.P(w), Look.P(h)) };
            return c;
        }

        /// <summary>Repeat delay: one key, a pause, then the letters.</summary>
        public static Control RepeatDelay()
        {
            return Picture(40, 32, (g, r) =>
            {
                Key(g, new Rectangle(0, 0, Look.P(18), Look.P(18)), "A", Look.Bold);
                TextRenderer.DrawText(g, "A    AAA", Tiny, new Point(0, Look.P(21)), Color.Black, TextFormatFlags.NoPadding);
            });
        }
        /// <summary>Repeat rate: a key and many letters.</summary>
        public static Control RepeatRate()
        {
            return Picture(40, 32, (g, r) =>
            {
                Key(g, new Rectangle(0, 0, Look.P(18), Look.P(18)), "A", Look.Bold);
                TextRenderer.DrawText(g, "AAAAAAAA", Tiny, new Point(0, Look.P(21)), Color.Black, TextFormatFlags.NoPadding);
            });
        }

        /// <summary>A white box with a blinking text cursor, at the speed the slider shows.</summary>
        public static Control BlinkingCursor(Func<int> ms)
        {
            bool on = true;
            var c = Picture(32, 24, (g, r) =>
            {
                using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, r);
                Look.Sunken(g, r);
                if (on) using (var b = new SolidBrush(Color.Black)) g.FillRectangle(b, r.X + r.Width / 2, r.Y + Look.P(5), Look.S, r.Height - Look.P(10));
            });
            var t = new System.Windows.Forms.Timer { Interval = 500 };
            t.Tick += delegate { int v = ms(); if (v <= 0) { on = true; } else { on = !on; t.Interval = Math.Max(100, v); } c.Invalidate(); };
            c.HandleCreated += delegate { t.Start(); };
            c.Disposed += delegate { t.Dispose(); };
            return c;
        }

        /// <summary>The 1995 mouse, in 3D: a rounded grey body lit from the top left (white edge on the left,
        /// grey shading on the right), two buttons with a groove between them, the main one dark, and the cord.
        /// Drawn in 1995 pixels and blown up, so it stays sharp at any screen scale.</summary>
        public static void Mouse(Graphics g, Rectangle r, bool leftHanded)
        {
            int s = Look.S;
            int W = Math.Max(16, r.Width / s), H = Math.Max(24, r.Height / s), cord = 8;
            using (var bmp = MouseBitmap(W, H, cord, leftHanded))
            {
                var im = g.InterpolationMode; var po = g.PixelOffsetMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(bmp, new Rectangle(r.X, r.Y - cord * s, W * s, (H + cord) * s));
                g.InterpolationMode = im; g.PixelOffsetMode = po;
            }
        }

        internal static Bitmap MouseBitmap(int W, int H, int cord, bool leftHanded)
        {
            var bmp = new Bitmap(W, H + cord);
            float half = W / 2f, topR = W * 0.55f, botR = W * 0.42f;
            Func<int, float> width = y =>
            {
                float yy = y + 0.5f, w = half;
                if (yy < topR) { float d = (topR - yy) / topR; w = half * (float)Math.Sqrt(Math.Max(0, 1 - d * d)); }
                else if (yy > H - botR) { float d = (yy - (H - botR)) / botR; w = half * (float)Math.Sqrt(Math.Max(0, 1 - d * d)); }
                return w * (0.9f + 0.1f * y / H);       // a little wider at the back, like a real mouse
            };
            Func<int, int, bool> inside = (x, y) => y >= 0 && y < H && x >= 0 && x < W && Math.Abs(x + 0.5f - half) < width(y);
            int line = (int)(H * 0.42f), mid = W / 2;
            Color white = Color.White, light = Color.FromArgb(223, 223, 223), face = Color.FromArgb(192, 192, 192), shadow = Color.FromArgb(128, 128, 128),
                  black = Color.Black, navy = Color.FromArgb(0, 0, 128), blue = Color.FromArgb(0, 0, 255), deep = Color.FromArgb(0, 0, 80);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!inside(x, y)) continue;
                    Color c;
                    if (!inside(x - 1, y) || !inside(x + 1, y) || !inside(x, y - 1) || !inside(x, y + 1)) c = black;
                    else
                    {
                        // light from the top left: how far across the body, and how close to the top or bottom
                        float nx = (x + 0.5f - half) / Math.Max(1f, width(y));
                        float l = -0.85f * nx;
                        if (y < topR) l += 0.7f * (topR - y) / topR;
                        if (y > H - botR) l -= 0.8f * (y - (H - botR)) / botR;
                        bool rimLight = !inside(x - 2, y) || !inside(x, y - 2);
                        bool rimDark = !inside(x + 2, y) || !inside(x, y + 2);
                        int level = rimLight && nx < 0.3f ? 3 : rimDark && nx > -0.3f ? 0 : l > 0.5f ? 3 : l > 0.1f ? 2 : l > -0.5f ? 1 : 0;
                        bool button = y < line;
                        bool main = button && (leftHanded ? x >= mid : x < mid);
                        if (main) c = level == 3 ? blue : level >= 1 ? navy : deep;
                        else c = level == 3 ? white : level == 2 ? light : level == 1 ? face : shadow;
                        // the grooves: down between the buttons, and across under them
                        if (button && x == mid - 1) c = shadow;
                        if (button && x == mid) c = white;
                        if (y == line) c = shadow;
                        if (y == line + 1 && c != black) c = white;
                    }
                    bmp.SetPixel(x, y + cord, c);
                }
            // the cord, curling up from the front
            for (int i = 0; i <= cord; i++)
            {
                int x = mid + (int)Math.Round(1.6 * Math.Sin(i * 0.75));
                if (x >= 0 && x < W) bmp.SetPixel(x, cord - i, black);
            }
            return bmp;
        }

        /// <summary>The double-click test: a box, and a jack-in-the-box that pops out on a double-click.</summary>
        public static void JackInTheBox(Graphics g, Rectangle r, bool open)
        {
            int s = Look.S;
            int bw = r.Width * 2 / 3, bh = r.Height / 2;
            var box = new Rectangle(r.X + (r.Width - bw) / 2, r.Bottom - bh, bw, bh - s);
            using (var b = new SolidBrush(Color.FromArgb(0, 0, 160))) g.FillRectangle(b, box);
            using (var b = new SolidBrush(Color.Yellow)) for (int i = 0; i < 3; i++) g.FillRectangle(b, box.X + (i * 2 + 1) * box.Width / 7, box.Y + box.Height / 3, box.Width / 7, box.Height / 3);
            using (var p = new Pen(Color.Black, s)) g.DrawRectangle(p, box);
            if (!open)
            {
                using (var b = new SolidBrush(Color.FromArgb(160, 0, 0))) g.FillRectangle(b, box.X - 2 * s, box.Y - 4 * s, box.Width + 4 * s, 4 * s);
                using (var p = new Pen(Color.Black, s)) g.DrawRectangle(p, box.X - 2 * s, box.Y - 4 * s, box.Width + 4 * s, 4 * s);
                return;
            }
            // the lid open to the side, the spring and the clown
            using (var b = new SolidBrush(Color.FromArgb(160, 0, 0))) g.FillRectangle(b, box.Right, box.Y - box.Width / 2, 4 * s, box.Width / 2);
            using (var p = new Pen(Color.Black, s)) g.DrawRectangle(p, box.Right, box.Y - box.Width / 2, 4 * s, box.Width / 2);
            int cx = box.X + box.Width / 2, top = r.Y + s;
            using (var p = new Pen(Color.Black, s)) for (int y = box.Y - s; y > top + 12 * s; y -= 3 * s) g.DrawLine(p, cx - 3 * s, y, cx + 3 * s, y - 2 * s);
            var face = new Rectangle(cx - 7 * s, top + 2 * s, 14 * s, 12 * s);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Color.FromArgb(255, 224, 192))) g.FillEllipse(b, face);
            using (var p = new Pen(Color.Black, s)) g.DrawEllipse(p, face);
            using (var b = new SolidBrush(Color.Red)) g.FillEllipse(b, cx - 2 * s, face.Y + 5 * s, 4 * s, 4 * s);
            using (var b = new SolidBrush(Color.FromArgb(0, 160, 0))) { g.FillPolygon(b, new[] { new Point(cx - 6 * s, face.Y + s), new Point(cx + 6 * s, face.Y + s), new Point(cx, face.Y - 6 * s) }); }
            g.SmoothingMode = SmoothingMode.None;
            using (var b = new SolidBrush(Color.Black)) { g.FillRectangle(b, cx - 4 * s, face.Y + 4 * s, 2 * s, 2 * s); g.FillRectangle(b, cx + 2 * s, face.Y + 4 * s, 2 * s, 2 * s); }
        }

        /// <summary>A power plug (plugged in) or a battery.</summary>
        public static void Plug(Graphics g, Rectangle r)
        {
            int s = Look.S;
            var body = new Rectangle(r.X + r.Width / 4, r.Y + r.Height / 4, r.Width / 2, r.Height / 3);
            using (var b = new SolidBrush(Color.FromArgb(64, 64, 64))) g.FillRectangle(b, body);
            using (var b = new SolidBrush(Color.FromArgb(192, 192, 192)))
            {
                g.FillRectangle(b, body.X + body.Width / 5, r.Y + s, 3 * s, body.Y - r.Y - s);
                g.FillRectangle(b, body.Right - body.Width / 5 - 3 * s, r.Y + s, 3 * s, body.Y - r.Y - s);
            }
            using (var p = new Pen(Color.Black, 2 * s)) g.DrawLine(p, body.X + body.Width / 2, body.Bottom, body.X + body.Width / 2, r.Bottom - s);
            using (var p = new Pen(Color.Black, s)) g.DrawRectangle(p, body);
        }

        /// <summary>The keys of the accessibility tab: sticky (two keys), filter (a key and a clock), toggle (a key and a speaker).</summary>
        public static Control AccessKeys(string kind)
        {
            return Picture(40, 32, (g, r) =>
            {
                if (kind == "sticky")
                {
                    Key(g, new Rectangle(Look.P(14), 0, Look.P(24), Look.P(16)), "Ctrl", Tiny);
                    Key(g, new Rectangle(0, Look.P(14), Look.P(26), Look.P(16)), "Shift", Tiny);
                }
                else if (kind == "filter")
                {
                    Key(g, new Rectangle(0, Look.P(8), Look.P(20), Look.P(20)), "A", Look.Bold);
                    var ic = Icons.Get("clock", false); if (ic != null) g.DrawImage(ic, Look.P(18), 0, Look.P(16), Look.P(16));
                }
                else
                {
                    Key(g, new Rectangle(0, Look.P(10), Look.P(24), Look.P(18)), "Caps", Tiny);
                    var ic = Icons.Get("sound", false); if (ic != null) g.DrawImage(ic, Look.P(20), 0, Look.P(16), Look.P(16));
                }
            });
        }

        class ArtBox : Control
        {
            readonly Action<Graphics, Rectangle> draw;
            public ArtBox(Action<Graphics, Rectangle> d)
            {
                draw = d;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }
            protected override void OnPaint(PaintEventArgs e) { draw(e.Graphics, ClientRectangle); }
        }
    }

    /// <summary>A panel of controls placed by hand (for tabs laid out like the 1995 ones).</summary>
    internal class Layout95 : Panel
    {
        public Layout95(int w, int h) { Size = new Size(w, Look.P(h)); BackColor = Look.Face; Font = Look.UI; }
        public T At<T>(T c, int x, int y) where T : Control { c.Location = new Point(Look.P(x), Look.P(y)); Controls.Add(c); return c; }
        public Label Text(string text, int x, int y, int w, int h) { return At(new Label { Text = text, Font = Look.UI, Size = new Size(Look.P(w), Look.P(h)) }, x, y); }
    }
}
