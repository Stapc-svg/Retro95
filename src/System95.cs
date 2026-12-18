// Retro95 - the 1995 versions of Windows' own little system programs:
// Close Program (Ctrl+Shift+Esc), Date/Time Properties, Volume Control and System Properties,
// and the switch that sends Windows' own Notepad, Paint, Calculator... to the Retro95 ones.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Retro95
{
    /// <summary>Windows' system programs, opened as their Retro95 versions (Taskbar Properties > "Use the 1995 system programs").</summary>
    internal static class SystemApps
    {
        public static bool On { get { return Prefs.Get("ClassicSystemApps", true); } }

        /// <summary>If this program (a file, shortcut or Store app id) is one Retro95 has its own version of, opens that.</summary>
        public static bool Redirect(string fileOrId)
        {
            if (!On || string.IsNullOrEmpty(fileOrId)) return false;
            string app = Which(fileOrId);
            if (app == null) return false;
            Open(app);
            return true;
        }

        public static void Open(string app)
        {
            switch (app)
            {
                case "taskmgr": if (Shell.Current != null) Shell.Current.ShowCloseProgram(); else Shell.RunApp("closeprogram", ""); break;
                case "explorer": Shell.OpenExplorer(Shell.MyComputer, true); break;
                case "controlpanel": Shell.OpenControlPanel(); break;
                default:
                    if (app.StartsWith("ms-settings:")) { var c = Settings95.ClassicFor(app); Settings95.Open(c[0], c[1]); break; }
                    Shell.RunApp(app, ""); break;
            }
        }

        static string Which(string s)
        {
            string low = s.ToLowerInvariant();
            // Store apps: "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App"
            if (low.Contains("!"))
            {
                if (low.StartsWith("microsoft.windowsnotepad_")) return "notepad";
                if (low.StartsWith("microsoft.paint_")) return "paint";
                if (low.StartsWith("microsoft.windowscalculator_")) return "calc";
                if (low.StartsWith("microsoft.screensketch_")) return "snapshot";
                if (low.StartsWith("microsoft.windowsalarms_")) return "datetime";
                if (low.StartsWith("windows.immersivecontrolpanel_")) return "controlpanel";
                return null;
            }
            if (low.StartsWith("ms-settings:")) return Settings95.ClassicFor(low) != null ? low : null;
            string name = Path.GetFileNameWithoutExtension(low);
            switch (name)
            {
                case "notepad": return "notepad";
                case "paint": case "mspaint": case "pbrush": return "paint";
                case "calculator": case "calc": return "calc";
                case "wordpad": case "write": return "write";
                case "snipping tool": case "snippingtool": return "snapshot";
                case "task manager": case "taskmgr": return "taskmgr";
                case "file explorer": return "explorer";
                case "volume mixer": case "sndvol": case "sndvol32": return "volume";
                case "timedate": return "datetime";
                case "sysdm": case "system information": return name == "sysdm" ? "system" : null;
                case "settings": return "controlpanel";
                case "control panel": return "controlpanel";
            }
            return null;
        }
    }

    // ---- Close Program ----
    /// <summary>The 1995 Close Program box: the open programs, End Task, Shut Down.</summary>
    internal class CloseProgram : Window95
    {
        readonly ListBox list;
        readonly List<IntPtr> handles = new List<IntPtr>();

        public CloseProgram(Action shutDown)
        {
            Text = "Close Program";
            IconName = "app";
            MakeDialog();
            ShowInTaskbar = true;
            TopMost = true;
            SetInnerSize(Look.P(372), Look.P(260));
            var inner = Inner;
            list = new ListBox { Font = Look.UI, Location = new Point(inner.X + Look.P(10), inner.Y + Look.P(10)), Size = new Size(inner.Width - Look.P(20), Look.P(140)), IntegralHeight = false };
            Controls.Add(list);
            Controls.Add(new Label
            {
                Text = "WARNING: Ending a program that isn't responding loses any unsaved work in it. Task Manager shows everything that's running, including programs without a window.",
                Font = Look.UI, Location = new Point(inner.X + Look.P(10), inner.Y + Look.P(156)), Size = new Size(inner.Width - Look.P(20), Look.P(58))
            });
            int y = inner.Bottom - Look.P(33), w = Look.P(75), gap = Look.P(4);
            var end = new Button95("&End Task", delegate { EndTask(); }) { Location = new Point(inner.X + Look.P(10), y) };
            var shut = new Button95("&Shut Down", delegate { Close(); if (shutDown != null) shutDown(); }) { Location = new Point(end.Right + gap, y), Enabled = shutDown != null };
            var tm = new Button95("&Task Manager", delegate { Close(); Shell.Launch("taskmgr.exe", ""); }) { Location = new Point(shut.Right + gap, y), Width = Look.P(84) };
            var cancel = new Button95("Cancel", delegate { Close(); }) { Location = new Point(inner.Right - Look.P(10) - w, y) };
            Controls.AddRange(new Control[] { end, shut, tm, cancel });
            AcceptButton = end; CancelButton = cancel;
            list.DoubleClick += delegate { EndTask(); };
            Fill();
            CenterOn(null);
        }

        void Fill()
        {
            list.Items.Clear(); handles.Clear();
            foreach (var h in Native.TaskWindows(null))
            {
                string t = Native.Title(h);
                if (t.Length == 0) continue;
                list.Items.Add(t); handles.Add(h);
            }
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }

        void EndTask()
        {
            int i = list.SelectedIndex;
            if (i < 0) return;
            var h = handles[i];
            string title = (string)list.Items[i];
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            // give it a few seconds; a program that doesn't close is "not responding"
            var t = new System.Windows.Forms.Timer { Interval = 5000 };
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                if (IsDisposed) return;
                if (Native.IsWindow(h) && Native.IsWindowVisible(h))
                {
                    if (Dialogs.YesNo(this, title + "\n\nThis program is not responding. To end it now, click Yes. You will lose any unsaved information in it.", "Close Program", "warning"))
                        try { Process.GetProcessById((int)pid).Kill(); } catch (Exception ex) { Dialogs.Message(this, ex.Message, "Close Program", "error"); }
                }
                Fill();
            };
            t.Start();
            list.Items[i] = title + "  (closing...)";
        }
    }

    // ---- Date/Time Properties ----
    internal class DateTimeProperties : Window95
    {
        readonly MonthCalendar cal;
        readonly ClockFace clock;
        readonly Label digital;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 1000 };

        public DateTimeProperties()
        {
            Text = "Date/Time Properties";
            IconName = "clock";
            MakeDialog();
            ShowInTaskbar = true;
            SetInnerSize(Look.P(400), Look.P(300));
            var inner = Inner;
            var tabs = new TabControl { Font = Look.UI, Location = new Point(inner.X + Look.P(6), inner.Y + Look.P(6)), Size = new Size(inner.Width - Look.P(12), inner.Height - Look.P(44)) };
            var dt = new TabPage("Date && Time") { BackColor = Look.Face };
            var tz = new TabPage("Time Zone") { BackColor = Look.Face };
            tabs.TabPages.Add(dt); tabs.TabPages.Add(tz);

            var gDate = new GroupBox { Text = "Date", Font = Look.UI, Location = new Point(Look.P(8), Look.P(8)), Size = new Size(Look.P(196), Look.P(200)) };
            cal = new MonthCalendar { MaxSelectionCount = 1, Location = new Point(Look.P(8), Look.P(20)), Font = Look.UI, ShowToday = false, ShowTodayCircle = true };
            gDate.Controls.Add(cal);
            var gTime = new GroupBox { Text = "Time", Font = Look.UI, Location = new Point(Look.P(212), Look.P(8)), Size = new Size(tabs.Width - Look.P(228), Look.P(200)) };
            clock = new ClockFace { Location = new Point((gTime.Width - Look.P(120)) / 2, Look.P(22)), Size = new Size(Look.P(120), Look.P(120)) };
            digital = new Label { Font = Look.UI, TextAlign = ContentAlignment.MiddleCenter, BorderStyle = BorderStyle.Fixed3D, BackColor = Color.White, Location = new Point(Look.P(20), Look.P(156)), Size = new Size(gTime.Width - Look.P(40), Look.P(22)) };
            gTime.Controls.AddRange(new Control[] { clock, digital });
            dt.Controls.AddRange(new Control[] { gDate, gTime });
            dt.Controls.Add(new Label { Text = "Current time zone: " + TimeZoneInfo.Local.StandardName, Font = Look.UI, Location = new Point(Look.P(8), Look.P(216)), AutoSize = true });

            var zone = TimeZoneInfo.Local;
            tz.Controls.Add(new Label { Text = zone.DisplayName, Font = Look.UI, Location = new Point(Look.P(10), Look.P(12)), Size = new Size(tabs.Width - Look.P(30), Look.P(30)) });
            tz.Controls.Add(new WorldMap { Location = new Point(Look.P(10), Look.P(46)), Size = new Size(tabs.Width - Look.P(30), Look.P(130)), Offset = zone.GetUtcOffset(DateTime.Now) });
            tz.Controls.Add(new CheckBox { Text = "Automatically adjust clock for &daylight saving changes", Font = Look.UI, Checked = zone.SupportsDaylightSavingTime, Enabled = false, Location = new Point(Look.P(10), Look.P(184)), AutoSize = true });

            var change = new Button95("C&hange...", delegate { Shell.Launch("ms-settings:dateandtime", ""); }) { Location = new Point(inner.X + Look.P(6), inner.Bottom - Look.P(31)) };
            var ok = new Button95("OK", delegate { Close(); }) { Location = new Point(inner.Right - Look.P(166), inner.Bottom - Look.P(31)) };
            var cancel = new Button95("Cancel", delegate { Close(); }) { Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(31)) };
            Controls.AddRange(new Control[] { tabs, change, ok, cancel });
            AcceptButton = ok; CancelButton = cancel;
            tick.Tick += delegate { Update2(); };
            tick.Start();
            Update2();
            CenterOn(null);
        }

        void Update2()
        {
            var now = DateTime.Now;
            clock.Time = now; clock.Invalidate();
            digital.Text = now.ToString("h:mm:ss tt");
            if (cal.SelectionStart.Date != now.Date && !cal.Focused) cal.SetDate(now);
        }

        protected override void OnFormClosed(FormClosedEventArgs e) { tick.Stop(); base.OnFormClosed(e); }

        /// <summary>The round clock with hands, like the 1995 one.</summary>
        class ClockFace : Control
        {
            public DateTime Time = DateTime.Now;
            public ClockFace() { DoubleBuffered = true; BackColor = Look.Face; }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.None;
                int s = Look.S;
                var c = new Point(Width / 2, Height / 2);
                int r = Math.Min(Width, Height) / 2 - Look.P(6);
                // the hour dots: green-blue squares, bigger at 12, 3, 6, 9
                for (int i = 0; i < 60; i++)
                {
                    double a = i * Math.PI / 30;
                    int x = c.X + (int)(r * Math.Sin(a)), y = c.Y - (int)(r * Math.Cos(a));
                    if (i % 5 == 0)
                    {
                        int d = (i % 15 == 0 ? 4 : 3) * s;
                        using (var b = new SolidBrush(Look.Teal)) g.FillRectangle(b, x - d / 2, y - d / 2, d, d);
                        g.FillRectangle(Brushes.White, x - d / 2, y - d / 2, d, s); g.FillRectangle(Brushes.White, x - d / 2, y - d / 2, s, d);
                        g.FillRectangle(Brushes.Black, x - d / 2, y + d / 2 - s, d, s); g.FillRectangle(Brushes.Black, x + d / 2 - s, y - d / 2, s, d);
                    }
                    else g.FillRectangle(Brushes.Black, x - s / 2, y - s / 2, s, s);
                }
                Hand(g, c, Time.Hour % 12 * 30 + Time.Minute / 2.0, r * 0.5, 3 * s, Look.Teal);
                Hand(g, c, Time.Minute * 6 + Time.Second / 10.0, r * 0.75, 2 * s, Look.Teal);
                Hand(g, c, Time.Second * 6, r * 0.85, s, Color.Black);
            }
            static void Hand(Graphics g, Point c, double deg, double len, int w, Color col)
            {
                double a = deg * Math.PI / 180;
                var tip = new PointF(c.X + (float)(len * Math.Sin(a)), c.Y - (float)(len * Math.Cos(a)));
                using (var p = new Pen(Color.Black, w + 2)) g.DrawLine(p, c, tip);
                using (var p = new Pen(col, w)) g.DrawLine(p, c, tip);
            }
        }

        /// <summary>A plain world strip with the time zone's band lit up, as the 1995 Time Zone tab had.</summary>
        internal class WorldMap : Control
        {
            public TimeSpan Offset;
            public Color Sea = Look.Teal;
            public WorldMap() { DoubleBuffered = true; }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var r = ClientRectangle;
                using (var sea = new SolidBrush(Sea)) g.FillRectangle(sea, r);
                // rough continents (longitude -180..180 -> x, latitude 80..-60 -> y)
                float[][] land = {
                    new float[] { -165, 70, -60, 50, -80, 10, -120, 20 },      // North America
                    new float[] { -80, 10, -35, -5, -70, -55, -80, -20 },      // South America
                    new float[] { -10, 70, 40, 70, 30, 35, -10, 36 },          // Europe
                    new float[] { -18, 35, 50, 30, 40, -35, 15, -35 },         // Africa
                    new float[] { 40, 75, 180, 70, 120, 20, 60, 10 },          // Asia
                    new float[] { 112, -12, 154, -12, 150, -40, 115, -35 },    // Australia
                };
                Func<float, float, PointF> P = (lon, lat) => new PointF(r.X + (lon + 180) / 360f * r.Width, r.Y + (80 - lat) / 140f * r.Height);
                using (var b = new SolidBrush(Color.FromArgb(0, 128, 0)))
                    foreach (var poly in land)
                    {
                        var pts = new PointF[poly.Length / 2];
                        for (int i = 0; i < pts.Length; i++) pts[i] = P(poly[2 * i], poly[2 * i + 1]);
                        g.FillPolygon(b, pts);
                    }
                float lon0 = (float)Offset.TotalHours * 15;
                var band = RectangleF.FromLTRB(P(lon0 - 7.5f, 0).X, r.Y, P(lon0 + 7.5f, 0).X, r.Bottom);
                using (var hb = new SolidBrush(Color.FromArgb(90, 255, 255, 0))) g.FillRectangle(hb, band);
                Look.Sunken(g, r);
            }
        }
    }

    // ---- Volume Control ----
    /// <summary>The 1995 Volume Control: a column for the speakers and one for each program playing sound.</summary>
    internal class VolumeControl : Window95
    {
        readonly Panel cols;
        readonly ToolStripStatusLabel device;
        readonly System.Windows.Forms.Timer meterTimer = new System.Windows.Forms.Timer { Interval = 80 };
        LevelMeter meter;

        public VolumeControl()
        {
            Text = "Volume Control";
            IconName = "sound";
            HasMaximize = false; Resizable = false;
            ShowInTaskbar = true;
            var menu = MakeMenu(this);
            AddMenu(menu, "&Options",
                Item("&Properties", Keys.None, delegate { Settings95.Open("sounds", ""); }),
                Item("&Refresh", Keys.F5, delegate { Fill(); }),
                Item("&Windows Mixer...", Keys.None, delegate { Shell.Launch("sndvol.exe", ""); }),
                new ToolStripSeparator(),
                Item("E&xit", Keys.None, delegate { Close(); }));
            AddMenu(menu, "&Help",
                Item("&Help Topics", Keys.None, delegate { Dialogs.HelpTopics(this); }),
                new ToolStripSeparator(),
                Item("&About Volume Control", Keys.None, delegate { Dialogs.About(this); }));
            cols = new Panel { Dock = DockStyle.Fill, BackColor = Look.Face };
            var status = MakeStatus();
            device = Pane("", true);
            status.Items.Add(device);
            Controls.Add(cols);
            Controls.Add(status);
            Controls.Add(menu);
            Fill();
            meterTimer.Tick += delegate { if (meter != null) meter.Level = Audio.Peak(); };
            meterTimer.Start();
            FormClosed += delegate { meterTimer.Dispose(); };
        }

        void Fill()
        {
            cols.SuspendLayout();
            cols.Controls.Clear();
            float v; bool m; float bal;
            bool ok = Audio.Get(out v, out m);
            bool hasBal = Audio.GetBalance(out bal);
            int x = 0;
            var master = Column("Volume Control", ok ? v : 0, ok && m, ok, hasBal ? bal : 0, hasBal, x2 => Audio.SetVolume(x2), x2 => Audio.SetMute(x2), b => Audio.SetBalance(b), true);
            master.Left = x; cols.Controls.Add(master); x += master.Width;
            foreach (var s in AudioSessions.List())
            {
                var sess = s;
                float sb; bool sbOk = sess.GetBalance(out sb);
                var c = Column(s.Name, s.Volume, s.Muted, true, sbOk ? sb : 0, sbOk, x2 => sess.SetVolume(x2), x2 => sess.SetMute(x2), b => sess.SetBalance(b), false);
                c.Left = x; cols.Controls.Add(c); x += c.Width;
            }
            cols.ResumeLayout();
            device.Text = AudioDevices.DefaultName() ?? "Speakers";
            int w = Math.Min(x, Screen.PrimaryScreen.WorkingArea.Width - Look.P(40));
            SetInnerSize(Math.Max(Look.P(180), w), Look.P(232) + MainMenuStrip.Height + Look.P(22));
        }

        /// <summary>One column: name, Balance (speaker, slider, speaker), Volume (a tall slider), Mute.</summary>
        Panel Column(string name, float vol, bool muted, bool enabled, float balance, bool balanceOk, Action<float> set, Action<bool> mute, Action<float> setBalance, bool master)
        {
            int W = Look.P(92);
            var p = new Panel { Size = new Size(W, Look.P(232)), Top = 0 };
            p.Paint += (s, e) => Look.EtchV(e.Graphics, p.Width - Look.P(2), Look.P(2), p.Height - Look.P(2));
            p.Controls.Add(new Label { Text = name, Font = Look.UI, Location = new Point(Look.P(6), Look.P(6)), Size = new Size(W - Look.P(10), Look.P(14)), AutoEllipsis = true, UseMnemonic = false });
            p.Controls.Add(new Label { Text = "Balance:", Font = Look.UI, Location = new Point(Look.P(6), Look.P(24)), AutoSize = true });
            p.Controls.Add(new PictureBox { Image = Icons.Get("speakerl", false), Location = new Point(Look.P(2), Look.P(44)), Size = new Size(Look.P(16), Look.P(16)) });
            p.Controls.Add(new PictureBox { Image = Icons.Get("speakerr", false), Location = new Point(W - Look.P(22), Look.P(44)), Size = new Size(Look.P(16), Look.P(16)) });
            var bal = new Slider95 { Minimum = -100, Maximum = 100, TickFrequency = 100, SmallChange = 5, LargeChange = 25, Value = (int)Math.Round(balance * 100), Enabled = enabled && balanceOk,
                Location = new Point(Look.P(17), Look.P(38)), Size = new Size(W - Look.P(40), Look.P(32)) };
            bal.ValueChanged += delegate { setBalance(bal.Value / 100f); };
            p.Controls.Add(bal);
            p.Controls.Add(new EtchLine { Location = new Point(Look.P(6), Look.P(76)), Width = W - Look.P(14) });
            p.Controls.Add(new Label { Text = "Volume:", Font = Look.UI, Location = new Point(Look.P(6), Look.P(84)), AutoSize = true });
            var tb = new Slider95 { Vertical = true, Reversed = true, Ticks = TickSide.Both, Minimum = 0, Maximum = 100, TickFrequency = 17, SmallChange = 2, LargeChange = 10, Value = (int)Math.Round(vol * 100), Enabled = enabled,
                Location = new Point(Look.P(18), Look.P(100)), Size = new Size(Look.P(40), Look.P(100)) };
            tb.ValueChanged += delegate { set(tb.Value / 100f); };
            tb.Released += delegate { if (master) Sounds.VolumeDing(); };
            p.Controls.Add(tb);
            if (master)
            {
                meter = new LevelMeter { Location = new Point(Look.P(64), Look.P(104)), Size = new Size(Look.P(12), Look.P(92)) };
                p.Controls.Add(meter);
            }
            var cb = new CheckBox { Text = master ? "&Mute all" : "&Mute", Font = Look.UI, FlatStyle = FlatStyle.System, Checked = muted, Enabled = enabled, Location = new Point(Look.P(6), Look.P(206)), AutoSize = true };
            cb.CheckedChanged += delegate { mute(cb.Checked); };
            p.Controls.Add(cb);
            return p;
        }
    }

    /// <summary>A sunken bar that fills with green blocks (yellow and red near the top) as the sound gets louder.</summary>
    internal class LevelMeter : Control
    {
        float level, shown;
        public LevelMeter() { DoubleBuffered = true; BackColor = Look.Face; }
        public float Level { set { level = Math.Max(0, Math.Min(1, value)); shown = Math.Max(level, shown * 0.8f); Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; int s = Look.S;
            using (var b = new SolidBrush(Color.Black)) g.FillRectangle(b, ClientRectangle);
            Look.Sunken(g, ClientRectangle);
            int n = Math.Max(1, (Height - 4 * s) / (3 * s));
            int on = (int)Math.Round(shown * n);
            for (int i = 0; i < on; i++)
            {
                Color c = i >= n * 0.85 ? Color.Red : i >= n * 0.65 ? Color.Yellow : Color.Lime;
                using (var b = new SolidBrush(c)) g.FillRectangle(b, 3 * s, Height - 2 * s - (i + 1) * 3 * s, Width - 6 * s, 2 * s);
            }
        }
    }

    /// <summary>The programs playing sound, each with its own volume (Windows' per-app volume mixer).</summary>
    internal static class AudioSessions
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int mask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionManager2
        {
            [PreserveSig] int GetAudioSessionControl(IntPtr guid, int flags, out IntPtr control);
            [PreserveSig] int GetSimpleAudioVolume(IntPtr guid, int flags, out IntPtr volume);
            [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
        }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionEnumerator
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object session);
        }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionControl2
        {
            [PreserveSig] int GetState(out int state);
            [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            [PreserveSig] int SetDisplayName(string name, IntPtr ctx);
            [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
            [PreserveSig] int SetIconPath(string path, IntPtr ctx);
            [PreserveSig] int GetGroupingParam(out Guid g);
            [PreserveSig] int SetGroupingParam(ref Guid g, IntPtr ctx);
            [PreserveSig] int RegisterAudioSessionNotification(IntPtr n);
            [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
            [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetProcessId(out uint pid);
            [PreserveSig] int IsSystemSoundsSession();
        }
        [ComImport, Guid("87CE5498-68D6-44E5-9215-6F7535A7B2E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface ISimpleAudioVolume
        {
            [PreserveSig] int SetMasterVolume(float level, IntPtr ctx);
            [PreserveSig] int GetMasterVolume(out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr ctx);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        public class Session
        {
            public string Name; public float Volume; public bool Muted;
            internal ISimpleAudioVolume Vol;
            public void SetVolume(float v) { try { Vol.SetMasterVolume(Math.Max(0f, Math.Min(1f, v)), IntPtr.Zero); } catch { } }
            public void SetMute(bool m) { try { Vol.SetMute(m, IntPtr.Zero); } catch { } }
            internal IChannelAudioVolume Channels;
            public bool GetBalance(out float b)
            {
                b = 0;
                try
                {
                    uint n; if (Channels == null || Channels.GetChannelCount(out n) != 0 || n < 2) return false;
                    float l, r; Channels.GetChannelVolume(0, out l); Channels.GetChannelVolume(1, out r);
                    b = Balance.Of(l, r); return true;
                }
                catch { return false; }
            }
            public void SetBalance(float b)
            {
                try
                {
                    uint n; if (Channels == null || Channels.GetChannelCount(out n) != 0 || n < 2) return;
                    Channels.SetChannelVolume(0, Balance.Left(1, b), IntPtr.Zero);
                    Channels.SetChannelVolume(1, Balance.Right(1, b), IntPtr.Zero);
                }
                catch { }
            }
        }
        [ComImport, Guid("1C158861-B533-4B30-B1CF-E853E51C59B8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IChannelAudioVolume
        {
            [PreserveSig] int GetChannelCount(out uint count);
            [PreserveSig] int SetChannelVolume(uint index, float level, IntPtr ctx);
            [PreserveSig] int GetChannelVolume(uint index, out float level);
        }

        public static List<Session> List()
        {
            var list = new List<Session>();
            if (!Native.IsWindows) return list;
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                IMMDevice dev;
                if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return list;
                var iid = typeof(IAudioSessionManager2).GUID;
                object o;
                if (dev.Activate(ref iid, 0x17, IntPtr.Zero, out o) != 0) return list;
                var mgr = (IAudioSessionManager2)o;
                IAudioSessionEnumerator se;
                if (mgr.GetSessionEnumerator(out se) != 0) return list;
                int n; se.GetCount(out n);
                var seen = new HashSet<string>();
                for (int i = 0; i < n; i++)
                {
                    object so;
                    if (se.GetSession(i, out so) != 0 || so == null) continue;
                    var ctl = so as IAudioSessionControl2;
                    var vol = so as ISimpleAudioVolume;
                    if (ctl == null || vol == null) continue;
                    int state; ctl.GetState(out state);
                    if (state == 2) continue;   // expired
                    string name = null;
                    if (ctl.IsSystemSoundsSession() == 0) name = "System Sounds";
                    else
                    {
                        uint pid; ctl.GetProcessId(out pid);
                        string dn; ctl.GetDisplayName(out dn);
                        if (!string.IsNullOrEmpty(dn) && !dn.StartsWith("@")) name = dn;
                        else try { using (var p = Process.GetProcessById((int)pid)) name = string.IsNullOrEmpty(p.MainWindowTitle) || p.MainWindowTitle.Length > 24 ? p.ProcessName : p.MainWindowTitle; } catch { name = "Program " + pid; }
                    }
                    if (!seen.Add(name)) continue;
                    float v; bool m;
                    vol.GetMasterVolume(out v); vol.GetMute(out m);
                    list.Add(new Session { Name = name, Volume = v, Muted = m, Vol = vol, Channels = so as IChannelAudioVolume });
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            return list;
        }
    }

    // ---- System Properties ----
    internal class SystemProperties : Window95
    {
        [StructLayout(LayoutKind.Sequential)]
        class MEMORYSTATUSEX { public uint dwLength = 64, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX m);

        public SystemProperties() : this("") { }
        public SystemProperties(string select)
        {
            Text = "System Properties";
            IconName = "system";
            MakeDialog();
            ShowInTaskbar = true;
            SetInnerSize(Look.P(400), Look.P(420));
            var inner = Inner;
            var tabs = new TabControl { Font = Look.UI, Location = new Point(inner.X + Look.P(6), inner.Y + Look.P(6)), Size = new Size(inner.Width - Look.P(12), inner.Height - Look.P(44)) };
            var gen = new TabPage("General") { BackColor = Look.Face };
            var dev = new TabPage("Device Manager") { BackColor = Look.Face };
            var perf = new TabPage("Performance") { BackColor = Look.Face };
            var screen = new TabPage("Screen") { BackColor = Look.Face };
            var storage = new TabPage("Storage") { BackColor = Look.Face };
            var options = new TabPage("Options") { BackColor = Look.Face };
            tabs.Multiline = true;
            tabs.TabPages.AddRange(new[] { gen, dev, perf, screen, storage, options });
            AddScreen(screen, tabs.Width - Look.P(8));
            AddStorage(storage, tabs.Width - Look.P(8));
            AddOptions(options, tabs.Width - Look.P(8));
            foreach (TabPage tp in tabs.TabPages) if (!string.IsNullOrEmpty(select) && tp.Text.Equals(select, StringComparison.OrdinalIgnoreCase)) tabs.SelectedTab = tp;

            // General
            gen.Controls.Add(new PictureBox { Image = Icons.Get("computer", true), SizeMode = PictureBoxSizeMode.Zoom, Location = new Point(Look.P(20), Look.P(24)), Size = new Size(Look.P(96), Look.P(96)) });
            var mem = new MEMORYSTATUSEX();
            try { GlobalMemoryStatusEx(mem); } catch { }
            string os = Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName") ?? "Microsoft Windows";
            string ver = Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion") ?? "";
            string build = Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild") ?? Environment.OSVersion.Version.Build.ToString();
            // Windows 11 still calls itself "Windows 10" in ProductName; its build number tells them apart
            // (Environment.OSVersion can't: .NET Framework reports an old version to programs without a manifest)
            int buildNo; if (int.TryParse(build, out buildNo) && buildNo >= 22000) os = os.Replace("Windows 10", "Windows 11");
            string owner = Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "RegisteredOwner") ?? Environment.UserName;
            string cpu = Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString") ?? "Unknown processor";
            var lines = new[]
            {
                "System:", "    " + os, "    " + (ver.Length > 0 ? "Version " + ver + ", " : "") + "build " + build, "    with the Retro95 shell", "",
                "Registered to:", "    " + owner, "    " + Environment.MachineName, "",
                "Computer:", "    " + cpu.Trim(), "    " + Environment.ProcessorCount + " processors", "    " + (mem.ullTotalPhys / (1024 * 1024)).ToString("N0") + " MB RAM",
            };
            gen.Controls.Add(new Label { Text = string.Join("\n", lines), Font = Look.UI, Location = new Point(Look.P(140), Look.P(24)), Size = new Size(tabs.Width - Look.P(160), Look.P(260)) });

            // Device Manager (read in the background: WMI takes a moment)
            var tree = new TreeView { Font = Look.UI, Location = new Point(Look.P(10), Look.P(10)), Size = new Size(tabs.Width - Look.P(30), tabs.Height - Look.P(80)), ShowLines = true };
            tree.Nodes.Add("Looking for devices...");
            dev.Controls.Add(tree);
            dev.Controls.Add(new Button95("&Properties...", delegate { Shell.Launch("devmgmt.msc", ""); }) { Location = new Point(Look.P(10), tabs.Height - Look.P(62)), Width = Look.P(110) });
            var th = new Thread(delegate ()
            {
                var groups = new SortedDictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    using (var s = new System.Management.ManagementObjectSearcher("SELECT Name, PNPClass FROM Win32_PnPEntity WHERE Present = TRUE"))
                        foreach (System.Management.ManagementObject o in s.Get())
                        {
                            string cls = o["PNPClass"] as string, name = o["Name"] as string;
                            if (string.IsNullOrEmpty(cls) || string.IsNullOrEmpty(name)) continue;
                            List<string> l; if (!groups.TryGetValue(cls, out l)) groups[cls] = l = new List<string>();
                            if (!l.Contains(name)) l.Add(name);
                        }
                }
                catch (Exception ex) { Program.Log(ex); }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        tree.BeginUpdate(); tree.Nodes.Clear();
                        var root = tree.Nodes.Add(Environment.MachineName);
                        foreach (var kv in groups) { var n = root.Nodes.Add(kv.Key); kv.Value.Sort(); foreach (var d in kv.Value) n.Nodes.Add(d); }
                        if (groups.Count == 0) root.Nodes.Add("(Device information isn't available)");
                        root.Expand(); tree.EndUpdate();
                    });
                }
                catch { }
            }) { IsBackground = true };
            HandleCreated += delegate { th.Start(); };

            // Performance
            var g1 = new GroupBox { Text = "Performance status", Font = Look.UI, Location = new Point(Look.P(10), Look.P(10)), Size = new Size(tabs.Width - Look.P(30), Look.P(170)) };
            string pl = string.Format("Memory:\t{0:N0} MB\nSystem Resources:\t{1}% free\nFile System:\t64-bit\nVirtual Memory:\t64-bit\nDisk Compression:\tNot installed\nPC Cards (PCMCIA):\tNo PC Card sockets are installed.",
                mem.ullTotalPhys / (1024 * 1024), 100 - mem.dwMemoryLoad);
            g1.Controls.Add(new Label { Text = pl.Replace("\t", "    "), Font = Look.UI, Location = new Point(Look.P(12), Look.P(22)), Size = new Size(g1.Width - Look.P(24), Look.P(110)) });
            g1.Controls.Add(new Label { Text = "Your system is configured for optimal performance.", Font = Look.UI, Location = new Point(Look.P(12), Look.P(140)), AutoSize = true });
            perf.Controls.Add(g1);
            var g2 = new GroupBox { Text = "Advanced settings", Font = Look.UI, Location = new Point(Look.P(10), Look.P(190)), Size = new Size(tabs.Width - Look.P(30), Look.P(60)) };
            g2.Controls.Add(new Button95("&File System...", delegate { Shell.Launch("SystemPropertiesAdvanced.exe", ""); }) { Location = new Point(Look.P(12), Look.P(22)), Width = Look.P(96) });
            g2.Controls.Add(new Button95("&Graphics...", delegate { Shell.Launch("ms-settings:display-advancedgraphics", ""); }) { Location = new Point(Look.P(114), Look.P(22)), Width = Look.P(96) });
            g2.Controls.Add(new Button95("&Virtual Memory...", delegate { Shell.Launch("SystemPropertiesPerformance.exe", ""); }) { Location = new Point(Look.P(216), Look.P(22)), Width = Look.P(110) });
            perf.Controls.Add(g2);

            var ok = new Button95("OK", delegate { Close(); }) { Location = new Point(inner.Right - Look.P(166), inner.Bottom - Look.P(31)) };
            var cancel = new Button95("Cancel", delegate { Close(); }) { Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(31)) };
            Controls.AddRange(new Control[] { tabs, ok, cancel });
            AcceptButton = ok; CancelButton = cancel;
            CenterOn(null);
        }

        void AddScreen(TabPage tp, int width)
        {
            var p = new Page(width);
            tp.Controls.Add(p);
            p.Group("Brightness");
            p.Slider("", 0, 100, () => { int b = Brightness.Get(); if (b < 0) throw new Exception("no brightness control"); return b; }, v => Brightness.Set(v), "Dim", "Bright");
            p.Note("External monitors usually set their brightness with their own buttons.");
            p.Group("Screen area");
            var modes = ScreenModes.List();
            var cur = ScreenModes.Current();
            p.Choice("Resolution:", modes.Select(m => m.Width + " by " + m.Height + " pixels").ToArray(), () => modes.FindIndex(m => m == cur), i =>
            {
                var before = ScreenModes.Current();
                if (modes[i] == before) return;
                ScreenModes.Set(modes[i]);
                if (!ScreenModes.Confirm(this)) ScreenModes.Set(before);
            });
            int dpi = 96;
            using (var g = CreateGraphics()) dpi = (int)g.DpiX;
            p.Value("Scale (text and apps):", (dpi * 100 / 96) + "%");
            p.EndGroup();
            p.Links("Display|display", "Night light|nightlight", "Graphics|display-advancedgraphics", "Advanced display|display-advanced");
        }

        void AddStorage(TabPage tp, int width)
        {
            var p = new Page(width);
            tp.Controls.Add(p);
            var lv = p.List(150, "Drive*30", "Used*20", "Free*20", "Size*20");
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady) continue;
                    var it = new ListViewItem((d.VolumeLabel.Length > 0 ? d.VolumeLabel : "Local Disk") + " (" + d.Name.TrimEnd('\\') + ")") { Tag = d.Name };
                    it.SubItems.Add(FileOps.Size(d.TotalSize - d.TotalFreeSpace)); it.SubItems.Add(FileOps.Size(d.TotalFreeSpace)); it.SubItems.Add(FileOps.Size(d.TotalSize));
                    lv.Items.Add(it);
                }
                catch { }
            }
            lv.DoubleClick += delegate { if (lv.SelectedItems.Count > 0) Shell.OpenExplorer((string)lv.SelectedItems[0].Tag, false); };
            p.Buttons("&Open", (Action)delegate { if (lv.SelectedItems.Count > 0) Shell.OpenExplorer((string)lv.SelectedItems[0].Tag, false); },
                "Disk &Cleanup...", (Action)delegate { Shell.Launch("cleanmgr.exe", ""); }, "&Defragment...", (Action)delegate { Shell.Launch("dfrgui.exe", ""); });
            p.Group("Storage Sense");
            p.Check("Let Windows free up space &automatically (Storage Sense)", () => Sys.RegInt(@"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", 0) != 0,
                on => Sys.SetRegInt(@"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", on ? 1 : 0));
            p.EndGroup();
            p.Links("Storage|storagesense", "Cleanup recommendations|storagerecommendations");
        }

        void AddOptions(TabPage tp, int width)
        {
            var p = new Page(width);
            tp.Controls.Add(p);
            p.Group("Notifications");
            p.Check("Show &notifications from apps", Sys.RegOn(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", true), Sys.RegSet(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled"));
            p.Check("Show notifications on the &lock screen", Sys.RegOn(@"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings", "NOC_GLOBAL_SETTING_ALLOW_TOASTS_ABOVE_LOCK", true),
                Sys.RegSet(@"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings", "NOC_GLOBAL_SETTING_ALLOW_TOASTS_ABOVE_LOCK"));
            p.Check("Show background programs' messages as 1995 &pop-ups", () => Prefs.Get("ClassicBalloons", true), on => { Prefs.Set("ClassicBalloons", on); Shell.SignalReload(); });
            p.Group("Multitasking");
            p.Check("&Snap windows (drag to the edges of the screen)", () => Sys.Get(0x82) != 0, on => Sys.SetParam(0x83, on ? 1 : 0));
            p.Check("&Clipboard history (Windows+V)", Sys.RegOn(@"Software\Microsoft\Clipboard", "EnableClipboardHistory", false), Sys.RegSet(@"Software\Microsoft\Clipboard", "EnableClipboardHistory"));
            p.EndGroup();
            p.AllWindowsPages("System");
        }

        static string Reg(string key, string name)
        {
            try
            {
                using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(key))
                    return k == null ? null : k.GetValue(name) as string;
            }
            catch { return null; }
        }
    }

    /// <summary>The main screen's resolution: the sizes it can show, the one it shows, and changing it (with a
    /// 15-second "keep this setting?" question, so a picture the screen can't show goes back by itself).</summary>
    internal static class ScreenModes
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettings(ref DEVMODE dm, int flags);

        static DEVMODE New() { var d = new DEVMODE(); d.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)); return d; }

        public static List<Size> List()
        {
            var r = new List<Size>();
            if (!Native.IsWindows) { r.Add(Screen.PrimaryScreen.Bounds.Size); return r; }
            var d = New();
            for (int i = 0; EnumDisplaySettings(null, i, ref d); i++)
            {
                var sz = new Size(d.dmPelsWidth, d.dmPelsHeight);
                if (sz.Width >= 800 && !r.Contains(sz)) r.Add(sz);
            }
            r.Sort((a, b) => b.Width != a.Width ? b.Width.CompareTo(a.Width) : b.Height.CompareTo(a.Height));
            var cur = Current();
            if (!r.Contains(cur)) r.Insert(0, cur);
            return r;
        }

        public static Size Current()
        {
            if (!Native.IsWindows) return Screen.PrimaryScreen.Bounds.Size;
            var d = New();
            return EnumDisplaySettings(null, -1, ref d) ? new Size(d.dmPelsWidth, d.dmPelsHeight) : Screen.PrimaryScreen.Bounds.Size;
        }

        public static void Set(Size s)
        {
            var d = New();
            if (!EnumDisplaySettings(null, -1, ref d)) throw new Exception("Windows didn't say what the screen shows now.");
            d.dmPelsWidth = s.Width; d.dmPelsHeight = s.Height;
            d.dmFields = 0x80000 | 0x100000; // DM_PELSWIDTH | DM_PELSHEIGHT
            int r = ChangeDisplaySettings(ref d, 1); // CDS_UPDATEREGISTRY
            if (r != 0) throw new Exception("The screen can't show " + s.Width + " by " + s.Height + " pixels (error " + r + ").");
        }

        /// <summary>"Do you want to keep this setting?" - No, or no answer in 15 seconds, goes back.</summary>
        public static bool Confirm(Form owner)
        {
            var f = Dialogs.Make("Monitor Settings", 300, 104);
            var inner = f.Inner;
            int left = 15;
            var l = new Label { Font = Look.UI, Location = new Point(inner.X + Look.P(12), inner.Y + Look.P(12)), Size = new Size(inner.Width - Look.P(24), Look.P(44)) };
            Action text = delegate { l.Text = "Your screen has changed. Do you want to keep this setting?\n\nReverting in " + left + " seconds."; };
            text();
            var yes = new Button95("&Yes") { DialogResult = DialogResult.Yes, Location = new Point(inner.X + inner.Width / 2 - Look.P(80), inner.Bottom - Look.P(33)) };
            var no = new Button95("&No") { DialogResult = DialogResult.No, Location = new Point(inner.X + inner.Width / 2 + Look.P(5), inner.Bottom - Look.P(33)) };
            f.Controls.AddRange(new Control[] { l, yes, no });
            f.AcceptButton = no; f.CancelButton = no;
            var t = new System.Windows.Forms.Timer { Interval = 1000 };
            t.Tick += delegate { left--; text(); if (left <= 0) { t.Stop(); f.DialogResult = DialogResult.No; f.Close(); } };
            f.Shown += delegate { t.Start(); };
            f.TopMost = true;
            Dialogs.Run(f, owner);
            t.Stop(); t.Dispose();
            return f.DialogResult == DialogResult.Yes;
        }
    }
}
