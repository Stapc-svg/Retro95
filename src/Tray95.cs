// Retro95 - the notification area: the little icons of programs running in the background, and their messages.
// Programs put their icon in the tray by sending it to the window called "Shell_TrayWnd" (that's how Shell_NotifyIcon
// works). Retro95 makes a window of that name, in front of Explorer's, so it gets told about every icon too. It passes
// every message on to Explorer's own tray unchanged, so the Windows 11 taskbar still has them all when Retro95 quits.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Retro95
{
    internal class TrayIcon
    {
        public string Key;
        public IntPtr Owner;
        public uint Id, CallbackMessage, Version;
        public Guid Guid;
        public string Tip = "";
        public Bitmap Image;
        public bool Hidden;
        public Rectangle Bounds;   // where the taskbar drew it
        public DateTime Added = DateTime.Now;
    }

    internal class TrayHost : IDisposable
    {
        delegate IntPtr WndProcFn(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WNDCLASSEX
        {
            public int cbSize, style; public WndProcFn lpfnWndProc; public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string lpszMenuName, lpszClassName; public IntPtr hIconSm;
        }
        [StructLayout(LayoutKind.Sequential)] struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassEx(ref WNDCLASSEX wc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool UnregisterClass(string cls, IntPtr inst);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(int ex, string cls, string title, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] static extern bool SendNotifyMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, int flags, int timeout, out IntPtr result);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);

        const uint WM_COPYDATA = 0x4A, WM_USER = 0x400;
        const int NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2, NIM_SETFOCUS = 3, NIM_SETVERSION = 4;
        const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4, NIF_STATE = 8, NIF_INFO = 0x10, NIF_GUID = 0x20;
        const uint NIS_HIDDEN = 1;
        public const string Title = "Retro95 tray";

        static WndProcFn keepAlive;
        static IntPtr instance;
        static bool registered;

        public static IntPtr Window { get; private set; }
        readonly uint taskbarCreated;
        readonly Timer raise;
        IntPtr explorerTray;

        public readonly List<TrayIcon> Icons = new List<TrayIcon>();
        public event Action Changed;
        /// <summary>A program asked for a message balloon: icon, title, text, NIIF_ flags.</summary>
        public event Action<TrayIcon, string, string, uint> Balloon;

        public TrayHost()
        {
            if (!Native.IsWindows) return;
            instance = Native.GetModuleHandle(null);
            keepAlive = WndProc;
            if (!registered)
            {
                var wc = new WNDCLASSEX { cbSize = Marshal.SizeOf(typeof(WNDCLASSEX)), lpfnWndProc = keepAlive, hInstance = instance, lpszClassName = "Shell_TrayWnd" };
                if (RegisterClassEx(ref wc) == 0) { Program.Log("Couldn't register the tray window class (error " + Marshal.GetLastWin32Error() + ")"); return; }
                registered = true;
            }
            explorerTray = FindExplorerTray();
            // WS_EX_TOPMOST | WS_EX_TOOLWINDOW, WS_POPUP; never shown
            Window = CreateWindowEx(0x8 | 0x80, "Shell_TrayWnd", Title, unchecked((int)0x80000000), 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
            if (Window == IntPtr.Zero) { Program.Log("Couldn't make the tray window"); return; }
            taskbarCreated = RegisterWindowMessage("TaskbarCreated");
            RaiseAboveExplorer();
            raise = new Timer { Interval = 1500 };
            raise.Tick += delegate { RaiseAboveExplorer(); Prune(); };
            raise.Start();
            // ask every running program to put its icon in again, so they come to Retro95 as well
            SendNotifyMessage(new IntPtr(0xFFFF), taskbarCreated, IntPtr.Zero, IntPtr.Zero);
            Program.Log("Tray started; Explorer's tray is " + explorerTray);
        }

        public void Dispose()
        {
            if (raise != null) { raise.Stop(); raise.Dispose(); }
            if (Window != IntPtr.Zero) { DestroyWindow(Window); Window = IntPtr.Zero; }
            foreach (var i in Icons) if (i.Image != null) i.Image.Dispose();
            Icons.Clear();
        }

        static IntPtr FindExplorerTray()
        {
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
                if (h != Window && Native.Title(h) != Title) return h;
            return IntPtr.Zero;
        }

        /// <summary>Programs look for the first "Shell_TrayWnd" in the window stack: keep that one ours.</summary>
        void RaiseAboveExplorer()
        {
            if (Window == IntPtr.Zero) return;
            if (explorerTray == IntPtr.Zero || !Native.IsWindow(explorerTray)) explorerTray = FindExplorerTray();
            if (Native.FindWindow("Shell_TrayWnd", null) != Window)
                Native.SetWindowPos(Window, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        /// <summary>Drops icons whose program has gone away without saying so.</summary>
        void Prune()
        {
            bool gone = false;
            for (int i = Icons.Count - 1; i >= 0; i--)
                if (!Native.IsWindow(Icons[i].Owner)) { if (Icons[i].Image != null) Icons[i].Image.Dispose(); Icons.RemoveAt(i); gone = true; }
            if (gone) OnChanged();
        }

        void OnChanged() { var c = Changed; if (c != null) c(); }

        IntPtr WndProc(IntPtr h, uint msg, IntPtr w, IntPtr l)
        {
            try
            {
                if (msg == WM_COPYDATA)
                {
                    var cds = (COPYDATASTRUCT)Marshal.PtrToStructure(l, typeof(COPYDATASTRUCT));
                    bool ours = false;
                    if (cds.dwData.ToInt64() == 1) ours = NotifyIcon(cds);
                    IntPtr res = Forward(msg, w, l);
                    // tell the program its icon is in, even if Explorer already had it
                    return ours ? new IntPtr(1) : res;
                }
                if (msg >= WM_USER && msg < 0x8000) return Forward(msg, w, l);
            }
            catch (Exception ex) { Program.Log(ex); }
            return DefWindowProc(h, msg, w, l);
        }

        IntPtr Forward(uint msg, IntPtr w, IntPtr l)
        {
            if (explorerTray == IntPtr.Zero || !Native.IsWindow(explorerTray)) explorerTray = FindExplorerTray();
            if (explorerTray == IntPtr.Zero) return IntPtr.Zero;
            IntPtr r;
            SendMessageTimeout(explorerTray, msg, w, l, 2 /* SMTO_ABORTIFHUNG */, 4000, out r);
            return r;
        }

        // The NOTIFYICONDATA inside the message, with 32-bit handles (the same on 32- and 64-bit Windows):
        // 0 cbSize, 4 hWnd, 8 uID, 12 uFlags, 16 uCallbackMessage, 20 hIcon, 24 szTip[128], 280 dwState, 284 dwStateMask,
        // 288 szInfo[256], 800 uVersion/uTimeout, 804 szInfoTitle[64], 932 dwInfoFlags, 936 guidItem, 952 hBalloonIcon
        bool NotifyIcon(COPYDATASTRUCT cds)
        {
            if (cds.cbData < 8 + 24) return false;
            int command = Marshal.ReadInt32(cds.lpData, 4);
            var buf = new byte[956];
            Marshal.Copy(new IntPtr(cds.lpData.ToInt64() + 8), buf, 0, Math.Min(buf.Length, cds.cbData - 8));
            int size = Math.Min(BitConverter.ToInt32(buf, 0), cds.cbData - 8);
            IntPtr owner = new IntPtr(BitConverter.ToInt32(buf, 4));
            uint id = BitConverter.ToUInt32(buf, 8), flags = BitConverter.ToUInt32(buf, 12);
            Guid guid = size >= 952 ? new Guid(Sub(buf, 936, 16)) : Guid.Empty;
            bool byGuid = (flags & NIF_GUID) != 0 && guid != Guid.Empty;
            string key = byGuid ? "g" + guid : "h" + owner.ToInt64() + ":" + id;

            TrayIcon icon = Icons.Find(x => x.Key == key);
            switch (command)
            {
                case NIM_DELETE:
                    if (icon != null) { Icons.Remove(icon); if (icon.Image != null) icon.Image.Dispose(); OnChanged(); }
                    return true;
                case NIM_SETVERSION:
                    if (icon != null && size >= 804) icon.Version = BitConverter.ToUInt32(buf, 800);
                    return icon != null;
                case NIM_SETFOCUS:
                    return icon != null;
                case NIM_ADD:
                case NIM_MODIFY:
                    if (icon == null)
                    {
                        if (command == NIM_MODIFY) return false;
                        icon = new TrayIcon { Key = key, Owner = owner, Id = id, Guid = guid };
                        Icons.Add(icon);
                    }
                    else if (command == NIM_ADD) icon.Added = DateTime.Now;
                    icon.Owner = owner; icon.Id = id;
                    if ((flags & NIF_MESSAGE) != 0) icon.CallbackMessage = BitConverter.ToUInt32(buf, 16);
                    if ((flags & NIF_ICON) != 0)
                    {
                        var hIcon = new IntPtr(BitConverter.ToInt32(buf, 20));
                        Bitmap bmp = null;
                        if (hIcon != IntPtr.Zero) try { using (var ic = Icon.FromHandle(hIcon)) using (var raw = ic.ToBitmap()) bmp = global::Retro95.Icons.Era(raw, 16); } catch { }
                        if (icon.Image != null) icon.Image.Dispose();
                        icon.Image = bmp;
                    }
                    if ((flags & NIF_TIP) != 0) icon.Tip = Str(buf, 24, 128);
                    if ((flags & NIF_STATE) != 0 && size >= 288)
                    {
                        uint state = BitConverter.ToUInt32(buf, 280), mask = BitConverter.ToUInt32(buf, 284);
                        if ((mask & NIS_HIDDEN) != 0) icon.Hidden = (state & NIS_HIDDEN) != 0;
                    }
                    OnChanged();
                    if ((flags & NIF_INFO) != 0 && size >= 936)
                    {
                        string text = Str(buf, 288, 256), title = Str(buf, 804, 64);
                        uint infoFlags = BitConverter.ToUInt32(buf, 932);
                        var b = Balloon;
                        if (text.Length > 0 && b != null && Prefs.Get("ClassicBalloons", true))
                        {
                            b(icon, title, text, infoFlags);
                            // Retro95 shows it, so Explorer shouldn't pop up its own Windows 11 version as well
                            try { Marshal.WriteInt32(new IntPtr(cds.lpData.ToInt64() + 8 + 12), (int)(flags & ~NIF_INFO)); } catch { }
                        }
                    }
                    return true;
            }
            return false;
        }

        static byte[] Sub(byte[] b, int at, int n) { var r = new byte[n]; Array.Copy(b, at, r, 0, n); return r; }
        static string Str(byte[] b, int at, int chars)
        {
            string s = System.Text.Encoding.Unicode.GetString(b, at, chars * 2);
            int z = s.IndexOf('\0');
            return z >= 0 ? s.Substring(0, z) : s;
        }

        // ---- telling a program its icon was clicked ----
        public const uint NIN_SELECT = 0x400, NIN_BALLOONSHOW = 0x402, NIN_BALLOONHIDE = 0x403, NIN_BALLOONTIMEOUT = 0x404, NIN_BALLOONUSERCLICK = 0x405;

        public static void Send(TrayIcon icon, uint what, Point at)
        {
            if (icon == null || icon.CallbackMessage == 0 || !Native.IsWindow(icon.Owner)) return;
            uint pid; Native.GetWindowThreadProcessId(icon.Owner, out pid);
            AllowSetForegroundWindow(pid);   // so the program's menu or window can come to the front
            IntPtr w, l;
            if (icon.Version >= 4)
            {
                w = new IntPtr((at.X & 0xFFFF) | ((at.Y & 0xFFFF) << 16));
                l = new IntPtr((int)((what & 0xFFFF) | ((icon.Id & 0xFFFF) << 16)));
            }
            else { w = new IntPtr((int)icon.Id); l = new IntPtr((int)what); }
            SendNotifyMessage(icon.Owner, icon.CallbackMessage, w, l);
        }

        public static void Click(TrayIcon icon, MouseButtons button, bool twice, Point at)
        {
            if (button == MouseButtons.Left)
            {
                if (twice) { Send(icon, 0x203, at); Send(icon, 0x202, at); }   // WM_LBUTTONDBLCLK, WM_LBUTTONUP
                else
                {
                    Send(icon, 0x201, at); Send(icon, 0x202, at);              // WM_LBUTTONDOWN, WM_LBUTTONUP
                    if (icon.Version >= 4) Send(icon, NIN_SELECT, at);
                }
            }
            else if (button == MouseButtons.Right)
            {
                Send(icon, 0x204, at); Send(icon, 0x205, at);                  // WM_RBUTTONDOWN, WM_RBUTTONUP
                if (icon.Version >= 4) Send(icon, 0x7B, at);                   // WM_CONTEXTMENU
            }
        }
    }

    /// <summary>A program's message, the 1995 way: a small window with a title bar, above the tray.</summary>
    internal class Balloon95 : Form
    {
        static readonly List<Balloon95> open = new List<Balloon95>();
        readonly TrayIcon icon;
        readonly string title, text;
        readonly uint kind;
        readonly Timer life = new Timer();
        bool closedByUser;
        Rectangle closeRect;
        bool closeDown;

        public static void Show(Taskbar bar, TrayIcon icon, string title, string text, uint kind)
        {
            Notices.Add(icon, title, text, kind);
            if (open.Count >= 4) open[0].Close();
            var b = new Balloon95(icon, title, text, kind);
            open.Add(b);
            b.FormClosed += delegate { open.Remove(b); Restack(bar); };
            Restack(bar);
            if (Native.IsWindows) { Native.ShowWindow(b.Handle, Native.SW_SHOWNA); b.Visible = true; }
            else b.Show();
            if (icon != null) TrayHost.Send(icon, TrayHost.NIN_BALLOONSHOW, Cursor.Position);
        }

        static void Restack(Taskbar bar)
        {
            var wa = Screen.PrimaryScreen.Bounds;
            int bottom = bar != null && bar.Visible ? bar.Top - Look.P(4) : Screen.PrimaryScreen.WorkingArea.Bottom - Look.P(4);
            for (int i = open.Count - 1; i >= 0; i--)
            {
                var b = open[i];
                b.Location = new Point(wa.Right - b.Width - Look.P(4), bottom - b.Height);
                bottom = b.Top - Look.P(4);
            }
        }

        Balloon95(TrayIcon icon, string title, string text, uint kind)
        {
            this.icon = icon; this.kind = kind & 0xF;
            this.title = string.IsNullOrEmpty(title) ? (icon != null && icon.Tip.Length > 0 ? icon.Tip.Split('\n')[0] : "Message") : title;
            this.text = text;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Look.Face;
            TopMost = true;
            int w = Look.P(300);
            var textSize = Text95.Measure(text, Look.UI, new Size(w - Look.P(56), 0), TextFormatFlags.WordBreak);
            Size = new Size(w, Look.P(18) + Look.P(14) + Math.Max(Look.P(32), textSize.Height) + Look.P(14));
            life.Interval = 10000;
            life.Tick += delegate { life.Stop(); Close(); };
            life.Start();
            MouseEnter += delegate { life.Stop(); };
            MouseLeave += delegate { life.Start(); };
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST; return cp; }
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = new IntPtr(Native.MA_NOACTIVATE); return; }
            base.WndProc(ref m);
        }

        Rectangle TitleBar { get { int f = Look.P(3); return new Rectangle(f, f, Width - 2 * f, Look.P(18)); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Look.Frame(g, ClientRectangle);
            var t = TitleBar;
            Look.FillTitle(g, t, true);
            int x = t.X + Look.P(2);
            if (icon != null && icon.Image != null)
            {
                g.DrawImage(icon.Image, new Rectangle(x, t.Y + (t.Height - Look.P(16)) / 2, Look.P(16), Look.P(16)));
                x += Look.P(19);
            }
            closeRect = new Rectangle(t.Right - Look.P(18), t.Y + Look.P(2), Look.P(16), Look.P(14));
            Look.Text(g, title, Look.Bold, Look.TitleText(true), new Rectangle(x, t.Y, closeRect.X - x - Look.P(2), t.Height),
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            Window95.PaintCaptionButton(g, closeRect, 2, closeDown, false, true);

            // the 1995 message-box icons: (i) information, (!) warning, (X) error
            var ir = new Rectangle(Look.P(12), t.Bottom + Look.P(10), Look.P(32), Look.P(32));
            string name = kind == 2 ? "warning" : kind == 3 ? "error" : "info";
            Image img = null;
            if (kind == 4 && icon != null && icon.Image != null) img = icon.Image;
            else img = Icons.Get(name, true);
            if (img != null) g.DrawImage(img, ir);
            Look.Text(g, text, Look.UI, Color.Black, new Rectangle(ir.Right + Look.P(10), t.Bottom + Look.P(10), Width - ir.Right - Look.P(22), Height - t.Bottom - Look.P(16)),
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (closeRect.Contains(e.Location)) { closeDown = true; Capture = true; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (closeDown)
            {
                closeDown = false; Capture = false; Invalidate();
                if (closeRect.Contains(e.Location)) { closedByUser = true; Close(); }
                return;
            }
            if (e.Button == MouseButtons.Left && icon != null)
            {
                TrayHost.Send(icon, TrayHost.NIN_BALLOONUSERCLICK, Cursor.Position);
                closedByUser = true;
                Close();
            }
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            life.Stop(); life.Dispose();
            if (icon != null && !closedByUser) TrayHost.Send(icon, TrayHost.NIN_BALLOONTIMEOUT, Cursor.Position);
            base.OnFormClosed(e);
        }
    }
}

namespace Retro95
{
    /// <summary>The tray's own little pictures, drawn in 1995 pixels: network signal and battery.</summary>
    internal static class TrayArt
    {
        static void Px(Graphics g, Brush b, Rectangle r, int x, int y, int w, int h)
        {
            int s = Look.S;
            g.FillRectangle(b, r.X + x * s, r.Y + y * s, w * s, h * s);
        }

        /// <summary>The sun, for the screen brightness: a yellow disc with a black edge and eight rays.</summary>
        public static void Sun(Graphics g, Rectangle r)
        {
            using (var k = new SolidBrush(Color.Black))
            using (var y = new SolidBrush(Color.Yellow))
            {
                Px(g, y, r, 6, 5, 4, 6); Px(g, y, r, 5, 6, 6, 4);
                Px(g, k, r, 6, 4, 4, 1); Px(g, k, r, 6, 11, 4, 1); Px(g, k, r, 4, 6, 1, 4); Px(g, k, r, 11, 6, 1, 4);
                Px(g, k, r, 5, 5, 1, 1); Px(g, k, r, 10, 5, 1, 1); Px(g, k, r, 5, 10, 1, 1); Px(g, k, r, 10, 10, 1, 1);
                // the rays
                Px(g, k, r, 7, 0, 2, 3); Px(g, k, r, 7, 13, 2, 3); Px(g, k, r, 0, 7, 3, 2); Px(g, k, r, 13, 7, 3, 2);
                Px(g, k, r, 2, 2, 2, 2); Px(g, k, r, 12, 2, 2, 2); Px(g, k, r, 2, 12, 2, 2); Px(g, k, r, 12, 12, 2, 2);
            }
        }

        /// <summary>Four signal bars, rising left to right.</summary>
        public static void Network(Graphics g, Rectangle r)
        {
            using (var k = new SolidBrush(Color.Black))
            using (var w = new SolidBrush(Color.White))
                for (int i = 0; i < 4; i++)
                {
                    int bh = 4 + i * 3, x = 1 + i * 4, y = 15 - bh;
                    Px(g, w, r, x + 1, y + 1, 3, bh);   // the white shadow that makes it look pressed into the bar
                    Px(g, k, r, x, y, 3, bh);
                }
        }

        /// <summary>The speaker: one, two or three sound waves for the volume, none at zero, and a red cross when muted.</summary>
        public static void Speaker(Graphics g, Rectangle r, float volume, bool muted, bool known)
        {
            using (var k = new SolidBrush(Color.Black))
            using (var w = new SolidBrush(Color.White))
            using (var grey = new SolidBrush(Look.Shadow))
            {
                // the box and the cone, with a white highlight down the front
                Px(g, k, r, 1, 6, 3, 4);
                for (int i = 0; i < 4; i++) Px(g, k, r, 4 + i, 5 - i, 1, 6 + 2 * i);
                Px(g, w, r, 2, 7, 1, 2);
                Px(g, grey, r, 5, 6, 1, 4);
                if (!known) return;
                int waves = muted || volume <= 0.001f ? 0 : volume < 0.34f ? 1 : volume < 0.67f ? 2 : 3;
                if (waves >= 1) { Px(g, k, r, 9, 6, 1, 4); }
                if (waves >= 2) { Px(g, k, r, 11, 4, 1, 8); Px(g, k, r, 10, 3, 1, 1); Px(g, k, r, 10, 12, 1, 1); }
                if (waves >= 3) { Px(g, k, r, 13, 2, 1, 12); Px(g, k, r, 12, 1, 1, 1); Px(g, k, r, 12, 14, 1, 1); }
                if (muted)
                    using (var red = new SolidBrush(Color.FromArgb(255, 0, 0)))
                        for (int i = 0; i < 6; i++)
                        {
                            Px(g, red, r, 9 + i, 5 + i, 2, 1);
                            Px(g, red, r, 14 - i, 5 + i, 2, 1);
                        }
            }
        }

        /// <summary>An upright battery, filled to its charge (green, yellow when low, red when nearly empty), with a plug when charging.</summary>
        public static void Battery(Graphics g, Rectangle r)
        {
            var st = SystemInformation.PowerStatus;
            float pct = Math.Max(0f, Math.Min(1f, st.BatteryLifePercent));
            using (var k = new SolidBrush(Color.Black))
            using (var face = new SolidBrush(Look.Face))
            {
                Px(g, k, r, 6, 1, 4, 2);       // the nub
                Px(g, k, r, 4, 3, 8, 12);      // the case
                Px(g, face, r, 5, 4, 6, 10);
                int fill = (int)Math.Round(10 * pct);
                var c = pct > 0.3f ? Color.FromArgb(0, 128, 0) : pct > 0.1f ? Color.FromArgb(255, 255, 0) : Color.FromArgb(255, 0, 0);
                using (var b = new SolidBrush(c)) if (fill > 0) Px(g, b, r, 5, 14 - fill, 6, fill);
                if (st.PowerLineStatus == PowerLineStatus.Online)
                {
                    // a little plug beside it
                    Px(g, k, r, 0, 6, 1, 2); Px(g, k, r, 2, 6, 1, 2);
                    Px(g, k, r, 0, 8, 3, 2); Px(g, k, r, 1, 10, 1, 3);
                }
            }
        }
    }
}
