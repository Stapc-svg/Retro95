// Retro95 - what the Programs menu shows, read ahead of time.
// Reading every Start Menu folder and asking Windows for each shortcut's icon took seconds, every time Programs
// opened. Now it's read once in the background when Retro95 starts, and again whenever a Start Menu folder changes.
// Also: the programs pinned to the top of the Start menu.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Retro95
{
    internal class PEntry
    {
        public string Name, Path, AppId;
        public List<PEntry> Kids;          // a folder's contents; null for a program
        public Image Icon;                 // small (16x16 in 1995 pixels), ready to draw
        public bool IsFolder { get { return Kids != null; } }
        public string Key { get { return AppId != null ? "app:" + AppId : "file:" + Path; } }
    }

    internal static class ProgramsCache
    {
        static List<PEntry> programs, apps;
        static bool busy, dirty;
        static readonly object gate = new object();
        static readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        static System.Threading.Timer later;

        public static List<string> Roots()
        {
            var list = new List<string>();
            foreach (var sm in new[] { StartMenu.UserStartMenu, StartMenu.CommonStartMenu })
            {
                if (string.IsNullOrEmpty(sm)) continue;
                var p = System.IO.Path.Combine(sm, "Programs");
                if (Directory.Exists(p)) list.Add(p);
            }
            return list;
        }

        /// <summary>Starts reading the menus in the background and watching the Start Menu folders for changes.</summary>
        public static void Start()
        {
            Refresh();
            try
            {
                later = new System.Threading.Timer(delegate { Refresh(); }, null, Timeout.Infinite, Timeout.Infinite);
                foreach (var root in Roots())
                {
                    var w = new FileSystemWatcher(root) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName };
                    FileSystemEventHandler ch = delegate { later.Change(2000, Timeout.Infinite); };
                    w.Created += ch; w.Deleted += ch;
                    w.Renamed += delegate { later.Change(2000, Timeout.Infinite); };
                    w.EnableRaisingEvents = true;
                    watchers.Add(w);
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        public static void Refresh()
        {
            lock (gate)
            {
                if (busy) { dirty = true; return; }
                busy = true; dirty = false;
            }
            var t = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            t.SetApartmentState(ApartmentState.STA);   // the shell's icon and app lookups need it
            t.Start();
        }

        static void Work()
        {
            try
            {
                var p = Scan(Roots());
                lock (gate) programs = p;
                var a = ScanApps();
                lock (gate) apps = a;
            }
            catch (Exception ex) { Program.Log(ex); }
            finally
            {
                bool again;
                lock (gate) { busy = false; again = dirty; }
                if (again) Refresh();
            }
        }

        /// <summary>The Programs folders' contents (read now if the background reading hasn't finished yet).</summary>
        public static List<PEntry> Programs
        {
            get
            {
                lock (gate) if (programs != null) return programs;
                var p = Scan(Roots());
                lock (gate) if (programs == null) programs = p;
                return p;
            }
        }

        public static List<PEntry> Apps
        {
            get
            {
                lock (gate) if (apps != null) return apps;
                var a = ScanApps();
                lock (gate) if (apps == null) apps = a;
                return a;
            }
        }

        /// <summary>Folders first, then programs, both in alphabetical order; several folders merged (the user's and everyone's).</summary>
        static List<PEntry> Scan(List<string> dirs)
        {
            var subs = new SortedDictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var files = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in dirs)
            {
                try
                {
                    foreach (var sd in Directory.GetDirectories(d))
                    {
                        if ((new DirectoryInfo(sd).Attributes & FileAttributes.Hidden) != 0) continue;
                        string n = System.IO.Path.GetFileName(sd);
                        List<string> l; if (!subs.TryGetValue(n, out l)) subs[n] = l = new List<string>();
                        l.Add(sd);
                    }
                    foreach (var f in Directory.GetFiles(d))
                    {
                        string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                        if (ext == ".ini" || (new FileInfo(f).Attributes & FileAttributes.Hidden) != 0) continue;
                        string n = System.IO.Path.GetFileNameWithoutExtension(f);
                        if (!files.ContainsKey(n)) files[n] = f;
                    }
                }
                catch { }
            }
            var list = new List<PEntry>();
            var single = new List<PEntry>();
            foreach (var kv in subs)
            {
                // a folder that only holds one program (AnyDesk, Android Studio...) shows that program, with its own icon
                string only = kv.Key.Equals("Accessories", StringComparison.OrdinalIgnoreCase) ? null : OnlyShortcut(kv.Value);
                if (only != null) single.Add(new PEntry { Name = kv.Key, Path = only, Icon = SmallIcon(only) });
                else list.Add(new PEntry { Name = kv.Key, Kids = Scan(kv.Value) });
            }
            var progs = new List<PEntry>(single);
            foreach (var kv in files) progs.Add(new PEntry { Name = kv.Key, Path = kv.Value, Icon = SmallIcon(kv.Value) });
            progs.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            list.AddRange(progs);
            return list;
        }

        static string OnlyShortcut(List<string> dirs)
        {
            string found = null;
            try
            {
                foreach (var d in dirs)
                {
                    if (Directory.GetDirectories(d).Length > 0) return null;
                    foreach (var f in Directory.GetFiles(d))
                    {
                        string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                        if (ext == ".ini" || (new FileInfo(f).Attributes & FileAttributes.Hidden) != 0) continue;
                        if (found != null && !System.IO.Path.GetFileName(found).Equals(System.IO.Path.GetFileName(f), StringComparison.OrdinalIgnoreCase)) return null;
                        if (found == null) found = f;
                    }
                }
            }
            catch { return null; }
            return found;
        }

        /// <summary>Store apps (Settings, Photos, the new Calculator...) have no shortcut files; Windows lists them in shell:AppsFolder.</summary>
        static List<PEntry> ScanApps()
        {
            var list = new List<PEntry>();
            if (!Native.IsWindows) return list;
            try
            {
                object sh = Com.Shell();
                object folder = Com.Call(sh, "NameSpace", "shell:AppsFolder");
                object items = Com.Call(folder, "Items");
                int n = (int)Com.Get(items, "Count");
                for (int i = 0; i < n; i++)
                {
                    object it = Com.Call(items, "Item", i);
                    string name = (string)Com.Get(it, "Name"), path = (string)Com.Get(it, "Path");
                    if (path != null && path.Contains("!")) list.Add(new PEntry { Name = name, AppId = path });
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            foreach (var e in list) e.Icon = Icons.Era(AppIconRaw(e.AppId, true), 16);
            return list;
        }

        // ---- icons ----
        public static Image SmallIcon(string path)
        {
            return Icons.Era(Native.ShellIcon(path, true, false), 16);
        }
        public static Image LargeIcon(string key)
        {
            if (key.StartsWith("app:")) return Icons.Era(AppIconRaw(key.Substring(4), true), 32);
            return Icons.Era(Native.ShellIcon(key.Substring(5), true, false), 32);
        }

        /// <summary>A copy of the picture at exactly sz x sz (sharp when blowing up pixel art, smooth when shrinking).</summary>
        public static Image Resize(Image img, int sz)
        {
            if (img == null) return null;
            var b = new Bitmap(sz, sz);
            using (var g = Graphics.FromImage(b))
            {
                g.InterpolationMode = img.Width <= sz ? System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor : System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(img, new Rectangle(0, 0, sz, sz));
            }
            return b;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHParseDisplayName(string name, IntPtr bindCtx, out IntPtr pidl, uint sfgaoIn, out uint sfgaoOut);
        [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW", CharSet = CharSet.Unicode)]
        static extern IntPtr SHGetFileInfoPidl(IntPtr pidl, uint attr, ref Native.SHFILEINFO info, int size, uint flags);
        [DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr p);

        /// <summary>A Store app's own icon (Photos, Settings...), found through its entry in shell:AppsFolder.</summary>
        public static Bitmap AppIconRaw(string id, bool large)
        {
            if (!Native.IsWindows) return null;
            try
            {
                IntPtr pidl; uint sf;
                if (SHParseDisplayName("shell:AppsFolder\\" + id, IntPtr.Zero, out pidl, 0, out sf) != 0 || pidl == IntPtr.Zero) return null;
                try
                {
                    var info = new Native.SHFILEINFO();
                    uint flags = 0x8 | 0x100 | (large ? 0u : 1u);   // SHGFI_PIDL | SHGFI_ICON | large/small
                    SHGetFileInfoPidl(pidl, 0, ref info, Marshal.SizeOf(info), flags);
                    if (info.hIcon == IntPtr.Zero) return null;
                    Bitmap b;
                    using (var ic = Icon.FromHandle(info.hIcon)) b = ic.ToBitmap();
                    Native.DestroyIcon(info.hIcon);
                    return b;
                }
                finally { CoTaskMemFree(pidl); }
            }
            catch { return null; }
        }
    }

    /// <summary>Programs pinned to the top of the Start menu (right-click a program > Pin to Start menu).</summary>
    internal static class Pins
    {
        // stored as "name?key|name?key" ('?' and '|' can't be in file names)
        public static List<KeyValuePair<string, string>> All()
        {
            var list = new List<KeyValuePair<string, string>>();
            try { Prefs.Load(); } catch { }   // pinned from an Explorer window, which is another Retro95 process
            foreach (var part in Prefs.Get("Pinned", "").Split('|'))
            {
                int q = part.IndexOf('?');
                if (q > 0) list.Add(new KeyValuePair<string, string>(part.Substring(0, q), part.Substring(q + 1)));
            }
            return list;
        }
        static void Save(List<KeyValuePair<string, string>> list)
        {
            var parts = new List<string>();
            foreach (var kv in list) parts.Add(kv.Key.Replace("|", " ").Replace("?", " ") + "?" + kv.Value);
            Prefs.Set("Pinned", string.Join("|", parts.ToArray()));
        }
        public static bool Has(string key) { foreach (var kv in All()) if (kv.Value.Equals(key, StringComparison.OrdinalIgnoreCase)) return true; return false; }
        public static void Add(string name, string key)
        {
            if (Has(key)) return;
            var l = All(); l.Add(new KeyValuePair<string, string>(name, key)); Save(l);
        }
        public static void Remove(string key)
        {
            var l = All(); l.RemoveAll(kv => kv.Value.Equals(key, StringComparison.OrdinalIgnoreCase)); Save(l);
        }
        /// <summary>Retro95's own programs: name, key, icon. They live in Start > Programs > Retro95 (and can be pinned).</summary>
        public static readonly string[][] ShellApps =
        {
            new[] { "Internet Explorer", "retro:iexplore", "globe" },
            new[] { "Windows Explorer", "retro:explorer", "explorer" },
            new[] { "Notepad", "retro:notepad", "notepad" },
            new[] { "WordPad", "retro:wordpad", "write" },
            new[] { "Paint", "retro:paint", "paint" },
            new[] { "Calculator", "retro:calc", "calc" },
            new[] { "Mines", "retro:mines", "mines" },
            new[] { "Screenshot", "retro:snapshot", "image" },
            new[] { "Media Player", "retro:mplayer", "mplayer" },
            new[] { "Sound Recorder", "retro:sndrec", "sndrec" },
            new[] { "Volume Control", "retro:volume", "sound" },
            new[] { "Desktop Themes", "retro:themes", "themes" },
            new[] { "Control Panel", "retro:control", "control" },
            new[] { "System Properties", "retro:system", "system" },
            new[] { "Close Program", "retro:closeprogram", "app" },
            new[] { "Retro95 Tour", "retro:tour", "help" },
        };

        /// <summary>The 1995 icon of a Retro95 program key ("retro:notepad"), or null.</summary>
        public static string ShellIcon(string key)
        {
            if (key.Equals("retro:write", StringComparison.OrdinalIgnoreCase)) return "write";   // pinned before WordPad got its 1995 name
            foreach (var a in ShellApps) if (a[1].Equals(key, StringComparison.OrdinalIgnoreCase)) return a[2];
            return null;
        }

        /// <summary>Pins every Retro95 program that isn't pinned yet (after the ones already there).</summary>
        public static void PinShellApps()
        {
            var l = All();
            foreach (var a in ShellApps)
                if (!l.Exists(kv => kv.Value.Equals(a[1], StringComparison.OrdinalIgnoreCase))) l.Add(new KeyValuePair<string, string>(a[0], a[1]));
            Save(l);
        }
        public static void UnpinShellApps()
        {
            var l = All(); l.RemoveAll(kv => kv.Value.StartsWith("retro:")); Save(l);
        }

        public static void Run(string key)
        {
            if (key.StartsWith("retro:"))
            {
                string app = key.Substring(6);
                if (app == "explorer") Shell.OpenExplorer(Shell.MyComputer, true);
                else if (app == "control") Shell.OpenControlPanel();
                else if (app == "tour") Tour.Open();
                else Shell.RunApp(app, "");
                return;
            }
            // Windows' own Notepad, Paint, Calculator, Snipping Tool... open as their Retro95 versions
            if (key.StartsWith("app:") && SystemApps.Redirect(key.Substring(4))) return;
            if (key.StartsWith("file:") && SystemApps.Redirect(key.Substring(5))) return;
            if (key.StartsWith("app:")) Shell.Launch("explorer.exe", "shell:AppsFolder\\" + key.Substring(4));
            else if (key.StartsWith("file:")) Shell.Launch(key.Substring(5), "");
        }
    }
}
