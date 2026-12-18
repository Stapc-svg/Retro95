// Retro95 - the Control Center: Wi-Fi, Bluetooth, volume, brightness and battery in one 1995 window,
// opened from the icons next to the clock.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Retro95
{
    internal static class ControlCenter
    {
        static Window95 open;

        public static void Close() { if (open != null && !open.IsDisposed) open.Close(); open = null; }

        public static void Toggle(Taskbar bar)
        {
            if (open != null && !open.IsDisposed) { open.Close(); open = null; return; }
            open = Build();
            var sb = Screen.PrimaryScreen.Bounds;
            open.Location = new Point(sb.Right - open.Width - Look.P(2), (bar != null && bar.Visible ? bar.Top : Screen.PrimaryScreen.WorkingArea.Bottom) - open.Height - Look.P(2));
            open.TopMost = true;
            open.Deactivate += delegate { var f = open; if (f != null && !f.IsDisposed && !f.ContainsFocus) f.BeginInvoke((MethodInvoker)delegate { if (!f.ContainsFocus) f.Close(); }); };
            open.FormClosed += delegate { open = null; };
            open.Show();
            open.Activate();
        }

        static Window95 Build()
        {
            var f = Dialogs.Make("Control Center", 300, 402);
            f.IconName = "control";
            var inner = f.Inner;
            int x = inner.X + Look.P(8), w = inner.Width - Look.P(16), y = inner.Y + Look.P(6);

            // ---- Wi-Fi ----
            var wifi = Group(f, "Wi-Fi", x, y, w, 128);
            var wifiOn = Check("&Wi-Fi on", 10, 18, 170);
            var wifiState = Label("Looking...", 10, 40, w / Look.S - 20, 16);
            var nets = new ListBox { Font = Look.UI, Location = new Point(Look.P(10), Look.P(58)), Size = new Size(w - Look.P(104), Look.P(62)), IntegralHeight = false };
            var connect = new Button95("&Connect") { Location = new Point(w - Look.P(86), Look.P(58)) };
            var more = new Button95("&More...") { Location = new Point(w - Look.P(86), Look.P(87)) };
            wifi.Controls.AddRange(new Control[] { wifiOn, wifiState, nets, connect, more });
            more.Click += delegate { Shell.Launch("ms-availablenetworks:", ""); };
            connect.Click += delegate
            {
                var n = nets.SelectedItem as string;
                if (n == null) return;
                wifiState.Text = "Connecting to " + n + "...";
                Background(delegate
                {
                    string r = Run("netsh.exe", "wlan connect name=\"" + n.Replace("\"", "") + "\"");
                    bool ok = r.IndexOf("success", StringComparison.OrdinalIgnoreCase) >= 0 || r.IndexOf("completed", StringComparison.OrdinalIgnoreCase) >= 0;
                    // a network Windows hasn't joined before needs its password: Windows' own list asks for it
                    if (!ok) Shell.Launch("ms-availablenetworks:", "");
                    Thread.Sleep(2500);
                    var st = WifiStatus();
                    UI(f, delegate { wifiState.Text = st; });
                });
            };
            nets.DoubleClick += delegate { connect.PerformClick(); };
            y += Look.P(134);

            // ---- Bluetooth ----
            var bt = Group(f, "Bluetooth", x, y, w, 50);
            var btOn = Check("&Bluetooth on", 10, 20, 170);
            var btSet = new Button95("&Devices...") { Location = new Point(w - Look.P(86), Look.P(17)) };
            btSet.Click += delegate { Shell.Launch("ms-settings:bluetooth", ""); };
            bt.Controls.AddRange(new Control[] { btOn, btSet });
            y += Look.P(56);

            // ---- Volume and brightness ----
            var sound = Group(f, "Volume and Brightness", x, y, w, 96);
            var vol = new TrackBar { Minimum = 0, Maximum = 100, TickFrequency = 10, SmallChange = 2, LargeChange = 10, AutoSize = false, Location = new Point(Look.P(70), Look.P(16)), Size = new Size(w - Look.P(140), Look.P(28)) };
            var mute = Check("&Mute", 0, 20, 60); mute.Left = w - Look.P(66);
            var bright = new TrackBar { Minimum = 0, Maximum = 100, TickFrequency = 10, SmallChange = 5, LargeChange = 10, AutoSize = false, Location = new Point(Look.P(70), Look.P(52)), Size = new Size(w - Look.P(140), Look.P(28)), Enabled = false };
            sound.Controls.AddRange(new Control[] { Label("&Volume:", 10, 22, 58, 16), vol, mute, Label("Br&ightness:", 10, 58, 60, 16), bright });
            var mixer = new Button95("Mi&xer") { Location = new Point(w - Look.P(66), Look.P(54)), Width = Look.P(56) };
            mixer.Click += delegate { f.Close(); if (SystemApps.On) Shell.RunApp("volume", ""); else Shell.Launch("sndvol.exe", ""); };
            sound.Controls.Add(mixer);
            float v; bool m;
            if (Audio.Get(out v, out m)) { vol.Value = (int)Math.Round(v * 100); mute.Checked = m; }
            else { vol.Enabled = false; mute.Enabled = false; }
            vol.Scroll += delegate { Audio.SetVolume(vol.Value / 100f); if (mute.Checked) { mute.Checked = false; } };
            mute.CheckedChanged += delegate { Audio.SetMute(mute.Checked); };
            var brightTimer = new System.Windows.Forms.Timer { Interval = 150 };
            brightTimer.Tick += delegate { brightTimer.Stop(); int b = bright.Value; Background(delegate { Brightness.Set(b); }); };
            bright.Scroll += delegate { brightTimer.Stop(); brightTimer.Start(); };
            y += Look.P(102);

            // ---- Battery ----
            PowerStatus power = null;
            try { power = SystemInformation.PowerStatus; } catch { }
            bool battery = power != null && (power.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0 && power.BatteryChargeStatus != BatteryChargeStatus.Unknown;
            var bat = Group(f, "Power", x, y, w, 46);
            string ptext = battery
                ? string.Format("Battery: {0}%{1}", (int)Math.Round(power.BatteryLifePercent * 100), power.PowerLineStatus == PowerLineStatus.Online ? ", plugged in" + ((power.BatteryChargeStatus & BatteryChargeStatus.Charging) != 0 ? " and charging" : "") : power.BatteryLifeRemaining > 0 ? string.Format(", about {0}:{1:00} left", power.BatteryLifeRemaining / 3600, power.BatteryLifeRemaining / 60 % 60) : "")
                : power == null ? "Power status isn't available." : "Plugged in (no battery)";
            bat.Controls.Add(Label(ptext, 10, 20, w / Look.S - 110, 16));
            var pset = new Button95("&Power...") { Location = new Point(w - Look.P(86), Look.P(15)) };
            pset.Click += delegate { Shell.Launch("ms-settings:powersleep", ""); };
            bat.Controls.Add(pset);
            y += Look.P(52);

            // ---- the rest of Windows 11's quick settings ----
            int bx = x;
            var airplane = new Button95("&Airplane...") { Location = new Point(bx, y), Width = Look.P(70) };
            airplane.Click += delegate { Shell.Launch("ms-settings:network-airplanemode", ""); };
            var night = new Button95("&Night light...") { Location = new Point(bx + Look.P(74), y), Width = Look.P(80) };
            night.Click += delegate { Shell.Launch("ms-settings:nightlight", ""); };
            var notes = new Button95("N&otifications") { Location = new Point(bx + Look.P(158), y), Width = w - Look.P(158) };
            notes.Click += delegate { f.Close(); WinKey(Keys.N); };
            f.Controls.AddRange(new Control[] { airplane, night, notes });
            y += Look.P(28);
            var win11 = new Button95("Windows &Quick Settings...") { Location = new Point(x, y), Width = Look.P(160) };
            win11.Click += delegate { f.Close(); WinKey(Keys.A); };
            var close = new Button95("Close") { Location = new Point(x + w - Look.P(75), y) };
            close.Click += delegate { f.Close(); };
            f.Controls.AddRange(new Control[] { win11, close });
            f.CancelButton = close;

            // the slow parts (netsh, PowerShell, WMI) run in the background and fill in when ready
            bool loading = true;
            wifiOn.Enabled = btOn.Enabled = false;
            Background(delegate
            {
                var radios = Radios.Get();
                string st = WifiStatus();
                var list = WifiNetworks();
                int b = Brightness.Get();
                UI(f, delegate
                {
                    bool w1, b1;
                    if (radios.TryGetValue("WiFi", out w1)) { wifiOn.Checked = w1; wifiOn.Enabled = true; } else wifiOn.Text = "Wi-Fi (no adapter)";
                    if (radios.TryGetValue("Bluetooth", out b1)) { btOn.Checked = b1; btOn.Enabled = true; } else btOn.Text = "Bluetooth (none found)";
                    wifiState.Text = st;
                    nets.Items.Clear();
                    foreach (var n in list) nets.Items.Add(n);
                    if (b >= 0) { bright.Value = Math.Max(0, Math.Min(100, b)); bright.Enabled = true; }
                    loading = false;
                });
            });
            wifiOn.CheckedChanged += delegate
            {
                if (loading) return;
                bool on = wifiOn.Checked;
                wifiOn.Enabled = false;
                Background(delegate { Radios.Set("WiFi", on); Thread.Sleep(on ? 3000 : 500); var st = WifiStatus(); var l = WifiNetworks(); UI(f, delegate { wifiOn.Enabled = true; wifiState.Text = st; nets.Items.Clear(); foreach (var n in l) nets.Items.Add(n); }); });
            };
            btOn.CheckedChanged += delegate
            {
                if (loading) return;
                bool on = btOn.Checked;
                btOn.Enabled = false;
                Background(delegate { Radios.Set("Bluetooth", on); UI(f, delegate { btOn.Enabled = true; }); });
            };
            return f;
        }

        static GroupBox Group(Form f, string text, int x, int y, int w, int h)
        {
            var g = new GroupBox { Text = text, Font = Look.UI, FlatStyle = FlatStyle.System, Location = new Point(x, y), Size = new Size(w, Look.P(h)) };
            f.Controls.Add(g);
            return g;
        }
        static CheckBox Check(string text, int x, int y, int w)
        {
            return new CheckBox { Text = text, Font = Look.UI, FlatStyle = FlatStyle.System, Location = new Point(Look.P(x), Look.P(y)), Size = new Size(Look.P(w), Look.P(18)) };
        }
        static Label Label(string text, int x, int y, int w, int h)
        {
            return new Label { Text = text, Font = Look.UI, Location = new Point(Look.P(x), Look.P(y)), Size = new Size(Look.P(w), Look.P(h)), AutoEllipsis = true };
        }

        static void Background(ThreadStart work)
        {
            new Thread(delegate () { try { work(); } catch (Exception ex) { Program.Log(ex); } }) { IsBackground = true }.Start();
        }
        static void UI(Control c, MethodInvoker work)
        {
            try { if (!c.IsDisposed && c.IsHandleCreated) c.BeginInvoke(work); } catch { }
        }

        /// <summary>Presses Windows+key (Windows+A is Windows 11's quick settings, Windows+N its notifications).</summary>
        static void WinKey(Keys k)
        {
            Native.keybd_event(0x5B, 0, 0, IntPtr.Zero);
            Native.keybd_event((byte)k, 0, 0, IntPtr.Zero);
            Native.keybd_event((byte)k, 0, 2, IntPtr.Zero);
            Native.keybd_event(0x5B, 0, 2, IntPtr.Zero);
        }

        /// <summary>Runs a console program hidden and returns what it printed.</summary>
        public static string Run(string exe, string args)
        {
            if (!Native.IsWindows) return "";
            try
            {
                var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.Default };
                using (var p = Process.Start(psi))
                {
                    string s = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(15000);
                    return s;
                }
            }
            catch (Exception ex) { Program.Log(ex); return ""; }
        }

        // netsh prints "    SSID   : name" (the label "SSID" is the same in every language)
        internal static string WifiStatus()
        {
            string s = Run("netsh.exe", "wlan show interfaces");
            if (s.Length == 0) return "Wi-Fi isn't available.";
            string ssid = null, signal = null;
            foreach (var raw in s.Split('\n'))
            {
                var line = raw.Trim();
                int c = line.IndexOf(':');
                if (c < 0) continue;
                string key = line.Substring(0, c).Trim(), val = line.Substring(c + 1).Trim();
                if (key == "SSID" && ssid == null) ssid = val;
                else if (signal == null && val.EndsWith("%") && val.Length <= 4) signal = val;
            }
            if (string.IsNullOrEmpty(ssid)) return "Not connected.";
            return "Connected to " + ssid + (signal != null ? " (signal " + signal + ")" : "");
        }

        internal static List<string> WifiNetworks()
        {
            var list = new List<string>();
            string s = Run("netsh.exe", "wlan show networks");
            foreach (var raw in s.Split('\n'))
            {
                var line = raw.Trim();
                if (!line.StartsWith("SSID")) continue;
                int c = line.IndexOf(':');
                if (c < 0) continue;
                string name = line.Substring(c + 1).Trim();
                if (name.Length > 0 && !list.Contains(name)) list.Add(name);
            }
            return list;
        }
    }

    /// <summary>The Wi-Fi and Bluetooth radios, switched on and off the way Windows 11's quick settings do it
    /// (through Windows.Devices.Radios, from a hidden PowerShell, which needs no administrator rights).</summary>
    internal static class Radios
    {
        const string Prelude =
            "Add-Type -AssemblyName System.Runtime.WindowsRuntime;" +
            "$g=([System.WindowsRuntimeSystemExtensions].GetMethods()|?{$_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'})[0];" +
            "function Await($t,$r){$a=$g.MakeGenericMethod($r);$n=$a.Invoke($null,@($t));$n.Wait(-1)|Out-Null;$n.Result};" +
            "[Windows.Devices.Radios.Radio,Windows.System.Devices,ContentType=WindowsRuntime]|Out-Null;" +
            "[Windows.Devices.Radios.RadioAccessStatus,Windows.System.Devices,ContentType=WindowsRuntime]|Out-Null;" +
            "[Windows.Devices.Radios.RadioState,Windows.System.Devices,ContentType=WindowsRuntime]|Out-Null;" +
            "Await ([Windows.Devices.Radios.Radio]::RequestAccessAsync()) ([Windows.Devices.Radios.RadioAccessStatus])|Out-Null;" +
            "$rs=Await ([Windows.Devices.Radios.Radio]::GetRadiosAsync()) ([System.Collections.Generic.IReadOnlyList[Windows.Devices.Radios.Radio]]);";

        static string PowerShell(string script)
        {
            string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(Prelude + script));
            return ControlCenter.Run("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + enc);
        }

        /// <summary>Each radio ("WiFi", "Bluetooth") and whether it's on.</summary>
        public static Dictionary<string, bool> Get()
        {
            var d = new Dictionary<string, bool>();
            string s = PowerShell("foreach($r in $rs){Write-Output (''+$r.Kind+'='+$r.State)}");
            foreach (var raw in s.Split('\n'))
            {
                var line = raw.Trim();
                int e = line.IndexOf('=');
                if (e <= 0) continue;
                string kind = line.Substring(0, e), state = line.Substring(e + 1);
                if (!d.ContainsKey(kind)) d[kind] = state == "On";
            }
            return d;
        }

        public static void Set(string kind, bool on)
        {
            PowerShell("foreach($r in $rs){if((''+$r.Kind) -eq '" + kind + "'){Await ($r.SetStateAsync('" + (on ? "On" : "Off") + "')) ([Windows.Devices.Radios.RadioAccessStatus])|Out-Null}}");
        }
    }

    /// <summary>The laptop screen's brightness, through WMI (external monitors usually can't be set this way).</summary>
    internal static class Brightness
    {
        public static int Get()
        {
            if (!Native.IsWindows) return -1;
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    foreach (System.Management.ManagementObject o in s.Get())
                        return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch { }
            return -1;
        }
        public static void Set(int percent)
        {
            BrightnessWatch.LastOwnChange = DateTime.Now;
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                    foreach (System.Management.ManagementObject o in s.Get())
                        o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Max(0, Math.Min(100, percent)) });
            }
            catch (Exception ex) { Program.Log(ex); }
        }
    }

    /// <summary>The speakers' master volume, through Windows' Core Audio.</summary>
    internal static class Audio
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

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out int count);
            [PreserveSig] int SetMasterVolumeLevel(float db, IntPtr context);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, IntPtr context);
            [PreserveSig] int GetMasterVolumeLevel(out float db);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(int channel, float db, IntPtr context);
            [PreserveSig] int SetChannelVolumeLevelScalar(int channel, float level, IntPtr context);
            [PreserveSig] int GetChannelVolumeLevel(int channel, out float db);
            [PreserveSig] int GetChannelVolumeLevelScalar(int channel, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        static IAudioEndpointVolume cached;
        static DateTime cachedAt;
        static bool failedLogged;

        /// <summary>The default speakers' volume control (looked up again every few seconds, in case the speakers change).</summary>
        static IAudioEndpointVolume Endpoint()
        {
            if (!Native.IsWindows) return null;
            if (cached != null && (DateTime.Now - cachedAt).TotalSeconds < 3) return cached;
            cached = Find();
            cachedAt = DateTime.Now;
            return cached;
        }

        static IAudioEndpointVolume Find()
        {
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                IMMDevice dev;
                if (en.GetDefaultAudioEndpoint(0 /* render */, 1 /* multimedia */, out dev) != 0 || dev == null) return null;
                var iid = typeof(IAudioEndpointVolume).GUID;
                object o;
                if (dev.Activate(ref iid, 0x17 /* CLSCTX_ALL */, IntPtr.Zero, out o) != 0) return null;
                return o as IAudioEndpointVolume;
            }
            catch (Exception ex) { if (!failedLogged) { failedLogged = true; Program.Log(ex); } return null; }
        }

        public static bool Get(out float volume, out bool mute)
        {
            volume = 0; mute = false;
            var ep = Endpoint();
            if (ep == null) return false;
            try { return ep.GetMasterVolumeLevelScalar(out volume) == 0 && ep.GetMute(out mute) == 0; }
            catch { cached = null; return false; }
        }
        public static void SetVolume(float v) { var ep = Endpoint(); if (ep != null) ep.SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, v)), IntPtr.Zero); }
        public static void SetMute(bool m) { var ep = Endpoint(); if (ep != null) ep.SetMute(m, IntPtr.Zero); }

        /// <summary>Left/right balance of the speakers: -1 all left, 0 middle, +1 all right (false when there aren't two channels).</summary>
        public static bool GetBalance(out float balance)
        {
            balance = 0;
            var ep = Endpoint();
            if (ep == null) return false;
            try
            {
                int n; if (ep.GetChannelCount(out n) != 0 || n < 2) return false;
                float l, r; ep.GetChannelVolumeLevelScalar(0, out l); ep.GetChannelVolumeLevelScalar(1, out r);
                balance = Balance.Of(l, r);
                return true;
            }
            catch { return false; }
        }
        public static void SetBalance(float balance)
        {
            var ep = Endpoint();
            if (ep == null) return;
            try
            {
                int n; if (ep.GetChannelCount(out n) != 0 || n < 2) return;
                float l, r; ep.GetChannelVolumeLevelScalar(0, out l); ep.GetChannelVolumeLevelScalar(1, out r);
                float m = Math.Max(l, r);
                ep.SetChannelVolumeLevelScalar(0, Balance.Left(m, balance), IntPtr.Zero);
                ep.SetChannelVolumeLevelScalar(1, Balance.Right(m, balance), IntPtr.Zero);
            }
            catch { }
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float peak); }
        static IAudioMeterInformation meter;
        /// <summary>How loud the sound playing right now is, 0 to 1 (for the level meter).</summary>
        public static float Peak()
        {
            if (!Native.IsWindows) return 0;
            try
            {
                if (meter == null)
                {
                    var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                    IMMDevice dev;
                    if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return 0;
                    var iid = typeof(IAudioMeterInformation).GUID;
                    object o;
                    if (dev.Activate(ref iid, 0x17, IntPtr.Zero, out o) != 0) return 0;
                    meter = o as IAudioMeterInformation;
                }
                float p; return meter != null && meter.GetPeakValue(out p) == 0 ? p : 0;
            }
            catch { meter = null; return 0; }
        }
    }

    /// <summary>Turning two channel volumes into a balance and back.</summary>
    internal static class Balance
    {
        public static float Of(float l, float r)
        {
            if (Math.Abs(l - r) < 0.001f || Math.Max(l, r) <= 0) return 0;
            return r > l ? 1 - l / r : -(1 - r / l);
        }
        public static float Left(float master, float b) { return master * (b > 0 ? 1 - b : 1); }
        public static float Right(float master, float b) { return master * (b < 0 ? 1 + b : 1); }
    }
}
