// Retro95 - Desktop Themes, like the 1995 Plus! pack: one click changes the wallpaper, the window colors, the sounds
// and the mouse pointers together. All the art is Retro95's own, drawn by code (no pictures from Microsoft).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace Retro95
{
    internal class Theme
    {
        public string Name, Id, Sound, Cursor;
        public Color Desktop;
        public Color[] Colors;          // face, light, shadow, title, title2, inactive, inactive2, inactive text (null: standard)
        public Action<Graphics, int, int, Random> Paint;   // the wallpaper (null: none)
        public int Pixel = 1;                              // draw small and blow up, for chunky pixels
        public string Skin;                                // "xp" or "7": the later title bars, taskbar and Start button
    }

    internal static class Themes
    {
        public static string Folder { get { return Path.Combine(Prefs.Folder, "Themes"); } }
        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        public static readonly List<Theme> All = new List<Theme>
        {
            new Theme { Name = "Retro95 Standard", Id = "standard", Desktop = C(0, 128, 128), Sound = "classic", Cursor = "" },
            new Theme { Name = "Deep Space", Id = "space", Desktop = C(0, 0, 32), Sound = "space", Cursor = "#00FFFF", Paint = Space,
                Colors = new[] { C(184, 184, 200), C(216, 216, 232), C(112, 112, 136), C(64, 0, 128), C(144, 80, 208), C(96, 96, 120), C(168, 168, 192), C(200, 200, 216) } },
            new Theme { Name = "Under the Sea", Id = "sea", Desktop = C(0, 64, 128), Sound = "sea", Cursor = "#FFFFFF", Paint = Sea,
                Colors = new[] { C(176, 200, 200), C(212, 232, 232), C(96, 128, 128), C(0, 96, 128), C(0, 168, 192), C(104, 136, 136), C(168, 192, 192), C(208, 224, 224) } },
            new Theme { Name = "Desert Sunset", Id = "desert", Desktop = C(160, 80, 48), Sound = "desert", Cursor = "#FFFF00", Paint = Desert,
                Colors = new[] { C(204, 192, 168), C(232, 224, 204), C(140, 124, 96), C(128, 48, 0), C(216, 128, 48), C(144, 128, 104), C(200, 184, 160), C(224, 216, 200) } },
            new Theme { Name = "Pixel Forest", Id = "forest", Desktop = C(32, 96, 32), Sound = "forest", Cursor = "#00FF00", Paint = Forest, Pixel = 4,
                Colors = new[] { C(184, 200, 176), C(220, 232, 212), C(112, 132, 104), C(0, 96, 0), C(72, 168, 64), C(112, 132, 104), C(176, 192, 168), C(208, 220, 200) } },
            new Theme { Name = "Arcade", Id = "arcade", Desktop = C(0, 0, 0), Sound = "arcade", Cursor = "#FF80FF", Paint = Arcade, Pixel = 2,
                Colors = new[] { C(192, 192, 192), C(223, 223, 223), C(128, 128, 128), C(128, 0, 128), C(255, 0, 255), C(128, 128, 128), C(192, 192, 192), C(192, 192, 192) } },
            new Theme { Name = "Windows XP Style", Id = "xp", Desktop = C(58, 110, 165), Sound = "classic", Cursor = "", Paint = Hill, Skin = "xp",
                Colors = new[] { C(236, 233, 216), C(241, 239, 226), C(172, 168, 153), C(49, 106, 197), C(61, 149, 255), C(122, 150, 223), C(157, 185, 235), C(216, 228, 248) } },
            new Theme { Name = "Windows 7 Style", Id = "seven", Desktop = C(30, 80, 140), Sound = "classic", Cursor = "", Paint = Aurora, Skin = "7",
                Colors = new[] { C(240, 240, 240), C(227, 227, 227), C(160, 160, 160), C(51, 153, 255), C(120, 190, 255), C(191, 205, 219), C(220, 228, 238), C(110, 110, 110) } },
            new Theme { Name = "Rainy Day", Id = "rain", Desktop = C(88, 96, 112), Sound = "rain", Cursor = "#C0C0C0", Paint = Rain,
                Colors = new[] { C(184, 184, 192), C(216, 216, 224), C(116, 116, 128), C(56, 88, 120), C(120, 152, 184), C(120, 120, 132), C(176, 176, 188), C(208, 208, 216) } },
        };

        public static Theme Find(string idOrName)
        {
            foreach (var t in All) if (t.Id == idOrName || t.Name == idOrName) return t;
            return null;
        }
        public static Theme Current { get { return Find(Prefs.Get("Theme", "standard")) ?? All[0]; } }

        /// <summary>The theme's wallpaper at w x h (null when it has none).</summary>
        public static Bitmap Wallpaper(Theme t, int w, int h)
        {
            if (t.Paint == null) return null;
            int k = Math.Max(1, t.Pixel);
            int sw = Math.Max(16, w / k), sh = Math.Max(16, h / k);
            var small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(small))
            {
                g.SmoothingMode = k > 1 ? SmoothingMode.None : SmoothingMode.AntiAlias;
                t.Paint(g, sw, sh, new Random(95));
            }
            if (k == 1) return small;
            var big = new Bitmap(sw * k, sh * k, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(big))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(small, new Rectangle(0, 0, big.Width, big.Height));
            }
            small.Dispose();
            return big;
        }

        public class Parts { public bool Wallpaper = true, Colors = true, Sounds = true, Pointers = true; }

        /// <summary>Puts the theme's parts in place and tells the shell to show them.</summary>
        public static void Apply(Theme t, Parts parts)
        {
            Prefs.Set("Theme", t.Id);
            if (parts.Wallpaper)
            {
                Prefs.DesktopColor = t.Desktop;
                if (t.Paint == null) Prefs.Set("Wallpaper", "");
                else
                {
                    var sb = Screen.PrimaryScreen.Bounds;
                    // half the screen size: plenty for soft pictures, and the file stays small
                    int w = Math.Max(640, sb.Width / 2), h = Math.Max(400, sb.Height / 2);
                    Directory.CreateDirectory(Folder);
                    string file = Path.Combine(Folder, t.Id + ".png");
                    using (var b = Wallpaper(t, w, h)) b.Save(file, ImageFormat.Png);
                    Prefs.Set("Wallpaper", file);
                    Prefs.Set("WallpaperMode", "Stretch");
                }
            }
            if (parts.Colors) Prefs.Set("Skin", t.Skin ?? "95");
            if (parts.Colors)
                Prefs.Set("Scheme", t.Colors == null ? "" : Look.SchemeText(t.Colors[0], t.Colors[1], t.Colors[2], t.Colors[3], t.Colors[4], t.Colors[5], t.Colors[6], t.Colors[7]));
            if (parts.Sounds) Prefs.Set("SoundStyle", t.Sound);
            if (parts.Pointers)
            {
                bool on = !string.IsNullOrEmpty(t.Cursor);
                Prefs.Set("PixelCursors", on);
                if (on) Prefs.Set("CursorColor", t.Cursor);
            }
            Look.LoadScheme();
            Shell.SignalReload();
        }

        // ================= the wallpapers =================

        static void Sky(Graphics g, int w, int h, Color top, Color bottom, float upTo)
        {
            var r = new Rectangle(0, 0, w, Math.Max(1, (int)(h * upTo)));
            using (var b = new LinearGradientBrush(new Rectangle(0, -1, w, r.Height + 2), top, bottom, 90f)) g.FillRectangle(b, r);
        }
        static void Fill(Graphics g, Color c, params Point[] poly) { using (var b = new SolidBrush(c)) g.FillPolygon(b, poly); }
        static void Dot(Graphics g, Color c, float x, float y, float r) { using (var b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r); }

        static void Space(Graphics g, int w, int h, Random rnd)
        {
            Sky(g, w, h, C(0, 0, 16), C(24, 0, 64), 1f);
            // a faint purple cloud across the middle
            for (int i = 0; i < 60; i++)
                Dot(g, Color.FromArgb(10, 160, 64, 220), (float)(w * (0.1 + 0.8 * rnd.NextDouble())), (float)(h * (0.35 + 0.3 * Math.Sin(i * 0.3)) + rnd.Next(-30, 30)), 30 + rnd.Next(40));
            for (int i = 0; i < w * h / 900; i++)
            {
                int x = rnd.Next(w), y = rnd.Next(h), b = 120 + rnd.Next(136);
                using (var br = new SolidBrush(Color.FromArgb(b, b, Math.Min(255, b + 30)))) g.FillRectangle(br, x, y, rnd.Next(8) == 0 ? 2 : 1, rnd.Next(8) == 0 ? 2 : 1);
            }
            // a ringed planet
            float px = w * 0.72f, py = h * 0.38f, pr = h * 0.16f;
            using (var p = new Pen(Color.FromArgb(200, 230, 190, 120), pr * 0.07f)) g.DrawEllipse(p, px - pr * 1.8f, py - pr * 0.45f, pr * 3.6f, pr * 0.9f);
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(px - pr, py - pr, 2 * pr, 2 * pr);
                using (var b = new PathGradientBrush(path) { CenterColor = C(255, 200, 120), SurroundColors = new[] { C(160, 60, 20) }, CenterPoint = new PointF(px - pr * 0.4f, py - pr * 0.4f) })
                    g.FillPath(b, path);
            }
            var clip = g.Clip; g.SetClip(new RectangleF(0, py, w, h));   // the front half of the ring goes over the planet
            using (var p = new Pen(Color.FromArgb(220, 240, 200, 130), pr * 0.07f)) g.DrawEllipse(p, px - pr * 1.8f, py - pr * 0.45f, pr * 3.6f, pr * 0.9f);
            g.Clip = clip;
            // a small moon
            Dot(g, C(180, 180, 200), w * 0.2f, h * 0.7f, h * 0.05f);
            Dot(g, C(140, 140, 160), w * 0.2f + h * 0.012f, h * 0.7f - h * 0.01f, h * 0.012f);
        }

        static void Sea(Graphics g, int w, int h, Random rnd)
        {
            Sky(g, w, h, C(0, 150, 200), C(0, 20, 70), 1f);
            // light from above
            for (int i = 0; i < 7; i++)
            {
                int x = rnd.Next(w);
                Fill(g, Color.FromArgb(22, 255, 255, 255), new Point(x, 0), new Point(x + w / 14, 0), new Point(x + w / 5, h), new Point(x + w / 9, h));
            }
            // sand and weed
            using (var b = new SolidBrush(C(194, 170, 110))) g.FillEllipse(b, -w / 4, h * 7 / 8, w * 3 / 2, h / 2);
            for (int i = 0; i < 9; i++)
            {
                int x = rnd.Next(w), top = h * 5 / 8 + rnd.Next(h / 6);
                using (var p = new Pen(C(0, 110 + rnd.Next(60), 40), Math.Max(3, w / 160)))
                    g.DrawBezier(p, x, h, x - 20, (h + top) / 2, x + 25, (h + top) / 2, x + rnd.Next(-15, 15), top);
            }
            // fish
            for (int i = 0; i < 6; i++)
            {
                float x = (float)(w * rnd.NextDouble()), y = (float)(h * (0.2 + 0.5 * rnd.NextDouble())), s = h / 40f * (1 + (float)rnd.NextDouble());
                var col = new[] { C(255, 160, 0), C(255, 220, 0), C(255, 90, 90), C(120, 200, 255) }[rnd.Next(4)];
                using (var b = new SolidBrush(col)) { g.FillEllipse(b, x, y, s * 3, s * 1.6f); g.FillPolygon(b, new[] { new PointF(x + s * 0.3f, y + s * 0.8f), new PointF(x - s, y), new PointF(x - s, y + s * 1.6f) }); }
                Dot(g, Color.Black, x + s * 2.3f, y + s * 0.6f, Math.Max(1, s * 0.18f));
            }
            // bubbles
            for (int i = 0; i < 40; i++)
            {
                float x = (float)(w * rnd.NextDouble()), y = (float)(h * rnd.NextDouble()), r = 2 + rnd.Next(6);
                using (var p = new Pen(Color.FromArgb(150, 220, 250, 255), 1.5f)) g.DrawEllipse(p, x, y, r * 2, r * 2);
            }
        }

        static void Desert(Graphics g, int w, int h, Random rnd)
        {
            Sky(g, w, h, C(72, 32, 112), C(255, 150, 60), 0.75f);
            Dot(g, C(255, 230, 120), w * 0.6f, h * 0.58f, h * 0.13f);
            Dot(g, Color.FromArgb(60, 255, 240, 160), w * 0.6f, h * 0.58f, h * 0.2f);
            // dunes, far to near
            Color[] dunes = { C(196, 112, 64), C(160, 80, 48), C(112, 48, 32) };
            for (int d = 0; d < 3; d++)
            {
                var pts = new List<PointF> { new PointF(0, h) };
                float baseY = h * (0.62f + d * 0.1f);
                for (int x = 0; x <= w; x += Math.Max(4, w / 60))
                    pts.Add(new PointF(x, baseY + (float)(Math.Sin(x * (0.006 + d * 0.003) + d * 2) * h * 0.05 + Math.Sin(x * 0.017 + d) * h * 0.015)));
                pts.Add(new PointF(w, h));
                using (var b = new SolidBrush(dunes[d])) g.FillPolygon(b, pts.ToArray());
            }
            // a cactus
            float cx = w * 0.18f, cy = h * 0.95f, u = h / 60f;
            using (var b = new SolidBrush(C(32, 72, 24)))
            {
                g.FillRectangle(b, cx, cy - u * 22, u * 3, u * 22);
                g.FillRectangle(b, cx - u * 4, cy - u * 14, u * 4, u * 2); g.FillRectangle(b, cx - u * 4, cy - u * 19, u * 2, u * 7);
                g.FillRectangle(b, cx + u * 3, cy - u * 11, u * 4, u * 2); g.FillRectangle(b, cx + u * 5, cy - u * 16, u * 2, u * 7);
            }
        }

        static void Forest(Graphics g, int w, int h, Random rnd)
        {
            // drawn small without smoothing: every pixel becomes a big square
            Sky(g, w, h, C(80, 160, 240), C(200, 232, 255), 0.7f);
            using (var b = new SolidBrush(C(255, 240, 120))) g.FillRectangle(b, w * 4 / 5, h / 8, Math.Max(3, h / 12), Math.Max(3, h / 12));
            for (int i = 0; i < 4; i++)
            {
                int cx = rnd.Next(w), cy = rnd.Next(h / 3);
                using (var b = new SolidBrush(Color.White)) { g.FillRectangle(b, cx, cy, h / 8, h / 30); g.FillRectangle(b, cx + h / 40, cy - h / 40, h / 14, h / 30); }
            }
            Color[] hills = { C(96, 168, 96), C(56, 136, 56), C(32, 104, 40) };
            for (int d = 0; d < 3; d++)
            {
                var pts = new List<Point> { new Point(0, h) };
                for (int x = 0; x <= w; x += 2) pts.Add(new Point(x, (int)(h * (0.5 + d * 0.12) + Math.Sin(x * 0.04 + d * 3) * h * 0.04)));
                pts.Add(new Point(w, h));
                using (var b = new SolidBrush(hills[d])) g.FillPolygon(b, pts.ToArray());
                // pine trees on each hill
                for (int i = 0; i < 6 + d * 3; i++)
                {
                    int x = rnd.Next(w), y = (int)(h * (0.5 + d * 0.12) + Math.Sin(x * 0.04 + d * 3) * h * 0.04) + 2;
                    int th = h / (10 - d * 2), tw = th / 2;
                    Color dark = d == 2 ? C(8, 56, 16) : d == 1 ? C(16, 80, 24) : C(40, 112, 48);
                    using (var b = new SolidBrush(C(96, 56, 24))) g.FillRectangle(b, x - 1, y - th / 5, 2, th / 5 + 1);
                    for (int k = 0; k < 3; k++)
                        Fill(g, dark, new Point(x, y - th + k * th / 4), new Point(x - tw / 2 - k, y - th / 2 + k * th / 4), new Point(x + tw / 2 + k, y - th / 2 + k * th / 4));
                }
            }
        }

        static void Arcade(Graphics g, int w, int h, Random rnd)
        {
            Sky(g, w, h, C(16, 0, 40), C(96, 0, 96), 0.55f);
            using (var b = new SolidBrush(C(8, 0, 24))) g.FillRectangle(b, 0, h * 55 / 100, w, h);
            // the striped sun
            float sx = w / 2f, sy = h * 0.45f, sr = h * 0.2f;
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(sx - sr, sy - sr, 2 * sr, 2 * sr);
                using (var b = new LinearGradientBrush(new RectangleF(sx - sr, sy - sr, 2 * sr, 2 * sr), C(255, 230, 0), C(255, 0, 128), 90f)) g.FillPath(b, path);
            }
            using (var b = new SolidBrush(C(96, 0, 96)))
                for (int i = 0; i < 5; i++) g.FillRectangle(b, sx - sr, sy + i * sr / 5 + 1, 2 * sr, 1 + i);
            using (var b = new SolidBrush(C(8, 0, 24))) g.FillRectangle(b, 0, h * 55 / 100, w, h);
            // the neon floor grid
            int horizon = h * 55 / 100;
            using (var p = new Pen(C(255, 0, 255), 1))
            {
                for (int i = -12; i <= 12; i++) g.DrawLine(p, w / 2 + i * w / 40, horizon, w / 2 + i * w / 4, h);
                for (int i = 0; i < 10; i++) { int y = horizon + (int)((h - horizon) * Math.Pow(i / 10.0, 1.8)); g.DrawLine(p, 0, y, w, y); }
            }
            for (int i = 0; i < 70; i++)
            {
                int x = rnd.Next(w), y = rnd.Next(horizon * 3 / 4);
                using (var b = new SolidBrush(rnd.Next(3) == 0 ? C(0, 255, 255) : Color.White)) g.FillRectangle(b, x, y, 1, 1);
            }
        }

        /// <summary>For the XP-style theme: a green hill under a blue sky with soft clouds.</summary>
        static void Hill(Graphics g, int w, int h, Random rnd)
        {
            Sky(g, w, h, C(30, 86, 196), C(160, 200, 245), 0.75f);
            using (var b = new SolidBrush(C(160, 200, 245))) g.FillRectangle(b, 0, (int)(h * 0.74f), w, h);
            // clouds: clusters of soft white puffs
            for (int c = 0; c < 5; c++)
            {
                float cx = (float)(w * (0.08 + 0.2 * c + 0.06 * rnd.NextDouble())), cy = (float)(h * (0.12 + 0.25 * rnd.NextDouble()));
                // many faint, flat puffs, each with a soft edge, so they blend into one cloud
                for (int i = 0; i < 40; i++)
                {
                    double a = rnd.NextDouble() * Math.PI * 2, d = Math.Sqrt(rnd.NextDouble());
                    float px = cx + (float)(Math.Cos(a) * d * w / 11), py = cy + (float)(Math.Sin(a) * d * h / 28);
                    float rw = h / 16f + rnd.Next(h / 24), rh = rw * 0.55f;
                    for (int k = 0; k < 3; k++)
                        using (var b = new SolidBrush(Color.FromArgb(9, 255, 255, 255)))
                            g.FillEllipse(b, px - rw * (1 - k * 0.25f), py - rh * (1 - k * 0.25f), 2 * rw * (1 - k * 0.25f), 2 * rh * (1 - k * 0.25f));
                }
            }
            // a lighter hill far behind, then the big one in front
            using (var p = new GraphicsPath())
            {
                p.AddBezier(w * 0.35f, h * 0.78f, w * 0.6f, h * 0.56f, w * 0.85f, h * 0.58f, w * 1.05f, h * 0.66f);
                p.AddLine(w * 1.05f, h * 1f, w * 0.35f, h * 1f);
                p.CloseFigure();
                using (var b = new LinearGradientBrush(new RectangleF(0, h * 0.55f, w, h * 0.45f), C(150, 205, 100), C(90, 160, 50), 90f)) g.FillPath(b, p);
            }
            using (var p = new GraphicsPath())
            {
                p.AddBezier(-w * 0.05f, h * 0.7f, w * 0.2f, h * 0.5f, w * 0.5f, h * 0.55f, w * 1.05f, h * 0.82f);
                p.AddLine(w * 1.05f, h * 1.01f, -w * 0.05f, h * 1.01f);
                p.CloseFigure();
                using (var b = new LinearGradientBrush(new RectangleF(0, h * 0.5f, w, h * 0.51f), C(120, 196, 56), C(40, 116, 24), 90f)) g.FillPath(b, p);
                // grass: little light strokes on the hill
                var clip = g.Clip; g.SetClip(p);
                using (var pen = new Pen(Color.FromArgb(40, 230, 255, 160), 1))
                    for (int i = 0; i < w * h / 600; i++) { int x = rnd.Next(w), y = (int)(h * 0.5) + rnd.Next(h / 2); g.DrawLine(pen, x, y, x + 3, y - 1); }
                g.Clip = clip;
            }
        }

        /// <summary>For the 7-style theme: deep blue with soft streaks of light.</summary>
        static void Aurora(Graphics g, int w, int h, Random rnd)
        {
            var r = new Rectangle(0, 0, w, h);
            using (var b = new LinearGradientBrush(new Rectangle(0, -1, w, h + 2), C(4, 30, 80), C(4, 40, 100), 90f))
            {
                b.InterpolationColors = new ColorBlend { Positions = new[] { 0f, 0.55f, 1f }, Colors = new[] { C(4, 28, 76), C(18, 92, 172), C(4, 36, 96) } };
                g.FillRectangle(b, r);
            }
            // sweeping streaks, wide and faint, then thin and bright
            for (int i = 0; i < 7; i++)
            {
                float y0 = h * (0.45f + 0.06f * i), lift = h * (0.18f + 0.04f * i);
                using (var pen = new Pen(Color.FromArgb(i < 4 ? 26 : 50, 140, 210, 255), i < 4 ? h / 14f : Math.Max(1f, h / 300f)))
                    g.DrawBezier(pen, -w * 0.1f, y0 + lift, w * 0.3f, y0 - lift, w * 0.65f, y0 + lift * 0.6f, w * 1.1f, y0 - lift * 0.8f);
            }
            // soft lights
            for (int i = 0; i < 18; i++)
                Dot(g, Color.FromArgb(18 + rnd.Next(18), 180, 225, 255), rnd.Next(w), (float)(h * (0.3 + 0.5 * rnd.NextDouble())), h / 60f + rnd.Next(h / 25));
        }

        static void Rain(Graphics g, int w, int h, Random rnd)
        {
            Sky(g, w, h, C(72, 80, 96), C(150, 158, 170), 1f);
            // clouds
            for (int i = 0; i < 26; i++)
                Dot(g, Color.FromArgb(60, 60, 64, 76), (float)(w * rnd.NextDouble()), (float)(h * 0.15 * rnd.NextDouble()), h / 8f + rnd.Next(h / 10));
            // a town far away
            using (var b = new SolidBrush(C(70, 76, 90)))
                for (int x = 0; x < w; x += w / 24) { int bh = h / 10 + rnd.Next(h / 6); g.FillRectangle(b, x, h - bh, w / 26, bh); }
            using (var b = new SolidBrush(Color.FromArgb(160, 255, 220, 120)))
                for (int i = 0; i < 40; i++) g.FillRectangle(b, rnd.Next(w), h - rnd.Next(h / 6), 2, 3);
            // rain
            using (var p = new Pen(Color.FromArgb(110, 210, 220, 235), 1))
                for (int i = 0; i < w * h / 1500; i++)
                {
                    int x = rnd.Next(w + h / 4), y = rnd.Next(h), l = 6 + rnd.Next(10);
                    g.DrawLine(p, x, y, x - l / 3, y + l);
                }
        }
    }

    /// <summary>Control Panel > Desktop Themes: pick a theme, see it, choose which parts to use.</summary>
    internal class DesktopThemes : Window95
    {
        readonly ComboBox pick;
        readonly ThemePreview preview;
        readonly CheckBox cWall, cColors, cSounds, cPointers;

        public DesktopThemes()
        {
            Text = "Desktop Themes";
            IconName = "themes";
            MakeDialog();
            ShowInTaskbar = true;
            int W = Look.P(460), H = Look.P(340);
            SetInnerSize(W, H);
            var r = Inner;
            int x = r.X + Look.P(10), y = r.Y + Look.P(10);
            Controls.Add(new Label { Text = "&Theme:", Font = Look.UI, Location = new Point(x, y + Look.P(3)), AutoSize = true });
            pick = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(x + Look.P(50), y), Width = Look.P(220) };
            foreach (var t in Themes.All) pick.Items.Add(t.Name);
            Controls.Add(pick);
            var sound = new Button95("&Preview Sound", delegate { if (Selected != null) PlayStyle(Selected.Sound); }) { Location = new Point(r.Right - Look.P(10) - Look.P(110), y - Look.P(1)), Width = Look.P(110) };
            Controls.Add(sound);
            y += Look.P(32);
            preview = new ThemePreview { Location = new Point(x, y), Size = new Size(Look.P(300), Look.P(220)) };
            Controls.Add(preview);
            var grp = new GroupBox { Text = "Settings", Font = Look.UI, Location = new Point(x + Look.P(310), y - Look.P(6)), Size = new Size(r.Right - Look.P(10) - (x + Look.P(310)), Look.P(150)) };
            int gy = Look.P(22);
            Func<string, CheckBox> add = text => { var c = new CheckBox { Text = text, Font = Look.UI, Checked = true, Location = new Point(Look.P(10), gy), Size = new Size(grp.Width - Look.P(16), Look.P(20)), FlatStyle = FlatStyle.System }; grp.Controls.Add(c); gy += Look.P(28); return c; };
            cWall = add("Desktop &wallpaper");
            cColors = add("Window &colors and style");
            cSounds = add("&Sound events");
            cPointers = add("&Mouse pointers");
            Controls.Add(grp);
            var note = new Label { Font = Look.UI, Location = new Point(grp.Left, grp.Bottom + Look.P(8)), Size = new Size(grp.Width, Look.P(70)),
                Text = "Retro95's own themes, drawn by Retro95. Windows gets its own mouse pointers back when you close Retro95." };
            Controls.Add(note);
            y += preview.Height + Look.P(12);
            Controls.Add(new Label { Font = Look.UI, Location = new Point(x, y), Size = new Size(r.Width - Look.P(20), Look.P(32)),
                Text = "A theme changes the wallpaper, window colors, sounds and mouse pointers together. Clear a box to keep what you have now." });

            int by = r.Bottom - Look.P(33);
            var ok = new Button95("OK", delegate { Apply(); Close(); }) { Location = new Point(r.Right - Look.P(10) - Look.P(75) * 3 - Look.P(12), by) };
            var cancel = new Button95("Cancel", delegate { Close(); }) { Location = new Point(ok.Right + Look.P(6), by) };
            var apply = new Button95("&Apply", delegate { Apply(); }) { Location = new Point(cancel.Right + Look.P(6), by) };
            Controls.Add(ok); Controls.Add(cancel); Controls.Add(apply);
            AcceptButton = ok; CancelButton = cancel;

            pick.SelectedIndexChanged += delegate { preview.Theme = Selected; };
            pick.SelectedIndex = Math.Max(0, Themes.All.IndexOf(Themes.Current));
            CenterOn(null);
        }

        Theme Selected { get { return pick.SelectedIndex >= 0 ? Themes.All[pick.SelectedIndex] : null; } }

        void Apply()
        {
            var t = Selected;
            if (t == null) return;
            Cursor = Cursors.WaitCursor;
            try
            {
                var old = Look.Face;
                Themes.Apply(t, new Themes.Parts { Wallpaper = cWall.Checked, Colors = cColors.Checked, Sounds = cSounds.Checked, Pointers = cPointers.Checked });
                Look.Recolor(this, old);
                Invalidate(true);
            }
            finally { Cursor = Cursors.Default; }
        }

        static void PlayStyle(string style) { Sounds.Preview("start", style); }
    }

    /// <summary>The theme's look in a small monitor: its wallpaper, a window in its colors, and a taskbar.</summary>
    internal class ThemePreview : Control
    {
        Theme theme;
        Bitmap wall;
        public ThemePreview() { DoubleBuffered = true; BackColor = Look.Face; }
        public Theme Theme
        {
            get { return theme; }
            set
            {
                theme = value;
                if (wall != null) { wall.Dispose(); wall = null; }
                if (theme != null) wall = Themes.Wallpaper(theme, Look.P(320), Look.P(200));
                Invalidate();
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, ClientRectangle);
            if (theme == null) return;
            var screen = new Rectangle(Look.P(8), Look.P(8), Width - Look.P(16), Height - Look.P(16));
            Look.Sunken(g, Rectangle.Inflate(screen, Look.P(2), Look.P(2)));
            using (var b = new SolidBrush(theme.Desktop)) g.FillRectangle(b, screen);
            if (wall != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(wall, screen); }
            var c = theme.Colors ?? new[] { Color.FromArgb(192, 192, 192), Color.FromArgb(223, 223, 223), Color.FromArgb(128, 128, 128), Color.FromArgb(0, 0, 128), Color.FromArgb(16, 132, 208), Color.FromArgb(128, 128, 128), Color.FromArgb(192, 192, 192), Color.FromArgb(192, 192, 192) };
            int s = Look.S;
            // draw it in the theme's own look (1995, XP style or 7 style), then put the current one back
            string was = Skin.Id;
            Skin.Id = theme.Skin ?? "95";
            try { PaintScreen(g, screen, c, s); }
            finally { Skin.Id = was; }
        }

        void PaintScreen(Graphics g, Rectangle screen, Color[] c, int s)
        {
            // an inactive window behind an active one
            Win(g, new Rectangle(screen.X + Look.P(18), screen.Y + Look.P(14), Look.P(150), Look.P(80)), "Inactive Window", c, false);
            Win(g, new Rectangle(screen.X + Look.P(60), screen.Y + Look.P(46), Look.P(170), Look.P(96)), "Active Window", c, true);
            // the taskbar
            var bar = new Rectangle(screen.X, screen.Bottom - Look.P(16), screen.Width, Look.P(16));
            if (Skin.Modern)
            {
                Skin.Bar(g, bar, s);
                using (var small = new Bitmap(Icons.Get("logo", false), Look.P(10), Look.P(10)))
                    Skin.StartButton(g, Skin.XP ? new Rectangle(bar.X, bar.Y, Look.P(48), bar.Height) : new Rectangle(bar.X + Look.P(2), bar.Y, Look.P(18), bar.Height), false, small, s, 10);
                return;
            }
            using (var b = new SolidBrush(c[0])) g.FillRectangle(b, bar);
            using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, bar.X, bar.Y, bar.Width, s);
            var start = new Rectangle(bar.X + Look.P(2), bar.Y + Look.P(2), Look.P(34), bar.Height - Look.P(3));
            Bevel(g, start, c, true);
            using (var f = Look.MakeFont("Microsoft Sans Serif", 9, FontStyle.Bold)) TextRenderer.DrawText(g, "Start", f, start, Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        static void Bevel(Graphics g, Rectangle r, Color[] c, bool up)
        {
            using (var b = new SolidBrush(c[0])) g.FillRectangle(b, r);
            Look.Ring(g, r, up ? Color.White : Color.Black, up ? Color.Black : Color.White);
            var i = Rectangle.Inflate(r, -Look.S, -Look.S);
            Look.Ring(g, i, up ? c[1] : c[2], up ? c[2] : c[1]);
        }
        static void Win(Graphics g, Rectangle r, string title, Color[] c, bool on)
        {
            Bevel(g, r, c, true);
            var t = new Rectangle(r.X + Look.P(3), r.Y + Look.P(3), r.Width - Look.P(6), Look.P(13));
            if (Skin.Modern) Skin.Title(g, t, on);
            else if (Prefs.Get("Gradient", false))
                using (var b = new LinearGradientBrush(t, on ? c[3] : c[5], on ? c[4] : c[6], 0f)) g.FillRectangle(b, t);
            else using (var b = new SolidBrush(on ? c[3] : c[5])) g.FillRectangle(b, t);
            using (var f = Look.MakeFont("Microsoft Sans Serif", 9, FontStyle.Bold))
                TextRenderer.DrawText(g, title, f, new Rectangle(t.X + Look.P(3), t.Y, t.Width, t.Height), Skin.Modern ? Skin.TitleText(on) : on ? Color.White : c[7], TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            var cb = new Rectangle(t.Right - Look.P(13), t.Y + Look.P(2), Look.P(11), Look.P(9));
            if (Skin.Modern) Skin.CaptionButton(g, cb, 2, false, true, Look.S);
            else Bevel(g, cb, c, true);
            var body = new Rectangle(r.X + Look.P(5), t.Bottom + Look.P(4), r.Width - Look.P(10), r.Bottom - t.Bottom - Look.P(9));
            using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, body);
            Look.Ring(g, body, c[2], Color.White);
            if (on)
                using (var f = Look.MakeFont("Microsoft Sans Serif", 9, FontStyle.Regular))
                    TextRenderer.DrawText(g, "Window Text", f, new Rectangle(body.X + Look.P(4), body.Y + Look.P(3), body.Width, Look.P(14)), Color.Black, TextFormatFlags.Left);
        }
    }
}
