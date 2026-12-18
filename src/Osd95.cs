// Retro95 - the volume bar that shows when you press the volume keys, in 1995 style (instead of Windows 11's).
using System;
using System.Drawing;
using System.Windows.Forms;

namespace Retro95
{
    /// <summary>A raised grey box above the taskbar: the speaker, a sunken bar of navy blocks, and the volume
    /// as a number. It never takes the focus and goes away a moment after the last key.</summary>
    internal class VolumeBar : Form
    {
        static VolumeBar shown;
        readonly Timer hide = new Timer { Interval = 1600 };
        float volume; bool muted;
        bool brightness;     // showing the screen brightness instead of the volume

        /// <summary>On (the default): changing the screen brightness (the laptop's keys) shows the 1995 bar.</summary>
        public static bool BrightnessWanted { get { return Prefs.Get("ClassicBrightnessBar", true); } }

        /// <summary>The screen brightness changed to this (0-100).</summary>
        public static void ShowBrightness(int percent)
        {
            Show(Math.Max(0, Math.Min(100, percent)) / 100f, false);
            shown.brightness = true;
            shown.Invalidate();
        }

        /// <summary>On (the default): Retro95 handles the volume keys and shows this bar.</summary>
        public static bool Wanted { get { return Prefs.Get("ClassicVolumeBar", true); } }

        /// <summary>A volume key: +1 up, -1 down, 0 mute. Changes the volume by 2, like Windows, and shows the bar.</summary>
        public static void Key(int which)
        {
            float v; bool m;
            if (!Audio.Get(out v, out m)) return;
            if (which == 0) { m = !m; Audio.SetMute(m); }
            else
            {
                int level = (int)Math.Round(v * 100);
                level = Math.Max(0, Math.Min(100, (level / 2 + which) * 2));
                Audio.SetVolume(level / 100f);
                v = level / 100f;
                if (m) { m = false; Audio.SetMute(false); }
            }
            Show(v, m);
        }

        /// <summary>For previews: keep the bar up instead of hiding it.</summary>
        internal static bool Keep;

        public static void Show(float v, bool m)
        {
            if (shown == null || shown.IsDisposed) shown = new VolumeBar();
            shown.volume = v; shown.muted = m; shown.brightness = false;
            shown.Place();
            shown.Invalidate();
            if (!shown.Visible) shown.Show();
            shown.hide.Stop(); if (!Keep) shown.hide.Start();
        }

        VolumeBar()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Look.Face;
            Size = new Size(Look.P(236), Look.P(44));
            hide.Tick += delegate { hide.Stop(); Hide(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x80 | 0x20;   // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT (clicks go through)
                return cp;
            }
        }

        void Place()
        {
            var wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Bottom - Height - Look.P(48));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int s = Look.S;
            var r = ClientRectangle;
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
            Look.Raised(g, r);
            // the speaker (with the red cross when muted)
            // (the 16-pixel tray picture, drawn twice as big)
            var state = g.Save();
            g.TranslateTransform(Look.P(8), (Height - Look.P(32)) / 2);
            g.ScaleTransform(2, 2);
            if (brightness) TrayArt.Sun(g, new Rectangle(0, 0, Look.P(16), Look.P(16)));
            else TrayArt.Speaker(g, new Rectangle(0, 0, Look.P(16), Look.P(16)), volume, muted, true);
            g.Restore(state);
            // the 1995 progress bar: a sunken white trough with navy blocks
            var trough = new Rectangle(Look.P(48), (Height - Look.P(18)) / 2, Width - Look.P(48 + 46), Look.P(18));
            using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, trough);
            Look.Sunken(g, trough);
            var inside = Rectangle.Inflate(trough, -3 * s, -3 * s);
            int level = muted ? 0 : (int)Math.Round(volume * 100);
            int block = Look.P(8), gap = Look.P(2);
            int count = (inside.Width + gap) / (block + gap);
            int lit = (int)Math.Ceiling(count * level / 100.0);
            using (var b = new SolidBrush(Look.Navy))
                for (int i = 0; i < lit; i++) g.FillRectangle(b, inside.X + i * (block + gap), inside.Y, block, inside.Height);
            string text = muted ? "Mute" : level.ToString();
            Look.Text(g, text, Look.UI, Color.Black, new Rectangle(trough.Right + Look.P(4), 0, Width - trough.Right - Look.P(8), Height),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        protected override void Dispose(bool disposing) { if (disposing) hide.Dispose(); base.Dispose(disposing); }
    }
}

