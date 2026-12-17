// Retro95 - the 1995 minimize and restore animation.
// Windows 95 showed a window going down to the taskbar as its title bar, shrinking and sliding to the window's
// taskbar button (and back up again on restore). Windows 11's own zoom-and-fade animation is switched off while
// Retro95 runs (it fought with the 1995 title bars), and put back the way it was when Retro95 quits.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Retro95
{
    internal class Animator : IDisposable
    {
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Native.RECT r);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Native.RECT r, int size);
        [StructLayout(LayoutKind.Sequential)] struct ANIMATIONINFO { public int cbSize, iMinAnimate; }
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int param, ref ANIMATIONINFO info, int winIni);

        const uint EVENT_SYSTEM_MINIMIZESTART = 0x16, EVENT_SYSTEM_MINIMIZEEND = 0x17;
        const int SPI_GETANIMATION = 0x48, SPI_SETANIMATION = 0x49;

        readonly Shell shell;
        readonly WinEventProc proc;
        IntPtr hook;
        readonly Dictionary<IntPtr, DateTime> recent = new Dictionary<IntPtr, DateTime>();

        public Animator(Shell shell)
        {
            this.shell = shell;
            proc = OnEvent;
            WindowsAnimation(false);
            hook = SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND, IntPtr.Zero, proc, 0, 0, 0);
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) { UnhookWinEvent(hook); hook = IntPtr.Zero; }
            WindowsAnimation(true);
        }

        /// <summary>Switches Windows' own minimize/maximize animation off (saving the setting), or puts it back.</summary>
        public static void WindowsAnimation(bool restore)
        {
            if (!Native.IsWindows) return;
            try
            {
                var ai = new ANIMATIONINFO { cbSize = 8 };
                if (!restore)
                {
                    if (!SystemParametersInfo(SPI_GETANIMATION, 8, ref ai, 0)) return;
                    if (ai.iMinAnimate == 0) return;
                    if (Prefs.Get("WindowsAnimation", "") == "") Prefs.Set("WindowsAnimation", ai.iMinAnimate.ToString());
                    ai.iMinAnimate = 0;
                    SystemParametersInfo(SPI_SETANIMATION, 8, ref ai, 2); // SPIF_SENDCHANGE, not saved to the profile
                    Program.Log("Switched off the Windows 11 minimize animation");
                }
                else
                {
                    int saved;
                    if (!int.TryParse(Prefs.Get("WindowsAnimation", ""), out saved)) return;
                    ai.iMinAnimate = saved;
                    SystemParametersInfo(SPI_SETANIMATION, 8, ref ai, 2);
                    Prefs.Set("WindowsAnimation", "");
                    Program.Log("Put the Windows 11 minimize animation back");
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        void OnEvent(IntPtr hk, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            try
            {
                if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero) return;
                if (!shell.IsTaskWindow(hwnd)) return;
                // one animation at a time for a window (some apps minimize and restore in quick succession)
                DateTime last;
                if (recent.TryGetValue(hwnd, out last) && (DateTime.Now - last).TotalMilliseconds < 150) return;
                recent[hwnd] = DateTime.Now;
                if (recent.Count > 200) recent.Clear();

                var button = shell.TaskButtonOnScreen(hwnd);
                if (button.IsEmpty) return;
                var win = NormalRect(hwnd);
                if (win.IsEmpty) return;
                var caption = new Rectangle(win.X, win.Y, win.Width, Look.P(18) + Look.P(4));
                string title = Native.Title(hwnd);
                Bitmap icon = null;
                try { var ic = Native.WindowIcon(hwnd, false); if (ic != null) icon = ic.ToBitmap(); } catch { }
                bool down = ev == EVENT_SYSTEM_MINIMIZESTART;
                Sounds.Play(down ? "minimize" : "restore");
                Zoom.Run(down ? caption : button, down ? button : caption, title, icon);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>Where the window is (or will be) when it isn't minimized, on the screen.</summary>
        static Rectangle NormalRect(IntPtr h)
        {
            if (!Native.IsIconic(h))
            {
                Native.RECT r;
                if (DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(Native.RECT))) == 0 && r.Right > r.Left && r.Left > -30000) return r.ToRect();
            }
            var wp = new Native.WINDOWPLACEMENT { length = Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT)) };
            if (!Native.GetWindowPlacement(h, ref wp)) return Rectangle.Empty;
            var normal = wp.rcNormal.ToRect();
            if ((wp.flags & 2) != 0 || wp.showCmd == Native.SW_MAXIMIZE) return Screen.FromRectangle(normal).WorkingArea; // WPF_RESTORETOMAXIMIZED
            // the normal position is in work-area coordinates; with the taskbar at the bottom that's the screen
            var wa = Screen.FromRectangle(normal).WorkingArea;
            var sb = Screen.FromRectangle(normal).Bounds;
            normal.Offset(wa.X - sb.X, wa.Y - sb.Y);
            return normal;
        }

        /// <summary>The moving title bar itself.</summary>
        class Zoom : Form
        {
            readonly Rectangle from, to;
            readonly string title;
            readonly Bitmap icon;
            readonly Stopwatch clock = Stopwatch.StartNew();
            readonly Timer timer = new Timer { Interval = 10 };
            const int Steps = 12, Duration = 240;
            int step = -1;

            public static void Run(Rectangle from, Rectangle to, string title, Bitmap icon)
            {
                var z = new Zoom(from, to, title, icon);
                z.Start();
            }

            Zoom(Rectangle from, Rectangle to, string title, Bitmap icon)
            {
                this.from = from; this.to = to; this.title = title ?? ""; this.icon = icon;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                DoubleBuffered = true;
                BackColor = Look.Navy;
                Bounds = from;
                timer.Tick += delegate { Advance(); };
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.Style = unchecked((int)0x80000000);
                    cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST | 0x20; // click-through
                    return cp;
                }
            }
            protected override bool ShowWithoutActivation { get { return true; } }

            void Start()
            {
                Advance();
                Native.ShowWindow(Handle, Native.SW_SHOWNA);
                timer.Start();
            }

            void Advance()
            {
                // 1995 moved in clear steps rather than a smooth glide
                int now = (int)Math.Min(Steps, clock.ElapsedMilliseconds * Steps / Duration);
                if (now == step) return;
                step = now;
                if (step >= Steps) { timer.Stop(); timer.Dispose(); Close(); if (icon != null) icon.Dispose(); return; }
                double t = (double)step / Steps;
                var r = new Rectangle(Lerp(from.X, to.X, t), Lerp(from.Y, to.Y, t), Math.Max(Look.P(8), Lerp(from.Width, to.Width, t)), Math.Max(Look.P(6), Lerp(from.Height, to.Height, t)));
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, Native.SWP_NOACTIVATE);
                Invalidate(); Update();
            }
            static int Lerp(int a, int b, double t) { return (int)Math.Round(a + (b - a) * t); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var r = ClientRectangle;
                if (Prefs.Get("Gradient", false))
                    using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(r, Look.Navy, Look.NavyLight, 0f)) g.FillRectangle(b, r);
                else
                    using (var b = new SolidBrush(Look.Navy)) g.FillRectangle(b, r);
                int x = Look.P(2);
                int isz = Look.P(16);
                if (icon != null && r.Height >= isz && r.Width > isz * 2)
                {
                    g.DrawImage(icon, new Rectangle(x, (r.Height - isz) / 2, isz, isz));
                    x += isz + Look.P(3);
                }
                if (r.Width - x > Look.P(20))
                    Look.Text(g, title, Look.Bold, Color.White, new Rectangle(x, 0, r.Width - x - Look.P(2), r.Height),
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }
        }
    }
}
