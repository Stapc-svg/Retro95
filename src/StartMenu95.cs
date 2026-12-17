// Retro95 - the Start menu: the grey banner down the side, Programs built from your real Start Menu folders,
// Documents, Settings, Find, Help, Run and Shut Down.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Retro95
{
    internal class StartMenu : ContextMenuStrip
    {
        public static string UserStartMenu { get { return Environment.GetFolderPath(Environment.SpecialFolder.StartMenu); } }
        public static string CommonStartMenu { get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu); } }
        static readonly Dictionary<string, Image> iconCache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        readonly Shell shell;
        public int BannerWidth { get { return Look.P(21); } }

        public StartMenu(Shell s)
        {
            shell = s;
            Renderer = new BannerRenderer(this);
            Font = Look.UI;
            ShowImageMargin = true;
            ImageScalingSize = new Size(Look.P(32), Look.P(32));
            Padding = new Padding(BannerWidth + Look.P(1), Look.P(2), Look.P(1), Look.P(2));

            var programs = Big("&Programs", "programs", null);
            Lazy(programs, FillPrograms);
            var docs = Big("&Documents", "documents", null);
            Lazy(docs, FillDocuments);
            var settings = Big("&Settings", "settings", null);
            settings.DropDownItems.AddRange(new ToolStripItem[] {
                Small("&Control Panel", Icons.Get("control", false), delegate { Shell.OpenControlPanel(); }),
                Small("&Printers", Icons.Get("printers", false), delegate { Shell.Launch("ms-settings:printers", ""); }),
                Small("&Taskbar...", Icons.Get("taskbar", false), delegate { shell.ShowTaskbarProperties(); }),
                Small("&Display...", Icons.Get("display", false), delegate { Shell.RunApp("display", ""); }),
                DevModeItem(),
                new ToolStripSeparator(),
                Small("Windows &Settings", Icons.Get("system", false), delegate { Shell.Launch("ms-settings:", ""); }),
            });
            Style(settings);
            var find = Big("&Find", "find", null);
            find.DropDownItems.AddRange(new ToolStripItem[] {
                Small("&Files or Folders...", Icons.Get("find", false), delegate { Shell.RunApp("find", ""); }),
                Small("&On the Internet...", Icons.Get("network", false), delegate { Shell.Launch("https://www.bing.com/", ""); }),
            });
            Style(find);
            var help = Big("&Help", "help", delegate { Dialogs.About(null); });
            var run = Big("&Run...", "run", delegate { Shell.RunApp("run", ""); });
            var shut = Big("Sh&ut Down...", "shutdown", delegate { shell.ShutDown(); });

            Items.AddRange(new ToolStripItem[] { programs, docs, settings, find, help, run, new ToolStripSeparator(), shut });
        }

        /// <summary>Settings > Developer Mode: a quick switch between Retro95's Explorer and the regular one.</summary>
        ToolStripMenuItem DevModeItem()
        {
            var it = new ToolStripMenuItem("De&veloper Mode") { Checked = Shell.DeveloperMode, Enabled = Native.IsWindows, ToolTipText = "Open folders in the regular Windows Explorer" };
            it.Click += delegate { Prefs.Set("DeveloperMode", !Prefs.Get("DeveloperMode", false)); };
            return it;
        }

        ToolStripMenuItem Big(string text, string icon, EventHandler click)
        {
            var it = new ToolStripMenuItem(text, Icons.Get(icon, true), click) { ImageScaling = ToolStripItemImageScaling.None, Padding = new Padding(0, Look.P(3), 0, Look.P(3)) };
            Style(it);
            return it;
        }
        static ToolStripMenuItem Small(string text, Image img, EventHandler click)
        {
            return new ToolStripMenuItem(text, img, click) { ImageScaling = ToolStripItemImageScaling.SizeToFit };
        }
        static void Style(ToolStripMenuItem it)
        {
            it.DropDown.Renderer = Look.Renderer;
            it.DropDown.Font = Look.UI;
            var dd = it.DropDown as ToolStripDropDownMenu;
            if (dd != null) { dd.ShowImageMargin = true; dd.ImageScalingSize = new Size(Look.P(16), Look.P(16)); }
        }
        /// <summary>Fills a submenu the first time it opens (the Start Menu folders can be big).</summary>
        static void Lazy(ToolStripMenuItem it, Action<ToolStripMenuItem> fill)
        {
            Style(it);
            it.DropDownItems.Add(new ToolStripMenuItem("(Empty)") { Enabled = false });
            bool done = false;
            it.DropDownOpening += delegate
            {
                if (done) return;
                done = true;
                it.DropDownItems.Clear();
                try { fill(it); } catch (Exception ex) { Program.Log(ex); }
                if (it.DropDownItems.Count == 0) it.DropDownItems.Add(new ToolStripMenuItem("(Empty)") { Enabled = false });
            };
        }

        public static Image FileIcon(string path)
        {
            Image img;
            if (iconCache.TryGetValue(path, out img)) return img;
            // at 2x and up the menu shows icons 32 pixels big: take the shell's 32-pixel icon, not a blown-up 16-pixel one
            var ic = Native.ShellIcon(path, Look.S >= 2, false);
            img = ic != null ? ic.ToBitmap() : Icons.Get("app", false);
            iconCache[path] = img;
            return img;
        }

        // ---- Programs ----
        void FillPrograms(ToolStripMenuItem root)
        {
            var folders = new List<string>();
            foreach (var sm in new[] { UserStartMenu, CommonStartMenu })
            {
                if (string.IsNullOrEmpty(sm)) continue;
                var p = Path.Combine(sm, "Programs");
                if (Directory.Exists(p)) folders.Add(p);
            }
            var acc = Folder("Accessories", "programs");
            acc.DropDownItems.AddRange(new ToolStripItem[] {
                Small("Calculator", Icons.Get("calc", false), delegate { Shell.RunApp("calc", ""); }),
                Small("Notepad", Icons.Get("notepad", false), delegate { Shell.RunApp("notepad", ""); }),
                Small("Paint", Icons.Get("paint", false), delegate { Shell.RunApp("paint", ""); }),
                Small("Write", Icons.Get("write", false), delegate { Shell.RunApp("write", ""); }),
            });
            var games = Folder("Games", "programs");
            games.DropDownItems.Add(Small("Mines", Icons.Get("mines", false), delegate { Shell.RunApp("mines", ""); }));
            var sys = Folder("System Tools", "programs");
            sys.DropDownItems.AddRange(new ToolStripItem[] {
                Small("Disk Cleanup", Icons.Get("drive", false), delegate { Shell.Launch("cleanmgr.exe", ""); }),
                Small("Character Map", Icons.Get("fonts", false), delegate { Shell.Launch("charmap.exe", ""); }),
                Small("System Information", Icons.Get("system", false), delegate { Shell.Launch("msinfo32.exe", ""); }),
                Small("Task Manager", Icons.Get("app", false), delegate { Shell.Launch("taskmgr.exe", ""); }),
            });
            acc.DropDownItems.Insert(0, games);
            acc.DropDownItems.Insert(1, sys);
            acc.DropDownItems.Insert(2, new ToolStripSeparator());

            AddFolderContents(root, folders, acc);
            var apps = Folder("Windows Apps", "programs");
            Lazy(apps, FillStoreApps);
            root.DropDownItems.Insert(0, apps);
            root.DropDownItems.Add(new ToolStripSeparator());
            root.DropDownItems.Add(Small("MS-DOS Prompt", Icons.Get("dos", false), delegate { Shell.Launch("cmd.exe", ""); }));
            root.DropDownItems.Add(Small("Windows Explorer", Icons.Get("explorer", false), delegate { Shell.OpenExplorer(Shell.MyComputer, true); }));
        }

        static ToolStripMenuItem Folder(string name, string icon)
        {
            var it = new ToolStripMenuItem(name, Icons.Get(icon, false)) { ImageScaling = ToolStripItemImageScaling.SizeToFit };
            Style(it);
            return it;
        }

        /// <summary>Adds the folders and shortcuts of several merged folders (the user's and everyone's Start Menu).</summary>
        static void AddFolderContents(ToolStripMenuItem into, List<string> dirs, ToolStripMenuItem extraAccessories)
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
                        string n = Path.GetFileName(sd);
                        List<string> l; if (!subs.TryGetValue(n, out l)) subs[n] = l = new List<string>();
                        l.Add(sd);
                    }
                    foreach (var f in Directory.GetFiles(d))
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext == ".ini" || (new FileInfo(f).Attributes & FileAttributes.Hidden) != 0) continue;
                        string n = Path.GetFileNameWithoutExtension(f);
                        if (!files.ContainsKey(n)) files[n] = f;
                    }
                }
                catch { }
            }
            if (extraAccessories != null && !subs.ContainsKey("Accessories")) subs["Accessories"] = new List<string>();
            foreach (var kv in subs)
            {
                var paths = kv.Value;
                bool isAcc = extraAccessories != null && kv.Key.Equals("Accessories", StringComparison.OrdinalIgnoreCase);
                // a folder that only holds one program (AnyDesk, Android Studio...) shows that program, with its own icon
                string only = isAcc ? null : OnlyShortcut(paths);
                if (only != null)
                {
                    string target = only;
                    string label = kv.Key;
                    into.DropDownItems.Add(Small(label, FileIcon(target), delegate { Shell.Launch(target, ""); }));
                    continue;
                }
                var it = Folder(kv.Key, "programs");
                it.DropDownItems.Add(new ToolStripMenuItem("(Empty)") { Enabled = false });
                bool done = false;
                it.DropDownOpening += delegate
                {
                    if (done) return; done = true;
                    it.DropDownItems.Clear();
                    if (isAcc) { foreach (var x in extraAccessories.DropDownItems.Cast<ToolStripItem>().ToList()) it.DropDownItems.Add(x); }
                    AddFolderContents(it, paths, null);
                    if (it.DropDownItems.Count == 0) it.DropDownItems.Add(new ToolStripMenuItem("(Empty)") { Enabled = false });
                };
                into.DropDownItems.Add(it);
            }
            foreach (var kv in files)
            {
                string path = kv.Value;
                into.DropDownItems.Add(Small(kv.Key, FileIcon(path), delegate { Shell.Launch(path, ""); }));
            }
        }

        /// <summary>The one shortcut in these folders, if that's all they hold (no subfolders, no other files).</summary>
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
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext == ".ini" || (new FileInfo(f).Attributes & FileAttributes.Hidden) != 0) continue;
                        if (found != null && !Path.GetFileName(found).Equals(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase)) return null;
                        if (found == null) found = f;
                    }
                }
            }
            catch { return null; }
            return found;
        }

        /// <summary>Store apps (Settings, Photos, the new Calculator...) have no shortcut files; Windows lists them in shell:AppsFolder.</summary>
        static void FillStoreApps(ToolStripMenuItem into)
        {
            var list = new List<KeyValuePair<string, string>>();
            try
            {
                var t = Type.GetTypeFromProgID("Shell.Application");
                object sh = Activator.CreateInstance(t);
                object folder = Com.Call(sh, "NameSpace", "shell:AppsFolder");
                object items = Com.Call(folder, "Items");
                int n = (int)Com.Get(items, "Count");
                for (int i = 0; i < n; i++)
                {
                    object it = Com.Call(items, "Item", i);
                    string name = (string)Com.Get(it, "Name"), path = (string)Com.Get(it, "Path");
                    if (path != null && path.Contains("!")) list.Add(new KeyValuePair<string, string>(name, path));
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            list.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            foreach (var kv in list)
            {
                string id = kv.Value;
                into.DropDownItems.Add(Small(kv.Key, AppIcon(id), delegate { Shell.Launch("explorer.exe", "shell:AppsFolder\\" + id); }));
            }
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SHParseDisplayName(string name, IntPtr bindCtx, out IntPtr pidl, uint sfgaoIn, out uint sfgaoOut);
        [System.Runtime.InteropServices.DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SHGetFileInfoPidl(IntPtr pidl, uint attr, ref Native.SHFILEINFO info, int size, uint flags);
        [System.Runtime.InteropServices.DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr p);

        /// <summary>A Store app's own icon (Photos, Settings...), found through its entry in shell:AppsFolder.</summary>
        static Image AppIcon(string id)
        {
            Image img;
            string key = "app:" + id;
            if (iconCache.TryGetValue(key, out img)) return img;
            img = null;
            if (Native.IsWindows)
                try
                {
                    IntPtr pidl; uint sf;
                    if (SHParseDisplayName("shell:AppsFolder\\" + id, IntPtr.Zero, out pidl, 0, out sf) == 0 && pidl != IntPtr.Zero)
                    {
                        try
                        {
                            var info = new Native.SHFILEINFO();
                            // SHGFI_PIDL | SHGFI_ICON | large or small
                            uint flags = 0x8 | 0x100 | (Look.S >= 2 ? 0u : 1u);
                            SHGetFileInfoPidl(pidl, 0, ref info, System.Runtime.InteropServices.Marshal.SizeOf(info), flags);
                            if (info.hIcon != IntPtr.Zero)
                            {
                                using (var ic = Icon.FromHandle(info.hIcon)) img = ic.ToBitmap();
                                Native.DestroyIcon(info.hIcon);
                            }
                        }
                        finally { CoTaskMemFree(pidl); }
                    }
                }
                catch { }
            if (img == null) img = Icons.Get("app", false);
            iconCache[key] = img;
            return img;
        }

        // ---- Documents ----
        static void FillDocuments(ToolStripMenuItem into)
        {
            into.DropDownItems.Add(Small("My Documents", Icons.Get("documents", false), delegate { Shell.OpenExplorer(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), false); }));
            into.DropDownItems.Add(new ToolStripSeparator());
            string recent = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
            try
            {
                var files = new DirectoryInfo(recent).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(15).ToList();
                foreach (var f in files)
                {
                    string path = f.FullName;
                    into.DropDownItems.Add(Small(Path.GetFileNameWithoutExtension(f.Name), FileIcon(path), delegate { Shell.Launch(path, ""); }));
                }
            }
            catch { }
        }

        /// <summary>Draws the grey banner with the sideways name, like the 1995 Start menu.</summary>
        class BannerRenderer : Renderer95
        {
            readonly StartMenu menu;
            public BannerRenderer(StartMenu m) { menu = m; }
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                base.OnRenderToolStripBackground(e);
                if (e.ToolStrip != menu) return;
                var g = e.Graphics;
                int s = Look.S;
                var r = new Rectangle(Look.P(3), Look.P(3), menu.BannerWidth - Look.P(2), menu.Height - Look.P(6));
                using (var b = new SolidBrush(Look.Shadow)) g.FillRectangle(b, r);
                var pic = Classic.Banner;
                if (pic != null)
                {
                    // the user's own banner picture, sitting at the bottom like 1995
                    int w = r.Width, h = pic.Height * w / Math.Max(1, pic.Width);
                    var im = g.InterpolationMode; var pm = g.PixelOffsetMode;
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(pic, new Rectangle(r.X, r.Bottom - h, w, h));
                    g.InterpolationMode = im; g.PixelOffsetMode = pm;
                    return;
                }
                var state = g.Save();
                g.TranslateTransform(r.X, r.Bottom);
                g.RotateTransform(-90);
                using (var big = Look.MakeFont("Arial", 18, FontStyle.Bold))
                using (var thin = Look.MakeFont("Arial", 18, FontStyle.Regular))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    var fmt = StringFormat.GenericTypographic;
                    var w1 = g.MeasureString("Retro", big, 1000, fmt);
                    float y = (r.Width - w1.Height) / 2f;
                    using (var c = new SolidBrush(Look.Face)) g.DrawString("Retro", big, c, Look.P(6), y, fmt);
                    using (var c = new SolidBrush(Color.White)) g.DrawString("95", thin, c, Look.P(6) + w1.Width + Look.P(2), y, fmt);
                }
                g.Restore(state);
            }
        }
    }

    /// <summary>Late-bound calls to Windows' scriptable shell objects (no interop assembly needed).</summary>
    internal static class Com
    {
        public static object Call(object o, string name, params object[] args)
        {
            return o.GetType().InvokeMember(name, System.Reflection.BindingFlags.InvokeMethod, null, o, args);
        }
        public static object Get(object o, string name)
        {
            return o.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty, null, o, null);
        }
        public static object Shell()
        {
            return Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        }
    }
}
