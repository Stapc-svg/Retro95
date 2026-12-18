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

        /// <summary>The 1995 mouse: a grey body, two buttons, the main one shown dark.</summary>
        public static void Mouse(Graphics g, Rectangle r, bool leftHanded)
        {
            int s = Look.S;
            using (var path = new GraphicsPath())
            {
                path.AddArc(r.X, r.Y, r.Width - s, r.Width - s, 180, 180);
                path.AddLine(r.Right - s, r.Y + r.Width / 2, r.Right - s, r.Bottom - r.Width / 3);
                path.AddArc(r.X, r.Bottom - r.Width * 2 / 3 - s, r.Width - s, r.Width * 2 / 3, 0, 180);
                path.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb(224, 224, 224))) g.FillPath(b, path);
                using (var p = new Pen(Color.Black, s)) g.DrawPath(p, path);
            }
            int bh = r.Height * 2 / 5, mid = r.X + r.Width / 2;
            var lb = new Rectangle(r.X + 3 * s, r.Y + r.Width / 6, mid - r.X - 4 * s, bh - r.Width / 6);
            var rb = new Rectangle(mid + s, r.Y + r.Width / 6, mid - r.X - 4 * s, bh - r.Width / 6);
            using (var dark = new SolidBrush(Color.FromArgb(0, 0, 128)))
            using (var light = new SolidBrush(Color.White))
            {
                g.FillRectangle(leftHanded ? light : dark, lb);
                g.FillRectangle(leftHanded ? dark : light, rb);
            }
            using (var p = new Pen(Color.Black, s))
            {
                g.DrawRectangle(p, lb); g.DrawRectangle(p, rb);
                g.DrawLine(p, r.X + s, r.Y + bh, r.Right - 2 * s, r.Y + bh);
                g.DrawLine(p, mid, r.Y - 6 * s, mid, r.Y + s);   // the cord
            }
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
