// Retro95 - the real 1995 system font.
// Windows 11 still ships "MS Sans Serif" (sserife.fon), the bitmap font Windows 95 used for menus, title bars and dialogs.
// GDI+ (System.Drawing) can only use TrueType fonts, so text is drawn here with GDI, the way Windows 95 drew it:
// one bit per pixel, no smoothing. Standard controls get the same font through WM_SETFONT.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Retro95
{
    internal static class Text95
    {
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct DRAWTEXTPARAMS { public int cbSize, iTabLength, iLeftMargin, iRightMargin, uiLengthDrawn; }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateFontW(int h, int w, int esc, int orient, int weight, int italic, int underline, int strike,
            int charset, int outPrec, int clipPrec, int quality, int pitch, string face);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern int SetTextColor(IntPtr dc, int color);
        [DllImport("gdi32.dll")] static extern int SetBkMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int GetTextFaceW(IntPtr dc, int count, System.Text.StringBuilder face);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int DrawTextExW(IntPtr dc, string text, int len, ref RECT r, int format, ref DRAWTEXTPARAMS p);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        const int NONANTIALIASED_QUALITY = 3, DT_CALCRECT = 0x400, DT_SINGLELINE = 0x20, DT_WORDBREAK = 0x10,
            DT_VCENTER = 0x4, DT_BOTTOM = 0x8, WM_SETFONT = 0x30;
        const string Raster = "MS Sans Serif";

        static bool? rasterOk;
        static readonly Dictionary<string, IntPtr> fonts = new Dictionary<string, IntPtr>();

        /// <summary>True when Retro95 draws its own text with GDI (Windows, and the classic font is switched on).</summary>
        public static bool On { get { return Native.IsWindows && Prefs.Get("ClassicFont", true); } }

        /// <summary>True if Windows has the MS Sans Serif bitmap font installed (Windows 10 and 11 do).</summary>
        public static bool HasRaster
        {
            get
            {
                if (rasterOk == null)
                {
                    rasterOk = false;
                    if (Native.IsWindows)
                        try
                        {
                            IntPtr f = CreateFontW(-11, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, NONANTIALIASED_QUALITY, 0, Raster);
                            IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
                            IntPtr old = SelectObject(dc, f);
                            var sb = new System.Text.StringBuilder(64);
                            GetTextFaceW(dc, 64, sb);
                            SelectObject(dc, old); DeleteDC(dc); Native.DeleteObject(f);
                            rasterOk = string.Equals(sb.ToString(), Raster, StringComparison.OrdinalIgnoreCase);
                        }
                        catch { }
                }
                return rasterOk.Value;
            }
        }

        static int Pixels(Font f)
        {
            if (f.Unit == GraphicsUnit.Pixel) return (int)Math.Round(f.Size);
            return (int)Math.Round(f.SizeInPoints * 96 * Look.S / 72f);
        }

        /// <summary>True for the 1995 dialog font (Look.UI and Look.Bold).</summary>
        public static bool IsSystem(Font f)
        {
            return f != null && f.Name == Look.UI.Name && Pixels(f) == Pixels(Look.UI) && !f.Italic && !f.Underline;
        }

        /// <summary>A GDI font for a System.Drawing font: MS Sans Serif for the system font, no smoothing for all.</summary>
        public static IntPtr HFont(Font f)
        {
            int px = Pixels(f);
            string face = f.Name;
            // The bitmap font only has 96-dpi sizes; at 2x and up a scaled TrueType font looks better than a stretched bitmap.
            if (Look.S == 1 && IsSystem(f) && HasRaster) face = Raster;
            string key = face + "|" + px + "|" + (int)f.Style;
            IntPtr h;
            if (fonts.TryGetValue(key, out h)) return h;
            h = CreateFontW(-px, 0, 0, 0, f.Bold ? 700 : 400, f.Italic ? 1 : 0, f.Underline ? 1 : 0, f.Strikeout ? 1 : 0,
                1, 0, 0, NONANTIALIASED_QUALITY, 0, face);
            fonts[key] = h;
            return h;
        }

        static int Pad(Font f, TextFormatFlags flags)
        {
            if ((flags & TextFormatFlags.NoPadding) != 0) return 0;
            int p = (int)Math.Ceiling(f.Height / 6f);
            return (flags & TextFormatFlags.LeftAndRightPadding) != 0 ? p * 2 : p;
        }

        static int Format(TextFormatFlags flags)
        {
            int dt = (int)flags & 0x00FFFFFF;
            // DrawText only centres vertically on a single line, the way TextRenderer does for us.
            if ((dt & (DT_VCENTER | DT_BOTTOM)) != 0 && (dt & DT_WORDBREAK) == 0) dt |= DT_SINGLELINE;
            return dt;
        }

        static readonly object gate = new object();
        static Bitmap scratch;
        static Bitmap Scratch(int w, int h)
        {
            if (scratch == null || scratch.Width < w || scratch.Height < h)
            {
                if (scratch != null) scratch.Dispose();
                scratch = new Bitmap(Math.Max(w, 64), Math.Max(h, 32), PixelFormat.Format32bppRgb);
            }
            return scratch;
        }

        /// <summary>Measures text the way it will be drawn (including TextRenderer's padding).</summary>
        public static Size Measure(string s, Font f, Size proposed, TextFormatFlags flags)
        {
            if (!On) return TextRenderer.MeasureText(s, f, proposed, flags);
            if (string.IsNullOrEmpty(s)) s = " ";
            int pad = Pad(f, flags);
            int wrapW = proposed.Width > 0 && (flags & TextFormatFlags.WordBreak) != 0 ? Math.Max(1, proposed.Width - pad * 2) : 0;
            lock (gate)
            {
                using (var g = Graphics.FromImage(Scratch(1, 1)))
                {
                    IntPtr dc = g.GetHdc();
                    try
                    {
                        IntPtr old = SelectObject(dc, HFont(f));
                        var r = new RECT { Right = wrapW > 0 ? wrapW : 0, Bottom = 0 };
                        var p = new DRAWTEXTPARAMS { cbSize = Marshal.SizeOf(typeof(DRAWTEXTPARAMS)) };
                        int fmt = Format(flags) | DT_CALCRECT;
                        if (wrapW == 0) fmt &= ~DT_WORDBREAK;
                        DrawTextExW(dc, s, s.Length, ref r, fmt, ref p);
                        SelectObject(dc, old);
                        return new Size(r.Right - r.Left + pad * 2, r.Bottom - r.Top);
                    }
                    finally { g.ReleaseHdc(dc); }
                }
            }
        }
        public static Size Measure(string s, Font f) { return Measure(s, f, Size.Empty, TextFormatFlags.Default); }

        /// <summary>Draws text with GDI, crisp and unsmoothed. Works through any GDI+ transform or clip,
        /// because the text is drawn on a scratch bitmap and then copied with GDI+.</summary>
        public static void Draw(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags flags)
        {
            if (!On) { TextRenderer.DrawText(g, s, f, r, c, flags); return; }
            if (string.IsNullOrEmpty(s) || r.Width <= 0 || r.Height <= 0) return;
            int pad = Pad(f, flags);
            int fmt = Format(flags);
            int w = r.Width, h = r.Height;
            lock (gate)
            {
                var bmp = Scratch(w, h);
                using (var bg = Graphics.FromImage(bmp))
                {
                    bg.Clear(Color.White);
                    IntPtr dc = bg.GetHdc();
                    try
                    {
                        IntPtr old = SelectObject(dc, HFont(f));
                        SetBkMode(dc, 1);
                        SetTextColor(dc, 0);
                        var p = new DRAWTEXTPARAMS { cbSize = Marshal.SizeOf(typeof(DRAWTEXTPARAMS)), iLeftMargin = pad, iRightMargin = pad };
                        var rc = new RECT { Left = 0, Top = 0, Right = w, Bottom = h };
                        if ((fmt & DT_WORDBREAK) != 0 && (fmt & (DT_VCENTER | DT_BOTTOM)) != 0)
                        {
                            // centre wrapped text by hand
                            var m = new RECT { Right = w };
                            DrawTextExW(dc, s, s.Length, ref m, fmt | DT_CALCRECT, ref p);
                            int th = m.Bottom - m.Top;
                            rc.Top = (fmt & DT_BOTTOM) != 0 ? h - th : (h - th) / 2;
                            fmt &= ~(DT_VCENTER | DT_BOTTOM);
                        }
                        DrawTextExW(dc, s, s.Length, ref rc, fmt, ref p);
                        SelectObject(dc, old);
                    }
                    finally { bg.ReleaseHdc(dc); }
                }
                // black-on-white -> the colour, on transparent
                using (var outB = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    var src = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                    var dst = outB.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        int[] row = new int[w], orow = new int[w];
                        int argb = c.ToArgb() | unchecked((int)0xFF000000);
                        for (int y = 0; y < h; y++)
                        {
                            Marshal.Copy(new IntPtr(src.Scan0.ToInt64() + (long)y * src.Stride), row, 0, w);
                            for (int x = 0; x < w; x++) orow[x] = (row[x] & 0xFF) < 128 ? argb : 0;
                            Marshal.Copy(orow, 0, new IntPtr(dst.Scan0.ToInt64() + (long)y * dst.Stride), w);
                        }
                    }
                    finally { bmp.UnlockBits(src); outB.UnlockBits(dst); }
                    var im = g.InterpolationMode; var pm = g.PixelOffsetMode;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(outB, new Rectangle(r.X, r.Y, w, h), 0, 0, w, h, GraphicsUnit.Pixel);
                    g.InterpolationMode = im; g.PixelOffsetMode = pm;
                }
            }
        }

        // ---- standard controls ----

        /// <summary>Gives a window and everything later put in it the classic font (standard controls draw it themselves).</summary>
        public static void Hook(Control c)
        {
            if (!On || c == null) return;
            Prepare(c);
            c.HandleCreated += delegate { SetNative(c); };
            if (c.IsHandleCreated) SetNative(c);
            c.ControlAdded += (s, e) => Hook(e.Control);
            foreach (Control k in c.Controls) Hook(k);
        }

        /// <summary>Buttons, check boxes, labels and group boxes are drawn by .NET unless asked to let Windows draw them;
        /// Windows draws them exactly like 1995 (no visual styles), in the font we give it.</summary>
        static void Prepare(Control c)
        {
            if (!IsSystem(c.Font)) return;
            var bb = c as ButtonBase;
            if (bb != null && bb.Image == null && bb.FlatStyle == FlatStyle.Standard && bb.BackgroundImage == null)
            {
                var cb = c as CheckBox;
                if (cb == null || cb.Appearance == Appearance.Normal) bb.FlatStyle = FlatStyle.System;
            }
            var lb = c as Label;
            if (lb != null && !(lb is LinkLabel) && lb.Image == null && lb.FlatStyle == FlatStyle.Standard
                && lb.BackColor != Color.Transparent && lb.BorderStyle == BorderStyle.None && !lb.AutoEllipsis)
                lb.FlatStyle = FlatStyle.System;
            var gb = c as GroupBox;
            if (gb != null && gb.FlatStyle == FlatStyle.Standard) gb.FlatStyle = FlatStyle.System;
        }

        static void SetNative(Control c)
        {
            if (!IsSystem(c.Font) || c is RichTextBox) return;
            bool native = c is TextBoxBase || c is ListView || c is TreeView || c is ComboBox || c is ListBox || c is TabControl
                || c is DateTimePicker || c is MonthCalendar || c is UpDownBase
                || (c is ButtonBase && ((ButtonBase)c).FlatStyle == FlatStyle.System)
                || (c is Label && ((Label)c).FlatStyle == FlatStyle.System)
                || (c is GroupBox && ((GroupBox)c).FlatStyle == FlatStyle.System);
            if (!native) return;
            try { SendMessage(c.Handle, WM_SETFONT, HFont(c.Font), new IntPtr(1)); } catch { }
        }
    }
}
