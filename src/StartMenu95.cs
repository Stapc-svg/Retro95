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
            var favorites = Big("F&avorites", "favorites", null);
            Lazy(favorites, it => FillFavorites(it, Browser.FavoritesFolder, 0));
            var docs = Big("&Documents", "documents", null);
            Lazy(docs, FillDocuments);
            var settings = Big("&Settings", "settings", null);
            settings.DropDownItems.AddRange(new ToolStripItem[] {
                Small("&Control Panel", Icons.Get("control", false), delegate { Shell.OpenControlPanel(); }),
                Small("&Printers", Icons.Get("printers", false), delegate { Shell.Launch("ms-settings:printers", ""); }),
                Small("&Taskbar...", Icons.Get("taskbar", false), delegate { shell.ShowTaskbarProperties(); }),
                Small("&Display...", Icons.Get("display", false), delegate { Shell.RunApp("display", ""); }),
                Small("Desktop T&hemes...", Icons.Get("themes", false), delegate { Shell.RunApp("themes", ""); }),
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
            var help = Big("&Help", "help", null);
            help.DropDownItems.AddRange(new ToolStripItem[] {
                Small("Retro95 &Tour", Icons.Get("help", false), delegate { Tour.Open(); }),
                Small("&Help Topics", Icons.Get("help", false), delegate { Dialogs.HelpTopics(null); }),
                Small("&Welcome Screen", Icons.Get("info", false), delegate { Dialogs.Welcome(); }),
                new ToolStripSeparator(),
                Small("&About Retro95", Icons.Get("logo", false), delegate { Dialogs.About(null); }),
            });
            Style(help);
            var run = Big("&Run...", "run", delegate { Shell.RunApp("run", ""); });
            var close = Big("&Close Shell", "logo", delegate { shell.CloseShell(); });
            close.ToolTipText = "Quit Retro95 and go back to the Windows 11 taskbar";
            var logoff = Big("&Log Off " + LogOffName + "...", "key", delegate { shell.LogOff(); });
            logoff.ToolTipText = "Sign out of Windows (close your programs first)";
            var shut = Big("Sh&ut Down...", "shutdown", delegate { shell.ShutDown(); });
            var lockIt = Big("Loc&k Computer...", "lock", delegate { BeginInvoke((MethodInvoker)LogonScreen.Show); });
            lockIt.ToolTipText = "Show the 1995 \"Welcome to Windows\" box until your Windows password is typed";
            var suspend = Big("Suspe&nd", "power", delegate { BeginInvoke((MethodInvoker)Power95.Suspend); });
            suspend.Visible = Prefs.Get("SuspendOnStart", false);
            Opening += delegate { suspend.Visible = Prefs.Get("SuspendOnStart", false); };

            Items.AddRange(new ToolStripItem[] { programs, favorites, docs, settings, find, help, run, new ToolStripSeparator(), close, suspend, lockIt, logoff, shut });
            try { AddPinned(); } catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>The name shown in "Log Off ...": the Windows user name, made short if it is long.</summary>
        static string LogOffName
        {
            get
            {
                string n = (Environment.UserName ?? "").Replace("&", "&&");
                return n.Length > 18 ? n.Substring(0, 16) + "..." : n;
            }
        }

        /// <summary>Start > Favorites: the same Favorites folder Internet Explorer uses. Folders open as submenus;
        /// web links open in Internet Explorer, other files and shortcuts open as usual.</summary>
        static void FillFavorites(ToolStripMenuItem root, string dir, int depth)
        {
            var items = root.DropDownItems;
            if (depth == 0)
            {
                items.Add(Small("&Organize Favorites...", Icons.Get("folderopen", false), delegate { try { Directory.CreateDirectory(Browser.FavoritesFolder); } catch { } Shell.OpenExplorer(Browser.FavoritesFolder, false); }));
                items.Add(Small("&Internet Explorer", Icons.Get("globe", false), delegate { Shell.RunApp("iexplore", ""); }));
            }
            var list = new List<ToolStripItem>();
            if (Directory.Exists(dir) && depth < 6)
            {
                var dirs = new List<string>(Directory.GetDirectories(dir));
                dirs.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (var d in dirs)
                {
                    try { if ((new DirectoryInfo(d).Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue; } catch { continue; }
                    var sub = new ToolStripMenuItem(Path.GetFileName(d).Replace("&", "&&"), Fit(Icons.Get("folder", false))) { ImageScaling = ToolStripItemImageScaling.None };
                    string path = d; int next = depth + 1;
                    Lazy(sub, it => FillFavorites(it, path, next));
                    list.Add(sub);
                }
                var files = new List<string>(Directory.GetFiles(dir));
                files.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (var f in files)
                {
                    var fi = new FileInfo(f);
                    if ((fi.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || fi.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    string file = f;
                    if (fi.Extension.Equals(".url", StringComparison.OrdinalIgnoreCase))
                    {
                        string url = Browser.ReadUrl(f);
                        if (string.IsNullOrEmpty(url)) continue;
                        var it = Small(Path.GetFileNameWithoutExtension(f).Replace("&", "&&"), Icons.Get("globe", false), delegate { Shell.RunApp("iexplore", url); });
                        it.ToolTipText = url;
                        list.Add(it);
                    }
                    else list.Add(Small(FileOps.DisplayName(f).Replace("&", "&&"), FileIcon(f), delegate { Shell.OpenFile(file); }));
                }
            }
            if (list.Count > 0)
            {
                if (depth == 0) items.Add(new ToolStripSeparator());
                items.AddRange(list.ToArray());
            }
        }

        /// <summary>Settings > Developer Mode: a quick switch between Retro95's Explorer and the regular one.</summary>
        ToolStripMenuItem DevModeItem()
        {
            var it = new ToolStripMenuItem("De&veloper Mode") { Checked = Shell.DeveloperMode, Enabled = Native.IsWindows, ToolTipText = "Open folders in the regular Windows Explorer" };
            it.Click += delegate { Prefs.Set("DeveloperMode", !Prefs.Get("DeveloperMode", false)); };
            return it;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollMenu.WheelAt(Cursor.Position, e.Delta);
        }

        ToolStripMenuItem Big(string text, string icon, EventHandler click)
        {
            var it = new ToolStripMenuItem(text, Icons.Get(icon, true), click) { ImageScaling = ToolStripItemImageScaling.None, Padding = new Padding(0, Look.P(3), 0, Look.P(3)) };
            Style(it);
            return it;
        }
        static ToolStripMenuItem Small(string text, Image img, EventHandler click)
        {
            return new ToolStripMenuItem(text, Fit(img), click) { ImageScaling = ToolStripItemImageScaling.None };
        }

        static readonly Dictionary<Image, Image> fitted = new Dictionary<Image, Image>();
        /// <summary>The picture at exactly the 1995 small-icon size. Windows Forms scales menu pictures up again on
        /// high-DPI screens (that made the Programs menu twice too tall), so the menus get them ready-sized.</summary>
        static Image Fit(Image img)
        {
            if (img == null) return null;
            int sz = Look.P(16);
            if (img.Width == sz && img.Height == sz) return img;
            Image r;
            if (fitted.TryGetValue(img, out r)) return r;
            var b = new Bitmap(sz, sz);
            using (var g = Graphics.FromImage(b))
            {
                bool pixel = img.Width <= sz;   // blow up 1995 pixel art sharply, shrink real icons smoothly
                g.InterpolationMode = pixel ? System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor : System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(img, new Rectangle(0, 0, sz, sz));
            }
            fitted[img] = b;
            return b;
        }

        static void Style(ToolStripMenuItem it)
        {
            // long menus (Programs) get a 1995 scroll bar
            if (it.DropDownItems.Count == 0 && !(it.DropDown is ScrollMenu)) it.DropDown = new ScrollMenu();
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
            img = Icons.Era(Native.ShellIcon(path, true, false), 16) ?? Icons.Get("app", false);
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
            // all of Retro95's own programs in one folder, at the top of Programs
            var mine = Folder("Retro95", "programs");
            foreach (var a in Pins.ShellApps) mine.DropDownItems.Add(Launcher(a[0], Icons.Get(a[2], false), a[1]));
            var acc = Folder("Accessories", "programs");
            var media = Folder("Multimedia", "programs");
            media.DropDownItems.AddRange(new ToolStripItem[] {
                Launcher("Media Player", Icons.Get("mplayer", false), "retro:mplayer"),
                Launcher("Sound Recorder", Icons.Get("sndrec", false), "retro:sndrec"),
                Launcher("Volume Control", Icons.Get("sound", false), "retro:volume"),
            });
            acc.DropDownItems.AddRange(new ToolStripItem[] {
                Launcher("Calculator", Icons.Get("calc", false), "retro:calc"),
                Launcher("Notepad", Icons.Get("notepad", false), "retro:notepad"),
                Launcher("Paint", Icons.Get("paint", false), "retro:paint"),
                Launcher("Screenshot", Icons.Get("image", false), "retro:snapshot"),
                Launcher("WordPad", Icons.Get("write", false), "retro:wordpad"),
            });
            var games = Folder("Games", "programs");
            games.DropDownItems.Add(Launcher("Mines", Icons.Get("mines", false), "retro:mines"));
            var sys = Folder("System Tools", "programs");
            sys.DropDownItems.AddRange(new ToolStripItem[] {
                Small("Disk Cleanup", Icons.Get("drive", false), delegate { Shell.Launch("cleanmgr.exe", ""); }),
                Small("Character Map", Icons.Get("fonts", false), delegate { Shell.Launch("charmap.exe", ""); }),
                Small("System Information", Icons.Get("system", false), delegate { Shell.Launch("msinfo32.exe", ""); }),
                Launcher("System Properties", Icons.Get("system", false), "retro:system"),
                Launcher("Close Program", Icons.Get("app", false), "retro:closeprogram"),
                Small("Task Manager", Icons.Get("app", false), delegate { Shell.Launch("taskmgr.exe", ""); }),
            });
            acc.DropDownItems.Insert(0, games);
            acc.DropDownItems.Insert(1, media);
            acc.DropDownItems.Insert(2, sys);
            acc.DropDownItems.Insert(3, new ToolStripSeparator());

            AddEntries(root, ProgramsCache.Programs, acc);
            var apps = Folder("Windows Apps", "programs");
            Lazy(apps, FillStoreApps);
            root.DropDownItems.Insert(0, apps);
            root.DropDownItems.Insert(0, mine);
            root.DropDownItems.Add(new ToolStripSeparator());
            root.DropDownItems.Add(Launcher("Internet Explorer", Icons.Get("globe", false), "retro:iexplore"));
            root.DropDownItems.Add(Small("MS-DOS Prompt", Icons.Get("dos", false), delegate { Shell.Launch("cmd.exe", ""); }));
            root.DropDownItems.Add(Launcher("Windows Explorer", Icons.Get("explorer", false), "retro:explorer"));
        }

        static ToolStripMenuItem Folder(string name, string icon)
        {
            var it = new ToolStripMenuItem(name, Fit(Icons.Get(icon, false))) { ImageScaling = ToolStripItemImageScaling.None };
            Style(it);
            return it;
        }

        /// <summary>Puts the (already read) folders and programs into a menu. Folders fill in when they first open.</summary>
        static void AddEntries(ToolStripMenuItem into, List<PEntry> list, ToolStripMenuItem extraAccessories)
        {
            var entries = new List<PEntry>(list);
            if (extraAccessories != null && !entries.Exists(e => e.IsFolder && e.Name.Equals("Accessories", StringComparison.OrdinalIgnoreCase)))
            {
                entries.Add(new PEntry { Name = "Accessories", Kids = new List<PEntry>() });
                entries.Sort((x, y) => x.IsFolder != y.IsFolder ? (x.IsFolder ? -1 : 1) : string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase));
            }
            foreach (var e in entries)
            {
                if (e.IsFolder)
                {
                    var it = Folder(e.Name, "programs");
                    var kids = e.Kids;
                    bool isAcc = extraAccessories != null && e.Name.Equals("Accessories", StringComparison.OrdinalIgnoreCase);
                    it.DropDownItems.Add(new ToolStripMenuItem("(Empty)") { Enabled = false });
                    bool done = false;
                    it.DropDownOpening += delegate
                    {
                        if (done) return; done = true;
                        it.DropDown.SuspendLayout();
                        it.DropDownItems.Clear();
                        if (isAcc) { foreach (var x in extraAccessories.DropDownItems.Cast<ToolStripItem>().ToList()) it.DropDownItems.Add(x); }
                        AddEntries(it, kids, null);
                        if (it.DropDownItems.Count == 0) it.DropDownItems.Add(new ToolStripMenuItem("(Empty)") { Enabled = false });
                        it.DropDown.ResumeLayout();
                    };
                    into.DropDownItems.Add(it);
                }
                else into.DropDownItems.Add(Launcher(e.Name, e.Icon ?? Icons.Get("app", false), e.Key));
            }
        }

        static void FillStoreApps(ToolStripMenuItem into)
        {
            into.DropDown.SuspendLayout();
            foreach (var e in ProgramsCache.Apps) into.DropDownItems.Add(Launcher(e.Name, e.Icon ?? Icons.Get("app", false), e.Key));
            into.DropDown.ResumeLayout();
        }

        // ---- running programs, and pinning them to the Start menu ----
        /// <summary>A program in a menu: click runs it, right-click offers to pin it to the top of the Start menu.</summary>
        static ToolStripMenuItem Launcher(string name, Image img, string key)
        {
            var it = Small(name, img, null);
            bool right = false;
            it.MouseDown += (s2, e) => { right = e.Button == MouseButtons.Right; };
            it.Click += delegate { if (right) { right = false; return; } Pins.Run(key); };
            it.MouseUp += (s2, e) => { if (e.Button == MouseButtons.Right) PinMenu(it, name, key); };
            return it;
        }

        static void PinMenu(ToolStripItem item, string name, string key)
        {
            var m = Taskbar.NewMenu();
            bool pinned = Pins.Has(key);
            m.Items.Add(new ToolStripMenuItem("&Open", null, delegate { CloseAll(item); Pins.Run(key); }) { Font = Look.Bold });
            m.Items.Add(new ToolStripMenuItem(pinned ? "Unpin from &Start menu" : "Pin to &Start menu", null, delegate
            {
                if (pinned) Pins.Remove(key); else Pins.Add(name, key);
                CloseAll(item);
            }));
            if (key.StartsWith("file:"))
            {
                string path = key.Substring(5);
                m.Items.Add(new ToolStripMenuItem("Open File &Location", null, delegate { CloseAll(item); Shell.OpenExplorer(Path.GetDirectoryName(path), false); }));
            }
            // keep the Start menu open underneath: the little menu belongs to the item that was right-clicked
            m.OwnerItem = item;
            m.Show(Cursor.Position);
        }

        static void CloseAll(ToolStripItem item)
        {
            ToolStrip top = item.Owner;
            while (top is ToolStripDropDown && ((ToolStripDropDown)top).OwnerItem != null) top = ((ToolStripDropDown)top).OwnerItem.Owner;
            var dd = top as ToolStripDropDown;
            if (dd != null) dd.Close();
        }

        /// <summary>The pinned programs at the top of the Start menu, with big icons like the rest of it.</summary>
        void AddPinned()
        {
            var pins = Pins.All();
            if (pins.Count == 0) return;
            bool compact = pins.Count > 4;
            int at = 0;
            foreach (var kv in pins)
            {
                string name = kv.Key, key = kv.Value;
                Image img;
                if (!iconCache.TryGetValue("pin:" + key, out img))
                {
                    string retro = Pins.ShellIcon(key);
                    img = retro != null ? Icons.Get(retro, true) : ProgramsCache.LargeIcon(key) ?? Icons.Get("app", true);
                    iconCache["pin:" + key] = img;
                }
                // a few pins get big icons like the rest of the menu; many get small ones so the menu still fits the screen
                var it = compact ? new ToolStripMenuItem(name, Fit(img)) { ImageScaling = ToolStripItemImageScaling.None, Padding = new Padding(0, Look.S, 0, Look.S) }
                                 : new ToolStripMenuItem(name, img) { ImageScaling = ToolStripItemImageScaling.None, Padding = new Padding(0, Look.P(3), 0, Look.P(3)) };
                bool right = false;
                it.MouseDown += (s2, e) => { right = e.Button == MouseButtons.Right; };
                it.Click += delegate { if (right) { right = false; return; } Pins.Run(key); };
                it.MouseUp += (s2, e) => { if (e.Button == MouseButtons.Right) PinMenu(it, name, key); };
                Items.Insert(at++, it);
            }
            Items.Insert(at, new ToolStripSeparator());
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

    /// <summary>A menu that, when it's too long for the screen, shows only as many items as fit, with a 1995
    /// scroll bar down its right side (arrows, a thumb to drag, page clicks) and mouse-wheel scrolling.</summary>
    internal class ScrollMenu : ToolStripDropDownMenu
    {
        static readonly List<ScrollMenu> open = new List<ScrollMenu>();
        bool bar;
        int first, fits = int.MaxValue;
        int dragOffset = -1;
        readonly Timer repeat = new Timer { Interval = 70 };
        int repeatDir;
        int BarW { get { return Look.P(16); } }

        public ScrollMenu()
        {
            repeat.Tick += delegate { if (repeatDir != 0) ScrollBy(repeatDir); };
        }

        protected override void OnOpening(System.ComponentModel.CancelEventArgs e)
        {
            base.OnOpening(e);
            first = 0;
            foreach (ToolStripItem it in Items) it.Available = true;
            // how many items fit between the top and bottom of the screen
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int room = wa.Height - Padding.Vertical - Look.P(10);
            int used = 0, n = 0;
            foreach (ToolStripItem it in Items)
            {
                int h = it.GetPreferredSize(Size.Empty).Height + it.Margin.Vertical;
                if (used + h > room) break;
                used += h; n++;
            }
            bool need = n < Items.Count;
            fits = need ? Math.Max(3, n) : int.MaxValue;
            if (need != bar)
            {
                bar = need;
                var p = Padding;
                Padding = new Padding(p.Left, p.Top, need ? p.Right + BarW + Look.P(2) : Math.Max(0, p.Right - BarW - Look.P(2)), p.Bottom);
            }
            if (bar) Apply();
        }

        protected override void OnOpened(EventArgs e) { base.OnOpened(e); if (!open.Contains(this)) open.Add(this); }
        protected override void OnClosed(ToolStripDropDownClosedEventArgs e) { open.Remove(this); repeat.Stop(); repeatDir = 0; dragOffset = -1; base.OnClosed(e); }

        int MaxFirst { get { return Math.Max(0, Items.Count - fits); } }

        void Apply()
        {
            SuspendLayout();
            for (int i = 0; i < Items.Count; i++) Items[i].Available = i >= first && i < first + fits;
            ResumeLayout(true);
            Invalidate();
        }

        bool ScrollBy(int by)
        {
            int was = first;
            first = Math.Max(0, Math.Min(MaxFirst, first + by));
            if (first == was) return false;
            Apply();
            return true;
        }

        /// <summary>Wheel turns that reached another menu (the one with the focus) go to the open long menu under the mouse.</summary>
        public static bool WheelAt(Point screen, int delta)
        {
            foreach (var m in open.ToArray())
                if (m.Visible && m.bar && m.Bounds.Contains(screen)) { m.Wheel(delta); return true; }
            return false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Bounds.Contains(Cursor.Position)) Wheel(e.Delta);
            else WheelAt(Cursor.Position, e.Delta);
        }

        void Wheel(int delta)
        {
            if (!bar || delta == 0) return;
            int lines = Math.Max(1, SystemInformation.MouseWheelScrollLines * Math.Abs(delta) / 120);
            ScrollBy(delta > 0 ? -lines : lines);
        }

        Rectangle Track
        {
            get
            {
                int f = Look.P(3);
                return new Rectangle(Width - f - BarW, f, BarW, Math.Max(BarW * 3, Height - 2 * f));
            }
        }
        Rectangle UpArrow { get { var t = Track; return new Rectangle(t.X, t.Y, t.Width, BarW); } }
        Rectangle DownArrow { get { var t = Track; return new Rectangle(t.X, t.Bottom - BarW, t.Width, BarW); } }
        Rectangle Thumb
        {
            get
            {
                var t = Track;
                int top = t.Y + BarW, room = t.Height - 2 * BarW;
                int total = Math.Max(1, Items.Count), shown = Math.Min(fits, total);
                int h = Math.Max(Look.P(8), room * shown / total);
                int y = top + (MaxFirst == 0 ? 0 : (int)((long)(room - h) * first / MaxFirst));
                return new Rectangle(t.X, y, t.Width, h);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!bar) return;
            var g = e.Graphics;
            var t = Track;
            using (var d = Look.Dither(Look.White, Look.Face)) g.FillRectangle(d, t);
            for (int k = 0; k < 2; k++)
            {
                var r = k == 0 ? UpArrow : DownArrow;
                bool down = k == 0 ? repeatDir < 0 : repeatDir > 0;
                bool can = k == 0 ? first > 0 : first < MaxFirst;
                using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
                if (down) Look.Pressed(g, r); else Look.Raised(g, r);
                int o = down ? Look.S : 0;
                Look.Arrow(g, can ? Color.Black : Look.Shadow, r.X + r.Width / 2 + o, r.Y + r.Height / 2 + o, 4, k == 0 ? 'u' : 'd');
            }
            var th = Thumb;
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, th);
            Look.Raised(g, th);
        }

        bool OnBar(Point p) { return bar && p.X >= Track.X - Look.P(1); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!OnBar(e.Location)) { base.OnMouseDown(e); return; }
            if (e.Button != MouseButtons.Left) return;
            Capture = true;
            if (UpArrow.Contains(e.Location)) { repeatDir = -1; ScrollBy(-1); repeat.Start(); }
            else if (DownArrow.Contains(e.Location)) { repeatDir = 1; ScrollBy(1); repeat.Start(); }
            else
            {
                var th = Thumb;
                if (th.Contains(e.Location)) dragOffset = e.Y - th.Y;
                else ScrollBy(e.Y < th.Y ? -(fits - 1) : fits - 1);   // a page at a time
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragOffset >= 0)
            {
                var t = Track;
                int top = t.Y + BarW, room = t.Height - 2 * BarW - Thumb.Height;
                int want = room <= 0 ? 0 : (int)Math.Round((double)(e.Y - dragOffset - top) / room * MaxFirst);
                ScrollBy(Math.Max(0, Math.Min(MaxFirst, want)) - first);
                return;
            }
            if (OnBar(e.Location) || repeatDir != 0) return;
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool wasBar = dragOffset >= 0 || repeatDir != 0 || OnBar(e.Location);
            dragOffset = -1; repeatDir = 0; repeat.Stop(); Capture = false;
            if (wasBar) { Invalidate(); return; }
            base.OnMouseUp(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { repeat.Stop(); repeat.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
