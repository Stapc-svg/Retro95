// Retro95 - 1995 caption buttons on other apps' windows.
// Retro95 can't change how another program draws its title bar, so it lays a small window of its own over the
// Windows 11 minimize / maximize / close buttons. The window follows its app around, sits just above it in the
// window stack (so other windows still cover it), and sends the app the same commands its own buttons send.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Retro95
{
    internal class CaptionButtons : IDisposable
    {
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Native.RECT r);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Native.RECT r, int size);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Point p);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
        [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token, int cls, out int info, int size, out int ret);

        const uint EVENT_SYSTEM_FOREGROUND = 0x3, EVENT_SYSTEM_MOVESIZEEND = 0xB, EVENT_SYSTEM_MINIMIZESTART = 0x16, EVENT_SYSTEM_MINIMIZEEND = 0x17;
        const uint EVENT_OBJECT_DESTROY = 0x8001, EVENT_OBJECT_SHOW = 0x8002, EVENT_OBJECT_HIDE = 0x8003, EVENT_OBJECT_REORDER = 0x8004;
        const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B, EVENT_OBJECT_NAMECHANGE = 0x800C, EVENT_OBJECT_CLOAKED = 0x8017, EVENT_OBJECT_UNCLOAKED = 0x8018;
        const uint WINEVENT_OUTOFCONTEXT = 0, WINEVENT_SKIPOWNPROCESS = 2;
        const int DWMWA_CAPTION_BUTTON_BOUNDS = 5, DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        const uint GW_HWNDPREV = 3;
        const int WS_CAPTION = 0xC00000;
        static readonly IntPtr HWND_TOP = IntPtr.Zero;

        readonly Shell shell;
        readonly Dictionary<IntPtr, Overlay> overlays = new Dictionary<IntPtr, Overlay>();
        readonly Dictionary<IntPtr, Border> borders = new Dictionary<IntPtr, Border>();
        readonly HashSet<IntPtr> ours = new HashSet<IntPtr>();
        readonly Dictionary<uint, bool> skipPid = new Dictionary<uint, bool>();
        readonly WinEventProc proc;
        readonly List<IntPtr> hooks = new List<IntPtr>();
        readonly Timer timer, sampler;
        readonly HashSet<IntPtr> toSample = new HashSet<IntPtr>();
        bool syncQueued;
        DateTime pidsCleared = DateTime.Now;
        readonly Control invoker;

        public CaptionButtons(Shell shell, Control invoker)
        {
            this.shell = shell;
            this.invoker = invoker;
            proc = OnEvent;
            uint flags = WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS;
            hooks.Add(SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, proc, 0, 0, flags));
            hooks.Add(SetWinEventHook(EVENT_SYSTEM_MOVESIZEEND, EVENT_SYSTEM_MOVESIZEEND, IntPtr.Zero, proc, 0, 0, flags));
            hooks.Add(SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND, IntPtr.Zero, proc, 0, 0, flags));
            hooks.Add(SetWinEventHook(EVENT_OBJECT_DESTROY, EVENT_OBJECT_REORDER, IntPtr.Zero, proc, 0, 0, flags));
            hooks.Add(SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, proc, 0, 0, flags));
            hooks.Add(SetWinEventHook(EVENT_OBJECT_CLOAKED, EVENT_OBJECT_UNCLOAKED, IntPtr.Zero, proc, 0, 0, flags));
            hooks.Add(SetWinEventHook(EVENT_OBJECT_NAMECHANGE, EVENT_OBJECT_NAMECHANGE, IntPtr.Zero, proc, 0, 0, flags));
            timer = new Timer { Interval = 500 };
            timer.Tick += delegate { SyncAll(); };
            timer.Start();
            sampler = new Timer { Interval = 180 };
            sampler.Tick += delegate { sampler.Stop(); SampleQueued(); };
            SyncAll();
        }

        public void Dispose()
        {
            foreach (var h in hooks) if (h != IntPtr.Zero) UnhookWinEvent(h);
            hooks.Clear();
            timer.Stop(); timer.Dispose();
            sampler.Stop(); sampler.Dispose();
            foreach (var o in overlays.Values) o.Close();
            foreach (var b in borders.Values) b.Close();
            overlays.Clear(); borders.Clear(); ours.Clear();
        }

        void OnEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            try
            {
                if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero || ours.Contains(hwnd)) return;
                Overlay o;
                if (ev == EVENT_OBJECT_NAMECHANGE)
                {
                    if (overlays.TryGetValue(hwnd, out o)) o.SetTitle(Native.Title(hwnd));
                    return;
                }
                if (ev == EVENT_OBJECT_LOCATIONCHANGE)
                {
                    Border bd;
                    if (overlays.TryGetValue(hwnd, out o) && borders.TryGetValue(hwnd, out bd)) Sync(hwnd, o, bd);
                    return;
                }
                if (ev == EVENT_SYSTEM_FOREGROUND || ev == EVENT_SYSTEM_MOVESIZEEND || ev == EVENT_SYSTEM_MINIMIZEEND)
                {
                    // the title bar's colour changes when a window becomes active, so look at it again
                    foreach (var k in overlays.Keys) toSample.Add(k);
                    sampler.Stop(); sampler.Start();
                }
                QueueSync();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        void QueueSync()
        {
            if (syncQueued) return;
            syncQueued = true;
            invoker.BeginInvoke((MethodInvoker)delegate { syncQueued = false; SyncAll(); });
        }

        void SyncAll()
        {
            try
            {
                if ((DateTime.Now - pidsCleared).TotalMinutes > 5) { skipPid.Clear(); pidsCleared = DateTime.Now; }
                var wins = Native.TaskWindows(h => ours.Contains(h) || shell.IsShellWindow(h));
                var keep = new HashSet<IntPtr>();
                foreach (var h in wins)
                {
                    if (!Wanted(h)) continue;
                    keep.Add(h);
                    Overlay o;
                    if (!overlays.TryGetValue(h, out o))
                    {
                        o = new Overlay(h);
                        o.SetTitle(Native.Title(h));
                        try { var ic = Native.WindowIcon(h, false); if (ic != null) o.AppIcon = ic.ToBitmap(); } catch { }
                        overlays[h] = o;
                        ours.Add(o.Handle);
                        toSample.Add(h);
                        sampler.Stop(); sampler.Start();
                    }
                    Border b;
                    if (!borders.TryGetValue(h, out b)) { b = new Border(); borders[h] = b; ours.Add(b.Handle); }
                    Sync(h, o, b);
                }
                foreach (var h in new List<IntPtr>(overlays.Keys))
                    if (!keep.Contains(h))
                    {
                        var o = overlays[h];
                        overlays.Remove(h); ours.Remove(o.Handle);
                        o.Close();
                        Border b;
                        if (borders.TryGetValue(h, out b)) { borders.Remove(h); ours.Remove(b.Handle); b.Close(); }
                    }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        bool Wanted(IntPtr h)
        {
            if (Native.IsIconic(h)) return false;
            int style = Native.GetWindowLong(h, Native.GWL_STYLE);
            // only real app windows with a title bar: not pop-ups, see-through layers or little tool windows
            if ((style & WS_CAPTION) != WS_CAPTION || (style & Native.WS_SYSMENU) == 0) return false;
            int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            if ((ex & 0x20) != 0) return false;                       // WS_EX_TRANSPARENT: clicks go through it
            var size = Frame(h);
            if (size.Width < Look.P(200) || size.Height < Look.P(100)) return false;
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (SkipProcess(pid)) return false;
            // full-screen games and videos keep their screen to themselves
            var fr = Frame(h);
            var mon = Screen.FromHandle(h).Bounds;
            if (fr.Contains(mon) && !Native.IsZoomed(h)) return false;
            return true;
        }

        /// <summary>Retro95's own windows already have 1995 buttons; elevated (administrator) apps don't take
        /// commands from a normal program, so they keep their own.</summary>
        bool SkipProcess(uint pid)
        {
            bool skip;
            if (skipPid.TryGetValue(pid, out skip)) return skip;
            skip = false;
            try
            {
                var me = Process.GetCurrentProcess();
                if (pid == (uint)me.Id) skip = true;
                else
                    using (var p = Process.GetProcessById((int)pid))
                        if (string.Equals(p.ProcessName, me.ProcessName, StringComparison.OrdinalIgnoreCase)) skip = true;
            }
            catch { }
            if (!skip && !Elevated(0) && Elevated(pid)) skip = true;
            skipPid[pid] = skip;
            return skip;
        }

        static bool Elevated(uint pid)
        {
            IntPtr proc = pid == 0 ? Process.GetCurrentProcess().Handle : OpenProcess(0x1000, false, pid);
            if (proc == IntPtr.Zero) return true; // can't even look: treat it as out of reach
            try
            {
                IntPtr tok;
                if (!OpenProcessToken(proc, 8, out tok)) return true;
                try
                {
                    int elevated, ret;
                    return GetTokenInformation(tok, 20, out elevated, 4, out ret) && elevated != 0;
                }
                finally { CloseHandle(tok); }
            }
            finally { if (pid != 0) CloseHandle(proc); }
        }

        static Rectangle Frame(IntPtr h)
        {
            Native.RECT r;
            if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(Native.RECT))) == 0 && r.Right > r.Left)
                return r.ToRect();
            GetWindowRect(h, out r);
            return r.ToRect();
        }

        /// <summary>Where Windows 11 draws the app's caption buttons, on the screen; empty if Windows can't say for sure.
        /// Only a box in the window's top-right corner counts: anything else would cover the app's own content.</summary>
        static Rectangle ButtonArea(IntPtr h, int count)
        {
            Native.RECT wr; GetWindowRect(h, out wr);
            Native.RECT b;
            if (DwmGetWindowAttribute(h, DWMWA_CAPTION_BUTTON_BOUNDS, out b, Marshal.SizeOf(typeof(Native.RECT))) != 0) return Rectangle.Empty;
            var r = Rectangle.FromLTRB(wr.Left + b.Left, wr.Top + b.Top, wr.Left + b.Right, wr.Top + b.Bottom);
            var fr = Frame(h);
            int dpi = 96;
            try { dpi = (int)GetDpiForWindow(h); } catch { }
            if (dpi <= 0) dpi = 96;
            int slack = 12 * dpi / 96;
            bool sane = r.Width >= 30 * dpi / 96 && r.Width <= 70 * count * dpi / 96
                && r.Height >= 16 * dpi / 96 && r.Height <= 60 * dpi / 96
                && Math.Abs(r.Top - fr.Top) <= slack && Math.Abs(r.Right - fr.Right) <= slack;
            return sane ? Rectangle.Intersect(r, fr) : Rectangle.Empty;
        }

        void Sync(IntPtr h, Overlay o, Border b)
        {
            if (!Native.IsWindow(h) || Native.IsIconic(h) || !Native.IsWindowVisible(h)) { o.Hide2(); b.Hide2(); return; }
            int style = Native.GetWindowLong(h, Native.GWL_STYLE);
            o.CanMin = (style & Native.WS_MINIMIZEBOX) != 0;
            o.CanMax = (style & Native.WS_MAXIMIZEBOX) != 0;
            o.Maximized = Native.IsZoomed(h);
            var fr = Frame(h);
            int dpi = 96;
            try { dpi = (int)GetDpiForWindow(h); } catch { }
            if (dpi <= 0) dpi = 96;

            // the 1995 window frame all the way around (not on maximized windows: they have no frame)
            bool showBorder = Prefs.Get("ClassicBorders", true) && !o.Maximized;
            var area = ButtonArea(h, o.CanMin || o.CanMax ? 3 : 1);
            bool showTitle = !area.IsEmpty;   // if Windows didn't say where the buttons are, leave the title bar alone
            if (showTitle)
            {
                o.Active = Native.GetForegroundWindow() == h;
                // 1995 buttons were 16x14 on a 18-pixel title bar: make them as big, next to the Windows 11 title bar, as they
                // were next to the 1995 one (Windows 11's bar is much taller, so pixel-for-pixel copies looked tiny)
                o.SetScale(Math.Max(Look.S, ((area.Height + o.Extra) * 3 / 4 + 7) / 14));
                o.Full = Prefs.Get("ClassicTitles", true) && StandardCaption(h, area);
                o.Bordered = showBorder;
                if (o.Full)
                    // the whole title bar, from the window's left edge to its right edge
                    o.Place(new Rectangle(fr.Left, fr.Top, fr.Width, Math.Max(area.Bottom - fr.Top, 18 * o.BarScale)));
                else
                {
                    // some apps draw their own, taller title bar: cover their buttons all the way down
                    if (o.Extra > 0) area.Height += o.Extra;
                    o.Place(area);
                }
            }
            else o.Hide2();
            if (showBorder) b.Place(fr, showTitle ? o.BarScale : Math.Max(Look.S, (dpi + 48) / 96), 8 * dpi / 96);
            else b.Hide2();

            // keep them directly above their window, title bar on top: windows on top of the app also cover them
            var chain = new List<Form>();
            if (showTitle) chain.Add(o);
            if (showBorder) chain.Add(b);
            KeepAbove(h, chain);
            if (showTitle) o.Show2();
            if (showBorder) b.Show2();
        }

        /// <summary>Puts the overlays straight above their window in the window stack (first one on top).</summary>
        void KeepAbove(IntPtr h, List<Form> chain)
        {
            if (chain.Count == 0) return;
            IntPtr below = h;
            bool right = true;
            for (int i = chain.Count - 1; i >= 0 && right; i--)
            {
                if (Native.GetWindow(below, GW_HWNDPREV) != chain[i].Handle) right = false;
                below = chain[i].Handle;
            }
            if (right) return;
            IntPtr prev = Native.GetWindow(h, GW_HWNDPREV);
            while (prev != IntPtr.Zero && ours.Contains(prev)) prev = Native.GetWindow(prev, GW_HWNDPREV);
            bool top = (Native.GetWindowLong(h, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) != 0;
            bool prevTop = prev != IntPtr.Zero && (Native.GetWindowLong(prev, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) != 0;
            IntPtr after = prev == IntPtr.Zero ? (top ? Native.HWND_TOPMOST : HWND_TOP) : (prevTop && !top ? HWND_TOP : prev);
            for (int i = 0; i < chain.Count; i++)
            {
                var f = chain[i];
                if (!top && (Native.GetWindowLong(f.Handle, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST) != 0)
                    Native.SetWindowPos(f.Handle, new IntPtr(-2), 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE); // HWND_NOTOPMOST
                Native.SetWindowPos(f.Handle, i == 0 ? after : chain[i - 1].Handle, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
        }

        /// <summary>True if Windows draws this window's title bar. Apps that draw their own (tabs or menus in the
        /// title bar, like Chrome or VS Code) only get the 1995 buttons, so nothing of theirs gets covered.</summary>
        static bool StandardCaption(IntPtr h, Rectangle area)
        {
            int style = Native.GetWindowLong(h, Native.GWL_STYLE);
            if ((style & WS_CAPTION) != WS_CAPTION) return false;
            string cls = Native.ClassOf(h);
            if (cls == "ApplicationFrameWindow" || cls == "Chrome_WidgetWin_1" || cls == "MozillaWindowClass") return false;
            var p = Point.Empty;
            if (!ClientToScreen(h, ref p)) return false;
            // the app's own content starts below Windows' title bar
            return p.Y >= area.Bottom - Look.P(2);
        }

        void SampleQueued()
        {
            if (toSample.Count == 0) return;
            IntPtr dc = GetDC(IntPtr.Zero);
            try
            {
                foreach (var h in toSample)
                {
                    Overlay o;
                    if (!overlays.TryGetValue(h, out o) || !o.Visible || o.Full) continue;
                    // the title bar just left of the buttons
                    var b = o.Bounds;
                    uint c = GetPixel(dc, b.Left - Look.P(3), b.Top + b.Height / 2);
                    if (c != 0xFFFFFFFF) o.SetBack(Color.FromArgb((int)(c & 0xFF), (int)((c >> 8) & 0xFF), (int)((c >> 16) & 0xFF)));
                    Border bd;
                    if (o.MeasurePeek() && borders.TryGetValue(h, out bd)) Sync(h, o, bd);
                }
            }
            finally { ReleaseDC(IntPtr.Zero, dc); toSample.Clear(); }
        }

        /// <summary>The little window with the three 1995 buttons.</summary>
        class Overlay : Form
        {
            readonly IntPtr target;
            public bool CanMin, CanMax, Maximized;
            public Bitmap AppIcon;
            bool full, activeNow = true;
            string title = "";
            public bool Full { get { return full; } set { if (full != value) { full = value; Invalidate(); } } }
            public bool Active { get { return activeNow; } set { if (activeNow != value) { activeNow = value; Invalidate(); } } }
            bool bordered;
            /// <summary>The 1995 frame around the whole window is showing: the title bar leaves the edges to it.</summary>
            public bool Bordered { get { return bordered; } set { if (bordered != value) { bordered = value; Invalidate(); } } }
            public void SetTitle(string t) { if (t == null) t = ""; if (t != title) { title = t; Invalidate(); } }
            Color back = Look.Face;
            int down = -1; bool inside;
            int bs = Look.S;
            Font titleFont;
            /// <summary>The pixel size of the 1995 drawing on this overlay (2 = every 1995 pixel is 2x2).</summary>
            public int BarScale { get { return bs; } }
            public void SetScale(int v)
            {
                if (v < 1) v = 1;
                if (v == bs && titleFont != null) return;
                bs = v;
                if (titleFont != null) titleFont.Dispose();
                titleFont = new Font("Microsoft Sans Serif", 11f * bs, FontStyle.Bold, GraphicsUnit.Pixel);
                Invalidate();
            }

            public Overlay(IntPtr target)
            {
                this.target = target;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                DoubleBuffered = true;
                BackColor = back;
                Size = new Size(1, 1);
                CreateHandle();
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.Style = unchecked((int)0x80000000); // WS_POPUP
                    cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                    return cp;
                }
            }
            protected override bool ShowWithoutActivation { get { return true; } }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = new IntPtr(Native.MA_NOACTIVATE); return; }
                base.WndProc(ref m);
            }

            public void Place(Rectangle r)
            {
                if (Bounds != r) { Native.SetWindowPos(Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE); Invalidate(); }
                else Invalidate();
            }
            public void Show2()
            {
                if (Visible) return;
                if (!full) { SampleNow(); MeasurePeek(); }
                Native.ShowWindow(Handle, Native.SW_SHOWNA); Visible = true;
            }
            /// <summary>Takes the colour of the app's title bar just left of the buttons, so the overlay blends in.</summary>
            void SampleNow()
            {
                IntPtr dc = GetDC(IntPtr.Zero);
                try
                {
                    var b = Bounds;
                    uint c = GetPixel(dc, b.Left - Look.P(3), b.Top + b.Height / 2);
                    if (c != 0xFFFFFFFF) SetBack(Color.FromArgb((int)(c & 0xFF), (int)((c >> 8) & 0xFF), (int)((c >> 16) & 0xFF)));
                }
                finally { ReleaseDC(IntPtr.Zero, dc); }
            }
            public void Hide2() { if (Visible) Visible = false; }
            /// <summary>Extra height below the area Windows reported, found by looking for the app's own buttons
            /// sticking out underneath (apps that draw a taller title bar of their own).</summary>
            public int Extra;
            int peekChecks;

            public bool MeasurePeek()
            {
                if (full || peekChecks >= 3 || !Native.IsWindows) return false;
                peekChecks++;
                var b = Bounds;
                if (b.Width <= 4 || b.Height <= 4) return false;
                int depth = Math.Max(Look.P(10), b.Height);
                try
                {
                    using (var bmp = new Bitmap(b.Width, depth))
                    {
                        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(b.Left, b.Bottom, 0, 0, bmp.Size);
                        int last = -1, gap = 0;
                        for (int y = 0; y < depth; y++)
                        {
                            int hits = 0;
                            for (int x = 0; x < b.Width; x++) if (Differs(bmp.GetPixel(x, y), back)) hits++;
                            // a cut-off button symbol: a few odd pixels in a row, not a line or the app's content
                            bool glyph = hits > 0 && hits < b.Width / 3;
                            if (glyph) { last = y; gap = 0; }
                            else if (last < 0) { if (y >= 2 || hits > 0) return false; }
                            else if (++gap >= 4) break;
                        }
                        if (last < 0) return false;
                        int add = Math.Min(last + 1 + 3 * Look.S, b.Height);
                        Extra += add;
                        Program.Log("The app's own caption buttons showed below the 1995 ones; covering " + add + " more pixels");
                        return true;
                    }
                }
                catch { return false; }
            }
            static bool Differs(Color a, Color b)
            {
                return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 90;
            }

            public void SetBack(Color c) { if (c != back) { back = c; BackColor = c; Invalidate(); } }

            /// <summary>The navy bar (full mode): inside a 3-pixel grey window edge.</summary>
            Rectangle Bar { get { int f = (bordered ? 1 : 3) * bs; return new Rectangle(f, f, Math.Max(0, ClientSize.Width - f * 2), Math.Max(0, ClientSize.Height - f)); } }
            Rectangle IconRect { get { var t = Bar; int sz = Math.Min(16 * bs, t.Height - 2 * bs); return new Rectangle(t.X + 2 * bs, t.Y + (t.Height - sz) / 2, sz, sz); } }

            Rectangle ButtonRect(int which)
            {
                int bw = 16 * bs, bh = 14 * bs;
                int y = (ClientSize.Height - bh) / 2;
                int x = ClientSize.Width - 6 * bs - bw;      // close
                if (full) { var t = Bar; bh = Math.Min(bh, t.Height - 2 * bs); bw = bh * 16 / 14; y = t.Y + (t.Height - bh) / 2; x = t.Right - 2 * bs - bw; }
                if (which == 2) return new Rectangle(x, y, bw, bh);
                if (!CanMin && !CanMax) return Rectangle.Empty;
                x -= 2 * bs + bw;
                if (which == 1) return new Rectangle(x, y, bw, bh);
                return new Rectangle(x - bw, y, bw, bh);
            }
            int ButtonAt(Point p)
            {
                for (int i = 0; i < 3; i++) { var r = ButtonRect(i); if (!r.IsEmpty && r.Contains(p)) return i; }
                return -1;
            }
            bool CanUse(int which) { return which == 2 || (which == 0 && CanMin) || (which == 1 && CanMax); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                if (full) PaintTitle(g);
                else using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
                for (int i = 0; i < 3; i++)
                {
                    var r = ButtonRect(i);
                    if (r.IsEmpty) continue;
                    Window95.PaintCaptionButton(e.Graphics, r, i, down == i && inside, Maximized, CanUse(i), bs);
                }
            }

            void PaintTitle(Graphics g)
            {
                var all = ClientRectangle;
                using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, all);
                int s = bs;
                if (!bordered)
                {
                using (var l = new SolidBrush(Look.Light)) { g.FillRectangle(l, 0, 0, all.Width, s); g.FillRectangle(l, 0, 0, s, all.Height); }
                using (var w = new SolidBrush(Look.White)) { g.FillRectangle(w, s, s, all.Width - 2 * s, s); g.FillRectangle(w, s, s, s, all.Height); }
                using (var d = new SolidBrush(Look.Dark)) g.FillRectangle(d, all.Width - s, 0, s, all.Height);
                using (var sh = new SolidBrush(Look.Shadow)) g.FillRectangle(sh, all.Width - 2 * s, s, s, all.Height);
                }
                var t = Bar;
                if (t.Width <= 0 || t.Height <= 0) return;
                bool on = activeNow;
                if (Prefs.Get("Gradient", false))
                    using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(t, on ? Look.Navy : Look.Shadow, on ? Look.NavyLight : Look.Face, 0f)) g.FillRectangle(b, t);
                else
                    using (var b = new SolidBrush(on ? Look.Navy : Look.Shadow)) g.FillRectangle(b, t);
                int tx = t.X + 3 * bs;
                if (AppIcon != null)
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(AppIcon, IconRect);
                    tx = IconRect.Right + 3 * bs;
                }
                int right = t.Right;
                for (int i = 0; i < 3; i++) { var br = ButtonRect(i); if (!br.IsEmpty) right = Math.Min(right, br.X); }
                Look.Text(g, title, titleFont ?? Look.Bold, on ? Color.White : Look.Face, new Rectangle(tx, t.Y, Math.Max(0, right - tx - s), t.Height),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (full && e.Button == MouseButtons.Left && IconRect.Contains(e.Location))
                {
                    // the 1995 window menu lives behind the icon; double-click it to close
                    if (e.Clicks >= 2) Command(Native.SC_CLOSE); else ShowSystemMenu();
                    return;
                }
                int b = ButtonAt(e.Location);
                if (e.Button == MouseButtons.Right) { ShowSystemMenu(); return; }
                if (e.Button != MouseButtons.Left) return;
                if (b >= 0 && CanUse(b)) { down = b; inside = true; Capture = true; Invalidate(); return; }
                // the empty part works like the title bar: drag to move, double-click to maximize
                if (e.Clicks >= 2) { Command(Native.IsZoomed(target) ? Native.SC_RESTORE : Native.SC_MAXIMIZE); return; }
                Native.Activate(target);
                // Windows only lets a window's own program start its move loop, so Retro95 moves the window itself
                dragging = true; dragMoved = false;
                dragStart = Cursor.Position;
                Native.RECT wr; GetWindowRect(target, out wr);
                dragFrom = new Point(wr.Left, wr.Top);
                Capture = true;
            }

            bool dragging, dragMoved;
            Point dragStart, dragFrom;

            void DragTo(Point p)
            {
                if (!dragMoved)
                {
                    if (Math.Abs(p.X - dragStart.X) < SystemInformation.DragSize.Width && Math.Abs(p.Y - dragStart.Y) < SystemInformation.DragSize.Height) return;
                    dragMoved = true;
                    if (Native.IsZoomed(target))
                    {
                        // a maximized window comes off the top of the screen at its normal size, still under the mouse
                        Native.RECT before; GetWindowRect(target, out before);
                        double fx = before.Right > before.Left ? (double)(dragStart.X - before.Left) / (before.Right - before.Left) : 0.5;
                        Native.ShowWindow(target, Native.SW_RESTORE);
                        Native.RECT after; GetWindowRect(target, out after);
                        int w = after.Right - after.Left;
                        dragFrom = new Point(dragStart.X - (int)(w * fx), before.Top);
                    }
                }
                int x = dragFrom.X + p.X - dragStart.X, y = dragFrom.Y + p.Y - dragStart.Y;
                // never lose the title bar above the top of the screen
                var wa = Screen.FromPoint(p).WorkingArea;
                if (y < wa.Top) y = wa.Top;
                Native.SetWindowPos(target, IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | 0x4000); // SWP_ASYNCWINDOWPOS
            }

            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                base.OnMouseCaptureChanged(e);
                if (!Capture) dragging = false;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (dragging) { DragTo(Cursor.Position); return; }
                if (down < 0) return;
                bool now = ButtonRect(down).Contains(e.Location);
                if (now != inside) { inside = now; Invalidate(); }
            }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (dragging) { if (dragMoved) DragTo(Cursor.Position); dragging = false; Capture = false; return; }
                if (down < 0) return;
                int b = down; bool hit = inside;
                down = -1; inside = false; Capture = false; Invalidate();
                if (!hit) return;
                if (b == 0) Command(Native.SC_MINIMIZE);
                else if (b == 1) Command(Native.IsZoomed(target) ? Native.SC_RESTORE : Native.SC_MAXIMIZE);
                else Command(Native.SC_CLOSE);
            }

            void Command(int sc)
            {
                if (sc == Native.SC_MAXIMIZE) Sounds.Play("maximize"); else if (sc == Native.SC_RESTORE) Sounds.Play("restore");
                if (Native.PostMessage(target, Native.WM_SYSCOMMAND, new IntPtr(sc), IntPtr.Zero)) return;
                // some windows ignore posted commands from other programs
                if (sc == Native.SC_CLOSE) Native.PostMessage(target, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                else Native.ShowWindowAsync(target, sc == Native.SC_MINIMIZE ? Native.SW_MINIMIZE : sc == Native.SC_MAXIMIZE ? Native.SW_MAXIMIZE : Native.SW_RESTORE);
            }

            void ShowSystemMenu()
            {
                var p = Cursor.Position;
                Native.Activate(target);
                Native.PostMessage(target, 0x313, IntPtr.Zero, new IntPtr((p.Y << 16) | (p.X & 0xFFFF))); // the window's own system menu
            }
        }
            /// <summary>The 1995 window frame around another app's window: grey, raised, four pixels wide, square corners.
        /// It sits mostly just outside the window and lets every click through, so the app can still be resized by its edges.</summary>
        internal class Border : Form
        {
            [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
            int bs = 1;
            Rectangle placed;

            public Border()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Look.Face;
                Size = new Size(1, 1);
                CreateHandle();
                SetLayeredWindowAttributes(Handle, 0, 255, 2); // LWA_ALPHA: fully solid, but clicks pass through
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.Style = unchecked((int)0x80000000); // WS_POPUP
                    cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x80000 | 0x20; // WS_EX_LAYERED | WS_EX_TRANSPARENT
                    return cp;
                }
            }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = new IntPtr(Native.MA_NOACTIVATE); return; }
                if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; } // WM_NCHITTEST: HTTRANSPARENT
                base.WndProc(ref m);
            }

            /// <summary>Frames the window's visible rectangle; scale = size of a 1995 pixel; radius = Windows 11's corner rounding.</summary>
            public void Place(Rectangle frame, int scale, int radius)
            {
                int outside = 3 * scale;
                var r = Rectangle.Inflate(frame, outside, outside);
                if (r == placed && scale == bs) return;
                bool resized = r.Size != placed.Size || scale != bs;
                placed = r; bs = scale;
                if (resized)
                {
                    // a ring: everything except the window's own (rounded) inside, so its square corners fill the round ones
                    var inner = new Rectangle(outside + scale, outside + scale, frame.Width - 2 * scale, frame.Height - 2 * scale);
                    var reg = new Region(new Rectangle(0, 0, r.Width, r.Height));
                    if (inner.Width > 0 && inner.Height > 0)
                        using (var path = Rounded(inner, Math.Max(0, radius - scale))) reg.Exclude(path);
                    var old = Region;
                    Region = reg;
                    if (old != null) old.Dispose();
                }
                Native.SetWindowPos(Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
                if (resized) Invalidate();
            }

            static System.Drawing.Drawing2D.GraphicsPath Rounded(Rectangle r, int rad)
            {
                var p = new System.Drawing.Drawing2D.GraphicsPath();
                if (rad <= 0) { p.AddRectangle(r); return p; }
                int d = rad * 2;
                p.AddArc(r.X, r.Y, d, d, 180, 90);
                p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                p.CloseFigure();
                return p;
            }

            public void Show2() { if (!Visible) { Native.ShowWindow(Handle, Native.SW_SHOWNA); Visible = true; } }
            public void Hide2() { if (Visible) Visible = false; }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var all = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
                using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, all);
                Look.Ring(g, all, Look.Light, Look.Dark, bs);
                Look.Ring(g, Rectangle.Inflate(all, -bs, -bs), Look.White, Look.Shadow, bs);
            }
        }
    }
}