namespace Retro95
{
    /// <summary>Watches the screen brightness (Windows tells WMI when the laptop's keys change it) and shows the
    /// 1995 bar each time. Changes Retro95 makes itself (the Control Center slider) don't show it.</summary>
    internal static class BrightnessWatch
    {
        static System.Management.ManagementEventWatcher watcher;
        static Control invoker;
        public static DateTime LastOwnChange = DateTime.MinValue;

        public static void Set(bool on, Control ui)
        {
            invoker = ui;
            if (on && watcher == null)
            {
                try
                {
                    var w = new System.Management.ManagementEventWatcher(new System.Management.ManagementScope("root\\WMI"),
                        new System.Management.EventQuery("SELECT * FROM WmiMonitorBrightnessEvent"));
                    w.EventArrived += (s, e) =>
                    {
                        try
                        {
                            int b = Convert.ToInt32(e.NewEvent["Brightness"]);
                            if ((DateTime.Now - LastOwnChange).TotalSeconds < 2) return;
                            var c = invoker;
                            if (c != null && !c.IsDisposed && c.IsHandleCreated) c.BeginInvoke((MethodInvoker)delegate { VolumeBar.ShowBrightness(b); });
                        }
                        catch (Exception ex) { Program.Log(ex); }
                    };
                    w.Start();
                    watcher = w;
                }
                catch (Exception ex) { Program.Log(ex); }     // no brightness control (most desktop monitors)
            }
            else if (!on && watcher != null)
            {
                try { watcher.Stop(); watcher.Dispose(); } catch { }
                watcher = null;
            }
        }
    }
}

namespace Retro95
{
    /// <summary>Which program a window belongs to, for stacking a program's windows into one taskbar button.
    /// Retro95's own windows carry their program's name (they all run as Retro95.exe); others go by their .exe.</summary>
    internal static class TaskGroups
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool SetProp(IntPtr h, string name, IntPtr data);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string name);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern ushort GlobalAddAtom(string s);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern uint GlobalGetAtomName(ushort atom, System.Text.StringBuilder buf, int size);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, int flags, System.Text.StringBuilder buf, ref int size);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        const string Prop = "Retro95.Group";

        /// <summary>On (the default): a program's windows share one taskbar button.</summary>
        public static bool On { get { return Prefs.Get("GroupButtons", true); } }

        public static void Mark(IntPtr h, string group)
        {
            if (!Native.IsWindows || string.IsNullOrEmpty(group)) return;
            try { SetProp(h, Prop, (IntPtr)GlobalAddAtom("Retro95:" + group.ToLowerInvariant())); } catch { }
        }

        /// <summary>The group's key: "Retro95:notepad", or the program's .exe path.</summary>
        public static string Key(IntPtr h)
        {
            if (!Native.IsWindows) return null;
            try
            {
                var atom = GetProp(h, Prop);
                if (atom != IntPtr.Zero)
                {
                    var sb = new System.Text.StringBuilder(256);
                    if (GlobalGetAtomName((ushort)atom.ToInt64(), sb, sb.Capacity) > 0) return sb.ToString();
                }
                uint pid; Native.GetWindowThreadProcessId(h, out pid);
                IntPtr p = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
                if (p == IntPtr.Zero) return "pid:" + pid;
                try
                {
                    var buf = new System.Text.StringBuilder(1024); int size = buf.Capacity;
                    if (QueryFullProcessImageName(p, 0, buf, ref size)) return buf.ToString().ToLowerInvariant();
                }
                finally { CloseHandle(p); }
                return "pid:" + pid;
            }
            catch { return null; }
        }

        /// <summary>What the stacked button says: the part all the titles end with ("... - Notepad"), else the
        /// program's own description, else the first title.</summary>
        public static string Name(string key, System.Collections.Generic.List<string> titles)
        {
            string common = null;
            foreach (var t in titles)
            {
                int dash = t.LastIndexOf(" - ", StringComparison.Ordinal);
                string tail = dash >= 0 ? t.Substring(dash + 3).Trim() : null;
                if (common == null) common = tail;
                else if (tail != common) { common = null; break; }
                if (common == null) break;
            }
            if (!string.IsNullOrEmpty(common)) return common;
            if (key != null && key.StartsWith("Retro95:"))
            {
                string n = key.Substring(8);
                return n.Length > 0 ? char.ToUpperInvariant(n[0]) + n.Substring(1) : n;
            }
            if (key != null && System.IO.File.Exists(key))
                try
                {
                    var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(key);
                    if (!string.IsNullOrEmpty(info.FileDescription)) return info.FileDescription;
                    return System.IO.Path.GetFileNameWithoutExtension(key);
                }
                catch { }
            return titles.Count > 0 ? titles[0] : "";
        }
    }
}
