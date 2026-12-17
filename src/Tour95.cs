// Retro95 - the tour for new users, like the 1995 "Windows Tour": one page for each part of the shell, with a
// little picture of it, a blinking frame around the real thing on the screen and a "Show Me" button.
// It opens by itself the first time Retro95 starts, and from Start > Help > Retro95 Tour.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace Retro95
{
    internal class Tour : Window95
    {
        class Step
        {
            public string Title, Text, Scene, Spot, ShowMe;
            public Action Do;
        }

        static Tour current;
        readonly Step[] steps;
        int index;
        readonly TourScene scene;
        readonly Label title, body, counter;
        readonly Button95 back, next, showMe;
        Spotlight spot;

        /// <summary>Opens the tour (or brings it to the front).</summary>
        public static void Open()
        {
            if (current != null && !current.IsDisposed) { current.Activate(); return; }
            current = new Tour();
            current.Show();
            current.Activate();
        }

        public Tour()
        {
            Text = "Welcome to Retro95";
            IconName = "help";
            MakeDialog();
            ShowInTaskbar = true;
            SetInnerSize(Look.P(540), Look.P(318));
            var shell = Shell.Current;
            steps = new[]
            {
                new Step { Title = "Welcome to Retro95", Scene = "welcome",
                    Text = "Retro95 turns Windows 11 into Windows 95: a 1995 taskbar, Start menu, desktop and programs.\n\nThis tour shows you around. It takes about two minutes. Click Next to start.\n\nYou can open the tour again any time from Start > Help > Retro95 Tour." },
                new Step { Title = "The Start button", Scene = "start", Spot = "start", ShowMe = "Open Start",
                    Text = "Everything starts here. Click Start, or press the Windows key, to open the Start menu.\n\nPrograms: all your programs.\nDocuments: the files you used last.\nSettings: Control Panel, Taskbar and Display.\nFind: search your PC.\nRun: open a program by typing its name.",
                    Do = delegate { if (shell != null) shell.ShowStartMenu(); } },
                new Step { Title = "Your pinned programs", Scene = "startmenu", Spot = "start", ShowMe = "Open Start",
                    Text = "The programs at the top of the Start menu are pinned, so they are always one click away. All of Retro95's own programs are pinned there for you.\n\nTo pin another program, right-click it in the Start menu and choose Pin to Start menu. Right-click a pinned program to unpin it.",
                    Do = delegate { if (shell != null) shell.ShowStartMenu(); } },
                new Step { Title = "The taskbar", Scene = "tasks", Spot = "tasks",
                    Text = "Every open window has a button on the taskbar. Click a button to switch to that window, and click it again to minimize it.\n\nRight-click a button for Restore, Minimize, Maximize and Close. Right-click an empty part of the taskbar to cascade or tile your windows, or to open Taskbar Properties." },
                new Step { Title = "Alt+Tab", Scene = "alttab", ShowMe = "Show Me",
                    Text = "Hold down Alt and press Tab to switch windows the 1995 way: a grey box shows all your open windows.\n\nKeep Alt down and press Tab again to move to the next window (Shift+Tab goes back). Let go of Alt to switch. Esc cancels.",
                    Do = delegate { DemoAltTab(shell); } },
                new Step { Title = "The tray and the clock", Scene = "tray", Spot = "tray", ShowMe = "Show Me",
                    Text = "The corner by the clock shows programs running in the background, the speaker, Wi-Fi and battery.\n\nClick the speaker to change the volume. Click Wi-Fi or the battery for Wi-Fi, Bluetooth, brightness and more. Double-click the clock to set the date and time.",
                    Do = delegate { if (shell != null) ControlCenter.Toggle(shell.Bar); } },
                new Step { Title = "The desktop", Scene = "desktop", Spot = "desktop", ShowMe = "My Computer",
                    Text = "My Computer shows your drives. My Documents holds your files. Deleted files go to the Recycle Bin. The Internet opens Internet Explorer.\n\nDouble-click an icon to open it, right-click it for more. Right-click an empty part of the desktop and choose Properties to change the background.",
                    Do = delegate { Shell.OpenExplorer(Shell.MyComputer, false); } },
                new Step { Title = "Windows Explorer", Scene = "explorer", ShowMe = "Open Explorer",
                    Text = "Windows Explorer opens your folders. The toolbar goes up a level, cuts, copies, pastes and deletes. The View menu shows big icons, small icons, a list or details. Drag files to move them.\n\nWould you rather use the Windows 11 File Explorer? Turn on Start > Settings > Developer Mode.",
                    Do = delegate { Shell.OpenExplorer(Shell.MyComputer, true); } },
                new Step { Title = "Internet Explorer", Scene = "iexplore", ShowMe = "Open It",
                    Text = "Internet Explorer opens web pages. Type an address in the Address bar, or type words to search for them.\n\nBack and Forward go through the pages you've seen. Ctrl+D adds a page to your Favorites. F11 shows the page on the whole screen.",
                    Do = delegate { Shell.RunApp("iexplore", ""); } },
                new Step { Title = "Control Panel", Scene = "control", ShowMe = "Open It",
                    Text = "Control Panel has 1995 settings windows for everything in Windows 11 Settings: mouse, keyboard, sounds, display, network, Bluetooth, programs, users, date and time, and more.\n\nOpen it from Start > Settings > Control Panel.",
                    Do = delegate { Shell.OpenControlPanel(); } },
                new Step { Title = "Handy keys", Scene = "keys",
                    Text = "Windows key or Ctrl+Esc:  the Start menu\nWindows+E:  Windows Explorer\nWindows+R:  Run\nAlt+Tab:  switch windows\nPrint Screen:  a screenshot (Alt+Print Screen: just the window; Windows+Shift+S: drag a box)\nCtrl+Shift+Esc:  Close Program\nCtrl+Alt+Shift+R:  quit Retro95 at once" },
                new Step { Title = "Getting Windows 11 back", Scene = "close", ShowMe = "Taskbar Properties",
                    Text = "To quit Retro95, choose Start > Close Shell. The Windows 11 taskbar comes back. Ctrl+Alt+Shift+R always works too.\n\nTo change how Retro95 looks and works, right-click the taskbar and choose Properties.\n\nThat's it. Have fun!",
                    Do = delegate { if (shell != null) shell.ShowTaskbarProperties(); else Shell.RunApp("taskbar", ""); } },
            };

            var inner = Inner;
            scene = new TourScene { Location = new Point(inner.X + Look.P(12), inner.Y + Look.P(12)), Size = new Size(Look.P(210), Look.P(246)) };
            int tx = scene.Right + Look.P(16), tw = inner.Right - tx - Look.P(12);
            title = new Label { Font = Look.MakeFont("Times New Roman", 22, FontStyle.Bold), Location = new Point(tx, inner.Y + Look.P(10)), Size = new Size(tw, Look.P(32)), AutoEllipsis = true };
            body = new Label { Font = Look.UI, Location = new Point(tx, inner.Y + Look.P(48)), Size = new Size(tw, Look.P(180)) };
            showMe = new Button95("Show &Me", delegate { var s = steps[index]; if (s.Do != null) s.Do(); }) { Location = new Point(tx, inner.Y + Look.P(232)), Width = Look.P(110) };
            var line = new EtchLine { Location = new Point(inner.X + Look.P(12), inner.Bottom - Look.P(44)), Width = inner.Width - Look.P(24) };
            counter = new Label { Font = Look.UI, Location = new Point(inner.X + Look.P(12), inner.Bottom - Look.P(30)), Size = new Size(Look.P(150), Look.P(20)), TextAlign = ContentAlignment.MiddleLeft };
            back = new Button95("< &Back", delegate { Go(index - 1); }) { Location = new Point(inner.Right - Look.P(258), inner.Bottom - Look.P(33)) };
            next = new Button95("&Next >", delegate { if (index == steps.Length - 1) Close(); else Go(index + 1); }) { Location = new Point(inner.Right - Look.P(177), inner.Bottom - Look.P(33)) };
            var close = new Button95("Close") { DialogResult = DialogResult.Cancel, Location = new Point(inner.Right - Look.P(87), inner.Bottom - Look.P(33)) };
            close.Click += delegate { Close(); };
            Controls.AddRange(new Control[] { scene, title, body, showMe, line, counter, back, next, close });
            AcceptButton = next; CancelButton = close;
            CenterOn(null);
            Go(0);
        }

        void Go(int i)
        {
            if (i < 0 || i >= steps.Length) return;
            index = i;
            var s = steps[i];
            title.Text = s.Title;
            body.Text = s.Text;
            scene.Scene = s.Scene;
            showMe.Text = "&" + (s.ShowMe ?? "Show Me");
            showMe.Visible = s.Do != null;
            counter.Text = "Step " + (i + 1) + " of " + steps.Length;
            back.Enabled = i > 0;
            next.Text = i == steps.Length - 1 ? "&Finish" : "&Next >";
            next.Focus();
            ShowSpot(s.Spot);
        }

        /// <summary>A blinking frame around the real thing on the screen.</summary>
        void ShowSpot(string part)
        {
            if (spot != null) { spot.Close(); spot = null; }
            var shell = Shell.Current;
            if (part == null || shell == null) return;
            Rectangle r = Rectangle.Empty;
            try
            {
                if (part == "desktop") { if (shell.Desk != null && !shell.Desk.IsDisposed) r = shell.Desk.IconsOnScreen(); }
                else if (shell.Bar != null && !shell.Bar.IsDisposed) r = shell.Bar.PartOnScreen(part);
            }
            catch (Exception ex) { Program.Log(ex); }
            if (r.IsEmpty) return;
            spot = new Spotlight(Rectangle.Inflate(r, Look.P(5), Look.P(5)));
            spot.Show();
        }

        static void DemoAltTab(Shell shell)
        {
            if (shell == null) return;
            AltTab.Step(shell, false);
            var t = new Timer { Interval = 1400 };
            int n = 0;
            t.Tick += delegate
            {
                if (++n < 3) { AltTab.Arrow(1); return; }
                t.Stop(); t.Dispose();
                AltTab.Cancel();
            };
            t.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (spot != null) { spot.Close(); spot = null; }
            current = null;
            base.OnFormClosed(e);
        }
    }

    /// <summary>A red frame that blinks around a spot on the screen. Clicks go through it.</summary>
    internal class Spotlight : Form
    {
        readonly Timer blink = new Timer { Interval = 450 };
        bool on = true;
        int left = 14;

        public Spotlight(Rectangle around)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Red;
            Bounds = around;
            int w = Look.P(4);
            var ring = new Region(new Rectangle(0, 0, around.Width, around.Height));
            ring.Exclude(new Rectangle(w, w, around.Width - 2 * w, around.Height - 2 * w));
            Region = ring;
            blink.Tick += delegate
            {
                on = !on;
                BackColor = on ? Color.Red : Color.Yellow;
                if (--left <= 0) { blink.Stop(); BackColor = Color.Red; }
            };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST | 0x20 /* WS_EX_TRANSPARENT */;
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnShown(EventArgs e) { base.OnShown(e); TopMost = true; blink.Start(); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; }   // WM_NCHITTEST: HTTRANSPARENT
            base.WndProc(ref m);
        }
        protected override void Dispose(bool disposing) { if (disposing) blink.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>The little picture on each page of the tour: a tiny Retro95 screen, with the part that page is about blinking.</summary>
    internal class TourScene : Control
    {
        string sceneName = "welcome";
        bool on = true;
        readonly Timer blink = new Timer { Interval = 500 };

        public TourScene()
        {
            DoubleBuffered = true;
            BackColor = Look.Face;
            blink.Tick += delegate { on = !on; Invalidate(); };
            blink.Start();
        }

        public string Scene { get { return sceneName; } set { sceneName = value; on = true; Invalidate(); } }

        static Font small;
        static Font Small { get { if (small == null) small = Look.MakeFont("Microsoft Sans Serif", 9, FontStyle.Regular); return small; } }

        void Mark(Graphics g, Rectangle r)
        {
            if (!on) return;
            using (var p = new Pen(Color.Red, Look.P(2))) g.DrawRectangle(p, Rectangle.Inflate(r, Look.P(2), Look.P(2)));
        }

        void Icon(Graphics g, string name, int x, int y, int size)
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.DrawImage(Icons.Get(name, size > Look.P(16)), new Rectangle(x, y, size, size));
        }

        void MiniWindow(Graphics g, Rectangle r, string icon, string caption)
        {
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
            Look.Raised(g, r);
            var cap = new Rectangle(r.X + Look.P(3), r.Y + Look.P(3), r.Width - Look.P(6), Look.P(13));
            using (var b = new SolidBrush(Look.Navy)) g.FillRectangle(b, cap);
            Icon(g, icon, cap.X + Look.S, cap.Y + Look.S / 2, Look.P(12));
            Look.Text(g, caption, Small, Color.White, new Rectangle(cap.X + Look.P(15), cap.Y, cap.Width - Look.P(15), cap.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var all = ClientRectangle;
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, all);
            // the monitor
            var mon = new Rectangle(0, 0, all.Width, all.Height - Look.P(30));
            Look.Raised(g, mon);
            var screen = Rectangle.Inflate(mon, -Look.P(10), -Look.P(10));
            Look.Sunken(g, Rectangle.Inflate(screen, Look.P(2), Look.P(2)));
            var stand = new Rectangle(all.Width / 2 - Look.P(40), mon.Bottom, Look.P(80), Look.P(10));
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, stand);
            Look.Raised(g, new Rectangle(all.Width / 2 - Look.P(60), mon.Bottom + Look.P(10), Look.P(120), Look.P(16)));
            using (var b = new SolidBrush(Prefs.DesktopColor)) g.FillRectangle(b, screen);
            var clip = g.Clip; g.SetClip(screen);

            // desktop icons
            var deskIcons = new Rectangle(screen.X + Look.P(6), screen.Y + Look.P(6), Look.P(16), Look.P(4 * 24 - 8));
            string[] di = { "computer", "documents", "recycle", "globe" };
            for (int i = 0; i < di.Length; i++) Icon(g, di[i], deskIcons.X, deskIcons.Y + i * Look.P(24), Look.P(16));

            // the taskbar
            var bar = new Rectangle(screen.X, screen.Bottom - Look.P(16), screen.Width, Look.P(16));
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, bar);
            Look.EtchH(g, bar.X, bar.Right, bar.Y);
            var start = new Rectangle(bar.X + Look.P(2), bar.Y + Look.P(2), Look.P(40), Look.P(12));
            Look.Raised(g, start);
            Icon(g, "logo", start.X + Look.S, start.Y + Look.S, Look.P(10));
            Look.Text(g, "Start", Small, Color.Black, new Rectangle(start.X + Look.P(12), start.Y, start.Width - Look.P(12), start.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            var tasks = new Rectangle(start.Right + Look.P(3), start.Y, Look.P(78), start.Height);
            var t1 = new Rectangle(tasks.X, tasks.Y, Look.P(37), tasks.Height);
            var t2 = new Rectangle(t1.Right + Look.P(3), tasks.Y, Look.P(37), tasks.Height);
            Look.Pressed(g, t1); Look.Raised(g, t2);
            Icon(g, "explorer", t1.X + Look.S * 2, t1.Y + Look.S, Look.P(10));
            Icon(g, "notepad", t2.X + Look.S * 2, t2.Y + Look.S, Look.P(10));
            var tray = new Rectangle(bar.Right - Look.P(44), start.Y, Look.P(42), start.Height);
            Look.Thin(g, tray);
            Icon(g, "sound", tray.X + Look.P(2), tray.Y + Look.S, Look.P(10));
            Look.Text(g, "9:41", Small, Color.Black, new Rectangle(tray.X + Look.P(13), tray.Y, tray.Width - Look.P(13), tray.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);

            var mid = new Rectangle(screen.X + Look.P(30), screen.Y + Look.P(8), screen.Width - Look.P(36), bar.Y - screen.Y - Look.P(14));
            switch (sceneName)
            {
                case "welcome":
                    Icon(g, "logo", mid.X + (mid.Width - Look.P(64)) / 2, mid.Y + Look.P(20), Look.P(64));
                    using (var f = Look.MakeFont("Times New Roman", 18, FontStyle.Bold))
                        Look.Text(g, "Retro95", f, Color.White, new Rectangle(mid.X, mid.Y + Look.P(92), mid.Width, Look.P(26)), TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
                    break;
                case "start": Mark(g, start); break;
                case "startmenu":
                {
                    var menu = new Rectangle(bar.X + Look.P(2), bar.Y - Look.P(150), Look.P(110), Look.P(150));
                    using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, menu);
                    Look.Raised(g, menu);
                    using (var b = new SolidBrush(Look.Shadow)) g.FillRectangle(b, menu.X + Look.P(3), menu.Y + Look.P(3), Look.P(12), menu.Height - Look.P(6));
                    string[][] rows = { new[] { "globe", "Internet Explorer" }, new[] { "explorer", "Windows Explorer" }, new[] { "notepad", "Notepad" }, new[] { "paint", "Paint" },
                                        null, new[] { "programs", "Programs" }, new[] { "documents", "Documents" }, new[] { "settings", "Settings" }, new[] { "find", "Find" } };
                    int y = menu.Y + Look.P(5);
                    var pinned = Rectangle.Empty;
                    foreach (var row in rows)
                    {
                        if (row == null) { Look.EtchH(g, menu.X + Look.P(18), menu.Right - Look.P(4), y + Look.P(3)); y += Look.P(8); continue; }
                        Icon(g, row[0], menu.X + Look.P(18), y, Look.P(12));
                        Look.Text(g, row[1], Small, Color.Black, new Rectangle(menu.X + Look.P(33), y - Look.S, menu.Width - Look.P(35), Look.P(14)), TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                        var rr = new Rectangle(menu.X + Look.P(16), y - Look.S, menu.Width - Look.P(20), Look.P(14));
                        if (y < menu.Y + Look.P(60)) pinned = pinned.IsEmpty ? rr : Rectangle.Union(pinned, rr);
                        y += Look.P(15);
                    }
                    Look.Pressed(g, start);
                    Mark(g, pinned);
                    break;
                }
                case "tasks": Mark(g, tasks); break;
                case "tray": Mark(g, tray); break;
                case "desktop": Mark(g, deskIcons); break;
                case "alttab":
                {
                    var box = new Rectangle(mid.X + (mid.Width - Look.P(120)) / 2, mid.Y + Look.P(40), Look.P(120), Look.P(54));
                    using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, box);
                    Look.Raised(g, box);
                    string[] ic = { "explorer", "notepad", "globe", "paint" };
                    for (int i = 0; i < ic.Length; i++)
                    {
                        var r = new Rectangle(box.X + Look.P(10) + i * Look.P(26), box.Y + Look.P(8), Look.P(16), Look.P(16));
                        Icon(g, ic[i], r.X, r.Y, r.Width);
                        if (i == 1 && on) using (var p = new Pen(Look.Navy, Look.P(2))) g.DrawRectangle(p, Rectangle.Inflate(r, Look.P(3), Look.P(3)));
                    }
                    var tr = new Rectangle(box.X + Look.P(6), box.Y + Look.P(32), box.Width - Look.P(12), Look.P(14));
                    Look.Sunken(g, tr);
                    Look.Text(g, "Untitled - Notepad", Small, Color.Black, tr, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    break;
                }
                case "explorer":
                {
                    var w = new Rectangle(mid.X, mid.Y + Look.P(10), mid.Width, mid.Height - Look.P(20));
                    MiniWindow(g, w, "computer", "My Computer");
                    var c = new Rectangle(w.X + Look.P(4), w.Y + Look.P(30), w.Width - Look.P(8), w.Height - Look.P(34));
                    g.FillRectangle(Brushes.White, c);
                    string[] ic = { "floppy", "drive", "drive", "cdrom", "control", "printers" };
                    for (int i = 0; i < ic.Length; i++) Icon(g, ic[i], c.X + Look.P(6) + (i % 3) * Look.P(34), c.Y + Look.P(6) + (i / 3) * Look.P(30), Look.P(20));
                    break;
                }
                case "iexplore":
                {
                    var w = new Rectangle(mid.X, mid.Y + Look.P(10), mid.Width, mid.Height - Look.P(20));
                    MiniWindow(g, w, "globe", "Internet Explorer");
                    string[] ic = { "back", "forward", "stop", "refresh", "home" };
                    for (int i = 0; i < ic.Length; i++) Icon(g, ic[i], w.X + Look.P(6) + i * Look.P(16), w.Y + Look.P(19), Look.P(12));
                    var addr = new Rectangle(w.X + Look.P(4), w.Y + Look.P(34), w.Width - Look.P(8), Look.P(10));
                    g.FillRectangle(Brushes.White, addr); Look.Thin(g, addr);
                    Look.Text(g, "www.example.com", Small, Color.Black, addr, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    var page = new Rectangle(w.X + Look.P(4), addr.Bottom + Look.P(3), w.Width - Look.P(8), w.Bottom - addr.Bottom - Look.P(7));
                    g.FillRectangle(Brushes.White, page);
                    using (var b = new SolidBrush(Look.Navy)) g.FillRectangle(b, page.X + Look.P(6), page.Y + Look.P(6), page.Width / 2, Look.P(5));
                    using (var b = new SolidBrush(Look.Shadow))
                        for (int i = 0; i < 4; i++) g.FillRectangle(b, page.X + Look.P(6), page.Y + Look.P(16) + i * Look.P(7), page.Width - Look.P(12) - (i == 3 ? Look.P(30) : 0), Look.P(3));
                    break;
                }
                case "control":
                {
                    var w = new Rectangle(mid.X, mid.Y + Look.P(10), mid.Width, mid.Height - Look.P(20));
                    MiniWindow(g, w, "control", "Control Panel");
                    var c = new Rectangle(w.X + Look.P(4), w.Y + Look.P(20), w.Width - Look.P(8), w.Height - Look.P(24));
                    g.FillRectangle(Brushes.White, c);
                    string[] ic = { "mouse", "keyboard", "sound", "display", "network", "power", "date", "fonts", "users" };
                    for (int i = 0; i < ic.Length; i++) Icon(g, ic[i], c.X + Look.P(6) + (i % 3) * Look.P(34), c.Y + Look.P(6) + (i / 3) * Look.P(28), Look.P(20));
                    break;
                }
                case "keys":
                    Icon(g, "keyboard", mid.X + (mid.Width - Look.P(64)) / 2, mid.Y + Look.P(30), Look.P(64));
                    break;
                case "close":
                    Icon(g, "shutdown", mid.X + (mid.Width - Look.P(64)) / 2, mid.Y + Look.P(30), Look.P(64));
                    break;
            }
            g.Clip = clip;
        }

        protected override void Dispose(bool disposing) { if (disposing) blink.Dispose(); base.Dispose(disposing); }
    }
}
