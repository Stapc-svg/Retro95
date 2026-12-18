// Retro95 - the building blocks of the 1995 settings windows (Mouse, Keyboard, Sounds, Network, Privacy...):
// a tabbed property sheet, a page that stacks checkboxes, sliders and lists, helpers that read and change Windows'
// own settings, and the list of every Windows 11 Settings page (which Find searches, and each sheet links to).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Retro95
{
    /// <summary>A 1995 property sheet: tabs, and OK at the bottom. Changes take effect as soon as you make them.</summary>
    internal class Sheet : Window95
    {
        readonly TabControl tabs;
        readonly Dictionary<string, TabPage> byName = new Dictionary<string, TabPage>(StringComparer.OrdinalIgnoreCase);
        int extraX;

        public Sheet(string title, string icon) : this(title, icon, 420, 470) { }
        public Sheet(string title, string icon, int w, int h)
        {
            Text = title;
            IconName = icon;
            MakeDialog();
            ShowInTaskbar = true;
            SetInnerSize(Look.P(w), Look.P(h));
            var inner = Inner;
            tabs = new TabControl { Font = Look.UI, Multiline = true, Location = new Point(inner.X + Look.P(6), inner.Y + Look.P(6)), Size = new Size(inner.Width - Look.P(12), inner.Height - Look.P(44)) };
            Controls.Add(tabs);
            var ok = new Button95("OK", delegate { Close(); }) { Location = new Point(inner.Right - Look.P(81), inner.Bottom - Look.P(31)) };
            Controls.Add(ok);
            AcceptButton = ok; CancelButton = ok;
            extraX = inner.X + Look.P(6);
        }

        /// <summary>A new tab with a page to fill.</summary>
        public Page Tab(string name)
        {
            var tp = new TabPage(name.Replace("&", "&&")) { BackColor = Look.Face };
            tabs.TabPages.Add(tp);
            byName[name] = tp;
            var p = new Page(tabs.Width - Look.P(8));
            tp.Controls.Add(p);
            return p;
        }

        /// <summary>A button at the bottom left (next to OK's row).</summary>
        public void Extra(string text, Action click)
        {
            var b = new Button95(text, delegate { click(); }) { Location = new Point(extraX, Inner.Bottom - Look.P(31)) };
            b.Width = Math.Max(Look.P(75), Text95.Measure(text.Replace("&", ""), Look.UI).Width + Look.P(20));
            Controls.Add(b);
            extraX += b.Width + Look.P(6);
        }

        public void Select(string tab)
        {
            TabPage tp;
            if (!string.IsNullOrEmpty(tab) && byName.TryGetValue(tab, out tp)) tabs.SelectedTab = tp;
        }

        /// <summary>Runs slow work (netsh, WMI, PowerShell) in the background, then shows the result.</summary>
        public void Later<T>(Func<T> work, Action<T> show)
        {
            var t = new Thread(delegate ()
            {
                T r = default(T);
                try { r = work(); } catch (Exception ex) { Program.Log(ex); }
                try { if (!IsDisposed) BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) try { show(r); } catch (Exception ex) { Program.Log(ex); } }); } catch { }
            }) { IsBackground = true };
            if (IsHandleCreated) t.Start(); else HandleCreated += delegate { t.Start(); };
        }
    }

    /// <summary>One tab's contents, stacked from the top: group boxes, checkboxes, sliders, choices, buttons, lists.</summary>
    internal class Page : Panel
    {
        Control into;
        int cy, cx, cw;
        readonly int width;
        GroupBox group;

        public Page(int width)
        {
            this.width = width;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            BackColor = Look.Face;
            Font = Look.UI;
            into = this;
            cx = Look.P(10); cy = Look.P(8);
            cw = width - SystemInformation.VerticalScrollBarWidth - Look.P(26);
        }

        int Width0 { get { return width - SystemInformation.VerticalScrollBarWidth - Look.P(6); } }

        public Page Group(string title)
        {
            EndGroup();
            group = new GroupBox { Text = title.Replace("&", "&&"), Font = Look.UI, Location = new Point(Look.P(8), cy), Width = Width0 - Look.P(16), Height = Look.P(40) };
            Controls.Add(group);
            into = group;
            cx = Look.P(10); cy = Look.P(20);
            cw = group.Width - Look.P(20);
            return this;
        }

        public Page EndGroup()
        {
            if (group == null) return this;
            group.Height = cy + Look.P(6);
            int after = group.Bottom + Look.P(8);
            group = null;
            into = this;
            cx = Look.P(10); cy = after;
            cw = Width0 - Look.P(20);
            return this;
        }

        void Put(Control c, int h)
        {
            c.Location = new Point(cx + c.Left, cy);
            into.Controls.Add(c);
            cy += h;
        }

        public Page Space(int px) { cy += Look.P(px); return this; }

        public Label Note(string text)
        {
            var sz = Text95.Measure(text, Look.UI, new Size(cw, 2000), TextFormatFlags.WordBreak);
            var l = new Label { Text = text, Font = Look.UI, Size = new Size(cw, sz.Height + Look.P(2)), UseMnemonic = false };
            Put(l, l.Height + Look.P(6));
            return l;
        }

        public Label Value(string label, string value)
        {
            int lw = cw * 2 / 5;
            into.Controls.Add(new Label { Text = label, Font = Look.UI, Location = new Point(cx, cy), Size = new Size(lw, Look.P(16)), UseMnemonic = false });
            var v = new Label { Text = value, Font = Look.UI, Location = new Point(cx + lw, cy), Size = new Size(cw - lw, Look.P(16)), UseMnemonic = false, AutoEllipsis = true };
            into.Controls.Add(v);
            cy += Look.P(18);
            return v;
        }

        /// <summary>A checkbox that reads its state from Windows and changes it at once when clicked.</summary>
        public CheckBox Check(string text, Func<bool> get, Action<bool> set)
        {
            var c = new CheckBox { Text = text, Font = Look.UI, FlatStyle = FlatStyle.System, Size = new Size(cw, Look.P(18)) };
            try { c.Checked = get(); } catch { c.Enabled = false; }
            c.CheckedChanged += delegate { Apply(delegate { set(c.Checked); }); };
            Put(c, Look.P(21));
            return c;
        }

        /// <summary>A slider between two labels, like 1995's "Slow ... Fast".</summary>
        /// <summary>A picture for the next slider, on its left (like 1995's keyboard and mouse tabs).</summary>
        public Control SliderPicture;

        public Slider95 Slider(string label, int min, int max, Func<int> get, Action<int> set, string lo, string hi)
        {
            int px = 0;
            var pic = SliderPicture; SliderPicture = null;
            if (pic != null) px = pic.Width + Look.P(8);
            if (!string.IsNullOrEmpty(label)) { into.Controls.Add(new Label { Text = label, Font = Look.UI, AutoSize = true, Location = new Point(cx + px, cy) }); cy += Look.P(18); }
            if (pic != null) { pic.Location = new Point(cx, cy - (string.IsNullOrEmpty(label) ? 0 : Look.P(14))); into.Controls.Add(pic); }
            int lw = Look.P(48);
            var l1 = new Label { Text = lo, Font = Look.UI, Location = new Point(cx + px, cy + Look.P(6)), Size = new Size(lw, Look.P(16)), TextAlign = ContentAlignment.TopRight };
            var tb = new Slider95 { Minimum = min, Maximum = max, Location = new Point(cx + px + lw + Look.P(4), cy), Size = new Size(cw - px - 2 * lw - Look.P(8), Look.P(30)), TickFrequency = Math.Max(1, (max - min) / 10), LargeChange = Math.Max(1, (max - min) / 10) };
            var l2 = new Label { Text = hi, Font = Look.UI, Location = new Point(tb.Right + Look.P(4), cy + Look.P(6)), Size = new Size(lw, Look.P(16)) };
            try { tb.Value = Math.Max(min, Math.Min(max, get())); } catch { tb.Enabled = false; }
            var later = new System.Windows.Forms.Timer { Interval = 200 };
            later.Tick += delegate { later.Stop(); Apply(delegate { set(tb.Value); }); };
            // only when you move it
            tb.ValueChanged += delegate { later.Stop(); later.Start(); };
            into.Controls.Add(l1); into.Controls.Add(tb); into.Controls.Add(l2);
            cy += Math.Max(Look.P(34), pic == null ? 0 : pic.Height - Look.P(10));
            return tb;
        }

        /// <summary>A label and a drop-down list.</summary>
        public ComboBox Choice(string label, string[] items, Func<int> get, Action<int> set)
        {
            int lw = cw / 2;
            into.Controls.Add(new Label { Text = label, Font = Look.UI, Location = new Point(cx, cy + Look.P(3)), Size = new Size(lw - Look.P(4), Look.P(16)) });
            var cb = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(cx + lw, cy), Width = cw - lw, MaxDropDownItems = 16 };
            cb.Items.AddRange(items);
            try { int i = get(); if (i >= 0 && i < items.Length) cb.SelectedIndex = i; } catch { cb.Enabled = false; }
            cb.SelectedIndexChanged += delegate { if (cb.SelectedIndex >= 0) Apply(delegate { set(cb.SelectedIndex); }); };
            into.Controls.Add(cb);
            cy += Look.P(28);
            return cb;
        }

        /// <summary>A row of buttons: pairs of text and action.</summary>
        public Page Buttons(params object[] pairs)
        {
            int x = cx;
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                string text = (string)pairs[i];
                var act = (Action)pairs[i + 1];
                var b = new Button95(text, delegate { Apply(act); });
                b.Width = Math.Max(Look.P(75), Text95.Measure(text.Replace("&", ""), Look.UI).Width + Look.P(20));
                if (x > cx && x + b.Width > cx + cw) { x = cx; cy += Look.P(28); }
                b.Location = new Point(x, cy);
                into.Controls.Add(b);
                x += b.Width + Look.P(6);
            }
            cy += Look.P(30);
            return this;
        }

        /// <summary>Buttons that open Windows 11 Settings pages, two to a row: "Caption|ms-settings page".</summary>
        public Page Links(params string[] items)
        {
            int gap = Look.P(6), bw = (cw - gap) / 2, n = 0;
            foreach (var it in items)
            {
                int bar = it.IndexOf('|');
                string text = bar < 0 ? it : it.Substring(0, bar), target = bar < 0 ? "" : it.Substring(bar + 1);
                var b = new Button95(text + "...", delegate { Settings95.OpenWindows(target); }) { Size = new Size(bw, Look.P(23)), Location = new Point(cx + (n % 2) * (bw + gap), cy) };
                b.UseMnemonic = false;
                into.Controls.Add(b);
                if (n % 2 == 1) cy += Look.P(27);
                n++;
            }
            if (n % 2 == 1) cy += Look.P(27);
            cy += Look.P(4);
            return this;
        }

        /// <summary>Every Windows 11 page in a category, in a group of its own (so nothing in Windows Settings is out of reach).</summary>
        public Page AllWindowsPages(string category)
        {
            Group("More " + category + " settings in Windows");
            Links(SettingsIndex.Pages.Where(p => p.Category == category).Select(p => p.Name + "|" + p.Uri).ToArray());
            return EndGroup();
        }

        public ListView List(int height, params string[] columns)
        {
            var lv = new ListView { View = View.Details, FullRowSelect = true, HideSelection = false, Font = Look.UI, Size = new Size(cw, Look.P(height)), BorderStyle = BorderStyle.Fixed3D };
            lv.HandleCreated += delegate { Native.Classic(lv.Handle); };
            int each = (cw - Look.P(24)) / Math.Max(1, columns.Length);
            for (int i = 0; i < columns.Length; i++)
            {
                string c = columns[i];
                int w = each;
                int star = c.IndexOf('*');
                if (star > 0) { w = cw * int.Parse(c.Substring(star + 1)) / 100; c = c.Substring(0, star); }
                lv.Columns.Add(c, w);
            }
            Put(lv, lv.Height + Look.P(6));
            return lv;
        }

        public Control Add(Control c, int height) { Put(c, Look.P(height)); return c; }
        public int InnerWidth { get { return cw; } }

        // controls can report changes while a tab is first being shown; only your own changes count
        bool armed;
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var t = new System.Windows.Forms.Timer { Interval = 500 };
            t.Tick += delegate { t.Stop(); t.Dispose(); armed = true; };
            t.Start();
        }

        /// <summary>Changes a setting, and says so if Windows refused.</summary>
        void Apply(Action a)
        {
            if (!armed) return;
            try { a(); }
            catch (Exception ex)
            {
                Program.Log(ex);
                Dialogs.Message(FindForm(), "Windows didn't accept this change.\n\n" + ex.Message, "Settings", "error");
            }
        }
    }

    /// <summary>Reading and changing Windows' settings: SystemParametersInfo, the registry, and console tools.</summary>
    internal static class Sys
    {
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, IntPtr pv, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint timeout, out IntPtr result);
        const uint Save = 3; // SPIF_UPDATEINIFILE | SPIF_SENDCHANGE

        /// <summary>A setting Windows hands back through a pointer to a number (or a BOOL).</summary>
        public static int Get(uint action)
        {
            if (!Native.IsWindows) throw new PlatformNotSupportedException();
            IntPtr mem = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteInt64(mem, 0); Marshal.WriteInt64(mem, 8, 0);
                if (!SystemParametersInfo(action, 0, mem, 0)) throw new System.ComponentModel.Win32Exception();
                return Marshal.ReadInt32(mem);
            }
            finally { Marshal.FreeHGlobal(mem); }
        }
        /// <summary>Settings Windows takes in uiParam.</summary>
        public static void SetParam(uint action, int value)
        {
            if (!SystemParametersInfo(action, (uint)value, IntPtr.Zero, Save)) throw new System.ComponentModel.Win32Exception();
        }
        /// <summary>Settings Windows takes as the pointer itself (mouse speed, BOOL flags...).</summary>
        public static void SetPv(uint action, int value)
        {
            if (!SystemParametersInfo(action, 0, new IntPtr(value), Save)) throw new System.ComponentModel.Win32Exception();
        }
        /// <summary>A structure of whole numbers whose first one is its size (STICKYKEYS, FILTERKEYS...).</summary>
        public static int[] GetStruct(uint action, int words)
        {
            if (!Native.IsWindows) throw new PlatformNotSupportedException();
            var d = new int[words]; d[0] = words * 4;
            IntPtr mem = Marshal.AllocHGlobal(words * 4);
            try
            {
                Marshal.Copy(d, 0, mem, words);
                if (!SystemParametersInfo(action, (uint)(words * 4), mem, 0)) throw new System.ComponentModel.Win32Exception();
                Marshal.Copy(mem, d, 0, words);
                return d;
            }
            finally { Marshal.FreeHGlobal(mem); }
        }
        public static void SetStruct(uint action, int[] d)
        {
            IntPtr mem = Marshal.AllocHGlobal(d.Length * 4);
            try
            {
                d[0] = d.Length * 4;
                Marshal.Copy(d, 0, mem, d.Length);
                if (!SystemParametersInfo(action, (uint)(d.Length * 4), mem, Save)) throw new System.ComponentModel.Win32Exception();
            }
            finally { Marshal.FreeHGlobal(mem); }
        }
        /// <summary>Turns one flag of a STICKYKEYS-like structure on or off.</summary>
        public static bool GetFlag(uint get, int words, int flag) { return (GetStruct(get, words)[1] & flag) != 0; }
        public static void SetFlag(uint get, uint set, int words, int flag, bool on)
        {
            var d = GetStruct(get, words);
            d[1] = on ? d[1] | flag : d[1] & ~flag;
            SetStruct(set, d);
        }

        // ---- the registry (your own part of it: HKEY_CURRENT_USER) ----
        public static int RegInt(string key, string name, int def)
        {
            if (!Native.IsWindows) throw new PlatformNotSupportedException();
            using (var k = Registry.CurrentUser.OpenSubKey(key))
            {
                if (k == null) return def;
                var v = k.GetValue(name);
                if (v is int) return (int)v;
                int n;
                return v != null && int.TryParse(v.ToString(), out n) ? n : def;
            }
        }
        public static void SetRegInt(string key, string name, int value)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, value, RegistryValueKind.DWord);
        }
        public static string RegStr(string key, string name, string def)
        {
            if (!Native.IsWindows) throw new PlatformNotSupportedException();
            using (var k = Registry.CurrentUser.OpenSubKey(key)) { if (k == null) return def; var v = k.GetValue(name); return v == null ? def : v.ToString(); }
        }
        public static void SetRegStr(string key, string name, string value)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, value, RegistryValueKind.String);
        }
        /// <summary>A switch stored as a number in the registry, 1 = on (or the other way round).</summary>
        public static Func<bool> RegOn(string key, string name, bool def) { return () => RegInt(key, name, def ? 1 : 0) != 0; }
        public static Action<bool> RegSet(string key, string name) { return on => SetRegInt(key, name, on ? 1 : 0); }

        /// <summary>Tells every program a setting changed (so Windows redraws in dark mode, and so on).</summary>
        public static void Broadcast(string area)
        {
            if (!Native.IsWindows) return;
            IntPtr r;
            SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, area, 2, 1000, out r);
        }

        public static string Run(string exe, string args) { return ControlCenter.Run(exe, args); }
    }

    /// <summary>One page of Windows 11 Settings, and where Retro95 shows the same settings the 1995 way.</summary>
    internal class SettingsPage
    {
        public string Category, Name, Uri, Sheet, Tab, Keywords;
    }

    /// <summary>A setting Find can find: name, words to match, where it is, and how to open it.</summary>
    internal class SettingsHit
    {
        public string Name, Keywords, Where;
        public Action Run;
    }

    internal static class SettingsIndex
    {
        static List<SettingsPage> pages;

        /// <summary>Every page of Windows 11 Settings, by category. Where a page has a 1995 version, Sheet/Tab say where.</summary>
        public static List<SettingsPage> Pages
        {
            get
            {
                if (pages != null) return pages;
                pages = new List<SettingsPage>();
                string cat = null;
                foreach (var line in Table.Split('\n'))
                {
                    var l = line.Trim();
                    if (l.Length == 0) continue;
                    if (l.StartsWith("#")) { cat = l.Substring(1).Trim(); continue; }
                    var f = l.Split('|');
                    pages.Add(new SettingsPage { Category = cat, Name = f[0], Uri = f[1], Sheet = f.Length > 2 ? f[2] : "", Tab = f.Length > 3 ? f[3] : "", Keywords = f.Length > 4 ? f[4] : "" });
                }
                return pages;
            }
        }

        // name | ms-settings page | Retro95 sheet | its tab | more words to find it by
        const string Table = @"
# System
Display|display|system|Screen|screen monitor resolution brightness scale night light hdr
Sound|sound|sounds|Devices|speakers headphones microphone output input volume audio
Notifications|notifications|system|Options|toast alerts banners do not disturb
Focus|quiethours|||focus assist concentrate
Power & battery|powersleep|power|Power Schemes|sleep screen timeout battery saver energy
Storage|storagesense|system|Storage|disk drive space cleanup storage sense
Nearby sharing|crossdevice|||share files bluetooth
Multitasking|multitasking|system|Options|snap windows alt tab virtual desktops
Activation|activation|||product key license
Troubleshoot|troubleshoot|||fix problems
Recovery|recovery|||reset reinstall restore
Projecting to this PC|project|||miracast wireless display
Remote Desktop|remotedesktop|||rdp remote access
Clipboard|clipboard|system|Options|copy paste history
About|about|system|General|computer name version specifications ram processor
# Bluetooth & devices
Bluetooth & devices|bluetooth|devices|Bluetooth|pair headphones speakers
Devices|connecteddevices|devices|Bluetooth|add device
Printers & scanners|printers|devices|Printers|print default printer scanner
Phone Link|mobile-devices|||android iphone mobile
Cameras|camera|||webcam
Mouse|mousetouchpad|mouse|Buttons|pointer speed double-click wheel scroll
Touchpad|devices-touchpad|||trackpad gestures tap
Pen & Windows Ink|pen|||stylus handwriting
AutoPlay|autoplay|devices|Other Devices|usb drive memory card
USB|usb|||usb notifications power
# Network & internet
Network status|network-status|network|Configuration|connection internet ip address adapters
Wi-Fi|network-wifi|network|Wi-Fi|wireless wlan networks
Ethernet|network-ethernet|network|Configuration|cable lan
VPN|network-vpn|||virtual private network
Mobile hotspot|network-mobilehotspot|||tethering share connection
Airplane mode|network-airplanemode|network|Wi-Fi|flight radios
Proxy|network-proxy|||proxy server
Dial-up|network-dialup|||modem
Advanced network settings|network-advancedsettings|network|Configuration|adapter reset sharing
Data usage|datausage|||data limit
# Personalization
Background|personalization-background|personalize|Background|wallpaper desktop picture
Colors|colors|personalize|Colors|dark mode light mode accent transparency
Themes|themes|personalize|Background|theme
Dynamic Lighting|personalization-lighting|||rgb lights
Lock screen|lockscreen|personalize|Background|lock picture
Text input|personalization-textinput|||touch keyboard emoji
Start|personalization-start|personalize|Start & Taskbar|start menu recommended
Taskbar|taskbar|personalize|Start & Taskbar|taskbar tray icons
Fonts|fonts|personalize|Background|font typeface
Device usage|deviceusage|||suggestions
# Apps
Installed apps|appsfeatures|apps|Install/Uninstall|programs uninstall remove add
Advanced app settings|appsfeatures-app|||app execution aliases
Default apps|defaultapps|apps|Defaults|open with browser file types
Offline maps|maps|apps|Defaults|maps
Optional features|optionalfeatures|apps|Windows Setup|components features
Apps for websites|appsforwebsites|apps|Defaults|links
Video playback|videoplayback|apps|Defaults|video hdr
Startup|startupapps|apps|Startup|start up programs run at sign in
# Accounts
Your info|yourinfo|users|Your Account|account picture name microsoft account
Email & accounts|emailandaccounts|users|Your Account|mail
Sign-in options|signinoptions|users|Your Account|password pin windows hello fingerprint face
Family|family-group|users|Other Users|parental children
Windows backup|backup|users|Backup|onedrive backup restore
Other users|otherusers|users|Other Users|add user guest
Access work or school|workplace|users|Backup|work school organization
# Time & language
Date & time|dateandtime|regional|Time|clock time zone date
Language & region|regionlanguage|regional|Regional Settings|language region country format
Typing|typing|regional|Language|autocorrect spelling suggestions
Speech|speech|regional|Language|voice recognition
# Gaming
Game Bar|gaming-gamebar|gaming|Gaming|xbox game bar controller
Captures|gaming-gamedvr|gaming|Gaming|record screenshot video
Game Mode|gaming-gamemode|gaming|Gaming|performance
# Accessibility
Text size|easeofaccess-display|access|Display|bigger font larger
Visual effects|easeofaccess-visualeffects|access|Display|animations scroll bars transparency
Mouse pointer and touch|easeofaccess-mousepointer|access|Mouse|cursor size color
Text cursor|easeofaccess-cursor|access|Display|caret thickness
Magnifier|easeofaccess-magnifier|access|General|zoom
Color filters|easeofaccess-colorfilter|||color blind grayscale
Contrast themes|easeofaccess-highcontrast|access|Display|high contrast
Narrator|easeofaccess-narrator|access|General|screen reader
Audio|easeofaccess-audio|access|Sound|mono audio flash
Captions|easeofaccess-closedcaptioning|access|Sound|subtitles live captions
Speech|easeofaccess-speechrecognition|access|General|voice access dictation
Keyboard|easeofaccess-keyboard|access|Keyboard|sticky keys filter keys toggle keys on-screen keyboard
Mouse|easeofaccess-mouse|access|Mouse|mouse keys
Eye control|easeofaccess-eyecontrol|||eye tracker
# Privacy & security
Windows Security|windowsdefender|privacy|General|antivirus defender firewall virus
Find my device|findmydevice|privacy|General|lost location
Device encryption|deviceencryption|privacy|General|bitlocker
For developers|developers|privacy|General|developer mode
General|privacy-general|privacy|General|advertising id tracking
Speech|privacy-speech|||online speech recognition
Inking & typing personalization|privacy-speechtyping|||dictionary
Diagnostics & feedback|privacy-feedback|||telemetry diagnostic data
Activity history|privacy-activityhistory|||timeline
Search permissions|search-permissions|||safesearch cloud content
Searching Windows|cortana-windowssearch|||indexing index
App permissions|privacy-location|privacy|App Permissions|location camera microphone contacts calendar
# Windows Update
Windows Update|windowsupdate|update|Windows Update|updates check install
Check for updates|windowsupdate-action|update|Windows Update|download install now
Update history|windowsupdate-history|update|History|installed updates
Advanced options|windowsupdate-options|update|Windows Update|active hours delivery
Optional updates|windowsupdate-optionalupdates|update|Windows Update|drivers
Windows Insider Program|windowsinsider|update|Windows Update|preview builds
Delivery Optimization|delivery-optimization|update|Windows Update|download from other pcs
";

        /// <summary>Everything Find can show: Retro95's own settings windows and every Windows Settings page.</summary>
        public static List<SettingsHit> All
        {
            get
            {
                var r = new List<SettingsHit>();
                foreach (var s in Settings95.Sheets)
                {
                    var key = s[0];
                    r.Add(new SettingsHit { Name = s[1], Keywords = s[1] + " " + s[2], Where = "Control Panel", Run = delegate { Settings95.Open(key, ""); } });
                }
                foreach (var p in Pages)
                {
                    var page = p;
                    r.Add(new SettingsHit
                    {
                        Name = p.Name,
                        Keywords = p.Name + " " + p.Category + " " + p.Keywords,
                        Where = "Settings\\" + p.Category,
                        Run = delegate { if (page.Sheet.Length > 0) Settings95.Open(page.Sheet, page.Tab); else Settings95.OpenWindows(page.Uri); },
                    });
                }
                return r;
            }
        }
    }

    internal static class Settings95
    {
        /// <summary>Retro95's settings windows: key, Control Panel name, what it's for.</summary>
        public static readonly string[][] Sheets =
        {
            new[] { "access", "Accessibility Options", "Changes accessibility options for your system." },
            new[] { "apps", "Add/Remove Programs", "Installs and removes programs and chooses what starts with Windows." },
            new[] { "devices", "Bluetooth & Devices", "Bluetooth, printers, AutoPlay and the devices connected to your computer." },
            new[] { "gaming", "Game Controllers", "Game Mode, Game Bar, captures and game controllers." },
            new[] { "keyboard", "Keyboard", "Changes keyboard settings." },
            new[] { "mouse", "Mouse", "Changes mouse settings." },
            new[] { "network", "Network", "Wi-Fi, network adapters and internet settings." },
            new[] { "users", "Users", "Your account, sign-in, other users and backup." },
            new[] { "personalize", "Personalization", "Dark mode, colors, background, Start and taskbar." },
            new[] { "power", "Power", "Changes power-saving settings and shows the battery." },
            new[] { "privacy", "Privacy & Security", "Chooses what apps may use, and Windows Security." },
            new[] { "regional", "Regional Settings", "Changes language, number, currency, time and date formats, and the time zone." },
            new[] { "sounds", "Sounds", "Changes the sounds, the speakers and the microphone." },
            new[] { "update", "Windows Update", "Checks for updates and shows the update history." },
        };

        /// <summary>Opens a 1995 settings window (in a process of its own, like every Retro95 program).</summary>
        public static void Open(string sheet, string tab)
        {
            switch (sheet)
            {
                case "system": Shell.RunApp("system", tab); return;
                case "display": Shell.RunApp("display", ""); return;
                case "datetime": Shell.RunApp("datetime", ""); return;
            }
            Shell.RunApp("settings", string.IsNullOrEmpty(tab) ? sheet : sheet + "/" + tab);
        }

        /// <summary>The 1995 window (sheet, tab) for a Windows setting: "ms-settings:printers", "main.cpl", "mmsys.cpl"... or null.</summary>
        public static string[] ClassicFor(string target)
        {
            if (string.IsNullOrEmpty(target)) return null;
            string t = target.Trim().ToLowerInvariant();
            if (t.StartsWith("ms-settings:"))
            {
                string uri = t.Substring(12);
                int q = uri.IndexOfAny(new[] { '?', '#' });
                if (q >= 0) uri = uri.Substring(0, q);
                if (uri.Length == 0) return new[] { "control", "" };
                foreach (var p in SettingsIndex.Pages) if (p.Uri == uri && p.Sheet.Length > 0) return new[] { p.Sheet, p.Tab };
                return null;
            }
            string cpl = System.IO.Path.GetFileName(t.Split(new[] { ',', ' ', '@' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "");
            switch (cpl)
            {
                case "main.cpl": return new[] { t.Contains("@1") ? "keyboard" : "mouse", "" };
                case "mmsys.cpl": return new[] { "sounds", "" };
                case "powercfg.cpl": return new[] { "power", "" };
                case "ncpa.cpl": return new[] { "network", "" };
                case "appwiz.cpl": return new[] { "apps", "" };
                case "intl.cpl": return new[] { "regional", "" };
                case "access.cpl": return new[] { "access", "" };
                case "joy.cpl": return new[] { "gaming", "" };
                case "desk.cpl": return new[] { "display", "" };
                case "timedate.cpl": return new[] { "datetime", "" };
                case "sysdm.cpl": return new[] { "system", "" };
                case "firewall.cpl": case "wscui.cpl": return new[] { "privacy", "General" };
            }
            return null;
        }

        /// <summary>Opens the 1995 window for a Windows setting if there is one (and the 1995 programs are switched on).</summary>
        public static bool OpenClassic(string target)
        {
            if (!SystemApps.On) return false;
            var c = ClassicFor(target);
            if (c == null) return false;
            if (c[0] == "control") Shell.OpenControlPanel(); else Open(c[0], c[1]);
            return true;
        }

        /// <summary>Opens a Windows 11 Settings page ("printers"), or runs a command ("osk.exe", "control.exe mmsys.cpl").</summary>
        public static void OpenWindows(string target)
        {
            if (string.IsNullOrEmpty(target)) { Shell.Launch("ms-settings:", ""); return; }
            if (target.StartsWith("ms-") || target.Contains(":")) { Shell.Launch(target, ""); return; }
            if (target.EndsWith(".exe") || target.EndsWith(".msc") || target.EndsWith(".cpl")) { Shell.Launch(target, ""); return; }
            int sp = target.IndexOf(' ');
            if (sp > 0 && (target.Substring(0, sp).EndsWith(".exe"))) { Shell.Launch(target.Substring(0, sp), target.Substring(sp + 1)); return; }
            Shell.Launch("ms-settings:" + target, "");
        }

        /// <summary>Builds a settings window from "sheet" or "sheet/tab".</summary>
        public static Form Make(string arg)
        {
            string sheet = arg ?? "", tab = "";
            int slash = sheet.IndexOf('/');
            if (slash >= 0) { tab = sheet.Substring(slash + 1); sheet = sheet.Substring(0, slash); }
            Sheet s;
            switch (sheet.ToLowerInvariant())
            {
                case "access": s = SettingsSheets.Accessibility(); break;
                case "apps": s = SettingsSheets.Apps(); break;
                case "devices": s = SettingsSheets.Devices(); break;
                case "gaming": s = SettingsSheets.Gaming(); break;
                case "keyboard": s = SettingsSheets.Keyboard(); break;
                case "mouse": s = SettingsSheets.Mouse(); break;
                case "network": s = SettingsSheets.Network(); break;
                case "users": s = SettingsSheets.Users(); break;
                case "personalize": s = SettingsSheets.Personalize(); break;
                case "power": s = SettingsSheets.Power(); break;
                case "privacy": s = SettingsSheets.Privacy(); break;
                case "regional": s = SettingsSheets.Regional(); break;
                case "sounds": s = SettingsSheets.Sounds(); break;
                case "update": s = SettingsSheets.Update(); break;
                default: return null;
            }
            s.Select(tab);
            s.CenterOn(null);
            return s;
        }
    }
}
