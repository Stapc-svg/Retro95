// Retro95 - 1995 pixel-art mouse pointers (Mouse settings > Pointers) and the 1995 way of dragging windows (only an
// outline moves until you let go). Both change Windows settings while Retro95 runs, and both are put back when it closes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Retro95
{
    /// <summary>Win95 dragging: windows move and resize as a dotted outline, and jump to the new place when you let go.</summary>
    internal static class OutlineDrag
    {
        const int SPI_SETDRAGFULLWINDOWS = 0x25, SPI_GETDRAGFULLWINDOWS = 0x26;
        public static bool Wanted { get { return Prefs.Get("OutlineDrag", true); } }

        static bool Full()
        {
            IntPtr p = Marshal.AllocHGlobal(4);
            try { Marshal.WriteInt32(p, 1); Native.SystemParametersInfo(SPI_GETDRAGFULLWINDOWS, 0, p, 0); return Marshal.ReadInt32(p) != 0; }
            finally { Marshal.FreeHGlobal(p); }
        }

        /// <summary>on: outline dragging (saving Windows' own setting first). off: Windows' own setting back.</summary>
        public static void Set(bool on)
        {
            if (!Native.IsWindows) return;
            try
            {
                if (on)
                {
                    bool full = Full();
                    if (!full) return;
                    if (Prefs.Get("WindowsDragFull", "") == "") Prefs.Set("WindowsDragFull", "1");
                    Native.SystemParametersInfo(SPI_SETDRAGFULLWINDOWS, 0, IntPtr.Zero, Native.SPIF_SENDCHANGE);
                    Program.Log("Window dragging: 1995 outline");
                }
                else
                {
                    if (Prefs.Get("WindowsDragFull", "") == "") return;
                    Native.SystemParametersInfo(SPI_SETDRAGFULLWINDOWS, 1, IntPtr.Zero, Native.SPIF_SENDCHANGE);
                    Prefs.Set("WindowsDragFull", "");
                    Program.Log("Window dragging: Windows' own setting back");
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }
    }

    /// <summary>Retro95's own pixel-art pointers, drawn like the 1995 ones (not copies of Microsoft's files). They are
    /// written as .cur files in %APPDATA%\Retro95\Cursors in several sizes with square pixels, so they stay sharp at
    /// 100 %, 150 %, 200 % and 300 % screen scale.</summary>
    internal static class PixelCursors
    {
        public static readonly string[] Names = { "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand" };
        public static readonly string[] Labels = { "Normal Select", "Help Select", "Working in Background", "Busy", "Precision Select", "Text Select", "Unavailable", "Vertical Resize", "Horizontal Resize", "Diagonal Resize 1", "Diagonal Resize 2", "Move", "Alternate Select", "Link Select" };
        const string Key = @"Control Panel\Cursors";
        const int SPI_SETCURSORS = 0x57;

        public static bool On { get { return Prefs.Get("PixelCursors", false); } }
        public static string Folder { get { return Path.Combine(Prefs.Folder, "Cursors"); } }

        /// <summary>The color inside the arrow (white, or the Desktop Theme's color).</summary>
        public static Color Fill
        {
            get { try { return ColorTranslator.FromHtml(Prefs.Get("CursorColor", "#FFFFFF")); } catch { return Color.White; } }
        }

        // ---- the pictures: 'k' black, 'w' fill color, 'W' always white, '.' see-through ----
        internal class Art { public char[,] Cells; public int W, H, HotX, HotY; }

        static Art Canvas(int w, int h, int hx, int hy)
        {
            var a = new Art { Cells = new char[w, h], W = w, H = h, HotX = hx, HotY = hy };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) a.Cells[x, y] = '.';
            return a;
        }
        static void Put(Art a, string[] map, int ox, int oy)
        {
            for (int y = 0; y < map.Length; y++)
                for (int x = 0; x < map[y].Length; x++)
                {
                    char c = map[y][x];
                    if (c != '.' && ox + x < a.W && oy + y < a.H) a.Cells[ox + x, oy + y] = c;
                }
        }
        /// <summary>Fills a shape and draws a 1-pixel outline around it (also on the diagonals).</summary>
        static void Shape(Art a, Func<int, int, bool> inside, char fill, char edge)
        {
            var on = new bool[a.W, a.H];
            for (int y = 0; y < a.H; y++) for (int x = 0; x < a.W; x++) on[x, y] = inside(x, y);
            for (int y = 0; y < a.H; y++)
                for (int x = 0; x < a.W; x++)
                {
                    if (on[x, y]) { a.Cells[x, y] = fill; continue; }
                    bool near = false;
                    for (int dy = -1; dy <= 1 && !near; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < a.W && ny < a.H && on[nx, ny]) { near = true; break; }
                        }
                    if (near && a.Cells[x, y] == '.') a.Cells[x, y] = edge;
                }
        }

        static readonly string[] arrow = {
            "k...........",
            "kk..........",
            "kwk.........",
            "kwwk........",
            "kwwwk.......",
            "kwwwwk......",
            "kwwwwwk.....",
            "kwwwwwwk....",
            "kwwwwwwwk...",
            "kwwwwwwwwk..",
            "kwwwwwwwwwk.",
            "kwwwwwwkkkkk",
            "kwwwkwwk....",
            "kwwkkwwk....",
            "kwk..kwwk...",
            "kk...kwwk...",
            "k.....kwwk..",
            "......kwwk..",
            ".......kk..." };
        static readonly string[] hourglass = {
            "kkkkkkkkkkk",
            "kWWWWWWWWWk",
            "kkkkkkkkkkk",
            ".kWWWWWWWk.",
            ".kWWWWWWWk.",
            ".kWkkkkkWk.",
            ".kWWkkkWWk.",
            "..kWWkWWk..",
            "...kWkWk...",
            "....kWk....",
            "....kWk....",
            "...kWWWk...",
            "..kWWkWWk..",
            ".kWWWkWWWk.",
            ".kWWkkkWWk.",
            ".kWkkkkkWk.",
            ".kkkkkkkkk.",
            "kkkkkkkkkkk",
            "kWWWWWWWWWk",
            "kkkkkkkkkkk" };
        static readonly string[] miniGlass = {
            "kkkkkkk",
            ".kWWWk.",
            ".kkkkk.",
            "..kkk..",
            "...k...",
            "..kWk..",
            ".kWkWk.",
            ".kkkkk.",
            "kkkkkkk" };
        static readonly string[] question = {
            ".kkkk.",
            "kk..kk",
            "kk..kk",
            "...kk.",
            "..kk..",
            "..kk..",
            "......",
            "..kk..",
            "..kk.." };
        static readonly string[] hand = {
            ".....kk.........",
            "....kwwk........",
            "....kwwk........",
            "....kwwk........",
            "....kwwk........",
            "....kwwkkk......",
            "....kwwkwwkkk...",
            "....kwwkwwkwwkk.",
            ".kk.kwwkwwkwwkwk",
            "kwwkkwwwwwwwwkwk",
            "kwwwkwwwwwwwwwwk",
            ".kwwkwwwwwwwwwwk",
            "..kwwwwwwwwwwwwk",
            "..kwwwwwwwwwwwk.",
            "...kwwwwwwwwwwk.",
            "...kwwwwwwwwwk..",
            "....kwwwwwwwwk..",
            "....kwwwwwwwk...",
            ".....kwwwwwwk...",
            ".....kkkkkkkk..." };

        /// <summary>One pointer's picture, on a 24 x 24 grid.</summary>
        public static Art Make(string name)
        {
            Art a;
            switch (name)
            {
                case "Arrow": a = Canvas(24, 24, 0, 0); Put(a, arrow, 0, 0); return a;
                case "Help":
                    a = Canvas(24, 24, 0, 0); Put(a, arrow, 0, 0);
                    Shape(a, (x, y) => x >= 14 && y >= 1 && x - 14 < 6 && y - 1 < question.Length && question[y - 1][x - 14] == 'k', 'k', 'W');
                    return a;
                case "AppStarting":
                    a = Canvas(24, 24, 0, 0); Put(a, arrow, 0, 0); Put(a, miniGlass, 11, 10); return a;
                case "Wait": a = Canvas(24, 24, 5, 10); Put(a, hourglass, 0, 0); return a;
                case "Hand": a = Canvas(24, 24, 5, 0); Put(a, hand, 0, 0); return a;
                case "IBeam":
                    a = Canvas(24, 24, 4, 9);
                    Shape(a, (x, y) => (y == 1 && (x == 2 || x == 3 || x == 5 || x == 6)) || (y == 17 && (x == 2 || x == 3 || x == 5 || x == 6)) || (x == 4 && y >= 2 && y <= 16), 'k', 'W');
                    return a;
                case "Crosshair":
                    a = Canvas(24, 24, 10, 10);
                    Shape(a, (x, y) => (x == 10 && y >= 1 && y <= 19 && Math.Abs(y - 10) > 1) || (y == 10 && x >= 1 && x <= 19 && Math.Abs(x - 10) > 1), 'k', 'W');
                    return a;
                case "No":
                    a = Canvas(24, 24, 9, 9);
                    Shape(a, (x, y) =>
                    {
                        double d = Math.Sqrt((x - 9) * (x - 9) + (y - 9) * (y - 9));
                        return (d <= 8.4 && d >= 5.6) || (d < 7 && Math.Abs((x - 9) - (y - 9)) <= 1);
                    }, 'k', 'W');
                    return a;
                case "SizeNS": a = Canvas(24, 24, 4, 10); Shape(a, (x, y) => DoubleArrow(x - 4, y - 10, 10), 'w', 'k'); return a;
                case "SizeWE": a = Canvas(24, 24, 10, 4); Shape(a, (x, y) => DoubleArrow(y - 4, x - 10, 10), 'w', 'k'); return a;
                case "SizeNWSE": a = Canvas(24, 24, 8, 8); Shape(a, (x, y) => Diagonal(x - 8, y - 8), 'w', 'k'); return a;
                case "SizeNESW": a = Canvas(24, 24, 8, 8); Shape(a, (x, y) => Diagonal(8 - x, y - 8), 'w', 'k'); return a;
                case "SizeAll": a = Canvas(24, 24, 10, 10); Shape(a, (x, y) => DoubleArrow(x - 10, y - 10, 10) || DoubleArrow(y - 10, x - 10, 10), 'w', 'k'); return a;
                case "UpArrow":
                    a = Canvas(24, 24, 5, 1);
                    Shape(a, (x, y) => (y >= 1 && y <= 5 && Math.Abs(x - 5) <= y - 1) || (y > 5 && y <= 18 && Math.Abs(x - 5) <= 1), 'w', 'k');
                    return a;
            }
            return Make("Arrow");
        }
        /// <summary>A two-headed arrow along y, centered on 0, reaching +-len.</summary>
        static bool DoubleArrow(int across, int along, int len)
        {
            int fromEnd = len - Math.Abs(along);
            if (fromEnd < 1) return false;
            if (fromEnd <= 4) return Math.Abs(across) <= fromEnd - 1;
            return across == 0;
        }
        static bool Diagonal(int x, int y)
        {
            int len = 7;
            if (Math.Abs(x) > len || Math.Abs(y) > len) return false;
            if (x <= -2 && y <= -2 && (x + len) + (y + len) <= 4) return true;     // the top-left head
            if (x >= 2 && y >= 2 && (len - x) + (len - y) <= 4) return true;        // the bottom-right head
            return x == y;
        }

        /// <summary>A picture of one pointer, k screen pixels per art pixel.</summary>
        public static Bitmap Render(Art a, int k, int canvas, Color fill)
        {
            var b = new Bitmap(canvas, canvas, PixelFormat.Format32bppArgb);
            for (int y = 0; y < a.H; y++)
                for (int x = 0; x < a.W; x++)
                {
                    char c = a.Cells[x, y];
                    if (c == '.') continue;
                    Color col = c == 'k' ? Color.Black : c == 'W' ? Color.White : fill;
                    for (int yy = 0; yy < k; yy++)
                        for (int xx = 0; xx < k; xx++)
                        {
                            int px = x * k + xx, py = y * k + yy;
                            if (px < canvas && py < canvas) b.SetPixel(px, py, col);
                        }
                }
            return b;
        }
        public static Bitmap Preview(string name, int k) { return Render(Make(name), k, 24 * k, Fill); }

        // the sizes in each .cur file and how big their pixels are
        static readonly int[] sizes = { 32, 48, 64, 96, 128 };
        static readonly int[] scales = { 1, 2, 2, 3, 4 };

        /// <summary>A Windows .cur file holding the pointer in every size (32-bit color with see-through edges).</summary>
        public static byte[] CurFile(Art a, Color fill)
        {
            var images = new List<byte[]>();
            foreach (int i in new[] { 0, 1, 2, 3, 4 })
            {
                using (var bmp = Render(a, scales[i], sizes[i], fill)) images.Add(Dib(bmp));
            }
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((short)0); w.Write((short)2); w.Write((short)images.Count);
                int offset = 6 + 16 * images.Count;
                for (int i = 0; i < images.Count; i++)
                {
                    int sz = sizes[i], k = scales[i];
                    w.Write((byte)(sz >= 256 ? 0 : sz)); w.Write((byte)(sz >= 256 ? 0 : sz)); w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)(a.HotX * k + k / 2)); w.Write((short)(a.HotY * k + k / 2));
                    w.Write(images[i].Length); w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (var im in images) w.Write(im);
                w.Flush();
                return ms.ToArray();
            }
        }
        static byte[] Dib(Bitmap bmp)
        {
            int n = bmp.Width;
            int maskStride = ((n + 31) / 32) * 4;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0);
                w.Write(n * n * 4 + maskStride * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int y = n - 1; y >= 0; y--)
                    for (int x = 0; x < n; x++)
                    {
                        var c = bmp.GetPixel(x, y);
                        w.Write(c.B); w.Write(c.G); w.Write(c.R); w.Write(c.A);
                    }
                for (int y = n - 1; y >= 0; y--)
                {
                    var row = new byte[maskStride];
                    for (int x = 0; x < n; x++) if (bmp.GetPixel(x, y).A == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
                    w.Write(row);
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>Writes all the .cur files (again, so a new color shows).</summary>
        public static void WriteFiles()
        {
            Directory.CreateDirectory(Folder);
            var fill = Fill;
            foreach (var n in Names) File.WriteAllBytes(Path.Combine(Folder, "retro95_" + n.ToLowerInvariant() + ".cur"), CurFile(Make(n), fill));
        }

        /// <summary>Switches the pixel pointers on (Windows' own pointer settings are saved first) or puts Windows' own back.</summary>
        public static void Apply(bool on)
        {
            if (!Native.IsWindows) return;
            try
            {
                if (on)
                {
                    WriteFiles();
                    using (var k = Registry.CurrentUser.CreateSubKey(Key))
                    {
                        if (Prefs.Get("CursorBackup", "") == "")
                        {
                            var saved = new List<string>();
                            foreach (var n in new List<string>(Names) { "" })
                            {
                                object v = k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                                saved.Add((n == "" ? "(Default)" : n) + "=" + (v == null ? "\u0001" : v.ToString()));
                            }
                            Prefs.Set("CursorBackup", Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", saved.ToArray()))));
                        }
                        foreach (var n in Names) k.SetValue(n, Path.Combine(Folder, "retro95_" + n.ToLowerInvariant() + ".cur"), RegistryValueKind.ExpandString);
                        k.SetValue("", "Retro95 Pixel");
                    }
                    Reload();
                    Program.Log("Pixel pointers on");
                }
                else
                {
                    string b64 = Prefs.Get("CursorBackup", "");
                    if (b64 == "") return;
                    string text = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(b64));
                    using (var k = Registry.CurrentUser.CreateSubKey(Key))
                        foreach (var line in text.Split('\n'))
                        {
                            int eq = line.IndexOf('=');
                            if (eq <= 0) continue;
                            string n = line.Substring(0, eq), v = line.Substring(eq + 1);
                            if (n == "(Default)") n = "";
                            if (v == "\u0001") { try { k.DeleteValue(n, false); } catch { } }
                            else k.SetValue(n, v, n == "" ? RegistryValueKind.String : RegistryValueKind.ExpandString);
                        }
                    Prefs.Set("CursorBackup", "");
                    Reload();
                    Program.Log("Windows' own pointers back");
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }
        static void Reload() { Native.SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, Native.SPIF_SENDCHANGE); }
    }
}

namespace Retro95
{
    /// <summary>The list of pointers on Mouse Properties > Pointers: each one's name and picture, two columns.</summary>
    internal class PointerGrid : System.Windows.Forms.Control
    {
        public PointerGrid(int width)
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            Font = Look.UI;
            Size = new Size(width, Look.P(30) * ((PixelCursors.Names.Length + 1) / 2) + Look.P(4));
        }
        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
        {
            var g = e.Graphics;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            int half = (Width - Look.P(4)) / 2, rowH = Look.P(30);
            bool pixel = PixelCursors.On;
            for (int i = 0; i < PixelCursors.Names.Length; i++)
            {
                int col = i % 2, row = i / 2;
                var cell = new Rectangle(Look.P(2) + col * half, Look.P(2) + row * rowH, half, rowH);
                var pic = new Rectangle(cell.Right - Look.P(28), cell.Y + Look.P(3), Look.P(24), Look.P(24));
                if (pixel) using (var b = PixelCursors.Preview(PixelCursors.Names[i], Look.S)) g.DrawImage(b, pic);
                else
                {
                    var cur = SystemCursor(PixelCursors.Names[i]);
                    if (cur != null) try { cur.Draw(g, new Rectangle(pic.X, pic.Y, cur.Size.Width, cur.Size.Height)); } catch { }
                }
                Look.Text(g, PixelCursors.Labels[i], Look.UI, Color.Black, new Rectangle(cell.X + Look.P(4), cell.Y, cell.Width - Look.P(36), cell.Height),
                    System.Windows.Forms.TextFormatFlags.VerticalCenter | System.Windows.Forms.TextFormatFlags.EndEllipsis);
            }
            Look.Sunken(g, new Rectangle(0, 0, Width, Height));
        }
        static System.Windows.Forms.Cursor SystemCursor(string n)
        {
            switch (n)
            {
                case "Arrow": return System.Windows.Forms.Cursors.Arrow;
                case "Help": return System.Windows.Forms.Cursors.Help;
                case "AppStarting": return System.Windows.Forms.Cursors.AppStarting;
                case "Wait": return System.Windows.Forms.Cursors.WaitCursor;
                case "Crosshair": return System.Windows.Forms.Cursors.Cross;
                case "IBeam": return System.Windows.Forms.Cursors.IBeam;
                case "No": return System.Windows.Forms.Cursors.No;
                case "SizeNS": return System.Windows.Forms.Cursors.SizeNS;
                case "SizeWE": return System.Windows.Forms.Cursors.SizeWE;
                case "SizeNWSE": return System.Windows.Forms.Cursors.SizeNWSE;
                case "SizeNESW": return System.Windows.Forms.Cursors.SizeNESW;
                case "SizeAll": return System.Windows.Forms.Cursors.SizeAll;
                case "UpArrow": return System.Windows.Forms.Cursors.UpArrow;
                case "Hand": return System.Windows.Forms.Cursors.Hand;
            }
            return null;
        }
    }
}
