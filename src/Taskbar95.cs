// Retro95 - the taskbar: Start button, one button per open window, and the tray with the clock.
// It replaces the Windows 11 taskbar (hidden while Retro95 runs) and reserves its strip of the screen.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Retro95
{
    internal class Taskbar : Form
    {
        readonly Shell shell;
        readonly Timer timer = new Timer { Interval = 400 };
        readonly ToolTip tip = new ToolTip { InitialDelay = 500, ReshowDelay = 100 };
        readonly List<Task> tasks = new List<Task>();
        readonly Dictionary<IntPtr, Image> iconCache = new Dictionary<IntPtr, Image>();
        bool appBar;
        bool startDown;
        int pressedTask = -1;
        string clockText = "";
        IntPtr lastForeground;
        Rectangle startRect, trayRect, clockRect, volumeRect, peekRect, networkRect, batteryRect;
        readonly List<TrayIcon> shownIcons = new List<TrayIcon>();
        bool skipUp;
        float volLevel; bool volMuted, volKnown; int volBand = -3;
        bool autoHidden;

        class Task { public IntPtr Hwnd; public string Title; public Rectangle Bounds; public string Group; }
        /// <summary>A button on the taskbar: one window, or a program's windows stacked together.</summary>
        class TaskButton
        {
            public List<Task> Members = new List<Task>(); public Rectangle Bounds; public string Title;
            public bool Stack { get { return Members.Count > 1; } }
            public bool Has(IntPtr h) { foreach (var t in Members) if (t.Hwnd == h) return true; return false; }
        }
        readonly List<TaskButton> buttons = new List<TaskButton>();

        /// <summary>For screenshots and tests: pretend these windows are open ("title|group").</summary>
        internal void FakeTasks(params string[] items)
        {
            timer.Stop();
            tasks.Clear();
            for (int i = 0; i < items.Length; i++)
            {
                var p = items[i].Split('|');
                tasks.Add(new Task { Hwnd = (IntPtr)(1000 + i), Title = p[0], Group = p.Length > 1 ? p[1] : "g" + i });
            }
            MakeButtons(); Layout2(); Invalidate();
        }
        internal int ButtonCount { get { return buttons.Count; } }
        readonly Dictionary<IntPtr, string> groupCache = new Dictionary<IntPtr, string>();

        /// <summary>Builds the buttons from the windows: a program with 2 or more windows gets one stacked button,
        /// where its first window was.</summary>
        void MakeButtons()
        {
            buttons.Clear();
            bool stack = TaskGroups.On;
            var byGroup = new Dictionary<string, TaskButton>();
            foreach (var t in tasks)
            {
                if (t.Group == null)
                {
                    string g;
                    if (!groupCache.TryGetValue(t.Hwnd, out g)) { g = TaskGroups.Key(t.Hwnd) ?? ("hwnd:" + t.Hwnd); groupCache[t.Hwnd] = g; }
                    t.Group = g;
                }
                TaskButton b;
                if (stack && byGroup.TryGetValue(t.Group, out b)) { b.Members.Add(t); continue; }
                b = new TaskButton();
                b.Members.Add(t);
                byGroup[t.Group] = b;
                buttons.Add(b);
            }
            foreach (var b in buttons)
                b.Title = b.Stack ? TaskGroups.Name(b.Members[0].Group, b.Members.ConvertAll(m => m.Title ?? "")) : b.Members[0].Title;
        }

        /// <summary>How many rows of window buttons (drag the taskbar's top edge, like 1995): 1 to 4.</summary>
        public int Rows { get { return Math.Max(1, Math.Min(4, Prefs.Get("TaskbarRows", 1))); } }
        public int BarHeight { get { return Look.P(4 + 24 * Rows); } }
        bool sizing;          // dragging the top edge
        int RowH { get { return Look.P(24); } }

        public Taskbar(Shell s)
        {
            shell = s;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Look.Face;
            Font = Look.UI;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            Text = "Retro95 Taskbar";
            PlaceOnScreen();
            timer.Tick += delegate { Refresh2(); };
            Action changed = delegate { if (!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)delegate { Layout2(); Invalidate(); }); };
            Notices.Changed += changed;
            Disposed += delegate { Notices.Changed -= changed; };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        void PlaceOnScreen()
        {
            var sb = Screen.PrimaryScreen.Bounds;
            Bounds = new Rectangle(sb.X, sb.Bottom - BarHeight, sb.Width, BarHeight);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.SquareCorners(Handle);
            RegisterAppBar();
            Refresh2();
            timer.Start();
        }

        // ---- the app bar: tells Windows to keep maximized windows above the taskbar ----
        int callbackMsg;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);

        void RegisterAppBar()
        {
            if (!Native.IsWindows) return;
            try
            {
                callbackMsg = RegisterWindowMessage("Retro95AppBar");
                var abd = new Native.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Native.APPBARDATA)), hWnd = Handle, uCallbackMessage = callbackMsg };
                Native.SHAppBarMessage(Native.ABM_NEW, ref abd);
                appBar = true;
                SetAppBarPos();
            }
            catch { }
        }
        void SetAppBarPos()
        {
            if (!appBar) { PlaceOnScreen(); return; }
            var sb = Screen.PrimaryScreen.Bounds;
            int reserve = Prefs.Get("AutoHide", false) ? Look.S * 2 : BarHeight;
            var abd = new Native.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Native.APPBARDATA)), hWnd = Handle, uEdge = Native.ABE_BOTTOM };
            abd.rc.Left = sb.Left; abd.rc.Right = sb.Right; abd.rc.Bottom = sb.Bottom; abd.rc.Top = sb.Bottom - reserve;
            Native.SHAppBarMessage(Native.ABM_QUERYPOS, ref abd);
            abd.rc.Top = abd.rc.Bottom - reserve;
            Native.SHAppBarMessage(Native.ABM_SETPOS, ref abd);
            lastSetPos = DateTime.Now;
            FixWorkArea(sb, reserve);
            PlaceOnScreen();
        }
        DateTime lastSetPos = DateTime.MinValue, lastWorkFix = DateTime.MinValue;
        readonly List<DateTime> workFixes = new List<DateTime>();

        /// <summary>Makes the work area end at our bar if Windows left it somewhere else, but never fights:
        /// at most once every few seconds, and not at all after a few tries in a row (that would make windows jump).</summary>
        void FixWorkArea(Rectangle sb, int reserve)
        {
            var r = new Native.RECT();
            IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(r));
            try
            {
                Marshal.StructureToPtr(r, p, false);
                if (!Native.SystemParametersInfo(Native.SPI_GETWORKAREA, 0, p, 0)) return;
                r = (Native.RECT)Marshal.PtrToStructure(p, typeof(Native.RECT));
            }
            finally { Marshal.FreeHGlobal(p); }
            int want = sb.Bottom - reserve;
            if (r.Bottom == want && r.Top == sb.Top && r.Left == sb.Left && r.Right == sb.Right) return;
            if ((DateTime.Now - lastWorkFix).TotalSeconds < 5) return;
            workFixes.RemoveAll(t => (DateTime.Now - t).TotalSeconds > 60);
            if (workFixes.Count >= 3) return;   // Windows keeps changing it back: leave it alone
            workFixes.Add(DateTime.Now);
            lastWorkFix = DateTime.Now;
            Program.Log("Work area was " + r.ToRect() + "; setting its bottom to " + want);
            var wa = new Native.RECT { Left = sb.Left, Top = sb.Top, Right = sb.Right, Bottom = want };
            Native.SystemParametersInfo(Native.SPI_SETWORKAREA, 0, ref wa, Native.SPIF_SENDCHANGE);
        }

        public void RemoveAppBar()
        {
            if (!appBar) return;
            appBar = false;
            try
            {
                var abd = new Native.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Native.APPBARDATA)), hWnd = Handle };
                Native.SHAppBarMessage(Native.ABM_REMOVE, ref abd);
            }
            catch { }
        }
        public void Reload() { iconCache.Clear(); MakeButtons(); SetAppBarPos(); Layout2(); Invalidate(); }

        /// <summary>True if this window has a button on the taskbar.</summary>
        public bool HasTask(IntPtr h) { foreach (var t in tasks) if (t.Hwnd == h) return true; return false; }

        /// <summary>The window's taskbar button, on the screen (or where a new button would go).</summary>
        public Rectangle TaskButtonOnScreen(IntPtr h)
        {
            if (!IsHandleCreated || !Visible) return Rectangle.Empty;
            foreach (var t in tasks) if (t.Hwnd == h && !t.Bounds.IsEmpty) return RectangleToScreen(t.Bounds);
            var r = new Rectangle(startRect.Right + Look.P(4), Look.P(4), Look.P(160), Height - Look.P(6));
            if (tasks.Count > 0) { var last = tasks[tasks.Count - 1].Bounds; r.X = last.Right + Look.P(3); r.Width = last.Width; }
            return RectangleToScreen(r);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = (IntPtr)Native.MA_NOACTIVATE; return; }
            if (callbackMsg != 0 && m.Msg == callbackMsg && m.WParam.ToInt32() == Native.ABN_POSCHANGED)
            {
                // our own changes come back as this notice too: answering those would start a loop
                if ((DateTime.Now - lastSetPos).TotalSeconds > 1) BeginInvoke((MethodInvoker)SetAppBarPos);
                return;
            }
            if (m.Msg == 0x7E /* WM_DISPLAYCHANGE */) BeginInvoke((MethodInvoker)SetAppBarPos);
            base.WndProc(ref m);
        }

        // ---- keeping up with the open windows ----
        void Refresh2()
        {
            string c = DateTime.Now.ToString("h:mm tt");
            bool changed = c != clockText;
            clockText = c;

            var fg = Native.IsWindows ? Native.GetForegroundWindow() : IntPtr.Zero;
            var wins = Native.TaskWindows(shell.IsShellWindow);
            if (wins.Count != tasks.Count) changed = true;
            var old = new Dictionary<IntPtr, Task>();
            foreach (var t in tasks) old[t.Hwnd] = t;
            // keep the order windows were first seen in (like the real taskbar), new ones at the end
            var next = new List<Task>();
            var set = new HashSet<IntPtr>(wins);
            foreach (var t in tasks) if (set.Contains(t.Hwnd)) next.Add(t);
            foreach (var h in wins) if (!old.ContainsKey(h)) { next.Add(new Task { Hwnd = h }); changed = true; }
            foreach (var t in next)
            {
                string title = Native.Title(t.Hwnd);
                if (title != t.Title) { t.Title = title; changed = true; }
            }
            foreach (var h in new List<IntPtr>(iconCache.Keys)) if (!set.Contains(h)) { iconCache.Remove(h); }
            foreach (var h in new List<IntPtr>(groupCache.Keys)) if (!set.Contains(h)) { groupCache.Remove(h); }
            tasks.Clear(); tasks.AddRange(next);
            if (fg != lastForeground) { lastForeground = fg; changed = true; }

            // the speaker icon shows the volume and mute, so look whether either changed
            if (Native.IsWindows)
            {
                float v; bool m;
                bool k = Audio.Get(out v, out m);
                int band = !k ? -1 : m ? -2 : v <= 0.001f ? 0 : v < 0.34f ? 1 : v < 0.67f ? 2 : 3;
                if (band != volBand) { volBand = band; Invalidate(volumeRect); }
                volKnown = k; volLevel = v; volMuted = m;
            }

            if (Prefs.Get("AutoHide", false)) AutoHideStep();
            else KeepInPlace();
            if (changed) { MakeButtons(); Layout2(); Invalidate(); }
        }

        int keepTick, fixes;
        /// <summary>Puts the bar back at the bottom of the screen, visible and on top, if anything moved or hid it.</summary>
        void KeepInPlace()
        {
            if (!Native.IsWindows) return;
            var sb = Screen.PrimaryScreen.Bounds;
            var want = new Rectangle(sb.X, sb.Bottom - BarHeight, sb.Width, BarHeight);
            bool moved = Bounds != want, hidden = !Native.IsWindowVisible(Handle);
            if (moved || hidden)
            {
                if (++fixes <= 20) Program.Log("Taskbar was " + (hidden ? "hidden" : "at " + Bounds) + "; putting it back at " + want);
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, want.X, want.Y, want.Width, want.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
                if (!Visible) Visible = true;
            }
            else if (++keepTick % 5 == 0)
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }

        void AutoHideStep()
        {
            var sb = Screen.PrimaryScreen.Bounds;
            bool near = Cursor.Position.Y >= sb.Bottom - Look.P(3) || Bounds.Contains(Cursor.Position) || shell.StartMenuOpen;
            if (near && autoHidden) { autoHidden = false; Top = sb.Bottom - BarHeight; }
            else if (!near && !autoHidden) { autoHidden = true; Top = sb.Bottom - Look.S * 2; }
        }

        Image TaskIcon(IntPtr h)
        {
            Image ic;
            if (iconCache.TryGetValue(h, out ic)) return ic;
            ic = Icons.Era(Native.WindowIcon(h, Look.S >= 2), 16);
            if (ic == null)
            {
                try
                {
                    uint pid; Native.GetWindowThreadProcessId(h, out pid);
                    var p = Process.GetProcessById((int)pid);
                    ic = Icons.Era(Native.ShellIcon(p.MainModule.FileName, Look.S >= 2, false), 16);
                }
                catch { }
            }
            iconCache[h] = ic;
            return ic;
        }

        static bool HasBattery
        {
            get
            {
                var st = SystemInformation.PowerStatus.BatteryChargeStatus;
                return (st & BatteryChargeStatus.NoSystemBattery) == 0 && st != BatteryChargeStatus.Unknown;
            }
        }

        void Layout2()
        {
            int h = Height;
            startRect = new Rectangle(Look.P(2), Look.P(4), Look.P(54), Math.Min(h, BarHeight) > Look.P(28) ? Look.P(22) : h - Look.P(6));
            startRect = Skin.StartRect(startRect, Math.Min(h, Look.P(28)), Look.S);
            int unseen = Notices.Unseen;
            int clockW = Text95.Measure(clockText, Look.UI).Width + Look.P(10) + (unseen > 0 ? Text95.Measure(Badge(unseen), Look.UI).Width + Look.P(8) : 0);
            bool peek = Prefs.Get("ReplaceTaskbar", true) && Native.IsWindows;
            bool controls = Native.IsWindows;
            bool battery = controls && HasBattery && Prefs.Get("TrayBattery", true);
            int step = Look.P(20);
            // the background programs' icons, as many as fit in a third of the bar
            shownIcons.Clear();
            var tray = shell != null ? shell.Tray : null;
            if (tray != null)
                foreach (var ic in tray.Icons) if (!ic.Hidden && ic.Image != null) shownIcons.Add(ic);
            int fixedW = clockW + Look.P(6) + (peek ? Look.P(14) : 0) + step * (1 + (controls ? 1 : 0) + (battery ? 1 : 0));
            int room = Math.Max(0, (Width / 3 - fixedW) / step);
            if (shownIcons.Count > room) shownIcons.RemoveRange(0, shownIcons.Count - room);   // keep the newest
            int trayW = fixedW + shownIcons.Count * step;
            trayRect = new Rectangle(Width - trayW - Look.P(2), Look.P(4), trayW, h - Look.P(6));
            int top = Math.Min(trayRect.Height, Look.P(22));      // with more rows, the tray's icons stay in the top row
            peekRect = peek ? new Rectangle(trayRect.X + Look.P(2), trayRect.Y + Look.P(2), Look.P(12), trayRect.Height - Look.P(4)) : Rectangle.Empty;
            int ix = trayRect.X + Look.P(4) + (peek ? Look.P(14) : 0);
            int iy = trayRect.Y + (top - Look.P(16)) / 2;
            foreach (var ic in shownIcons) { ic.Bounds = new Rectangle(ix, iy, Look.P(16), Look.P(16)); ix += step; }
            networkRect = controls ? new Rectangle(ix, iy, Look.P(16), Look.P(16)) : Rectangle.Empty; if (controls) ix += step;
            batteryRect = battery ? new Rectangle(ix, iy, Look.P(16), Look.P(16)) : Rectangle.Empty; if (battery) ix += step;
            volumeRect = new Rectangle(ix, iy, Look.P(16), Look.P(16));
            clockRect = new Rectangle(trayRect.Right - clockW, trayRect.Y, clockW - Look.P(2), top);
            int x0 = startRect.Right + Look.P(4), x1 = trayRect.X - Look.P(4);
            int rows = Math.Max(1, (h - Look.P(4)) / RowH);
            int n = Math.Max(1, buttons.Count);
            int perRow = Math.Max(1, (n + rows - 1) / rows);
            int w = Math.Min(Look.P(160), (x1 - x0) / perRow - Look.P(3));
            w = Math.Max(Look.P(24), w);
            int bh = rows == 1 ? h - Look.P(6) : Look.P(22);
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].Bounds = new Rectangle(x0 + (i % perRow) * (w + Look.P(3)), Look.P(4) + (i / perRow) * RowH, w, bh);
                foreach (var t in buttons[i].Members) t.Bounds = buttons[i].Bounds;
            }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Layout2(); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int s = Look.S;
            bool modern = Skin.Modern;
            bool sd = startDown || (shell != null && shell.StartMenuOpen);
            var logo = Icons.Get("logo", false);
            if (modern)
            {
                Skin.Bar(g, ClientRectangle, s);
                Skin.StartButton(g, startRect, sd, logo, s);
            }
            else
            {
                using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, ClientRectangle);
                // top edge: light grey then white, like the 1995 taskbar
                using (var b = new SolidBrush(Look.Light)) g.FillRectangle(b, 0, 0, Width, s);
                using (var b = new SolidBrush(Look.White)) g.FillRectangle(b, 0, s, Width, s);

                // Start button
                if (sd) Look.Pressed(g, startRect); else Look.Raised(g, startRect);
                int o = sd ? s : 0;
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(logo, new Rectangle(startRect.X + Look.P(3) + o, startRect.Y + (startRect.Height - logo.Height) / 2 + o, logo.Width, logo.Height));
                Look.Text(g, "Start", Look.Bold, Color.Black, new Rectangle(startRect.X + Look.P(21) + o, startRect.Y + o, startRect.Width - Look.P(21), startRect.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                if (sd) Look.Focus(g, Rectangle.Inflate(startRect, -Look.P(3), -Look.P(3)));
            }
            var ink = Skin.BarText;

            // window buttons
            var fg = lastForeground;
            for (int i = 0; i < buttons.Count; i++)
            {
                var bt = buttons[i]; var t = bt.Members[0]; var r = bt.Bounds;
                bool on = bt.Has(fg) || pressedTask == i;
                if (modern) Skin.TaskButton(g, r, on, s);
                else if (on)
                {
                    using (var d = Look.Dither(Look.White, Look.Face)) g.FillRectangle(d, Rectangle.Inflate(r, -2 * s, -2 * s));
                    Look.Pressed(g, r);
                }
                else Look.Raised(g, r);
                int oo = on && !modern ? s : 0;
                var ic = TaskIcon(t.Hwnd);
                int isz = Look.P(16);
                var ir = new Rectangle(r.X + Look.P(4) + oo, r.Y + (r.Height - isz) / 2 + oo, isz, isz);
                if (ic != null) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(ic, ir); }
                else g.DrawImage(Icons.Get("app", false), ir);
                var tr = new Rectangle(ir.Right + Look.P(3), r.Y + oo, r.Right - ir.Right - Look.P(6), r.Height);
                if (bt.Stack)
                {
                    // the number of windows on the icon's corner, and a small arrow at the right: click for the list
                    string count = bt.Members.Count.ToString();
                    var cs = Text95.Measure(count, Look.UI);
                    var badge = new Rectangle(ir.Right - Look.P(4), ir.Bottom - cs.Height + Look.P(2), cs.Width + Look.P(3), cs.Height - Look.P(1));
                    using (var bb = new SolidBrush(Look.Navy)) g.FillRectangle(bb, badge);
                    Look.Text(g, count, Look.UI, Color.White, badge, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    tr.X = badge.Right + Look.P(3); tr.Width = r.Right - tr.X - Look.P(14);
                    Look.Arrow(g, ink, r.Right - Look.P(8) + oo, r.Y + r.Height / 2 + oo, 3, 'd');
                }
                if (tr.Width > Look.P(8))
                    Look.Text(g, bt.Title, on ? Look.Bold : Look.UI, ink, tr, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }

            // tray
            if (modern) Skin.Tray(g, new Rectangle(trayRect.X, 0, Width - trayRect.X, Height), s);
            else Look.Thin(g, trayRect);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Default;
            foreach (var ic in shownIcons)
                if (ic.Image != null) try { g.DrawImage(ic.Image, ic.Bounds); } catch { }
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            if (!networkRect.IsEmpty) Skin.Light(g, networkRect, TrayArt.Network);
            if (!batteryRect.IsEmpty) Skin.Light(g, batteryRect, TrayArt.Battery);
            if (Native.IsWindows) Skin.Light(g, volumeRect, (gg, rr) => TrayArt.Speaker(gg, rr, volLevel, volMuted, volKnown));
            else g.DrawImage(Icons.Get("sound", false), volumeRect);
            if (!peekRect.IsEmpty) Look.Arrow(g, ink, peekRect.X + peekRect.Width / 2, peekRect.Y + peekRect.Height / 2, 4, 'l');
            var cr = clockRect;
            int unseen = Notices.Unseen;
            if (unseen > 0)
            {
                // new messages: a small count in front of the time (click the clock to read them)
                string n = Badge(unseen);
                var ns = Text95.Measure(n, Look.UI);
                var badge = new Rectangle(cr.X + Look.P(3), cr.Y + (cr.Height - ns.Height) / 2, ns.Width + Look.P(4), ns.Height);
                using (var bb = new SolidBrush(Look.Navy)) g.FillRectangle(bb, badge);
                Look.Text(g, n, Look.UI, Color.White, badge, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                cr = new Rectangle(badge.Right, cr.Y, cr.Right - badge.Right, cr.Height);
            }
            Look.Text(g, clockText, Look.UI, ink, cr, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
        static string Badge(int n) { return n > 9 ? "9+" : n.ToString(); }

        int TaskAt(Point p) { for (int i = 0; i < buttons.Count; i++) if (buttons[i].Bounds.Contains(p)) return i; return -1; }
        TrayIcon TrayAt(Point p)
        {
            foreach (var ic in shownIcons) if (Rectangle.Inflate(ic.Bounds, Look.P(2), Look.P(3)).Contains(p)) return ic;
            return null;
        }
        bool ControlAt(Point p)
        {
            return (!networkRect.IsEmpty && Rectangle.Inflate(networkRect, Look.P(2), Look.P(3)).Contains(p))
                || (!batteryRect.IsEmpty && Rectangle.Inflate(batteryRect, Look.P(2), Look.P(3)).Contains(p));
        }

        /// <summary>The tray changed (a program added, changed or removed its icon).</summary>
        public void TrayChanged()
        {
            if (IsDisposed) return;
            Layout2(); Invalidate();
        }
        int hoverTip = -2;

        bool OnTopEdge(Point p) { return p.Y < Look.P(4) && !autoHidden; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (sizing)
            {
                var sb = Screen.PrimaryScreen.Bounds;
                int want = (sb.Bottom - Cursor.Position.Y - Look.P(4) + RowH / 2) / RowH;
                want = Math.Max(1, Math.Min(Math.Min(4, (sb.Height / 2) / RowH), want));
                if (want != Rows) { Prefs.Set("TaskbarRows", want); SetAppBarPos(); Layout2(); Invalidate(); }
                return;
            }
            Cursor = OnTopEdge(e.Location) ? Cursors.SizeNS : Cursors.Default;
            int i = TaskAt(e.Location);
            var ti = TrayAt(e.Location);
            int key = i >= 0 ? i : clockRect.Contains(e.Location) ? -10 : ti != null ? -100 - shownIcons.IndexOf(ti)
                : ControlAt(e.Location) ? -12 : volumeRect.Contains(e.Location) ? -13 : -1;
            if (ti != null) TrayHost.Send(ti, 0x200, PointToScreen(e.Location));   // WM_MOUSEMOVE: some programs update their tip
            if (key == hoverTip) return;
            hoverTip = key;
            if (ti != null) { tip.SetToolTip(this, ti.Tip); return; }
            if (key == -12) { tip.SetToolTip(this, HasBattery ? string.Format("{0}% battery - click for Wi-Fi, Bluetooth and more", (int)Math.Round(SystemInformation.PowerStatus.BatteryLifePercent * 100)) : "Wi-Fi, Bluetooth and more"); return; }
            if (key == -13) { float v; bool m; tip.SetToolTip(this, Audio.Get(out v, out m) ? (m ? "Volume: muted" : "Volume: " + (int)Math.Round(v * 100) + "%") : "Volume"); return; }
            if (i >= 0 && buttons[i].Stack) tip.SetToolTip(this, buttons[i].Title + " (" + buttons[i].Members.Count + " windows)");
            else if (i >= 0 && Text95.Measure(buttons[i].Title ?? "", Look.Bold).Width > buttons[i].Bounds.Width - Look.P(26)) tip.SetToolTip(this, buttons[i].Title);
            else if (key == -10) tip.SetToolTip(this, DateTime.Now.ToString("dddd, MMMM d, yyyy") + "\nClick for notifications, double-click for the date and time");
            else if (peekRect.Contains(e.Location)) { hoverTip = -11; tip.SetToolTip(this, "Show the Windows 11 tray (Wi-Fi, battery, hidden icons)"); }
            else tip.SetToolTip(this, "");
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && OnTopEdge(e.Location)) { sizing = true; Capture = true; return; }
            if (e.Button == MouseButtons.Left && startRect.Contains(e.Location))
            {
                if (shell.StartMenuOpen) { shell.CloseStartMenu(); return; }
                startDown = true; Invalidate(); Update();
                shell.ShowStartMenu();
                startDown = false; Invalidate();
                return;
            }
            int i = TaskAt(e.Location);
            if (i >= 0 && e.Button == MouseButtons.Left) { pressedTask = i; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (sizing) { sizing = false; Capture = false; SetAppBarPos(); return; }
            var ti = TrayAt(e.Location);
            if (skipUp) { skipUp = false; if (ti != null || volumeRect.Contains(e.Location) || clockRect.Contains(e.Location)) return; }
            if (ti != null)
            {
                TrayHost.Click(ti, e.Button, false, PointToScreen(e.Location));
                return;
            }
            if (e.Button == MouseButtons.Left && clockRect.Contains(e.Location)) { ControlCenter.Close(); VolumePopup.CloseIt(); NotificationsPopup.Toggle(this, RectangleToScreen(clockRect)); return; }
            if (e.Button == MouseButtons.Left && volumeRect.Contains(e.Location)) { ControlCenter.Close(); NotificationsPopup.CloseIt(); VolumePopup.Toggle(this, RectangleToScreen(volumeRect)); return; }
            if (e.Button == MouseButtons.Left && ControlAt(e.Location)) { VolumePopup.CloseIt(); NotificationsPopup.CloseIt(); ControlCenter.Toggle(this); return; }
            int i = TaskAt(e.Location);
            int was = pressedTask; pressedTask = -1; Invalidate();
            if (e.Button == MouseButtons.Left && i >= 0 && i == was) { if (buttons[i].Stack) StackMenu(buttons[i], false); else ClickTask(buttons[i].Members[0]); }
            else if (e.Button == MouseButtons.Right && i >= 0) { if (buttons[i].Stack) StackMenu(buttons[i], true); else TaskMenu(buttons[i].Members[0], PointToScreen(e.Location)); }
            else if (e.Button == MouseButtons.Right && startRect.Contains(e.Location)) StartButtonMenu(PointToScreen(e.Location));
            else if (e.Button == MouseButtons.Right && i < 0) BarMenu(PointToScreen(e.Location));
            else if (e.Button == MouseButtons.Left && peekRect.Contains(e.Location)) shell.PeekWindowsTaskbar();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            var ti = TrayAt(e.Location);
            if (ti != null) { if (e.Button == MouseButtons.Left) { skipUp = true; TrayHost.Click(ti, e.Button, true, PointToScreen(e.Location)); } return; }
            if (clockRect.Contains(e.Location)) { skipUp = true; NotificationsPopup.CloseIt(); if (SystemApps.On) Shell.RunApp("datetime", ""); else Shell.Launch("control.exe", "timedate.cpl"); }
            else if (volumeRect.Contains(e.Location)) { skipUp = true; ControlCenter.Close(); VolumePopup.CloseIt(); if (SystemApps.On) Shell.RunApp("volume", ""); else Shell.Launch("sndvol.exe", ""); }
        }

        void ClickTask(Task t)
        {
            var h = t.Hwnd;
            if (!Native.IsWindow(h)) return;
            if (h == Native.GetForegroundWindow() && !Native.IsIconic(h)) Native.ShowWindowAsync(h, Native.SW_MINIMIZE);
            else Native.Activate(h);
            timer.Stop(); timer.Start();
            BeginInvoke((MethodInvoker)Refresh2);
        }

        /// <summary>A stacked button's list: each window (click to switch to it); the right button adds
        /// Restore All, Minimize All and Close Group.</summary>
        void StackMenu(TaskButton b, bool withCommands)
        {
            var m = new ContextMenuStrip { Renderer = Look.Renderer, Font = Look.UI, ShowImageMargin = true, ShowCheckMargin = false };
            var fg = Native.IsWindows ? Native.GetForegroundWindow() : IntPtr.Zero;
            foreach (var t in b.Members)
            {
                var h = t.Hwnd;
                var it = new ToolStripMenuItem(string.IsNullOrEmpty(t.Title) ? "(untitled)" : t.Title, TaskIcon(h), delegate { if (!Native.IsWindow(h)) return; Native.Activate(h); BeginInvoke((MethodInvoker)Refresh2); });
                it.ImageScaling = ToolStripItemImageScaling.None;
                if (h == fg) it.Font = Look.Bold;
                m.Items.Add(it);
            }
            if (withCommands)
            {
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(new ToolStripMenuItem("&Restore All", null, delegate { foreach (var t in b.Members) Native.ShowWindowAsync(t.Hwnd, Native.SW_RESTORE); }));
                m.Items.Add(new ToolStripMenuItem("Mi&nimize All", null, delegate { foreach (var t in b.Members) Native.ShowWindowAsync(t.Hwnd, Native.SW_MINIMIZE); }));
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(new ToolStripMenuItem("&Close Group", null, delegate { foreach (var t in b.Members) Native.PostMessage(t.Hwnd, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }) { Font = Look.Bold });
            }
            ShowMenu(m, PointToScreen(new Point(b.Bounds.X, b.Bounds.Y)));
        }

        void TaskMenu(Task t, Point at)
        {
            var h = t.Hwnd;
            bool max = Native.IsZoomed(h), min = Native.IsIconic(h);
            var m = NewMenu();
            m.Items.Add(new ToolStripMenuItem("&Restore", null, delegate { Native.ShowWindowAsync(h, Native.SW_RESTORE); Native.Activate(h); }) { Enabled = max || min });
            m.Items.Add(new ToolStripMenuItem("Mi&nimize", null, delegate { Native.ShowWindowAsync(h, Native.SW_MINIMIZE); }) { Enabled = !min });
            m.Items.Add(new ToolStripMenuItem("Ma&ximize", null, delegate { Native.ShowWindowAsync(h, Native.SW_MAXIMIZE); Native.Activate(h); }) { Enabled = !max });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("&Close", null, delegate { Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }) { Font = Look.Bold, ShortcutKeyDisplayString = "Alt+F4" });
            ShowMenu(m, at);
        }

        void StartButtonMenu(Point at)
        {
            var m = NewMenu();
            m.Items.Add(new ToolStripMenuItem("&Open", null, delegate { Shell.OpenExplorer(StartMenu.UserStartMenu, false); }));
            m.Items.Add(new ToolStripMenuItem("&Explore", null, delegate { Shell.OpenExplorer(StartMenu.UserStartMenu, true); }) { Font = Look.Bold });
            m.Items.Add(new ToolStripMenuItem("&Find...", null, delegate { Shell.RunApp("find", ""); }));
            ShowMenu(m, at);
        }

        void BarMenu(Point at)
        {
            var m = NewMenu();
            m.Items.Add(new ToolStripMenuItem("&Cascade", null, delegate { Arrange(0); }));
            m.Items.Add(new ToolStripMenuItem("Tile &Horizontally", null, delegate { Arrange(1); }));
            m.Items.Add(new ToolStripMenuItem("Tile &Vertically", null, delegate { Arrange(2); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("&Minimize All Windows", null, delegate { foreach (var t in tasks) Native.ShowWindowAsync(t.Hwnd, Native.SW_MINIMIZE); }));
            m.Items.Add(new ToolStripMenuItem("&Undo Minimize All", null, delegate { foreach (var t in tasks) Native.ShowWindowAsync(t.Hwnd, Native.SW_RESTORE); }));
            m.Items.Add(new ToolStripSeparator());
            if (SystemApps.On) m.Items.Add(new ToolStripMenuItem("&Close Program...", null, delegate { shell.ShowCloseProgram(); }) { ShortcutKeyDisplayString = "Ctrl+Shift+Esc" });
            m.Items.Add(new ToolStripMenuItem("Task &Manager...", null, delegate { Shell.Launch("taskmgr.exe", ""); }));
            m.Items.Add(new ToolStripMenuItem("P&roperties", null, delegate { shell.ShowTaskbarProperties(); }));
            ShowMenu(m, at);
        }

        void Arrange(int how)
        {
            var wa = Screen.PrimaryScreen.WorkingArea;
            var list = new List<IntPtr>();
            foreach (var t in tasks) if (!Native.IsIconic(t.Hwnd)) list.Add(t.Hwnd);
            if (list.Count == 0) return;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                if (Native.IsZoomed(h)) Native.ShowWindow(h, Native.SW_RESTORE);
                Rectangle r;
                if (how == 0) { int st = Look.P(26); r = new Rectangle(wa.X + i * st, wa.Y + i * st, wa.Width * 2 / 3, wa.Height * 2 / 3); }
                else if (how == 1) { int hh = wa.Height / list.Count; r = new Rectangle(wa.X, wa.Y + i * hh, wa.Width, hh); }
                else { int ww = wa.Width / list.Count; r = new Rectangle(wa.X + i * ww, wa.Y, ww, wa.Height); }
                Native.SetWindowPos(h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            }
        }

        public static ContextMenuStrip NewMenu()
        {
            return new ContextMenuStrip { Renderer = Look.Renderer, Font = Look.UI, ShowImageMargin = false, ShowCheckMargin = false };
        }
        static void ShowMenu(ContextMenuStrip m, Point at)
        {
            m.Closed += delegate { var t = new Timer { Interval = 50 }; t.Tick += delegate { t.Stop(); t.Dispose(); m.Dispose(); }; t.Start(); };
            m.Show(at, ToolStripDropDownDirection.AboveRight);
        }

        /// <summary>Where a part of the taskbar is on the screen ("start", "tasks", "tray", "clock"), for the tour.</summary>
        public Rectangle PartOnScreen(string part)
        {
            if (!IsHandleCreated || !Visible) return Rectangle.Empty;
            switch (part)
            {
                case "start": return RectangleToScreen(startRect);
                case "tray": return RectangleToScreen(trayRect);
                case "clock": return RectangleToScreen(clockRect);
                case "tasks": return RectangleToScreen(Rectangle.FromLTRB(startRect.Right + Look.P(4), startRect.Y, trayRect.X - Look.P(4), startRect.Bottom));
            }
            return Rectangle.Empty;
        }
        public void StartRect(out Point topLeft) { topLeft = PointToScreen(new Point(startRect.X, 0)); }

        protected override void OnFormClosed(FormClosedEventArgs e) { RemoveAppBar(); base.OnFormClosed(e); }
    }
}
