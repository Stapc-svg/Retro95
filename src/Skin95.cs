// Retro95 - the later looks a Desktop Theme can switch on: the 2001 (XP style) and 2009 (7 style) title bars,
// caption buttons, taskbar and Start button. All drawn by Retro95's own code; the 1995 look is the default.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Retro95
{
    internal static class Skin
    {
        /// <summary>"95" (the default), "xp" or "7". Set by a Desktop Theme; read by Look.LoadScheme.</summary>
        public static string Id = "95";
        public static bool XP { get { return Id == "xp"; } }
        public static bool Seven { get { return Id == "7"; } }
        public static bool Modern { get { return Id == "xp" || Id == "7"; } }

        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }
        static Color A(int a, int r, int g, int b) { return Color.FromArgb(a, r, g, b); }

        /// <summary>A vertical gradient with several stops (positions 0..1).</summary>
        public static void Fill(Graphics g, Rectangle r, float[] at, Color[] colors)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            var rr = new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2);     // GDI+ gradients wrap at the very edge
            using (var b = new LinearGradientBrush(rr, colors[0], colors[colors.Length - 1], 90f))
            {
                b.InterpolationColors = new ColorBlend { Positions = at, Colors = colors };
                g.FillRectangle(b, r);
            }
        }
        static void FillPath(Graphics g, GraphicsPath p, Rectangle r, float[] at, Color[] colors)
        {
            var rr = new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2);
            using (var b = new LinearGradientBrush(rr, colors[0], colors[colors.Length - 1], 90f))
            {
                b.InterpolationColors = new ColorBlend { Positions = at, Colors = colors };
                g.FillPath(b, p);
            }
        }

        /// <summary>A rectangle with rounded corners (which: 1 top-left, 2 top-right, 4 bottom-right, 8 bottom-left).</summary>
        public static GraphicsPath Round(Rectangle r, int rad, int which)
        {
            var p = new GraphicsPath();
            int d = Math.Max(1, rad * 2);
            if ((which & 1) != 0) p.AddArc(r.X, r.Y, d, d, 180, 90); else p.AddLine(r.X, r.Y, r.X, r.Y);
            if ((which & 2) != 0) p.AddArc(r.Right - d, r.Y, d, d, 270, 90); else p.AddLine(r.Right, r.Y, r.Right, r.Y);
            if ((which & 4) != 0) p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); else p.AddLine(r.Right, r.Bottom, r.Right, r.Bottom);
            if ((which & 8) != 0) p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); else p.AddLine(r.X, r.Bottom, r.X, r.Bottom);
            p.CloseFigure();
            return p;
        }

        // ================= title bars =================

        public static void Title(Graphics g, Rectangle t, bool on)
        {
            if (XP)
            {
                if (on) Fill(g, t, new[] { 0f, 0.1f, 0.45f, 0.85f, 1f }, new[] { C(90, 160, 255), C(10, 100, 240), C(0, 84, 227), C(0, 72, 210), C(0, 60, 180) });
                else Fill(g, t, new[] { 0f, 0.12f, 1f }, new[] { C(180, 200, 245), C(150, 175, 235), C(122, 150, 223) });
            }
            else
            {
                if (on) Fill(g, t, new[] { 0f, 0.48f, 0.52f, 1f }, new[] { C(222, 236, 250), C(198, 220, 244), C(184, 208, 236), C(204, 224, 246) });
                else Fill(g, t, new[] { 0f, 0.5f, 1f }, new[] { C(240, 244, 249), C(228, 234, 242), C(222, 229, 238) });
            }
        }

        public static Color TitleText(bool on)
        {
            if (XP) return on ? Color.White : C(216, 228, 248);
            return on ? Color.Black : C(110, 110, 110);
        }

        /// <summary>A caption button: rounded, glossy; close is red. Glyphs are drawn by the caller.</summary>
        public static void CaptionButton(Graphics g, Rectangle r, int which, bool pressed, bool enabled, int s)
        {
            var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            using (var p = Round(box, 2 * s, 15))
            {
                bool close = which == 2;
                Color[] c;
                if (XP)
                    c = close ? (pressed ? new[] { C(170, 50, 20), C(200, 70, 40), C(220, 110, 80) } : new[] { C(240, 140, 110), C(225, 85, 50), C(200, 60, 30) })
                              : (pressed ? new[] { C(20, 60, 170), C(40, 90, 210), C(80, 130, 240) } : new[] { C(120, 170, 255), C(50, 120, 245), C(30, 90, 220) });
                else
                    c = close ? (pressed ? new[] { C(150, 30, 20), C(180, 50, 35), C(210, 90, 70) } : new[] { C(235, 150, 140), C(210, 75, 60), C(190, 45, 30) })
                              : (pressed ? new[] { C(170, 190, 215), C(190, 208, 230), C(210, 222, 240) } : new[] { C(250, 252, 255), C(225, 234, 246), C(205, 218, 236) });
                FillPath(g, p, box, new[] { 0f, 0.5f, 1f }, c);
                using (var pen = new Pen(XP ? Color.White : (close ? C(120, 30, 20) : C(110, 130, 160)), s)) g.DrawPath(pen, p);
                if (!enabled) using (var veil = new SolidBrush(A(110, 255, 255, 255))) g.FillPath(veil, p);
            }
            g.SmoothingMode = sm;
        }
        /// <summary>The glyph color on a caption button.</summary>
        public static Color Glyph(int which) { return XP || which == 2 ? Color.White : C(40, 50, 70); }

        // ================= the taskbar =================

        public static Color BarText { get { return Modern ? Color.White : Color.Black; } }

        public static void Bar(Graphics g, Rectangle r, int s)
        {
            if (XP)
            {
                Fill(g, r, new[] { 0f, 0.06f, 0.15f, 0.9f, 1f }, new[] { C(90, 150, 245), C(60, 125, 235), C(36, 94, 220), C(36, 90, 214), C(25, 70, 185) });
                using (var b = new SolidBrush(C(120, 170, 250))) g.FillRectangle(b, r.X, r.Y, r.Width, s);
            }
            else
            {
                Fill(g, r, new[] { 0f, 0.08f, 0.5f, 1f }, new[] { C(110, 130, 160), C(66, 84, 112), C(40, 54, 80), C(18, 26, 44) });
                using (var b = new SolidBrush(C(150, 170, 200))) g.FillRectangle(b, r.X, r.Y, r.Width, s);
            }
        }

        public static void Tray(Graphics g, Rectangle r, int s)
        {
            if (XP)
            {
                Fill(g, r, new[] { 0f, 0.1f, 0.9f, 1f }, new[] { C(60, 170, 250), C(20, 145, 240), C(15, 125, 225), C(10, 100, 200) });
                using (var b = new SolidBrush(C(10, 70, 170))) g.FillRectangle(b, r.X, r.Y, s, r.Height);
                using (var b = new SolidBrush(C(80, 180, 250))) g.FillRectangle(b, r.X + s, r.Y, s, r.Height);
            }
            else
                using (var b = new SolidBrush(A(40, 255, 255, 255))) g.FillRectangle(b, r.X, r.Y + s, s, r.Height - 2 * s);
        }

        /// <summary>A window's button on the taskbar; on = its window is in front.</summary>
        public static void TaskButton(Graphics g, Rectangle r, bool on, int s)
        {
            var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            using (var p = Round(box, 3 * s, 15))
            {
                if (XP)
                {
                    FillPath(g, p, box, new[] { 0f, 0.15f, 1f }, on ? new[] { C(25, 65, 165), C(30, 75, 180), C(40, 90, 200) } : new[] { C(110, 165, 255), C(60, 130, 245), C(50, 112, 230) });
                    using (var pen = new Pen(on ? C(20, 50, 130) : C(30, 80, 190), s)) g.DrawPath(pen, p);
                }
                else
                {
                    FillPath(g, p, box, new[] { 0f, 0.5f, 1f }, on ? new[] { A(120, 255, 255, 255), A(70, 200, 220, 255), A(50, 160, 190, 240) } : new[] { A(60, 255, 255, 255), A(25, 255, 255, 255), A(15, 255, 255, 255) });
                    using (var pen = new Pen(A(on ? 200 : 120, 200, 220, 245), s)) g.DrawPath(pen, p);
                }
            }
            g.SmoothingMode = sm;
        }

        /// <summary>The Start button: XP's green one with "start", or 7's round orb with the logo in it.</summary>
        public static void StartButton(Graphics g, Rectangle r, bool down, Image logo, int s, int fontPx = 15)
        {
            var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            var im = g.InterpolationMode; var po = g.PixelOffsetMode;
            if (XP)
            {
                using (var p = Round(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), r.Height / 2, 2 | 4))
                {
                    FillPath(g, p, r, new[] { 0f, 0.12f, 0.5f, 0.88f, 1f }, down
                        ? new[] { C(40, 110, 40), C(45, 125, 45), C(50, 135, 50), C(60, 150, 60), C(70, 160, 70) }
                        : new[] { C(120, 200, 110), C(70, 170, 60), C(55, 150, 50), C(45, 130, 40), C(35, 105, 30) });
                    using (var pen = new Pen(C(30, 90, 30), s)) g.DrawPath(pen, p);
                }
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                int o = down ? s : 0;
                g.DrawImage(logo, new Rectangle(r.X + Math.Min(6 * s, r.Height / 3) + o, r.Y + (r.Height - logo.Height) / 2 + o, logo.Width, logo.Height));
                using (var f = Look.MakeFont("Trebuchet MS", fontPx, FontStyle.Bold | FontStyle.Italic))
                {
                    var tr = new Rectangle(r.X + Math.Min(6 * s, r.Height / 3) + logo.Width + 3 * s + o, r.Y + o, r.Width, r.Height);
                    Look.Text(g, "start", f, C(20, 60, 20), new Rectangle(tr.X + s, tr.Y + s, tr.Width, tr.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine);
                    Look.Text(g, "start", f, Color.White, tr, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine);
                }
            }
            else
            {
                int d = Math.Min(r.Width, r.Height) - 2 * s;
                var orb = new Rectangle(r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
                using (var p = new GraphicsPath())
                {
                    p.AddEllipse(orb);
                    FillPath(g, p, orb, new[] { 0f, 0.5f, 1f }, down
                        ? new[] { C(40, 100, 170), C(20, 60, 130), C(30, 110, 190) }
                        : new[] { C(120, 180, 240), C(30, 100, 190), C(60, 170, 240) });
                    using (var pen = new Pen(C(10, 35, 80), s)) g.DrawPath(pen, p);
                }
                // the shine on its top half
                using (var shine = new SolidBrush(A(down ? 50 : 90, 255, 255, 255)))
                    g.FillEllipse(shine, orb.X + d / 6, orb.Y + s, d * 2 / 3, d / 2 - s);
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(logo, new Rectangle(orb.X + (d - logo.Width) / 2, orb.Y + (d - logo.Height) / 2, logo.Width, logo.Height));
            }
            g.SmoothingMode = sm; g.InterpolationMode = im; g.PixelOffsetMode = po;
        }

        /// <summary>The Start button's size for this look (bar: the height of one row).</summary>
        public static Rectangle StartRect(Rectangle classic, int rowHeight, int s)
        {
            if (XP) return new Rectangle(0, 0, 76 * s, rowHeight);
            if (Seven) return new Rectangle(2 * s, 0, rowHeight + 10 * s, rowHeight);
            return classic;
        }

        /// <summary>Draws one of the tray's black pictures (speaker, signal, battery) in white, for a dark taskbar.</summary>
        public static void Light(Graphics g, Rectangle r, Action<Graphics, Rectangle> draw)
        {
            if (!Modern) { draw(g, r); return; }
            using (var b = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height), PixelFormat.Format32bppArgb))
            {
                using (var bg = Graphics.FromImage(b)) draw(bg, new Rectangle(0, 0, r.Width, r.Height));
                for (int y = 0; y < b.Height; y++)
                    for (int x = 0; x < b.Width; x++)
                    {
                        var c = b.GetPixel(x, y);
                        if (c.A > 0 && c.R < 60 && c.G < 60 && c.B < 60) b.SetPixel(x, y, Color.FromArgb(c.A, 255, 255, 255));
                        else if (c.A > 0 && c.R > 200 && c.G > 200 && c.B > 200) b.SetPixel(x, y, Color.FromArgb(c.A, 140, 160, 190));
                    }
                g.DrawImageUnscaled(b, r.X, r.Y);
            }
        }
    }
}
