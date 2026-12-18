// Retro95 - "--preview <what>": opens one window, takes a screenshot of the screen after a moment and quits.
// Used to make the README pictures and to check the look on a build machine.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Retro95
{
    internal static class Preview
    {
        public static int Run(string what)
        {
            string output = Environment.GetEnvironmentVariable("RETRO95_SHOT") ?? "retro95-preview.png";
            Form main; bool fullScreen = false;
            Action after = null;
            if (what.StartsWith("wall:"))
            {
                // just one Desktop Theme's wallpaper, as a picture
                var theme = Themes.Find(what.Substring(5));
                if (theme == null) return 1;
                using (var b = Themes.Wallpaper(theme, 960, 600)) { if (b == null) return 1; b.Save(output, System.Drawing.Imaging.ImageFormat.Png); }
                return 0;
            }
            if (what == "era")
            {
                // a modern-looking icon (soft gradient, orange star) through the 1995 icon converter, 16 and 32 pixels
                using (var src = new Bitmap(256, 256))
                {
                    using (var g = Graphics.FromImage(src))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 256, 256), Color.FromArgb(250, 249, 245), Color.FromArgb(225, 220, 205), 90f)) g.FillEllipse(bg, 8, 8, 240, 240);
                        using (var o = new SolidBrush(Color.FromArgb(217, 119, 87)))
                            for (int i = 0; i < 12; i++)
                            {
                                double a = i * Math.PI / 6;
                                var pts = new[] { new PointF(128, 128), new PointF((float)(128 + 100 * Math.Cos(a - 0.12)), (float)(128 + 100 * Math.Sin(a - 0.12))), new PointF((float)(128 + 100 * Math.Cos(a + 0.12)), (float)(128 + 100 * Math.Sin(a + 0.12))) };
                                g.FillPolygon(o, pts);
                            }
                    }
                    using (var e16 = Icons.Era(src, 16)) using (var e32 = Icons.Era(src, 32))
                    using (var outp = new Bitmap(e16.Width + e32.Width + 30, Math.Max(e16.Height, e32.Height) + 20))
                    {
                        using (var g = Graphics.FromImage(outp)) { g.Clear(Look.Face); g.DrawImage(e16, 10, 10); g.DrawImage(e32, e16.Width + 20, 10); }
                        outp.Save(output, ImageFormat.Png);
                    }
                }
                return 0;
            }
            switch (what)
            {
                case "shell":
                    Prefs.Set("Welcomed", true); Prefs.Set("Sound", false); Prefs.Set("WinKey", false);
                    var shell = new Shell();
                    main = new Explorer(Shell.ControlPanel, false);
                    after = delegate { main.Location = new Point(Look.P(140), Look.P(60)); var t2 = new Timer { Interval = 800 }; t2.Tick += delegate { t2.Stop(); shell.ShowStartMenu(); }; t2.Start(); };
                    fullScreen = true;
                    break;
                case "explorer": main = new Explorer(Shell.MyComputer, false); break;
                case "explore": main = new Explorer(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), true); break;
                case "control": main = new Explorer(Shell.ControlPanel, false); break;
                case "notepad": main = new Notepad(""); after = delegate { ((Control)main.Controls[0]).Text = "Welcome to Retro95!\r\n\r\nThis is Notepad. Type here, then use File > Save.\r\n"; }; break;
                case "write": main = new Write(""); break;
                case "paint": main = new Paint(""); break;
                case "calc": main = new Calculator(); break;
                case "mines": main = new Mines(); break;
                case "run": main = new RunDialog(); break;
                case "find": main = new FindFiles(""); break;
                case "display": main = new DisplayProperties(); break;
                case "themes": main = new DesktopThemes(); break;
                case "taskbar":
                    main = Dialogs.TaskbarProperties(null);
                    after = delegate { foreach (Control c in main.Controls) { var tc = c as TabControl; if (tc != null) tc.SelectedIndex = tc.TabCount - 1; } };
                    break;
                case "snapshot": main = new SnapshotViewer(Environment.GetEnvironmentVariable("RETRO95_IMG")); break;
                case "datetime": main = new DateTimeProperties(); break;
                case "volume": main = new VolumeControl(); break;
                case "stack":
                    Prefs.Set("Welcomed", true); Prefs.Set("TourShown", true); Prefs.Set("Sound", false); Prefs.Set("WinKey", false);
                    var sh3 = new Shell();
                    main = new Form { Size = new Size(10, 10), StartPosition = FormStartPosition.Manual, Location = new Point(-100, -100), ShowInTaskbar = false };
                    after = delegate { sh3.Bar.FakeTasks("Windows 95 shell for Windows 11 - Claude|claude", "Screenshot 2026-12-18 at 10.02 - Screenshot|Retro95:snapshot", "Screenshot 2026-12-18 at 10.05 - Screenshot|Retro95:snapshot", "Untitled - Notepad|Retro95:notepad"); };
                    fullScreen = true;
                    break;
                case "notices":
                    Prefs.Set("Welcomed", true); Prefs.Set("TourShown", true); Prefs.Set("Sound", false); Prefs.Set("WinKey", false);
                    var sh4 = new Shell();
                    main = new Form { Size = new Size(10, 10), StartPosition = FormStartPosition.Manual, Location = new Point(-100, -100), ShowInTaskbar = false };
                    after = delegate
                    {
                        Notices.Clear();
                        Notices.Add(null, "Backup finished", "All 1,204 files in Documents were copied to drive E:.", 1);
                        Notices.Add(null, "Low battery", "Your battery is running low (9% remaining). Plug in your PC.", 2);
                        Notices.Add(null, "New message", "Dana: Are we still meeting at 3?", 1);
                        sh4.Bar.Invalidate();
                        if (Environment.GetEnvironmentVariable("RETRO95_OPEN") != null) NotificationsPopup.Toggle(sh4.Bar, sh4.Bar.PartOnScreen("clock"));
                    };
                    fullScreen = true;
                    break;
                case "logon":
                    var back = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = Screen.PrimaryScreen.Bounds, BackColor = Prefs.DesktopColor };
                    main = back; fullScreen = true;
                    after = delegate { var box = LogonScreen.MakeBox(); box.CenterOn(null); box.Show(back); };
                    break;
                case "logonerror":
                    var back2 = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = Screen.PrimaryScreen.Bounds, BackColor = Prefs.DesktopColor };
                    main = back2; fullScreen = true;
                    after = delegate { back2.BeginInvoke((MethodInvoker)delegate { Dialogs.Message(back2, "The Windows password you typed is incorrect.", "Windows Networking", "error"); }); };
                    break;
                case "shutdownscreen": main = new ShutdownScreen(); fullScreen = true; break;
                case "shutdown":
                    var back3 = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = Screen.PrimaryScreen.Bounds, BackColor = Prefs.DesktopColor };
                    main = back3; fullScreen = true;
                    after = delegate { back3.BeginInvoke((MethodInvoker)delegate { Dialogs.ShutDown(); }); };
                    break;
                case "help":
                    var back4 = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = Screen.PrimaryScreen.Bounds, BackColor = Prefs.DesktopColor };
                    main = back4; fullScreen = true;
                    after = delegate { back4.BeginInvoke((MethodInvoker)delegate { Dialogs.HelpTopics(null); }); };
                    break;
                case "mplayer": main = new MediaPlayer(""); break;
                case "sndrec": main = new SoundRecorder(""); break;
                case "system": main = new SystemProperties(); break;
                case "tour": main = new Tour(); after = delegate { int n = int.Parse(Environment.GetEnvironmentVariable("RETRO95_STEP") ?? "0"); for (int i = 0; i < n; i++) ((IButtonControl)((Form)main).AcceptButton).PerformClick(); }; break;
                case "startpins":
                    Prefs.Set("Welcomed", true); Prefs.Set("TourShown", true); Prefs.Set("Sound", false); Prefs.Set("WinKey", false); Pins.PinShellApps();
                    var sh = new Shell();
                    main = new Form { Size = new Size(10, 10), StartPosition = FormStartPosition.Manual, Location = new Point(-100, -100), ShowInTaskbar = false };
                    after = delegate { var t2 = new Timer { Interval = 800 }; t2.Tick += delegate { t2.Stop(); sh.ShowStartMenu(); }; t2.Start(); };
                    fullScreen = true;
                    break;
                case "iexplore": main = new Browser("https://www.example.com/", false); break;
                case "alttab": main = AltTab.Sample(new[] { "Exploring - C:\\", "Untitled - Notepad", "Paint", "Calculator", "Mines", "Control Panel" }, new[] { "explorer", "notepad", "paint", "calc", "mines", "control" }); break;
                case "closeprogram": main = new CloseProgram(delegate { }); break;
                case "center": ControlCenter.Toggle(null); main = Application.OpenForms[Application.OpenForms.Count - 1]; break;
                case "balloon":
                    var host = new Form { Size = new Size(10, 10), StartPosition = FormStartPosition.Manual, Location = new Point(-100, -100), ShowInTaskbar = false };
                    main = host;
                    after = delegate
                    {
                        Balloon95.Show(null, null, "Updates are ready", "Your device will restart outside of active hours. Click here to choose a time that suits you.", 1);
                        Balloon95.Show(null, null, "Low battery", "Your battery is running low (9% remaining). Plug in your PC.", 2);
                    };
                    fullScreen = true;
                    break;
                case "volbar":
                    var host3 = new Form { Size = new Size(10, 10), StartPosition = FormStartPosition.Manual, Location = new Point(-100, -100), ShowInTaskbar = false };
                    main = host3;
                    after = delegate { VolumeBar.Keep = true; if (Environment.GetEnvironmentVariable("RETRO95_OPEN") != null) VolumeBar.ShowBrightness(40); else VolumeBar.Show(0.63f, false); };
                    fullScreen = true;
                    break;
                case "volpopup":
                    var host2 = new Form { Size = new Size(10, 10), StartPosition = FormStartPosition.Manual, Location = new Point(-100, -100), ShowInTaskbar = false };
                    main = host2;
                    after = delegate { var sb = Screen.PrimaryScreen.Bounds; VolumePopup.Toggle(null, new Rectangle(sb.Right - 60, sb.Bottom - 20, 16, 16)); };
                    fullScreen = true;
                    break;
                default:
                    if (what.StartsWith("skin:"))
                    {
                        // a Desktop Theme's whole look: the shell, a window over it, a few taskbar buttons
                        Prefs.Set("Welcomed", true); Prefs.Set("TourShown", true); Prefs.Set("Sound", false); Prefs.Set("WinKey", false);
                        Themes.Apply(Themes.Find(what.Substring(5)), new Themes.Parts { Pointers = false, Sounds = false });
                        var sh5 = new Shell();
                        main = new Notepad("");
                        after = delegate
                        {
                            ((Control)main.Controls[0]).Text = "Dear diary,\r\n\r\nToday the desktop changed its look.\r\n";
                            main.Location = new Point(Look.P(120), Look.P(70));
                            sh5.Bar.FakeTasks("Untitled - Notepad|Retro95:notepad", "My Computer|Retro95:explorer", "Screenshot 1 - Screenshot|Retro95:snapshot", "Screenshot 2 - Screenshot|Retro95:snapshot");
                        };
                        fullScreen = true;
                        break;
                    }
                    if (what.StartsWith("sheet:")) { main = Settings95.Make(what.Substring(6)); break; }
                    if (what.StartsWith("taskbar:"))
                    {
                        main = Dialogs.TaskbarProperties(null); int tab = int.Parse(what.Substring(8));
                        after = delegate { foreach (Control c in main.Controls) { var tc = c as TabControl; if (tc != null) tc.SelectedIndex = tab; } };
                        break;
                    }
                    if (what.StartsWith("system:")) { main = new SystemProperties(what.Substring(7)); break; }
                    if (what.StartsWith("display:"))
                    {
                        main = new DisplayProperties(); int tab = int.Parse(what.Substring(8));
                        after = delegate { foreach (Control c in main.Controls) { var tc = c as TabControl; if (tc != null) tc.SelectedIndex = tab; } };
                        break;
                    }
                    main = new Explorer(Shell.MyComputer, false); break;
            }
            var t = new Timer { Interval = 2500 };
            t.Tick += delegate
            {
                t.Stop();
                try
                {
                    var b = fullScreen ? Screen.PrimaryScreen.Bounds : main.Bounds;
                    if (!fullScreen) b.Inflate(8, 8);
                    var vs = SystemInformation.VirtualScreen;
                    b.Intersect(vs);
                    using (var bmp = new Bitmap(b.Width, b.Height))
                    {
                        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(b.Location, Point.Empty, b.Size);
                        bmp.Save(output, ImageFormat.Png);
                    }
                }
                catch (Exception ex) { Console.Error.WriteLine(ex); }
                Environment.Exit(0);
            };
            if (main.Visible) { if (after != null) after(); t.Start(); }
            else main.Shown += delegate { if (after != null) after(); t.Start(); };
            Application.Run(main);
            return 0;
        }
    }
}
