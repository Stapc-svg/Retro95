// Retro95 - the 1995 settings windows for everything in Windows 11 Settings: Mouse, Keyboard, Sounds, Power,
// Network, Bluetooth & Devices, Personalization, Add/Remove Programs, Users, Regional Settings, Game Controllers,
// Accessibility, Privacy & Security and Windows Update. Where Windows lets a normal program change a setting,
// the switch is right here; everything else opens the matching Windows 11 page.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Retro95
{
    internal static class SettingsSheets
    {
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern bool SwapMouseButton(bool swap);
        [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
        [DllImport("user32.dll")] static extern uint GetCaretBlinkTime();
        [DllImport("user32.dll")] static extern bool SetCaretBlinkTime(uint ms);
        [DllImport("user32.dll")] static extern bool LockWorkStation();

        static string P(string sub) { return @"Software\Microsoft\Windows\CurrentVersion\" + sub; }

        // ================= Mouse =================
        public static Sheet Mouse()
        {
            var s = new Sheet("Mouse Properties", "mouse");
            var b = s.Tab("Buttons");
            b.Group("Button configuration");
            bool lefty = false; try { lefty = Native.IsWindows && GetSystemMetrics(23) != 0; } catch { }
            var bc = new Layout95(b.InnerWidth, 118);
            var rRight = bc.At(new RadioButton { Text = "&Right-handed", Font = Look.UI, Checked = !lefty, AutoSize = true }, 4, 0);
            var rLeft = bc.At(new RadioButton { Text = "&Left-handed", Font = Look.UI, Checked = lefty, AutoSize = true }, b.InnerWidth / Look.S - 100, 0);
            var leftText = bc.Text("", 4, 30, 120, 60);
            var rightText = bc.Text("", b.InnerWidth / Look.S - 112, 30, 112, 60);
            var mousePic = bc.At(Art.Picture(44, 76, (g, r) => Art.Mouse(g, new Rectangle(r.X + Look.P(4), r.Y + Look.P(8), r.Width - Look.P(8), r.Height - Look.P(10)), rLeft.Checked)), (b.InnerWidth / Look.S - 44) / 2, 24);
            Action showButtons = delegate
            {
                string sel = "- Normal Select\n- Normal Drag", ctx = "- Context Menu\n- Special Drag";
                leftText.Text = "Left Button:\n" + (rLeft.Checked ? ctx : sel);
                rightText.Text = "Right Button:\n" + (rLeft.Checked ? sel : ctx);
                mousePic.Invalidate();
            };
            showButtons();
            rLeft.CheckedChanged += delegate
            {
                showButtons();
                if (!Native.IsWindows) return;
                try { SwapMouseButton(rLeft.Checked); Sys.SetParam(0x21, rLeft.Checked ? 1 : 0); } catch (Exception ex) { Program.Log(ex); }
            };
            b.Add(bc, 120);
            b.Group("Double-click speed");
            bool jackOpen = false;
            var jack = Art.Picture(48, 48, (g, r) => Art.JackInTheBox(g, r, jackOpen));
            jack.DoubleClick += delegate { jackOpen = !jackOpen; jack.Invalidate(); };
            jack.MouseDown += (o, e) => { if (e.Clicks == 2) { jackOpen = !jackOpen; jack.Invalidate(); } };
            b.SliderPicture = null;
            b.Slider("", 200, 900, () => 1100 - (int)GetDoubleClickTime(), v => Sys.SetParam(0x20, 1100 - v), "Slow", "Fast");
            var testRow = new Layout95(b.InnerWidth, 52);
            testRow.Text("Test area:", 4, 18, 70, 16);
            testRow.At(jack, 80, 2);
            testRow.Text("Double-click the box. A double-click this quick opens it.", 136, 10, b.InnerWidth / Look.S - 140, 32);
            b.Add(testRow, 54);
            b.Group("ClickLock");
            b.Check("Turn on &ClickLock (drag without holding the button down)", () => Sys.Get(0x101E) != 0, on => Sys.SetPv(0x101F, on ? 1 : 0));
            b.EndGroup();

            var m = s.Tab("Motion");
            m.Group("Pointer speed");
            m.Slider("", 1, 20, () => Sys.Get(0x70), v => Sys.SetPv(0x71, v), "Slow", "Fast");
            m.Check("&Enhance pointer precision", () => Sys.GetStruct(0x3, 3)[2] != 0, on => Sys.SetStruct(0x4, new[] { on ? 6 : 0, on ? 10 : 0, on ? 1 : 0 }));
            m.Group("Pointer trail");
            var trailOn = m.Check("Show pointer &trails", () => Sys.Get(0x5E) > 1, on => Sys.SetParam(0x5D, on ? 7 : 0));
            m.Slider("", 2, 16, () => Math.Max(2, Sys.Get(0x5E)), v => { if (trailOn.Checked) Sys.SetParam(0x5D, v); }, "Short", "Long");
            m.Group("Visibility");
            m.Check("&Hide pointer while typing", () => Sys.Get(0x1020) != 0, on => Sys.SetPv(0x1021, on ? 1 : 0));
            m.Check("Show &location of pointer when I press the Ctrl key", () => Sys.Get(0x101C) != 0, on => Sys.SetPv(0x101D, on ? 1 : 0));
            m.Check("Move the pointer to the default &button in dialog boxes", () => Sys.Get(0x5F) != 0, on => Sys.SetParam(0x60, on ? 1 : 0));
            m.EndGroup();

            var w = s.Tab("Wheel");
            w.Group("Vertical scrolling");
            w.Choice("Roll the wheel one notch to scroll:", new[] { "1 line", "2 lines", "3 lines", "4 lines", "5 lines", "6 lines", "8 lines", "10 lines", "15 lines", "One screen at a time" },
                () => { int v = Sys.Get(0x68); if (v < 0 || v > 100) return 9; int i = Array.IndexOf(new[] { 1, 2, 3, 4, 5, 6, 8, 10, 15 }, v); return i >= 0 ? i : 2; },
                i => Sys.SetParam(0x69, i == 9 ? -1 : new[] { 1, 2, 3, 4, 5, 6, 8, 10, 15 }[i]));
            w.Group("Horizontal scrolling");
            w.Choice("Tilt the wheel to scroll this many characters:", new[] { "1", "2", "3", "4", "5", "10" },
                () => Array.IndexOf(new[] { 1, 2, 3, 4, 5, 10 }, Sys.Get(0x6C)), i => Sys.SetParam(0x6D, new[] { 1, 2, 3, 4, 5, 10 }[i]));
            w.Group("Scroll inactive windows");
            w.Check("Scroll the window under the pointer, even if it isn't active", () => Sys.RegInt(@"Control Panel\Desktop", "MouseWheelRouting", 2) == 2,
                on => Sys.SetRegInt(@"Control Panel\Desktop", "MouseWheelRouting", on ? 2 : 0));
            w.EndGroup();

            var p = s.Tab("Pointers");
            p.Group("Scheme");
            var colorNames = new[] { "White", "Yellow", "Aqua", "Lime", "Pink", "Silver" };
            var colorValues = new[] { "#FFFFFF", "#FFFF00", "#00FFFF", "#00FF00", "#FF80FF", "#C0C0C0" };
            var grid = new PointerGrid(p.InnerWidth);
            p.Choice("&Scheme:", new[] { "Windows Default", "Retro95 Pixel (1995 style)" }, () => PixelCursors.On ? 1 : 0, i =>
            {
                Prefs.Set("PixelCursors", i == 1);
                PixelCursors.Apply(false);
                if (i == 1) PixelCursors.Apply(true);
                Shell.SignalReload();
                grid.Invalidate();
            });
            p.Choice("Pointer &color:", colorNames, () => Math.Max(0, Array.IndexOf(colorValues, ColorTranslator.ToHtml(PixelCursors.Fill).ToUpperInvariant())), i =>
            {
                Prefs.Set("CursorColor", colorValues[i]);
                if (PixelCursors.On) { PixelCursors.Apply(false); PixelCursors.Apply(true); Shell.SignalReload(); }
                grid.Invalidate();
            });
            p.Note("Retro95's own square-pixel pointers, sharp at every screen size. Windows gets its own pointers back when you close Retro95.");
            p.Add(grid, grid.Height / Look.S + 6);
            p.EndGroup();
            p.Note("Windows 11 sets the pointer's size, color and style on its own pages:");
            p.Links("Pointer size and color|easeofaccess-mousepointer", "Text cursor|easeofaccess-cursor", "Mouse settings|mousetouchpad", "Touchpad|devices-touchpad");
            p.Buttons("Pointer &Schemes (classic)...", (Action)delegate { Shell.Launch("control.exe", "main.cpl @0,1"); });
            return s;
        }

        // ================= Keyboard =================
        public static Sheet Keyboard()
        {
            var s = new Sheet("Keyboard Properties", "keyboard");
            var sp = s.Tab("Speed");
            sp.Group("Character repeat");
            sp.SliderPicture = Art.RepeatDelay();
            sp.Slider("Repeat &delay:", 0, 3, () => 3 - Sys.Get(0x16), v => Sys.SetParam(0x17, 3 - v), "Long", "Short");
            sp.SliderPicture = Art.RepeatRate();
            sp.Slider("&Repeat rate:", 0, 31, () => Sys.Get(0x0A), v => Sys.SetParam(0x0B, v), "Slow", "Fast");
            sp.Note("Click here and hold down a key to test the repeat rate:");
            sp.Add(new TextBox { Font = Look.UI, Width = sp.InnerWidth }, 28);
            sp.Group("Cursor blink rate");
            int blinkMs = 530;
            try { if (Native.IsWindows) { uint bt0 = GetCaretBlinkTime(); blinkMs = bt0 == uint.MaxValue ? 0 : (int)bt0; } } catch { }
            sp.SliderPicture = Art.BlinkingCursor(() => blinkMs);
            var blink = sp.Slider("", 0, 10, () => { uint ms = GetCaretBlinkTime(); return ms == uint.MaxValue ? 0 : Math.Max(1, Math.Min(10, 11 - (int)ms / 120)); },
                v => { int ms = v == 0 ? -1 : (11 - v) * 120; SetCaretBlinkTime(ms < 0 ? uint.MaxValue : (uint)ms); Sys.SetRegStr(@"Control Panel\Desktop", "CursorBlinkRate", ms.ToString()); }, "None", "Fast");
            blink.ValueChanged += delegate { blinkMs = blink.Value == 0 ? 0 : (11 - blink.Value) * 120; };
            sp.EndGroup();

            var lang = s.Tab("Language");
            lang.Group("Installed keyboard languages and layouts");
            var lv = lang.List(120, "Language*45", "Layout*48");
            try
            {
                foreach (InputLanguage il in InputLanguage.InstalledInputLanguages)
                {
                    var it = new ListViewItem(il.Culture.DisplayName); it.SubItems.Add(il.LayoutName);
                    if (il.Equals(InputLanguage.DefaultInputLanguage)) it.Font = Look.Bold;
                    lv.Items.Add(it);
                }
            }
            catch { }
            lang.Note("The language in bold is the default. Switch between them with Windows+Space.");
            lang.Links("Add a language|regionlanguage", "Typing|typing", "Touch keyboard|personalization-textinput", "On-screen keyboard|osk.exe");
            lang.EndGroup();
            lang.Group("Keyboard shortcuts");
            lang.Check("&Underline access keys in menus and buttons", () => Sys.Get(0x100A) != 0, on => Sys.SetPv(0x100B, on ? 1 : 0));
            lang.Check("Use the &Print Screen key to open the 1995 Screenshot", () => Prefs.Get("ClassicScreenshot", true), on => { Prefs.Set("ClassicScreenshot", on); Shell.SignalReload(); });
            lang.EndGroup();
            return s;
        }

        // ================= Sounds =================
        public static Sheet Sounds()
        {
            var s = new Sheet("Sounds Properties", "sound");
            var ev = s.Tab("Sounds");
            ev.Check("&Play Retro95's sound effects", () => global::Retro95.Sounds.On, on => { Prefs.Set("SoundEffects", on); Shell.SignalReload(); });
            ev.Check("Use the 1995 sounds that come with &Windows (ding, chord, chimes, tada)", () => global::Retro95.Sounds.UseWindowsSounds, on => Prefs.Set("WindowsSounds", on));
            ev.Note("Events (tick the ones that should make a sound):");
            var list = ev.List(170, "Event*60", "Sound*33");
            list.CheckBoxes = true;
            foreach (var e in global::Retro95.Sounds.Events)
            {
                var it = new ListViewItem(e[1]) { Tag = e[0] };
                bool own = File.Exists(Path.Combine(global::Retro95.Sounds.Folder, e[0] + ".wav"));
                string win = global::Retro95.Sounds.WindowsSound(e[0]);
                it.SubItems.Add(own ? e[0] + ".wav" : win != null ? Path.GetFileName(win) : "Retro95");
                it.Checked = e[0] == "start" ? Prefs.Get("Sound", true) && Prefs.Get("Snd_start", true) : Prefs.Get("Snd_" + e[0], e[2] == "1");
                list.Items.Add(it);
            }
            list.ItemChecked += (o, a) =>
            {
                string key = (string)a.Item.Tag;
                Prefs.Set("Snd_" + key, a.Item.Checked);
                if (key == "start") Prefs.Set("Sound", a.Item.Checked);
            };
            ev.Buttons("&Preview", (Action)delegate { foreach (ListViewItem it in list.SelectedItems) global::Retro95.Sounds.Preview((string)it.Tag); },
                "&Your Own Sounds...", (Action)delegate { Directory.CreateDirectory(global::Retro95.Sounds.Folder); Shell.OpenExplorer(global::Retro95.Sounds.Folder, false); });
            ev.Note("To use your own sound for an event, put a .wav file named like the event (ding.wav, start.wav, chord.wav, asterisk.wav, question.wav, recycle.wav, minimize.wav, maximize.wav, restore.wav, open.wav, close.wav, menu.wav, exit.wav) in that folder.");
            ev.Buttons("&Windows Sounds...", (Action)delegate { Shell.Launch("control.exe", "mmsys.cpl,,2"); });

            var dev = s.Tab("Devices");
            dev.Group("Playback (speakers and headphones)");
            var outs = dev.List(90, "Device*70", "Default*22");
            dev.Buttons("Set &Default", (Action)delegate { SetDefault(outs, 0); }, "&Refresh", (Action)delegate { FillDevices(outs, 0); });
            dev.Group("Recording (microphones)");
            var ins = dev.List(80, "Device*70", "Default*22");
            dev.Buttons("Set D&efault", (Action)delegate { SetDefault(ins, 1); }, "Re&fresh", (Action)delegate { FillDevices(ins, 1); });
            dev.EndGroup();
            FillDevices(outs, 0); FillDevices(ins, 1);
            dev.Links("Sound settings|sound", "Volume mixer|apps-volume", "Sound Control Panel|control.exe mmsys.cpl", "Audio (accessibility)|easeofaccess-audio");

            var vol = s.Tab("Volume");
            vol.Group("Speaker volume");
            float v; bool mt;
            bool ok = Audio.Get(out v, out mt);
            var tb = vol.Slider("", 0, 100, () => { if (!ok) throw new Exception(); return (int)Math.Round(v * 100); }, x => Audio.SetVolume(x / 100f), "Low", "High");
            tb.MouseUp += delegate { global::Retro95.Sounds.VolumeDing(); };
            vol.Check("&Mute", () => { if (!ok) throw new Exception(); return mt; }, on => Audio.SetMute(on));
            vol.Check("Play a \"&ding\" when the volume changes", () => Prefs.Get("Snd_ding", true), on => Prefs.Set("Snd_ding", on));
            vol.Buttons("&Volume Control...", (Action)delegate { Shell.RunApp("volume", ""); });
            vol.EndGroup();
            return s;
        }

        static void FillDevices(ListView lv, int flow)
        {
            lv.Items.Clear();
            foreach (var d in AudioDevices.List(flow))
            {
                var it = new ListViewItem(d.Name) { Tag = d.Id };
                it.SubItems.Add(d.Default ? "Default" : "");
                if (d.Default) it.Font = Look.Bold;
                lv.Items.Add(it);
            }
            if (lv.Items.Count == 0) lv.Items.Add(new ListViewItem(Native.IsWindows ? "(No devices found)" : "(Only on Windows)"));
        }
        static void SetDefault(ListView lv, int flow)
        {
            if (lv.SelectedItems.Count == 0) return;
            var id = lv.SelectedItems[0].Tag as string;
            if (id == null) return;
            AudioDevices.SetDefault(id);
            FillDevices(lv, flow);
        }

        // ================= Power =================
        static readonly int[] minutes = { 1, 2, 3, 5, 10, 15, 20, 25, 30, 45, 60, 120, 180, 240, 300, 0 };
        static string[] MinuteNames() { return minutes.Select(m => m == 0 ? "Never" : m < 60 ? "After " + m + " min" : "After " + (m / 60) + " hour" + (m >= 120 ? "s" : "")).ToArray(); }
        static int Nearest(int seconds) { if (seconds <= 0) return minutes.Length - 1; int best = 0; for (int i = 0; i < minutes.Length - 1; i++) if (Math.Abs(minutes[i] * 60 - seconds) < Math.Abs(minutes[best] * 60 - seconds)) best = i; return best; }

        /// <summary>A power setting's current values (seconds): plugged in, on battery.</summary>
        static int[] PowerValue(string sub, string setting)
        {
            string s = Sys.Run("powercfg.exe", "/q SCHEME_CURRENT " + sub + " " + setting);
            var hex = Regex.Matches(s, @"0x([0-9a-fA-F]{8})").Cast<Match>().Select(m => Convert.ToInt32(m.Groups[1].Value, 16)).ToList();
            if (hex.Count < 2) throw new Exception("powercfg didn't answer");
            return new[] { hex[hex.Count - 2], hex[hex.Count - 1] };
        }

        public static Sheet Power()
        {
            var s = new Sheet("Power Properties", "power");
            var pw = s.Tab("Power");
            PowerTab(pw);
            var pg = s.Tab("Power Schemes");
            pg.Note("Select the power scheme with the most appropriate settings for this computer.");
            pg.Group("Power schemes");
            var schemes = new List<KeyValuePair<string, string>>();
            string active = null;
            foreach (Match m in Regex.Matches(Sys.Run("powercfg.exe", "/list"), @"([0-9a-fA-F-]{36})\s+\((.+?)\)\s*(\*)?"))
            {
                schemes.Add(new KeyValuePair<string, string>(m.Groups[1].Value, m.Groups[2].Value));
                if (m.Groups[3].Success && m.Groups[3].Value == "*") active = m.Groups[1].Value;
            }
            pg.Choice("Power scheme:", schemes.Select(k => k.Value).ToArray(), () => schemes.FindIndex(k => k.Key == active),
                i => Sys.Run("powercfg.exe", "/setactive " + schemes[i].Key));
            pg.Group("Settings for this power scheme");
            int[] mon = null, sleep = null;
            try { mon = PowerValue("SUB_VIDEO", "VIDEOIDLE"); } catch { }
            try { sleep = PowerValue("SUB_SLEEP", "STANDBYIDLE"); } catch { }
            var names = MinuteNames();
            pg.Choice("Turn off monitor (plugged in):", names, () => Nearest(mon[0]), i => Sys.Run("powercfg.exe", "/change monitor-timeout-ac " + minutes[i]));
            pg.Choice("Turn off monitor (on battery):", names, () => Nearest(mon[1]), i => Sys.Run("powercfg.exe", "/change monitor-timeout-dc " + minutes[i]));
            pg.Choice("System standby (plugged in):", names, () => Nearest(sleep[0]), i => Sys.Run("powercfg.exe", "/change standby-timeout-ac " + minutes[i]));
            pg.Choice("System standby (on battery):", names, () => Nearest(sleep[1]), i => Sys.Run("powercfg.exe", "/change standby-timeout-dc " + minutes[i]));
            pg.EndGroup();

            var bt = s.Tab("Battery");
            bt.Group("Power status");
            PowerStatus ps = null;
            try { ps = SystemInformation.PowerStatus; } catch { }
            bool has = ps != null && (ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0 && ps.BatteryChargeStatus != BatteryChargeStatus.Unknown;
            bt.Value("Power source:", ps == null ? "Unknown" : ps.PowerLineStatus == PowerLineStatus.Online ? "AC power (plugged in)" : ps.PowerLineStatus == PowerLineStatus.Offline ? "Batteries" : "Unknown");
            bt.Value("Battery:", has ? (int)Math.Round(ps.BatteryLifePercent * 100) + "%" + ((ps.BatteryChargeStatus & BatteryChargeStatus.Charging) != 0 ? ", charging" : "") : "No battery");
            if (has && ps.BatteryLifeRemaining > 0) bt.Value("Time left:", string.Format("{0}:{1:00}", ps.BatteryLifeRemaining / 3600, ps.BatteryLifeRemaining / 60 % 60));
            var bar = new ProgressBar { Width = bt.InnerWidth, Height = Look.P(18), Value = has ? (int)Math.Round(ps.BatteryLifePercent * 100) : 0 };
            bt.Add(bar, 24);
            bt.EndGroup();
            bt.Links("Battery saver|batterysaver", "Battery usage|batterysaver-usagedetails", "Power & battery|powersleep", "Lid and power buttons|control.exe powercfg.cpl,,3");

            var adv = s.Tab("Advanced");
            adv.Note("What the power button, the sleep button and closing the lid do, and hibernation, are in the Power Options window:");
            adv.Buttons("&Power Buttons and Lid...", (Action)delegate { Shell.Launch("control.exe", "/name Microsoft.PowerOptions /page pageGlobalSettings"); },
                "&Edit Plan Settings...", (Action)delegate { Shell.Launch("control.exe", "powercfg.cpl"); });
            adv.AllWindowsPages("System");
            return s;
        }

        /// <summary>The 1995 Power tab: power management, the power status with its plug or battery, the
        /// battery meter, and the Suspend command on the Start menu.</summary>
        static void PowerTab(Page p)
        {
            var schemes = new List<KeyValuePair<string, string>>();
            string active = null;
            try
            {
                foreach (Match m in Regex.Matches(Sys.Run("powercfg.exe", "/list") ?? "", @"([0-9a-fA-F-]{36})\s+\((.+?)\)\s*(\*)?"))
                {
                    schemes.Add(new KeyValuePair<string, string>(m.Groups[1].Value, m.Groups[2].Value));
                    if (m.Groups[3].Success && m.Groups[3].Value == "*") active = m.Groups[1].Value;
                }
            }
            catch { }
            var top = new Layout95(p.InnerWidth, 34);
            top.At(new PictureBox { Image = Icons.Get("power", true), Size = new Size(Look.P(32), Look.P(32)) }, 0, 0);
            top.Text("Power &management:", 44, 9, 110, 16);
            var pm = top.At(new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, Width = p.InnerWidth - Look.P(162) }, 156, 5);
            foreach (var k in schemes) pm.Items.Add(k.Value);
            if (schemes.Count == 0) { pm.Items.Add("Standard"); pm.SelectedIndex = 0; pm.Enabled = false; }
            else pm.SelectedIndex = Math.Max(0, schemes.FindIndex(k => k.Key == active));
            int keep = pm.SelectedIndex;
            pm.SelectedIndexChanged += delegate { if (pm.SelectedIndex != keep && schemes.Count > 0) { Sys.Run("powercfg.exe", "/setactive " + schemes[pm.SelectedIndex].Key); keep = pm.SelectedIndex; } };
            p.Add(top, 40);

            p.Group("Power status");
            PowerStatus ps = null;
            try { ps = SystemInformation.PowerStatus; } catch { }
            bool has = ps != null && (ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0 && ps.BatteryChargeStatus != BatteryChargeStatus.Unknown;
            bool ac = ps == null || ps.PowerLineStatus != PowerLineStatus.Offline;
            var st = new Layout95(p.InnerWidth, 44);
            st.At(Art.Picture(32, 40, (g, r) => { if (ac || !has) Art.Plug(g, r); else TrayArt.Battery(g, new Rectangle(r.X + Look.P(8), r.Y, Look.P(16), r.Height)); }), 6, 0);
            st.Text("Power source:  " + (ac ? "AC power" : "Batteries"), 50, 4, 220, 16);
            st.Text("Battery:  " + (has ? (int)Math.Round(ps.BatteryLifePercent * 100) + "% remaining" + ((ps.BatteryChargeStatus & BatteryChargeStatus.Charging) != 0 ? " (charging)" : "") : "No battery"), 50, 22, 260, 16);
            p.Add(st, 46);
            p.EndGroup();
            p.Check("Enable &battery meter on taskbar", () => Prefs.Get("TrayBattery", true), on => { Prefs.Set("TrayBattery", on); Shell.SignalReload(); });

            p.Group("Show Suspend command on Start menu");
            bool on0 = Prefs.Get("SuspendOnStart", false);
            var row = new Layout95(p.InnerWidth, 22);
            var never = row.At(new RadioButton { Text = "&Never", Font = Look.UI, Checked = !on0, AutoSize = true }, 4, 0);
            var always = row.At(new RadioButton { Text = "&Always", Font = Look.UI, Checked = on0, AutoSize = true }, 90, 0);
            always.CheckedChanged += delegate { Prefs.Set("SuspendOnStart", always.Checked); Shell.SignalReload(); };
            p.Add(row, 26);
            p.EndGroup();
        }

        // ================= Network =================
        public static Sheet Network()
        {
            var s = new Sheet("Network", "network");
            var cfg = s.Tab("Configuration");
            cfg.Note("The following network components are installed:");
            var lv = cfg.List(150, "Adapter*36", "Status*20", "IP address*24", "Type*16");
            NetworkInterface[] nics = new NetworkInterface[0];
            try { nics = NetworkInterface.GetAllNetworkInterfaces(); } catch { }
            foreach (var nic in nics)
            {
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                string ip = "";
                try { foreach (var a in nic.GetIPProperties().UnicastAddresses) if (a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) { ip = a.Address.ToString(); break; } } catch { }
                var it = new ListViewItem(nic.Name);
                it.SubItems.Add(nic.OperationalStatus == OperationalStatus.Up ? "Connected" : "Not connected");
                it.SubItems.Add(ip);
                it.SubItems.Add(nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "Ethernet" : nic.NetworkInterfaceType.ToString());
                it.ToolTipText = nic.Description;
                lv.Items.Add(it);
            }
            lv.ShowItemToolTips = true;
            cfg.Buttons("&Adapters...", (Action)delegate { Shell.Launch("control.exe", "ncpa.cpl"); }, "&Status...", (Action)delegate { Settings95.OpenWindows("network-status"); },
                "&Diagnose...", (Action)delegate { Shell.Launch("msdt.exe", "/id NetworkDiagnosticsNetworkAdapter"); });
            cfg.Group("Identification");
            cfg.Value("Computer name:", Environment.MachineName);
            cfg.Value("Workgroup / domain:", Environment.UserDomainName);
            cfg.EndGroup();

            var wf = s.Tab("Wi-Fi");
            wf.Group("Wi-Fi");
            bool loadingRadio = true;
            var on = wf.Check("&Wi-Fi on", () => false, x => { if (!loadingRadio) { var k = x; s.Later(() => { Radios.Set("WiFi", k); return 0; }, r => { }); } });
            on.Enabled = false;
            var state = wf.Note("Looking for Wi-Fi...");
            var nets = wf.List(120, "Network*90");
            wf.Buttons("&Connect", (Action)delegate
            {
                if (nets.SelectedItems.Count == 0) return;
                string n = nets.SelectedItems[0].Text;
                state.Text = "Connecting to " + n + "...";
                s.Later(() =>
                {
                    string r = Sys.Run("netsh.exe", "wlan connect name=\"" + n.Replace("\"", "") + "\"");
                    bool okc = r.IndexOf("success", StringComparison.OrdinalIgnoreCase) >= 0 || r.IndexOf("completed", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!okc) Shell.Launch("ms-availablenetworks:", "");
                    System.Threading.Thread.Sleep(2500);
                    return ControlCenter.WifiStatus();
                }, t => state.Text = t);
            }, "&Refresh", (Action)delegate { LoadWifi(s, nets, state); }, "&Disconnect", (Action)delegate { s.Later(() => { Sys.Run("netsh.exe", "wlan disconnect"); return ControlCenter.WifiStatus(); }, t => state.Text = t); });
            wf.EndGroup();
            wf.Links("Wi-Fi settings|network-wifi", "Known networks|network-wifisettings", "Airplane mode|network-airplanemode", "Available networks|ms-availablenetworks:");
            s.Later(() => Radios.Get(), r => { bool b; if (r != null && r.TryGetValue("WiFi", out b)) { on.Checked = b; on.Enabled = true; } loadingRadio = false; });
            LoadWifi(s, nets, state);

            var inet = s.Tab("Internet");
            inet.Note("Proxy servers, VPN, the mobile hotspot and the other internet settings:");
            inet.AllWindowsPages("Network & internet");
            inet.Buttons("&Internet Options...", (Action)delegate { Shell.Launch("control.exe", "inetcpl.cpl"); }, "&Network Reset...", (Action)delegate { Settings95.OpenWindows("network-status"); });
            return s;
        }

        static void LoadWifi(Sheet s, ListView nets, Label state)
        {
            nets.Items.Clear();
            s.Later(() => new KeyValuePair<string, List<string>>(ControlCenter.WifiStatus(), ControlCenter.WifiNetworks()), r =>
            {
                state.Text = r.Key;
                foreach (var n in r.Value) nets.Items.Add(n);
                if (r.Value.Count == 0) nets.Items.Add("(No networks found)");
            });
        }

        // ================= Bluetooth & Devices =================
        public static Sheet Devices()
        {
            var s = new Sheet("Bluetooth & Devices", "devices");
            var bt = s.Tab("Bluetooth");
            bt.Group("Bluetooth");
            bool loading = true;
            var on = bt.Check("&Bluetooth on", () => false, x => { if (!loading) { var k = x; s.Later(() => { Radios.Set("Bluetooth", k); return 0; }, r => { }); } });
            on.Enabled = false;
            var lv = bt.List(150, "Device*60", "Kind*33");
            lv.Items.Add("Looking for devices...");
            bt.Buttons("&Add Device...", (Action)delegate { Shell.Launch("ms-settings:bluetooth", ""); }, "&Devices...", (Action)delegate { Settings95.OpenWindows("connecteddevices"); },
                "Device &Manager...", (Action)delegate { Shell.Launch("devmgmt.msc", ""); });
            bt.EndGroup();
            s.Later(() => Radios.Get(), r => { bool b; if (r != null && r.TryGetValue("Bluetooth", out b)) { on.Checked = b; on.Enabled = true; } else on.Text = "Bluetooth (not found)"; loading = false; });
            s.Later(() =>
            {
                var l = new List<string[]>();
                using (var q = new System.Management.ManagementObjectSearcher("SELECT Name, PNPClass FROM Win32_PnPEntity WHERE Present = TRUE AND (PNPClass = 'Bluetooth' OR PNPClass = 'Mouse' OR PNPClass = 'Keyboard' OR PNPClass = 'Camera' OR PNPClass = 'Image' OR PNPClass = 'AudioEndpoint')"))
                    foreach (System.Management.ManagementObject o in q.Get())
                    {
                        string name = o["Name"] as string, cls = o["PNPClass"] as string;
                        if (string.IsNullOrEmpty(name) || name.IndexOf("Enumerator", StringComparison.OrdinalIgnoreCase) >= 0 || name.StartsWith("Microsoft Bluetooth", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!l.Any(x => x[0] == name)) l.Add(new[] { name, cls == "AudioEndpoint" ? "Audio" : cls == "Image" ? "Camera" : cls });
                    }
                return l;
            }, r =>
            {
                lv.Items.Clear();
                if (r != null) foreach (var d in r.OrderBy(x => x[1]).ThenBy(x => x[0])) { var it = new ListViewItem(d[0]); it.SubItems.Add(d[1]); lv.Items.Add(it); }
                if (lv.Items.Count == 0) lv.Items.Add("(No devices found)");
            });

            var pr = s.Tab("Printers");
            pr.Group("Printers");
            var plist = pr.List(150, "Printer*70", "Default*22");
            Action fill = null;
            fill = delegate
            {
                plist.Items.Clear();
                string def = "";
                try { def = new System.Drawing.Printing.PrinterSettings().PrinterName; } catch { }
                try
                {
                    foreach (string p in System.Drawing.Printing.PrinterSettings.InstalledPrinters)
                    {
                        var it = new ListViewItem(p); it.SubItems.Add(p == def ? "Default" : "");
                        if (p == def) it.Font = Look.Bold;
                        plist.Items.Add(it);
                    }
                }
                catch { }
            };
            fill();
            pr.Buttons("Set as &Default", (Action)delegate
            {
                if (plist.SelectedItems.Count == 0) return;
                string name = plist.SelectedItems[0].Text;
                Sys.SetRegInt(@"Software\Microsoft\Windows NT\CurrentVersion\Windows", "LegacyDefaultPrinterMode", 1);
                using (var q = new System.Management.ManagementObjectSearcher("SELECT * FROM Win32_Printer WHERE Name = '" + name.Replace("\\", "\\\\").Replace("'", "\\'") + "'"))
                    foreach (System.Management.ManagementObject o in q.Get()) o.InvokeMethod("SetDefaultPrinter", null);
                fill();
            }, "&Open Queue", (Action)delegate { if (plist.SelectedItems.Count > 0) Shell.Launch("rundll32.exe", "printui.dll,PrintUIEntry /o /n \"" + plist.SelectedItems[0].Text + "\""); },
               "&Add Printer...", (Action)delegate { Settings95.OpenWindows("printers"); });
            pr.Check("Let &Windows choose my default printer (the last one used)", () => Sys.RegInt(@"Software\Microsoft\Windows NT\CurrentVersion\Windows", "LegacyDefaultPrinterMode", 0) == 0,
                x => Sys.SetRegInt(@"Software\Microsoft\Windows NT\CurrentVersion\Windows", "LegacyDefaultPrinterMode", x ? 0 : 1));
            pr.EndGroup();

            var other = s.Tab("Other Devices");
            other.Group("AutoPlay");
            other.Check("Use &AutoPlay for all media and devices", () => Sys.RegInt(P(@"Explorer\AutoplayHandlers"), "DisableAutoplay", 0) == 0, x => Sys.SetRegInt(P(@"Explorer\AutoplayHandlers"), "DisableAutoplay", x ? 0 : 1));
            other.Group("Input");
            other.Buttons("&Mouse...", (Action)delegate { Settings95.Open("mouse", ""); }, "&Keyboard...", (Action)delegate { Settings95.Open("keyboard", ""); }, "&Game Controllers...", (Action)delegate { Settings95.Open("gaming", ""); });
            other.EndGroup();
            other.AllWindowsPages("Bluetooth & devices");
            return s;
        }

        // ================= Personalization =================
        const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        public static Sheet Personalize()
        {
            var s = new Sheet("Personalization", "display");
            var c = s.Tab("Colors");
            c.Group("Light or dark");
            c.Note("Windows mode colors the taskbar, Start and menus; app mode colors Settings, File Explorer and apps.");
            c.Choice("Windows mode:", new[] { "Light", "Dark" }, () => Sys.RegInt(PersonalizeKey, "SystemUsesLightTheme", 1) != 0 ? 0 : 1,
                i => { Sys.SetRegInt(PersonalizeKey, "SystemUsesLightTheme", i == 0 ? 1 : 0); Sys.Broadcast("ImmersiveColorSet"); });
            c.Choice("App mode:", new[] { "Light", "Dark" }, () => Sys.RegInt(PersonalizeKey, "AppsUseLightTheme", 1) != 0 ? 0 : 1,
                i => { Sys.SetRegInt(PersonalizeKey, "AppsUseLightTheme", i == 0 ? 1 : 0); Sys.Broadcast("ImmersiveColorSet"); });
            c.Group("Effects");
            c.Check("&Transparency effects", Sys.RegOn(PersonalizeKey, "EnableTransparency", true), x => { Sys.SetRegInt(PersonalizeKey, "EnableTransparency", x ? 1 : 0); Sys.Broadcast("ImmersiveColorSet"); });
            c.Check("Show accent color on title bars and window &borders", Sys.RegOn(@"Software\Microsoft\Windows\DWM", "ColorPrevalence", false), x => { Sys.SetRegInt(@"Software\Microsoft\Windows\DWM", "ColorPrevalence", x ? 1 : 0); Sys.Broadcast("ImmersiveColorSet"); });
            c.Check("Show accent color on &Start and taskbar", Sys.RegOn(PersonalizeKey, "ColorPrevalence", false), x => { Sys.SetRegInt(PersonalizeKey, "ColorPrevalence", x ? 1 : 0); Sys.Broadcast("ImmersiveColorSet"); });
            c.EndGroup();
            c.Links("Accent color|colors", "Contrast themes|easeofaccess-highcontrast");

            var bg = s.Tab("Background");
            bg.Group("Retro95's desktop");
            bg.Note("The 1995 desktop's color, pattern and wallpaper, the screen saver and the window colors:");
            bg.Buttons("&Display Properties...", (Action)delegate { Shell.RunApp("display", ""); });
            bg.Group("Windows 11");
            bg.Links("Background|personalization-background", "Themes|themes", "Lock screen|lockscreen", "Dynamic Lighting|personalization-lighting");
            bg.Buttons("&Fonts", (Action)delegate { Shell.OpenExplorer(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), false); });
            bg.EndGroup();

            var st = s.Tab("Start & Taskbar");
            st.Group("Retro95");
            st.Buttons("&Taskbar Properties...", (Action)delegate { Shell.RunApp("taskbar", ""); });
            st.Check("Draw full 1995 &borders around other programs' windows", () => Prefs.Get("ClassicBorders", true), x => { Prefs.Set("ClassicBorders", x); Shell.SignalReload(); });
            st.Check("Draw 1995 &title bars on other programs' windows", () => Prefs.Get("ClassicTitles", true), x => { Prefs.Set("ClassicTitles", x); Shell.SignalReload(); });
            st.Group("Windows 11");
            st.Links("Start|personalization-start", "Taskbar|taskbar", "Text input|personalization-textinput", "Device usage|deviceusage");
            st.EndGroup();
            st.AllWindowsPages("Personalization");
            return s;
        }

        // ================= Add/Remove Programs =================
        class App { public string Name, Publisher, Version, Uninstall; public long SizeKb; }

        static List<App> InstalledApps()
        {
            var r = new List<App>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using (var root = RegistryKey.OpenBaseKey(hive, view))
                        using (var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                        {
                            if (k == null) continue;
                            foreach (var sub in k.GetSubKeyNames())
                                using (var a = k.OpenSubKey(sub))
                                {
                                    if (a == null) continue;
                                    string name = a.GetValue("DisplayName") as string, un = a.GetValue("UninstallString") as string;
                                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(un)) continue;
                                    if (Convert.ToInt32(a.GetValue("SystemComponent") ?? 0) == 1 || a.GetValue("ParentKeyName") != null) continue;
                                    if (!seen.Add(name)) continue;
                                    long kb = 0;
                                    try { kb = Convert.ToInt64(a.GetValue("EstimatedSize") ?? 0); } catch { }
                                    r.Add(new App { Name = name, Publisher = a.GetValue("Publisher") as string ?? "", Version = a.GetValue("DisplayVersion") as string ?? "", Uninstall = un, SizeKb = kb });
                                }
                        }
                    }
                    catch { }
                }
            r.Sort((x, y) => string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase));
            return r;
        }

        static void RunCommandLine(string cmd)
        {
            cmd = cmd.Trim();
            string file, args = "";
            if (cmd.StartsWith("\"")) { int q = cmd.IndexOf('"', 1); file = q > 0 ? cmd.Substring(1, q - 1) : cmd.Trim('"'); if (q > 0) args = cmd.Substring(q + 1).Trim(); }
            else
            {
                int e = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                if (e > 0) { file = cmd.Substring(0, e + 4); args = cmd.Substring(e + 4).Trim(); }
                else { int sp = cmd.IndexOf(' '); file = sp > 0 ? cmd.Substring(0, sp) : cmd; args = sp > 0 ? cmd.Substring(sp + 1) : ""; }
            }
            Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true });
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        public static Sheet Apps()
        {
            var s = new Sheet("Add/Remove Programs Properties", "programs");
            var iu = s.Tab("Install/Uninstall");
            iu.Note("To install a new program from a floppy disk, CD-ROM or a downloaded file, click Install.");
            iu.Buttons("&Install...", (Action)delegate
            {
                using (var d = new OpenFile95 { Title = "Install Program", Filter = "Setup programs (*.exe;*.msi)|*.exe;*.msi|All files (*.*)|*.*" })
                    if (d.ShowDialog() == DialogResult.OK) Shell.Launch(d.FileName, "");
            });
            iu.Note("The following software can be automatically removed by Windows. To remove a program, select it and click Remove.");
            var lv = iu.List(170, "Name*52", "Publisher*25", "Size*15");
            lv.Items.Add("Reading the list...");
            List<App> apps = null;
            s.Later(() => InstalledApps(), r =>
            {
                apps = r ?? new List<App>();
                lv.BeginUpdate(); lv.Items.Clear();
                foreach (var a in apps)
                {
                    var it = new ListViewItem(a.Name) { Tag = a, ToolTipText = a.Version.Length > 0 ? "Version " + a.Version : "" };
                    it.SubItems.Add(a.Publisher); it.SubItems.Add(a.SizeKb > 0 ? FileOps.Size(a.SizeKb * 1024) : "");
                    lv.Items.Add(it);
                }
                lv.ShowItemToolTips = true;
                lv.EndUpdate();
            });
            iu.Buttons("&Remove...", (Action)delegate
            {
                if (lv.SelectedItems.Count == 0) return;
                var a = lv.SelectedItems[0].Tag as App;
                if (a == null) return;
                if (Dialogs.YesNo(s, "Are you sure you want to remove '" + a.Name + "' and all of its components?", "Confirm File Deletion", "question")) RunCommandLine(a.Uninstall);
            }, "Windows &Apps...", (Action)delegate { Settings95.OpenWindows("appsfeatures"); });

            var su = s.Tab("Startup");
            su.Note("Programs that start when you sign in. Untick one to stop it starting (it stays installed).");
            var sl = su.List(200, "Program*45", "Command*48");
            sl.CheckBoxes = true;
            bool filling = true;
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using (var k = hive.OpenSubKey(RunKey))
                    {
                        if (k == null) continue;
                        foreach (var name in k.GetValueNames())
                        {
                            if (name.Length == 0) continue;
                            var it = new ListViewItem(name) { Tag = hive == Registry.CurrentUser ? "HKCU" : "HKLM" };
                            it.SubItems.Add(Convert.ToString(k.GetValue(name)));
                            bool enabled = true;
                            using (var ap = hive.OpenSubKey(Approved)) { var b = ap == null ? null : ap.GetValue(name) as byte[]; if (b != null && b.Length > 0) enabled = (b[0] & 1) == 0; }
                            it.Checked = enabled;
                            if (hive == Registry.LocalMachine) it.ForeColor = Look.Shadow;
                            sl.Items.Add(it);
                        }
                    }
                }
                catch { }
            }
            filling = false;
            sl.ItemCheck += (o, a) =>
            {
                if (filling) return;
                var it = sl.Items[a.Index];
                if ((string)it.Tag != "HKCU") { a.NewValue = a.CurrentValue; Dialogs.Message(s, "This program starts for everyone on this computer. Change it in Windows' Startup settings.", "Startup", "info"); return; }
                var data = new byte[12];
                data[0] = (byte)(a.NewValue == CheckState.Checked ? 2 : 3);
                if (a.NewValue != CheckState.Checked) BitConverter.GetBytes(DateTime.Now.ToFileTimeUtc()).CopyTo(data, 4);
                try { using (var k = Registry.CurrentUser.CreateSubKey(Approved)) k.SetValue(it.Text, data, RegistryValueKind.Binary); }
                catch (Exception ex) { a.NewValue = a.CurrentValue; Program.Log(ex); }
            };
            su.Buttons("&Startup Apps...", (Action)delegate { Settings95.OpenWindows("startupapps"); }, "Startup &Folder", (Action)delegate { Shell.OpenExplorer(Environment.GetFolderPath(Environment.SpecialFolder.Startup), false); });

            var ws = s.Tab("Windows Setup");
            ws.Note("To add or remove a component of Windows, open Optional features. Programs from the Microsoft Store are listed under Installed apps.");
            ws.Links("Optional features|optionalfeatures", "Installed apps|appsfeatures", "Windows features (classic)|optionalfeatures.exe", "Advanced app settings|appsfeatures-app");

            var df = s.Tab("Defaults");
            df.Note("Which programs open your files, links and videos:");
            df.AllWindowsPages("Apps");
            return s;
        }

        // ================= Users =================
        public static Sheet Users()
        {
            var s = new Sheet("User Settings", "users");
            var me = s.Tab("Your Account");
            me.Group("This account");
            me.Value("User name:", Environment.UserName);
            var full = me.Value("Full name:", "...");
            var kind = me.Value("Account type:", "...");
            me.Value("Signed in to:", Environment.UserDomainName);
            me.EndGroup();
            s.Later(() =>
            {
                string fn = "";
                try
                {
                    using (var q = new System.Management.ManagementObjectSearcher("SELECT FullName FROM Win32_UserAccount WHERE LocalAccount = TRUE AND Name = '" + Environment.UserName.Replace("'", "\\'") + "'"))
                        foreach (System.Management.ManagementObject o in q.Get()) fn = o["FullName"] as string ?? "";
                }
                catch { }
                bool admin = Sys.Run("whoami.exe", "/groups").Contains("S-1-5-32-544");
                return new[] { fn, admin ? "Administrator" : "Standard user" };
            }, r => { if (r != null) { full.Text = r[0].Length > 0 ? r[0] : "(none)"; kind.Text = r[1]; } });
            me.Buttons("&Lock Computer", (Action)delegate { LockWorkStation(); }, "&Change Password...", (Action)delegate { Settings95.OpenWindows("signinoptions"); });
            me.Links("Your info|yourinfo", "Sign-in options|signinoptions", "Email & accounts|emailandaccounts");

            var ou = s.Tab("Other Users");
            ou.Note("Users on this computer:");
            var lv = ou.List(150, "User*45", "Full name*35", "State*13");
            s.Later(() =>
            {
                var l = new List<string[]>();
                using (var q = new System.Management.ManagementObjectSearcher("SELECT Name, FullName, Disabled FROM Win32_UserAccount WHERE LocalAccount = TRUE"))
                    foreach (System.Management.ManagementObject o in q.Get())
                        l.Add(new[] { o["Name"] as string ?? "", o["FullName"] as string ?? "", Convert.ToBoolean(o["Disabled"] ?? false) ? "Off" : "On" });
                return l;
            }, r => { if (r != null) foreach (var u in r) { var it = new ListViewItem(u[0]); it.SubItems.Add(u[1]); it.SubItems.Add(u[2]); if (u[2] == "Off") it.ForeColor = Look.Shadow; lv.Items.Add(it); } });
            ou.Buttons("&Add User...", (Action)delegate { Settings95.OpenWindows("otherusers"); }, "User &Accounts...", (Action)delegate { Shell.Launch("netplwiz.exe", ""); }, "&Family...", (Action)delegate { Settings95.OpenWindows("family-group"); });

            var bk = s.Tab("Backup");
            bk.Note("Backing up your files and settings to OneDrive, and joining a work or school account:");
            bk.AllWindowsPages("Accounts");
            return s;
        }

        // ================= Regional Settings =================
        public static Sheet Regional()
        {
            var s = new Sheet("Regional Settings Properties", "regional");
            var ci = CultureInfo.CurrentCulture;
            var rs = s.Tab("Regional Settings");
            rs.Note("Many programs support international settings for numbers, currencies, times, and dates. Setting the regional settings below changes these formats for those programs.");
            var map = new DateTimeProperties.WorldMap { Size = new Size(rs.InnerWidth, Look.P(120)), Sea = Color.FromArgb(0, 0, 128), Offset = TimeZoneInfo.Local.BaseUtcOffset };
            rs.Add(map, 128);
            var cultures = CultureInfo.GetCultures(CultureTypes.SpecificCultures).OrderBy(c => c.DisplayName).ToList();
            var region = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, Width = rs.InnerWidth * 2 / 3, MaxDropDownItems = 16 };
            foreach (var c in cultures) region.Items.Add(c.DisplayName);
            region.SelectedIndex = Math.Max(0, cultures.FindIndex(c => c.Name == ci.Name));
            int keepRegion = region.SelectedIndex;
            region.SelectedIndexChanged += delegate
            {
                if (region.SelectedIndex == keepRegion || !Native.IsWindows) return;
                var c = cultures[region.SelectedIndex];
                if (!Dialogs.YesNo(s, "Use the formats of " + c.DisplayName + " for numbers, currencies, times and dates?\n\nPrograms you start from now on use them.", "Regional Settings", "question")) { region.SelectedIndex = keepRegion; return; }
                Sys.Run("powershell.exe", "-NoProfile -Command Set-Culture " + c.Name);
                keepRegion = region.SelectedIndex;
            };
            var regionRow = new Layout95(rs.InnerWidth, 26);
            regionRow.At(region, (rs.InnerWidth / Look.S - rs.InnerWidth * 2 / 3 / Look.S) / 2, 0);
            rs.Add(regionRow, 30);
            rs.Group("Appearance samples");
            rs.Value("Number:", (123456789.00).ToString("N2", ci));
            rs.Value("Currency:", (123456789.00).ToString("C", ci));
            rs.Value("Time:", DateTime.Now.ToString("T", ci));
            rs.Value("Short date:", DateTime.Now.ToString("d", ci));
            rs.Value("Long date:", DateTime.Now.ToString("D", ci));
            rs.EndGroup();
            rs.Buttons("&Change Formats...", (Action)delegate { Shell.Launch("control.exe", "intl.cpl"); }, "&Language && Region...", (Action)delegate { Settings95.OpenWindows("regionlanguage"); });

            var lg = s.Tab("Language");
            lg.Group("Languages");
            lg.Value("Windows display language:", CultureInfo.CurrentUICulture.DisplayName);
            var lv = lg.List(90, "Keyboard language*50", "Layout*43");
            try { foreach (InputLanguage il in InputLanguage.InstalledInputLanguages) { var it = new ListViewItem(il.Culture.DisplayName); it.SubItems.Add(il.LayoutName); lv.Items.Add(it); } } catch { }
            lg.Buttons("&Keyboard...", (Action)delegate { Settings95.Open("keyboard", "Language"); });
            lg.EndGroup();
            lg.Links("Add a language|regionlanguage", "Typing|typing", "Speech|speech", "Administrative language|control.exe intl.cpl,,3");

            var tm = s.Tab("Time");
            tm.Group("Time zone");
            var zones = TimeZoneInfo.GetSystemTimeZones().ToList();
            tm.Choice("Time zone:", zones.Select(z => z.DisplayName).ToArray(), () => zones.FindIndex(z => z.Id == TimeZoneInfo.Local.Id),
                i => { var r = Sys.Run("tzutil.exe", "/s \"" + zones[i].Id + "\""); TimeZoneInfo.ClearCachedData(); });
            tm.Check("Adjust for &daylight saving time automatically", () => Sys.Run("tzutil.exe", "/g").IndexOf("_dstoff", StringComparison.OrdinalIgnoreCase) < 0,
                x => Sys.Run("tzutil.exe", "/s \"" + TimeZoneInfo.Local.Id + (x ? "" : "_dstoff") + "\""));
            tm.Group("Date and time");
            tm.Value("Now:", DateTime.Now.ToString("F", ci));
            tm.Buttons("Date/&Time Properties...", (Action)delegate { Shell.RunApp("datetime", ""); }, "&Set Automatically...", (Action)delegate { Settings95.OpenWindows("dateandtime"); });
            tm.EndGroup();
            return s;
        }

        // ================= Game Controllers =================
        public static Sheet Gaming()
        {
            var s = new Sheet("Game Controllers", "joystick");
            var g = s.Tab("Gaming");
            g.Group("Game Mode");
            g.Check("Turn on &Game Mode (Windows puts games first)", Sys.RegOn(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", true), Sys.RegSet(@"Software\Microsoft\GameBar", "AutoGameModeEnabled"));
            g.Group("Game Bar");
            g.Check("Open Game Bar with the &controller's Xbox button", Sys.RegOn(@"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", true), Sys.RegSet(@"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled"));
            g.Check("&Record game clips and screenshots (Game DVR)", Sys.RegOn(P("GameDVR"), "AppCaptureEnabled", true),
                x => { Sys.SetRegInt(P("GameDVR"), "AppCaptureEnabled", x ? 1 : 0); Sys.SetRegInt(@"System\GameConfigStore", "GameDVR_Enabled", x ? 1 : 0); });
            g.Group("Captures");
            string caps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Captures");
            g.Value("Saved in:", caps);
            g.Buttons("&Open Folder", (Action)delegate { Directory.CreateDirectory(caps); Shell.OpenExplorer(caps, false); });
            g.Group("Game controllers");
            g.Note("Joysticks, gamepads and wheels connected to this computer:");
            g.Buttons("&Properties...", (Action)delegate { Shell.Launch("joy.cpl", ""); });
            g.EndGroup();
            g.AllWindowsPages("Gaming");
            return s;
        }

        /// <summary>One of the 1995 accessibility groups: a picture, the words, "Use ..." and Settings...</summary>
        static void AccessGroup(Page k, string title, string art, string text, string check, Func<bool> get, Action<bool> set)
        {
            k.Group(title);
            var row = new Layout95(k.InnerWidth, 40);
            row.At(Art.AccessKeys(art), 0, 2);
            row.Text(text, 46, 2, k.InnerWidth / Look.S - 50, 36);
            k.Add(row, 42);
            var c = k.Check(check, get, set);
            c.Width = k.InnerWidth - Look.P(100);
            var settings = new Button95("S&ettings...", delegate { Settings95.OpenWindows("easeofaccess-keyboard"); }) { Location = new Point(k.InnerWidth - Look.P(76), c.Top - Look.P(3)) };
            c.Parent.Controls.Add(settings);
        }

        // ================= Accessibility =================
        public static Sheet Accessibility()
        {
            var s = new Sheet("Accessibility Properties", "access");
            var k = s.Tab("Keyboard");
            AccessGroup(k, "StickyKeys", "sticky", "Use StickyKeys if you want to use Shift, Ctrl, or Alt key by pressing one key at a time.", "Use &StickyKeys", () => Sys.GetFlag(0x3A, 2, 1), x => Sys.SetFlag(0x3A, 0x3B, 2, 1, x));
            AccessGroup(k, "FilterKeys", "filter", "Use FilterKeys if you want Windows to ignore brief or repeated keystrokes, or slow the repeat rate.", "Use &FilterKeys", () => Sys.GetFlag(0x32, 6, 1), x => Sys.SetFlag(0x32, 0x33, 6, 1, x));
            AccessGroup(k, "ToggleKeys", "toggle", "Use ToggleKeys if you want to hear tones when pressing Caps Lock, Num Lock, and Scroll Lock.", "Use &ToggleKeys", () => Sys.GetFlag(0x34, 2, 1), x => Sys.SetFlag(0x34, 0x35, 2, 1, x));
            k.EndGroup();
            k.Check("Show &extra keyboard help in programs", () => Sys.Get(0x44) != 0, x => Sys.SetParam(0x45, x ? 1 : 0));

            var snd = s.Tab("Sound");
            snd.Note("Captions, mono audio and flashing the screen for notifications are on Windows 11's pages:");
            snd.Links("Audio|easeofaccess-audio", "Captions|easeofaccess-closedcaptioning");
            snd.Check("Play Retro95's &sound effects", () => global::Retro95.Sounds.On, x => { Prefs.Set("SoundEffects", x); Shell.SignalReload(); });

            var d = s.Tab("Display");
            d.Group("Visual effects");
            d.Check("Show &animations in Windows", () => Sys.Get(0x1042) != 0, x => Sys.SetPv(0x1043, x ? 1 : 0));
            d.Check("&Always show scroll bars", () => Sys.RegInt(@"Control Panel\Accessibility", "DynamicScrollbars", 1) == 0, x => { Sys.SetRegInt(@"Control Panel\Accessibility", "DynamicScrollbars", x ? 0 : 1); Sys.Broadcast("WindowsThemeElement"); });
            d.Check("&Transparency effects", Sys.RegOn(PersonalizeKey, "EnableTransparency", true), x => { Sys.SetRegInt(PersonalizeKey, "EnableTransparency", x ? 1 : 0); Sys.Broadcast("ImmersiveColorSet"); });
            d.Choice("Dismiss notifications after:", new[] { "5 seconds", "7 seconds", "15 seconds", "30 seconds", "1 minute", "5 minutes" },
                () => Array.IndexOf(new[] { 5, 7, 15, 30, 60, 300 }, Sys.Get(0x2016)), i => Sys.SetPv(0x2017, new[] { 5, 7, 15, 30, 60, 300 }[i]));
            d.Group("Text cursor");
            d.Slider("Cursor &width:", 1, 20, () => Sys.Get(0x2006), v => Sys.SetPv(0x2007, v), "Narrow", "Wide");
            d.EndGroup();
            d.Links("Text size|easeofaccess-display", "Contrast themes|easeofaccess-highcontrast", "Color filters|easeofaccess-colorfilter", "Visual effects|easeofaccess-visualeffects");

            var m = s.Tab("Mouse");
            m.Group("MouseKeys");
            m.Note("Use MouseKeys if you want to control the pointer with the numeric keypad.");
            m.Check("Use &MouseKeys", () => Sys.GetFlag(0x36, 7, 1), x => Sys.SetFlag(0x36, 0x37, 7, 1, x));
            m.EndGroup();
            m.Links("Mouse pointer and touch|easeofaccess-mousepointer", "Mouse|easeofaccess-mouse");
            m.Buttons("Mouse &Properties...", (Action)delegate { Settings95.Open("mouse", ""); });

            var g = s.Tab("General");
            g.Group("Tools");
            g.Buttons("&Magnifier", (Action)delegate { Shell.Launch("magnify.exe", ""); }, "&Narrator", (Action)delegate { Shell.Launch("narrator.exe", ""); }, "&On-Screen Keyboard", (Action)delegate { Shell.Launch("osk.exe", ""); });
            g.EndGroup();
            g.AllWindowsPages("Accessibility");
            return s;
        }

        // ================= Privacy & Security =================
        static readonly string[][] permissions =
        {
            new[] { "location", "Location", "privacy-location" }, new[] { "webcam", "Camera", "privacy-webcam" }, new[] { "microphone", "Microphone", "privacy-microphone" },
            new[] { "userNotificationListener", "Notifications", "privacy-notifications" }, new[] { "userAccountInformation", "Account info", "privacy-accountinfo" },
            new[] { "contacts", "Contacts", "privacy-contacts" }, new[] { "appointments", "Calendar", "privacy-calendar" }, new[] { "phoneCall", "Phone calls", "privacy-phonecalls" },
            new[] { "phoneCallHistory", "Call history", "privacy-callhistory" }, new[] { "email", "Email", "privacy-email" }, new[] { "userDataTasks", "Tasks", "privacy-tasks" },
            new[] { "chat", "Messaging", "privacy-messaging" }, new[] { "radios", "Radios", "privacy-radios" }, new[] { "bluetoothSync", "Other devices", "privacy-customdevices" },
            new[] { "appDiagnostics", "App diagnostics", "privacy-appdiagnostics" }, new[] { "documentsLibrary", "Documents", "privacy-documents" },
            new[] { "downloadsFolder", "Downloads folder", "privacy-downloadsfolder" }, new[] { "musicLibrary", "Music library", "privacy-musiclibrary" },
            new[] { "picturesLibrary", "Pictures", "privacy-pictures" }, new[] { "videosLibrary", "Videos", "privacy-videos" }, new[] { "broadFileSystemAccess", "File system", "privacy-broadfilesystemaccess" },
        };
        const string Consent = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

        public static Sheet Privacy()
        {
            var s = new Sheet("Privacy & Security", "key");
            var g = s.Tab("General");
            g.Group("Privacy");
            g.Check("Let apps show me personalized ads by using my &advertising ID", Sys.RegOn(P("AdvertisingInfo"), "Enabled", true), Sys.RegSet(P("AdvertisingInfo"), "Enabled"));
            g.Check("Let websites show local content by accessing my &language list", () => Sys.RegInt(@"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 0) == 0,
                x => Sys.SetRegInt(@"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", x ? 0 : 1));
            g.Check("Let Windows remember the &programs I start (for Start and search)", Sys.RegOn(P(@"Explorer\Advanced"), "Start_TrackProgs", true), Sys.RegSet(P(@"Explorer\Advanced"), "Start_TrackProgs"));
            g.Check("Show me &suggested content in the Settings app", Sys.RegOn(P("ContentDeliveryManager"), "SubscribedContent-338393Enabled", true),
                x => { foreach (var id in new[] { "338393", "353694", "353696" }) Sys.SetRegInt(P("ContentDeliveryManager"), "SubscribedContent-" + id + "Enabled", x ? 1 : 0); });
            g.Group("Security");
            g.Buttons("Windows &Security...", (Action)delegate { Shell.Launch("windowsdefender:", ""); }, "&Firewall...", (Action)delegate { Shell.Launch("windowsdefender://network", ""); });
            g.EndGroup();
            g.AllWindowsPages("Privacy & security");

            var ap = s.Tab("App Permissions");
            ap.Note("Tick what apps may use. If an item is grey, your administrator or Windows has switched it off for the whole computer.");
            var lv = ap.List(250, "Apps may use*60", "Now*33");
            lv.CheckBoxes = true;
            bool filling = true;
            foreach (var p in permissions)
            {
                var it = new ListViewItem(p[1]) { Tag = p };
                string user = null, machine = null;
                try { user = Sys.RegStr(Consent + p[0], "Value", null); } catch { }
                try { using (var k = Registry.LocalMachine.OpenSubKey(Consent + p[0])) machine = k == null ? null : k.GetValue("Value") as string; } catch { }
                bool allowed = user != "Deny";
                it.Checked = allowed && machine != "Deny";
                it.SubItems.Add(machine == "Deny" ? "Off for this computer" : allowed ? "Allowed" : "Not allowed");
                if (machine == "Deny") it.ForeColor = Look.Shadow;
                lv.Items.Add(it);
            }
            filling = false;
            lv.ItemCheck += (o, a) =>
            {
                if (filling) return;
                var p = (string[])lv.Items[a.Index].Tag;
                if (lv.Items[a.Index].ForeColor == Look.Shadow) { a.NewValue = a.CurrentValue; Settings95.OpenWindows(p[2]); return; }
                try
                {
                    Sys.SetRegStr(Consent + p[0], "Value", a.NewValue == CheckState.Checked ? "Allow" : "Deny");
                    lv.Items[a.Index].SubItems[1].Text = a.NewValue == CheckState.Checked ? "Allowed" : "Not allowed";
                }
                catch (Exception ex) { a.NewValue = a.CurrentValue; Program.Log(ex); }
            };
            ap.Buttons("&Choose Apps...", (Action)delegate { if (lv.SelectedItems.Count > 0) Settings95.OpenWindows(((string[])lv.SelectedItems[0].Tag)[2]); else Settings95.OpenWindows("privacy-location"); });
            return s;
        }

        // ================= Windows Update =================
        public static Sheet Update()
        {
            var s = new Sheet("Windows Update", "update");
            var u = s.Tab("Windows Update");
            u.Group("Status");
            var last = u.Note("Looking at the update history...");
            u.Buttons("&Check for Updates", (Action)delegate { Settings95.OpenWindows("windowsupdate-action"); }, "&Open Windows Update...", (Action)delegate { Settings95.OpenWindows("windowsupdate"); });
            u.EndGroup();
            u.AllWindowsPages("Windows Update");

            var h = s.Tab("History");
            h.Note("Updates installed on this computer, newest first:");
            var lv = h.List(260, "Update*58", "Installed*20", "Result*15");
            lv.Items.Add("Reading the history...");
            s.Later(() => UpdateHistory(), r =>
            {
                lv.BeginUpdate(); lv.Items.Clear();
                if (r == null || r.Count == 0) { lv.Items.Add(Native.IsWindows ? "(The history isn't available)" : "(Only on Windows)"); last.Text = "Windows Update keeps this computer up to date."; }
                else
                {
                    foreach (var e in r) { var it = new ListViewItem(e[0]) { ToolTipText = e[0] }; it.SubItems.Add(e[1]); it.SubItems.Add(e[2]); lv.Items.Add(it); }
                    last.Text = "The last update was installed on " + r[0][1] + ":\n" + r[0][0];
                }
                lv.ShowItemToolTips = true;
                lv.EndUpdate();
            });
            return s;
        }

        /// <summary>Windows Update's history, through its own COM objects (title, date, result).</summary>
        static List<string[]> UpdateHistory()
        {
            var r = new List<string[]>();
            if (!Native.IsWindows) return r;
            var t = Type.GetTypeFromProgID("Microsoft.Update.Session");
            if (t == null) return r;
            object session = Activator.CreateInstance(t);
            Func<object, string, object[], object> call = (o, name, args) => o.GetType().InvokeMember(name, System.Reflection.BindingFlags.InvokeMethod, null, o, args);
            Func<object, string, object> prop = (o, name) => o.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty, null, o, null);
            object searcher = call(session, "CreateUpdateSearcher", null);
            int count = Convert.ToInt32(call(searcher, "GetTotalHistoryCount", null));
            if (count <= 0) return r;
            object hist = call(searcher, "QueryHistory", new object[] { 0, Math.Min(count, 150) });
            int n = Convert.ToInt32(prop(hist, "Count"));
            for (int i = 0; i < n; i++)
            {
                object e = hist.GetType().InvokeMember("Item", System.Reflection.BindingFlags.GetProperty, null, hist, new object[] { i });
                string title = Convert.ToString(prop(e, "Title"));
                if (string.IsNullOrEmpty(title)) continue;
                DateTime when = Convert.ToDateTime(prop(e, "Date")).ToLocalTime();
                int code = Convert.ToInt32(prop(e, "ResultCode"));
                r.Add(new[] { title, when.ToString("d"), code == 2 ? "Succeeded" : code == 3 ? "Partly" : code == 4 ? "Failed" : code == 5 ? "Cancelled" : "In progress" });
            }
            return r;
        }
    }

    /// <summary>The speakers and microphones (Core Audio), and choosing the default one.</summary>
    internal static class AudioDevices
    {
        public class Device { public string Id, Name; public bool Default; }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int mask, out IMMDeviceCollection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int Item(int i, out IMMDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out int state);
        }
        [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public int pid; }
        [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public short vt; short r1, r2, r3; public IntPtr p; IntPtr p2; }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out int n);
            [PreserveSig] int GetAt(int i, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT v);
        }
        [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigClient { }
        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat(string id, IntPtr f);
            [PreserveSig] int GetDeviceFormat(string id, int def, IntPtr f);
            [PreserveSig] int ResetDeviceFormat(string id);
            [PreserveSig] int SetDeviceFormat(string id, IntPtr a, IntPtr b);
            [PreserveSig] int GetProcessingPeriod(string id, int def, IntPtr a, IntPtr b);
            [PreserveSig] int SetProcessingPeriod(string id, IntPtr a);
            [PreserveSig] int GetShareMode(string id, IntPtr m);
            [PreserveSig] int SetShareMode(string id, IntPtr m);
            [PreserveSig] int GetPropertyValue(string id, IntPtr key, IntPtr v);
            [PreserveSig] int SetPropertyValue(string id, IntPtr key, IntPtr v);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
            [PreserveSig] int SetEndpointVisibility(string id, int visible);
        }

        /// <summary>The working devices: flow 0 = speakers, 1 = microphones.</summary>
        /// <summary>The name of the speakers sound plays on now (for Volume Control's status bar).</summary>
        public static string DefaultName()
        {
            try { foreach (var d in List(0)) if (d.Default) return d.Name; } catch { }
            return null;
        }
        public static List<Device> List(int flow)
        {
            var r = new List<Device>();
            if (!Native.IsWindows) return r;
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                string defId = null;
                IMMDevice def;
                if (en.GetDefaultAudioEndpoint(flow, 1, out def) == 0 && def != null) def.GetId(out defId);
                IMMDeviceCollection col;
                if (en.EnumAudioEndpoints(flow, 1 /* active */, out col) != 0 || col == null) return r;
                int n; col.GetCount(out n);
                var key = new PROPERTYKEY { fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), pid = 14 }; // the friendly name
                for (int i = 0; i < n; i++)
                {
                    IMMDevice d;
                    if (col.Item(i, out d) != 0 || d == null) continue;
                    string id; d.GetId(out id);
                    string name = id;
                    IPropertyStore ps;
                    if (d.OpenPropertyStore(0, out ps) == 0 && ps != null)
                    {
                        PROPVARIANT v;
                        if (ps.GetValue(ref key, out v) == 0 && v.vt == 31 && v.p != IntPtr.Zero) name = Marshal.PtrToStringUni(v.p);
                    }
                    r.Add(new Device { Id = id, Name = name, Default = id == defId });
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            return r;
        }

        public static void SetDefault(string id)
        {
            var pc = (IPolicyConfig)new PolicyConfigClient();
            for (int role = 0; role < 3; role++) Marshal.ThrowExceptionForHR(pc.SetDefaultEndpoint(id, role));
        }
    }
}
