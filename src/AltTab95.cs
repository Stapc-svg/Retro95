// Retro95 - the 1995 Alt+Tab switcher: a grey box in the middle of the screen with an icon for every open
// window, a frame around the chosen one and its title underneath. Hold Alt, press Tab (Shift+Tab goes back),
// let go of Alt to switch. Esc cancels; the arrow keys and the mouse work too.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Retro95
{
    internal class AltTab : Form
    {
        static AltTab open;

        class Item { public IntPtr Hwnd; public string Title; public Bitmap Icon; }
        readonly List<Item> items = new List<Item>();
        int sel;
        const int PerRow = 7;

        public static bool IsOpen { get { return open != null && !open.IsDisposed; } }

        /// <summary>Tab (or Shift+Tab) with Alt held: opens the switcher, or moves to the next window.</summary>
        public static void Step(Shell shell, bool back)
        {
            if (!IsOpen)
            {
                var f = new AltTab(shell);
                if (f.items.Count == 0) { f.Dispose(); return; }
                open = f;
                // the window you're in is first, so one Tab picks the one you used before it
                f.sel = f.items.Count == 1 ? 0 : back ? f.items.Count - 1 : 1;
                f.Place();
                Native.ShowWindow(f.Handle, Native.SW_SHOWNA);
                f.Visible = true;
                Native.SetWindowPos(f.Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                f.Invalidate();
                return;
            }
            open.Move(back ? -1 : 1);
        }

        public static void Arrow(int delta) { if (IsOpen) open.Move(delta); }

        /// <summary>Alt was let go: switch to the chosen window.</summary>
        public static void Commit()
        {
            if (!IsOpen) return;
            var f = open; open = null;
            IntPtr h = f.sel >= 0 && f.sel < f.items.Count ? f.items[f.sel].Hwnd : IntPtr.Zero;
            f.Close();
            if (h != IntPtr.Zero && Native.IsWindow(h)) Native.Activate(h);
        }

        public static void Cancel()
        {
            if (!IsOpen) return;
            var f = open; open = null;
            f.Close();
        }

        AltTab(Shell shell)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Look.Face;
            DoubleBuffered = true;
            foreach (var h in Native.TaskWindows(shell.IsShellWindow))
            {
                if (Native.ClassOf(h) == "Shell_TrayWnd") continue;
                Bitmap icon = null;
                try { var ic = Native.WindowIcon(h, true); if (ic != null) using (ic) icon = ic.ToBitmap(); } catch { }
                if (icon == null) icon = Icons.Get("app", true);
                items.Add(new Item { Hwnd = h, Title = Native.Title(h), Icon = icon });
            }
            CreateHandle();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style = unchecked((int)0x80000000); // WS_POPUP
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST;
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = new IntPtr(Native.MA_NOACTIVATE); return; }
            base.WndProc(ref m);
        }

        int Cell { get { return Look.P(43); } }
        int Cols { get { return Math.Min(PerRow, Math.Max(1, items.Count)); } }
        int Rows { get { return (items.Count + PerRow - 1) / PerRow; } }
        Rectangle CellRect(int i) { return new Rectangle(Look.P(12) + (i % PerRow) * Cell, Look.P(12) + (i / PerRow) * Cell, Cell, Cell); }
        Rectangle TextRect { get { return new Rectangle(Look.P(12), Look.P(16) + Rows * Cell, Cols * Cell, Look.P(22)); } }

        void Place()
        {
            int w = Math.Max(Cols * Cell, Look.P(260)) + Look.P(24);
            int h = Look.P(12) + Rows * Cell + Look.P(4) + Look.P(22) + Look.P(12);
            var fg = Native.IsWindows ? Native.GetForegroundWindow() : IntPtr.Zero;
            var scr = fg != IntPtr.Zero ? Screen.FromHandle(fg).WorkingArea : Screen.PrimaryScreen.WorkingArea;
            Bounds = new Rectangle(scr.X + (scr.Width - w) / 2, scr.Y + (scr.Height - h) / 2, w, h);
        }

        void Move(int delta)
        {
            if (items.Count == 0) return;
            sel = ((sel + delta) % items.Count + items.Count) % items.Count;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var all = ClientRectangle;
            int x0 = (all.Width - Cols * Cell) / 2 - Look.P(12);
            g.TranslateTransform(x0, 0);
            for (int i = 0; i < items.Count; i++)
            {
                var c = CellRect(i);
                var ir = new Rectangle(c.X + (c.Width - Look.P(32)) / 2, c.Y + (c.Height - Look.P(32)) / 2, Look.P(32), Look.P(32));
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(items[i].Icon, ir);
                if (i == sel)
                {
                    // the 1995 selection: a frame around the icon
                    var fr = Rectangle.Inflate(ir, Look.P(5), Look.P(5));
                    using (var p = new SolidBrush(Look.Navy))
                        for (int k = 0; k < 2; k++)
                        {
                            var r = Rectangle.Inflate(fr, -k * Look.S, -k * Look.S);
                            g.FillRectangle(p, r.X, r.Y, r.Width, Look.S); g.FillRectangle(p, r.X, r.Bottom - Look.S, r.Width, Look.S);
                            g.FillRectangle(p, r.X, r.Y, Look.S, r.Height); g.FillRectangle(p, r.Right - Look.S, r.Y, Look.S, r.Height);
                        }
                }
            }
            g.ResetTransform();
            var tr = new Rectangle(Look.P(12), TextRect.Y, all.Width - Look.P(24), TextRect.Height);
            Look.Sunken(g, tr);
            string title = sel >= 0 && sel < items.Count ? items[sel].Title : "";
            Look.Text(g, title, Look.Bold, Color.Black, Rectangle.Inflate(tr, -Look.P(4), 0),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            Look.Raised(g, all);
        }

        int HitTest(Point p)
        {
            int x0 = (ClientSize.Width - Cols * Cell) / 2 - Look.P(12);
            p.Offset(-x0, 0);
            for (int i = 0; i < items.Count; i++) if (CellRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = HitTest(e.Location);
            if (i >= 0 && i != sel) { sel = i; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int i = HitTest(e.Location);
            if (i >= 0) { sel = i; Commit(); }
        }

        /// <summary>For the preview: a switcher showing these titles.</summary>
        public static Form Sample(string[] titles, string[] icons)
        {
            var f = new AltTab(null, titles, icons);
            f.sel = 1;
            f.Place();
            return f;
        }
        AltTab(object unused, string[] titles, string[] icons)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Look.Face;
            DoubleBuffered = true;
            for (int i = 0; i < titles.Length; i++) items.Add(new Item { Title = titles[i], Icon = Icons.Get(icons[i], true) });
        }
    }
}
