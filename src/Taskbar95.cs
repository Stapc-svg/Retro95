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

        class Task { public IntPtr Hwnd; public string Title; public Rectangle Bounds; }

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
        public void Reload() { iconCache.Clear(); SetAppBarPos(); Layout2(); Invalidate(); }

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
            if (changed) { Layout2(); Invalidate(); }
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
            int clockW = Text95.Measure(clockText, Look.UI).Width + Look.P(10);
            bool peek = Prefs.Get("ReplaceTaskbar", true) && Native.IsWindows;
            bool controls = Native.IsWindows;
            bool battery = controls && HasBattery && Prefs.Get("TrayBattery", true);
            int step = Look.P(20);
            // the background programs' icons, as many as fit in a third of the bar
            shownIcons.Clear();
            var tray = shell.Tray;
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
            int n = Math.Max(1, tasks.Count);
            int perRow = Math.Max(1, (n + rows - 1) / rows);
            int w = Math.Min(Look.P(160), (x1 - x0) / perRow - Look.P(3));
            w = Math.Max(Look.P(24), w);
            int bh = rows == 1 ? h - Look.P(6) : Look.P(22);
            for (int i = 0; i < tasks.Count; i++)
                tasks[i].Bounds = new Rectangle(x0 + (i % perRow) * (w + Look.P(3)), Look.P(4) + (i / perRow) * RowH, w, bh);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Layout2(); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int s = Look.S;
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, ClientRectangle);
            // top edge: light grey then white, like the 1995 taskbar
            using (var b = new SolidBrush(Look.Light)) g.FillRectangle(b, 0, 0, Width, s);
            using (var b = new SolidBrush(Look.White)) g.FillRectangle(b, 0, s, Width, s);

            // Start button
            bool sd = startDown || shell.StartMenuOpen;
            if (sd) Look.Pressed(g, startRect); else Look.Raised(g, startRect);
            int o = sd ? s : 0;
            var logo = Icons.Get("logo", false);
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(logo, new Rectangle(startRect.X + Look.P(3) + o, startRect.Y + (startRect.Height - logo.Height) / 2 + o, logo.Width, logo.Height));
            Look.Text(g, "Start", Look.Bold, Color.Black, new Rectangle(startRect.X + Look.P(21) + o, startRect.Y + o, startRect.Width - Look.P(21), startRect.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            if (sd) Look.Focus(g, Rectangle.Inflate(startRect, -Look.P(3), -Look.P(3)));

            // window buttons
            var fg = lastForeground;
            for (int i = 0; i < tasks.Count; i++)
            {
                var t = tasks[i]; var r = t.Bounds;
                bool on = t.Hwnd == fg || pressedTask == i;
                if (on)
                {
                    using (var d = Look.Dither(Look.White, Look.Face)) g.FillRectangle(d, Rectangle.Inflate(r, -2 * s, -2 * s));
                    Look.Pressed(g, r);
                }
                else Look.Raised(g, r);
                int oo = on ? s : 0;
                var ic = TaskIcon(t.Hwnd);
                int isz = Look.P(16);
                var ir = new Rectangle(r.X + Look.P(4) + oo, r.Y + (r.Height - isz) / 2 + oo, isz, isz);
                if (ic != null) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(ic, ir); }
                else g.DrawImage(Icons.Get("app", false), ir);
                var tr = new Rectangle(ir.Right + Look.P(3), r.Y + oo, r.Right - ir.Right - Look.P(6), r.Height);
                if (tr.Width > Look.P(8))
                    Look.Text(g, t.Title, on ? Look.Bold : Look.UI, Color.Black, tr, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }

            // tray
            Look.Thin(g, trayRect);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Default;
            foreach (var ic in shownIcons)
                if (ic.Image != null) try { g.DrawImage(ic.Image, ic.Bounds); } catch { }
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            if (!networkRect.IsEmpty) TrayArt.Network(g, networkRect);
            if (!batteryRect.IsEmpty) TrayArt.Battery(g, batteryRect);
            if (Native.IsWindows) TrayArt.Speaker(g, volumeRect, volLevel, volMuted, volKnown);
            else g.DrawImage(Icons.Get("sound", false), volumeRect);
            if (!peekRect.IsEmpty) Look.Arrow(g, Color.Black, peekRect.X + peekRect.Width / 2, peekRect.Y + peekRect.Height / 2, 4, 'l');
            Look.Text(g, clockText, Look.UI, Color.Black, clockRect, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }

        int TaskAt(Point p) { for (int i = 0; i < tasks.Count; i++) if (tasks[i].Bounds.Contains(p)) return i; return -1; }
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
            if (i >= 0 && Text95.Measure(tasks[i].Title, Look.Bold).Width > tasks[i].Bounds.Width - Look.P(26)) tip.SetToolTip(this, tasks[i].Title);
            else if (key == -10) tip.SetToolTip(this, DateTime.Now.ToString("dddd, MMMM d, yyyy"));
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
            if (skipUp) { skipUp = false; if (ti != null || volumeRect.Contains(e.Location)) return; }
            if (ti != null)
            {
                TrayHost.Click(ti, e.Button, false, PointToScreen(e.Location));
                return;
            }
            if (e.Button == MouseButtons.Left && volumeRect.Contains(e.Location)) { ControlCenter.Close(); VolumePopup.Toggle(this, RectangleToScreen(volumeRect)); return; }
            if (e.Button == MouseButtons.Left && ControlAt(e.Location)) { VolumePopup.CloseIt(); ControlCenter.Toggle(this); return; }
            int i = TaskAt(e.Location);
            int was = pressedTask; pressedTask = -1; Invalidate();
            if (e.Button == MouseButtons.Left && i >= 0 && i == was) ClickTask(tasks[i]);
            else if (e.Button == MouseButtons.Right && i >= 0) TaskMenu(tasks[i], PointToScreen(e.Location));
            else if (e.Button == MouseButtons.Right && startRect.Contains(e.Location)) StartButtonMenu(PointToScreen(e.Location));
            else if (e.Button == MouseButtons.Right && i < 0) BarMenu(PointToScreen(e.Location));
            else if (e.Button == MouseButtons.Left && peekRect.Contains(e.Location)) shell.PeekWindowsTaskbar();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            var ti = TrayAt(e.Location);
            if (ti != null) { if (e.Button == MouseButtons.Left) { skipUp = true; TrayHost.Click(ti, e.Button, true, PointToScreen(e.Location)); } return; }
            if (clockRect.Contains(e.Location)) { if (SystemApps.On) Shell.RunApp("datetime", ""); else Shell.Launch("control.exe", "timedate.cpl"); }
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
