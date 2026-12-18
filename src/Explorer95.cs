// Retro95 - Explorer: My Computer, folders, Control Panel and the Recycle Bin, with the folder tree ("Exploring"),
// large/small icons, list and details views, cut/copy/paste, drag and drop, rename and properties.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Retro95
{
    internal class Explorer : Window95
    {
        enum Kind { Drive, Folder, File, Special, Applet, Recycled }

        class Entry
        {
            public Kind Kind; public string Path; public string Name; public string Type = ""; public long Size = -1;
            public DateTime Date; public string Extra = ""; public Action Run; public object Com; public long Free = -1;
        }

        string location;
        readonly bool exploring;
        readonly Stack<string> back = new Stack<string>();
        readonly ListView list;
        readonly TreeView tree;
        readonly Splitter split;
        readonly ComboBox address;
        readonly ToolStrip toolbar;
        readonly StatusStrip status;
        readonly ToolStripStatusLabel statusLeft, statusRight;
        readonly ImageList large, small;
        readonly MenuStrip menu;
        readonly FileSystemWatcher watcher = new FileSystemWatcher();
        readonly Timer refreshSoon = new Timer { Interval = 400 };
        ToolStripMenuItem fileMenu, viewMenu;
        ToolStripButton[] viewButtons;
        int sortColumn; bool sortDesc;
        bool syncingTree;

        public Explorer(string where, bool explore)
        {
            exploring = explore;
            IconName = explore ? "explorer" : "folderopen";
            Size = new Size(Look.P(explore ? 640 : 520), Look.P(explore ? 440 : 360));

            large = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(Look.P(32), Look.P(32)) };
            small = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(Look.P(16), Look.P(16)) };

            list = new ListView
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.Fixed3D, LargeImageList = large, SmallImageList = small,
                View = ParseView(Prefs.Get("View", "LargeIcon")), HideSelection = false, AllowDrop = true, FullRowSelect = false,
                Font = Look.UI, BackColor = Color.White, LabelWrap = true,
            };
            list.HandleCreated += delegate { Native.Classic(list.Handle); };
            list.DoubleClick += delegate { OpenSelected(); };
            list.KeyDown += ListKeyDown;
            list.MouseUp += ListMouseUp;
            list.SelectedIndexChanged += delegate { UpdateStatus(); };
            list.ColumnClick += (s, e) => { if (sortColumn == e.Column) sortDesc = !sortDesc; else { sortColumn = e.Column; sortDesc = false; } Sort(); };
            list.AfterLabelEdit += ListAfterLabelEdit;
            list.ItemDrag += ListItemDrag;
            list.DragOver += ListDragOver;
            list.DragDrop += ListDragDrop;
            list.DragEnter += ListDragOver;

            tree = new TreeView
            {
                Dock = DockStyle.Left, Width = Look.P(190), BorderStyle = BorderStyle.Fixed3D, ImageList = small, ShowLines = true, ShowRootLines = true,
                ShowPlusMinus = true, HideSelection = false, Font = Look.UI, Visible = explore, ItemHeight = Look.P(17), BackColor = Color.White,
            };
            tree.HandleCreated += delegate { Native.Classic(tree.Handle); };
            tree.BeforeExpand += TreeBeforeExpand;
            tree.AfterSelect += delegate (object s, TreeViewEventArgs e) { if (!syncingTree && e.Node != null && e.Node.Tag is string) Navigate((string)e.Node.Tag, true); };
            split = new Splitter { Dock = DockStyle.Left, Width = Look.P(4), BackColor = Look.Face, Visible = explore };

            // toolbar: address box, up, cut/copy/paste, delete, properties, the four views
            toolbar = MakeToolbar();
            address = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Font = Look.UI, Width = Look.P(explore ? 220 : 180), FlatStyle = FlatStyle.Standard };
            address.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; GoTo(address.Text); } };
            address.SelectionChangeCommitted += delegate { var it = address.SelectedItem as AddrItem; if (it != null) BeginInvoke((MethodInvoker)delegate { Navigate(it.Path, true); }); };
            address.DrawMode = DrawMode.OwnerDrawFixed;
            address.ItemHeight = Look.P(16);
            address.DrawItem += AddressDrawItem;
            var host = new ToolStripControlHost(address) { AutoSize = false, Width = address.Width, Margin = new Padding(Look.P(2), Look.P(1), Look.P(2), 0) };
            toolbar.Items.Add(host);
            toolbar.Items.Add(ToolButton("up", "Up One Level", delegate { Up(); }));
            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(ToolButton("cut", "Cut", delegate { FileOps.ToClipboard(SelectedPaths(), true); }));
            toolbar.Items.Add(ToolButton("copy", "Copy", delegate { FileOps.ToClipboard(SelectedPaths(), false); }));
            toolbar.Items.Add(ToolButton("paste", "Paste", delegate { PasteHere(); }));
            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(ToolButton("delete", "Delete", delegate { DeleteSelected(false); }));
            toolbar.Items.Add(ToolButton("props", "Properties", delegate { ShowProperties(); }));
            toolbar.Items.Add(new ToolStripSeparator());
            viewButtons = new[] {
                ToolButton("vlarge", "Large Icons", delegate { SetView(View.LargeIcon); }),
                ToolButton("vsmall", "Small Icons", delegate { SetView(View.SmallIcon); }),
                ToolButton("vlist", "List", delegate { SetView(View.List); }),
                ToolButton("vdetails", "Details", delegate { SetView(View.Details); }) };
            toolbar.Items.AddRange(viewButtons);
            toolbar.Visible = Prefs.Get("Toolbar", true);

            status = MakeStatus();
            statusLeft = Pane("", true); statusRight = Pane("", false);
            statusRight.AutoSize = false; statusRight.Width = Look.P(180);
            status.Items.AddRange(new ToolStripItem[] { statusLeft, statusRight });
            status.Visible = Prefs.Get("StatusBar", true);

            menu = MakeMenu(this);
            BuildMenus();

            Controls.Add(list);
            Controls.Add(split);
            Controls.Add(tree);
            Controls.Add(toolbar);
            Controls.Add(status);
            Controls.Add(menu);

            watcher.IncludeSubdirectories = false;
            watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite;
            watcher.SynchronizingObject = this;
            FileSystemEventHandler changed = delegate { refreshSoon.Stop(); refreshSoon.Start(); };
            watcher.Created += changed; watcher.Deleted += changed; watcher.Changed += changed;
            watcher.Renamed += delegate { refreshSoon.Stop(); refreshSoon.Start(); };
            refreshSoon.Tick += delegate { refreshSoon.Stop(); if (!list.Focused || list.SelectedItems.Count == 0 || true) RefreshView(true); };

            if (explore) BuildTree();
            Navigate(where, true);
            UpdateViewChecks();
        }

        static View ParseView(string s)
        {
            switch (s) { case "SmallIcon": return View.SmallIcon; case "List": return View.List; case "Details": return View.Details; default: return View.LargeIcon; }
        }

        // ---- menus ----
        void BuildMenus()
        {
            fileMenu = AddMenu(menu, "&File");
            fileMenu.DropDownOpening += delegate { FillFileMenu(); };
            FillFileMenu();
            var edit = AddMenu(menu, "&Edit",
                new ToolStripMenuItem("&Undo") { Enabled = false, ShortcutKeys = Keys.Control | Keys.Z },
                new ToolStripSeparator(),
                Item("Cu&t", Keys.Control | Keys.X, delegate { FileOps.ToClipboard(SelectedPaths(), true); }),
                Item("&Copy", Keys.Control | Keys.C, delegate { FileOps.ToClipboard(SelectedPaths(), false); }),
                Item("&Paste", Keys.Control | Keys.V, delegate { PasteHere(); }),
                Item("Paste &Shortcut", Keys.None, delegate { PasteShortcut(); }),
                new ToolStripSeparator(),
                Item("Select &All", Keys.Control | Keys.A, delegate { foreach (ListViewItem i in list.Items) i.Selected = true; }),
                Item("&Invert Selection", Keys.None, delegate { foreach (ListViewItem i in list.Items) i.Selected = !i.Selected; }));
            edit.DropDownOpening += delegate
            {
                bool sel = list.SelectedItems.Count > 0 && IsFolderLocation;
                edit.DropDownItems[2].Enabled = sel; edit.DropDownItems[3].Enabled = sel;
                edit.DropDownItems[4].Enabled = IsFolderLocation && FileOps.CanPaste;
                edit.DropDownItems[5].Enabled = IsFolderLocation && FileOps.CanPaste;
            };
            viewMenu = AddMenu(menu, "&View");
            viewMenu.DropDownOpening += delegate { FillViewMenu(); };
            FillViewMenu();
            if (exploring)
                AddMenu(menu, "&Tools",
                    Item("&Find...", Keys.Control | Keys.F, delegate { Shell.RunApp("find", IsFolderLocation ? location : ""); }),
                    Item("&Go to...", Keys.Control | Keys.G, delegate { var s = Dialogs.Input(this, "Go to Folder", "Type the location of the folder:", location.StartsWith("::") ? "" : location); if (s != null) GoTo(s); }));
            AddMenu(menu, "&Help",
                Item("&Help Topics", Keys.F1, delegate { Dialogs.HelpTopics(this); }),
                new ToolStripSeparator(),
                Item("&About Retro95", Keys.None, delegate { Dialogs.About(this); }));
        }

        void FillFileMenu()
        {
            var d = fileMenu.DropDownItems;
            d.Clear();
            var sel = SelectedPaths();
            if (list.SelectedItems.Count > 0)
            {
                d.Add(new ToolStripMenuItem("&Open", null, delegate { OpenSelected(); }) { Font = Look.Bold });
                if (sel.Count == 1 && Directory.Exists(sel[0])) d.Add(new ToolStripMenuItem("&Explore", null, delegate { Shell.OpenExplorer(sel[0], true); }));
                d.Add(new ToolStripSeparator());
            }
            if (IsFolderLocation)
            {
                d.Add(FileOps.NewMenu(location, this, p => { RefreshView(true); SelectPath(p, true); }));
                d.Add(new ToolStripSeparator());
            }
            if (location == Shell.RecycleBin)
            {
                d.Add(new ToolStripMenuItem("R&estore", null, delegate { RecycleVerb("undelete"); }) { Enabled = list.SelectedItems.Count > 0 });
                d.Add(new ToolStripMenuItem("Empty Recycle &Bin", null, delegate { EmptyRecycleBin(); }));
                d.Add(new ToolStripSeparator());
            }
            bool fs = IsFolderLocation && sel.Count > 0;
            d.Add(new ToolStripMenuItem("Create &Shortcut", null, delegate { foreach (var p in sel) FileOps.CreateShortcut(p, FileOps.UniqueName(location, "Shortcut to " + Path.GetFileNameWithoutExtension(p), ".lnk")); RefreshView(true); }) { Enabled = fs });
            d.Add(new ToolStripMenuItem("&Delete", null, delegate { DeleteSelected(false); }) { Enabled = fs || (location == Shell.RecycleBin && list.SelectedItems.Count > 0) });
            d.Add(new ToolStripMenuItem("Rena&me", null, delegate { BeginRename(); }) { Enabled = fs && sel.Count == 1 });
            d.Add(new ToolStripMenuItem("P&roperties", null, delegate { ShowProperties(); }) { ShortcutKeyDisplayString = "Alt+Enter" });
            d.Add(new ToolStripSeparator());
            d.Add(new ToolStripMenuItem("&Close", null, delegate { Close(); }));
        }

        void FillViewMenu()
        {
            var d = viewMenu.DropDownItems;
            d.Clear();
            d.Add(new ToolStripMenuItem("&Toolbar", null, delegate { toolbar.Visible = !toolbar.Visible; Prefs.Set("Toolbar", toolbar.Visible); }) { Checked = toolbar.Visible });
            d.Add(new ToolStripMenuItem("Status &Bar", null, delegate { status.Visible = !status.Visible; Prefs.Set("StatusBar", status.Visible); }) { Checked = status.Visible });
            d.Add(new ToolStripSeparator());
            foreach (var v in new[] { new { V = View.LargeIcon, T = "Lar&ge Icons" }, new { V = View.SmallIcon, T = "S&mall Icons" }, new { V = View.List, T = "&List" }, new { V = View.Details, T = "&Details" } })
            {
                var vv = v.V;
                d.Add(new ToolStripMenuItem(v.T, null, delegate { SetView(vv); }) { Checked = list.View == vv, Tag = "radio" });
            }
            d.Add(new ToolStripSeparator());
            var arrange = new ToolStripMenuItem("Arrange &Icons");
            arrange.DropDown.Renderer = Look.Renderer;
            string[] by = { "by &Name", "by &Type", "by Si&ze", "by &Date" };
            int[] col = { 0, 2, 1, 3 };
            for (int i = 0; i < by.Length; i++) { int c = col[i]; arrange.DropDownItems.Add(new ToolStripMenuItem(by[i], null, delegate { sortColumn = c; sortDesc = false; Sort(); })); }
            d.Add(arrange);
            d.Add(new ToolStripMenuItem("Line &up Icons", null, delegate { list.ArrangeIcons(ListViewAlignment.SnapToGrid); }));
            d.Add(new ToolStripSeparator());
            d.Add(new ToolStripMenuItem("&Refresh", null, delegate { RefreshView(false); }) { ShortcutKeys = Keys.F5 });
            d.Add(new ToolStripMenuItem("&Options...", null, delegate { if (Dialogs.FolderOptions(this)) RefreshView(false); }));
        }

        void SetView(View v)
        {
            list.View = v;
            Prefs.Set("View", v.ToString());
            UpdateViewChecks();
            if (v == View.Details) AutoColumns();
        }
        void UpdateViewChecks()
        {
            View[] vs = { View.LargeIcon, View.SmallIcon, View.List, View.Details };
            for (int i = 0; i < 4; i++) viewButtons[i].Checked = list.View == vs[i];
        }

        // ---- where we are ----
        bool IsFolderLocation { get { return location != null && !location.StartsWith("::") && Directory.Exists(location); } }

        void GoTo(string text)
        {
            text = (text ?? "").Trim().Trim('"');
            if (text.Length == 0) return;
            string lower = text.ToLowerInvariant();
            if (lower == "my computer") { Navigate(Shell.MyComputer, true); return; }
            if (lower == "control panel") { Navigate(Shell.ControlPanel, true); return; }
            if (lower == "recycle bin") { Navigate(Shell.RecycleBin, true); return; }
            if (lower == "desktop") { Navigate(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), true); return; }
            string expanded = Environment.ExpandEnvironmentVariables(text);
            if (expanded.Length == 2 && expanded[1] == ':') expanded += "\\";
            if (Directory.Exists(expanded)) Navigate(expanded, true);
            else if (File.Exists(expanded)) Shell.OpenFile(expanded);
            else Shell.Launch(expanded, "");
        }

        void Up()
        {
            if (location == null || location == Shell.MyComputer) return;
            if (location.StartsWith("::")) { Navigate(Shell.MyComputer, true); return; }
            var parent = Directory.GetParent(location.TrimEnd('\\') + (location.EndsWith(":\\") ? "" : ""));
            if (location.Length <= 3 || parent == null) Navigate(Shell.MyComputer, true);
            else Navigate(parent.FullName, true);
        }

        public void Navigate(string where, bool remember)
        {
            if (where == null) return;
            if (!where.StartsWith("::"))
            {
                if (where.Length == 2 && where[1] == ':') where += "\\";
                if (!Directory.Exists(where))
                {
                    Dialogs.Message(this, where + " is not accessible.\n\nThe device is not ready, or the folder does not exist.", "Error", "error");
                    return;
                }
            }
            if (remember && location != null && location != where) back.Push(location);
            string prev = location;
            location = where;
            sortColumn = 0; sortDesc = false;
            try { if (!RefreshView(false)) { location = prev; return; } }
            catch (UnauthorizedAccessException) { location = prev; Dialogs.Message(this, where + " is not accessible.\n\nAccess is denied.", "Error", "error"); if (prev != null) RefreshView(false); return; }
            string title = TitleFor(where);
            Text = exploring ? "Exploring - " + title : title;
            IconName = where == Shell.MyComputer ? "computer" : where == Shell.ControlPanel ? "control" : where == Shell.RecycleBin ? "recycle" : exploring ? "explorer" : "folderopen";
            FillAddress();
            if (exploring) SyncTree();
            try
            {
                watcher.EnableRaisingEvents = false;
                if (IsFolderLocation) { watcher.Path = location; watcher.EnableRaisingEvents = true; }
            }
            catch { }
        }

        public static string TitleFor(string where)
        {
            if (where == Shell.MyComputer) return "My Computer";
            if (where == Shell.ControlPanel) return "Control Panel";
            if (where == Shell.RecycleBin) return "Recycle Bin";
            if (where.Length <= 3)
            {
                try { return DriveLabel(new DriveInfo(where)); } catch { return where; }
            }
            return Path.GetFileName(where.TrimEnd('\\'));
        }

        public static string DriveLabel(DriveInfo d)
        {
            string letter = d.Name.Length >= 2 && d.Name[1] == ':' ? d.Name.Substring(0, 2) : d.Name;
            string label = "";
            try { if (d.IsReady) label = d.VolumeLabel; } catch { }
            if (string.IsNullOrEmpty(label))
                switch (d.DriveType)
                {
                    case DriveType.CDRom: label = "CD-ROM"; break;
                    case DriveType.Removable: label = "Removable Disk"; break;
                    case DriveType.Network: label = "Network Drive"; break;
                    default: label = "Local Disk"; break;
                }
            return label + " (" + letter + ")";
        }
        public static string DriveIcon(DriveInfo d)
        {
            switch (d.DriveType) { case DriveType.CDRom: return "cdrom"; case DriveType.Removable: return "floppy"; case DriveType.Network: return "netdrive"; default: return "drive"; }
        }

        // ---- filling the list ----
        bool RefreshView(bool keepSelection)
        {
            var keep = keepSelection ? new HashSet<string>(SelectedPaths(), StringComparer.OrdinalIgnoreCase) : null;
            var entries = LoadEntries(location);
            if (entries == null) return false;
            list.BeginUpdate();
            list.Items.Clear();
            SetColumns();
            int perFile = 0;
            foreach (var e in entries)
            {
                var it = new ListViewItem(e.Name) { Tag = e, ImageKey = IconKey(e, ref perFile) };
                switch (e.Kind)
                {
                    case Kind.Drive: it.SubItems.Add(e.Type); it.SubItems.Add(e.Size >= 0 ? FileOps.Size(e.Size) : ""); it.SubItems.Add(e.Free >= 0 ? FileOps.Size(e.Free) : ""); break;
                    case Kind.Recycled: it.SubItems.Add(e.Extra); it.SubItems.Add(e.Date == DateTime.MinValue ? "" : e.Date.ToString("g")); it.SubItems.Add(e.Type); it.SubItems.Add(e.Size >= 0 ? FileOps.Size(e.Size) : ""); break;
                    case Kind.Applet: case Kind.Special: it.SubItems.Add(e.Extra); break;
                    default: it.SubItems.Add(e.Kind == Kind.File ? FileOps.Size(e.Size) : ""); it.SubItems.Add(e.Type); it.SubItems.Add(e.Date.ToString("M/d/yy h:mm tt")); break;
                }
                if (keep != null && e.Path != null && keep.Contains(e.Path)) it.Selected = true;
                list.Items.Add(it);
            }
            Sort();
            list.EndUpdate();
            if (list.View == View.Details) AutoColumns();
            UpdateStatus();
            return true;
        }

        void SetColumns()
        {
            list.Columns.Clear();
            int w = Look.P(1);
            if (location == Shell.MyComputer) { list.Columns.Add("Name", 160 * w); list.Columns.Add("Type", 100 * w); list.Columns.Add("Total Size", 80 * w, HorizontalAlignment.Right); list.Columns.Add("Free Space", 80 * w, HorizontalAlignment.Right); }
            else if (location == Shell.RecycleBin) { list.Columns.Add("Name", 150 * w); list.Columns.Add("Original Location", 160 * w); list.Columns.Add("Date Deleted", 110 * w); list.Columns.Add("Type", 100 * w); list.Columns.Add("Size", 70 * w, HorizontalAlignment.Right); }
            else if (location == Shell.ControlPanel) { list.Columns.Add("Name", 150 * w); list.Columns.Add("Description", 300 * w); }
            else { list.Columns.Add("Name", 180 * w); list.Columns.Add("Size", 70 * w, HorizontalAlignment.Right); list.Columns.Add("Type", 120 * w); list.Columns.Add("Modified", 120 * w); }
        }
        void AutoColumns() { }

        List<Entry> LoadEntries(string where)
        {
            var r = new List<Entry>();
            if (where == Shell.MyComputer)
            {
                foreach (var d in DriveInfo.GetDrives())
                {
                    var e = new Entry { Kind = Kind.Drive, Path = d.Name, Name = DriveLabel(d) };
                    e.Type = d.DriveType == DriveType.CDRom ? "CD-ROM Disc" : d.DriveType == DriveType.Removable ? "Removable Disk" : d.DriveType == DriveType.Network ? "Network Connection" : "Local Disk";
                    try { if (d.IsReady) { e.Size = d.TotalSize; e.Free = d.AvailableFreeSpace; } } catch { }
                    r.Add(e);
                }
                r.Add(new Entry { Kind = Kind.Special, Name = "Control Panel", Path = Shell.ControlPanel, Extra = "System Folder" });
                r.Add(new Entry { Kind = Kind.Special, Name = "Printers", Path = null, Extra = "System Folder", Run = delegate { Shell.Launch("ms-settings:printers", ""); } });
                r.Add(new Entry { Kind = Kind.Special, Name = "My Documents", Path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Extra = "System Folder" });
                return r;
            }
            if (where == Shell.ControlPanel)
            {
                foreach (var a in ControlPanelItems()) r.Add(a);
                return r;
            }
            if (where == Shell.RecycleBin)
            {
                try
                {
                    object folder = Com.Call(Com.Shell(), "NameSpace", 10);
                    object items = Com.Call(folder, "Items");
                    int n = (int)Com.Get(items, "Count");
                    for (int i = 0; i < n; i++)
                    {
                        object it = Com.Call(items, "Item", i);
                        var e = new Entry { Kind = Kind.Recycled, Com = it, Name = (string)Com.Get(it, "Name"), Path = (string)Com.Get(it, "Path") };
                        try { e.Extra = (string)Com.Call(folder, "GetDetailsOf", it, 1); } catch { }
                        try { DateTime dt; if (DateTime.TryParse(Clean((string)Com.Call(folder, "GetDetailsOf", it, 2)), out dt)) e.Date = dt; } catch { }
                        try { e.Size = Convert.ToInt64(Com.Get(it, "Size")); } catch { }
                        try { e.Type = (string)Com.Get(it, "Type"); } catch { }
                        r.Add(e);
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
                return r;
            }
            bool hidden = Prefs.Get("ShowHidden", false);
            bool hideExt = Prefs.Get("HideExt", false);
            var di = new DirectoryInfo(where);
            foreach (var d in di.GetDirectories())
            {
                if (!hidden && (d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                r.Add(new Entry { Kind = Kind.Folder, Path = d.FullName, Name = d.Name, Type = "File Folder", Date = d.LastWriteTime });
            }
            foreach (var f in di.GetFiles())
            {
                if (!hidden && (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                string name = f.Name, ext = f.Extension.ToLowerInvariant();
                if (ext == ".lnk" || ext == ".url" || (hideExt && ext.Length > 0)) name = Path.GetFileNameWithoutExtension(f.Name);
                r.Add(new Entry { Kind = Kind.File, Path = f.FullName, Name = name, Size = f.Length, Date = f.LastWriteTime, Type = TypeOf(f.Name) });
            }
            return r;
        }

        static string Clean(string s) { return new string((s ?? "").Where(c => c < 0x200E || c > 0x200F).ToArray()); }

        static readonly Dictionary<string, string> typeNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static string TypeOf(string file)
        {
            string ext = Path.GetExtension(file);
            if (string.IsNullOrEmpty(ext)) return "File";
            string t;
            if (typeNames.TryGetValue(ext, out t)) return t;
            t = Native.TypeName(file, true);
            if (string.IsNullOrEmpty(t)) t = ext.TrimStart('.').ToUpperInvariant() + " File";
            typeNames[ext] = t;
            return t;
        }

        IEnumerable<Entry> ControlPanelItems()
        {
            Func<string, string, string, Action, Entry> a = (n, icon, desc, run) => new Entry { Kind = Kind.Applet, Name = n, Extra = desc, Run = run, Type = icon };
            Func<string, Action> sheet = key => delegate { Settings95.Open(key, ""); };
            yield return a("Accessibility Options", "access", "Changes accessibility options for your system.", sheet("access"));
            yield return a("Add/Remove Programs", "programs", "Installs and removes programs and chooses what starts with Windows.", sheet("apps"));
            yield return a("Bluetooth & Devices", "devices", "Bluetooth, printers, AutoPlay and the devices connected to your computer.", sheet("devices"));
            yield return a("Date/Time", "clock", "Changes date, time and time zone information.", delegate { Shell.RunApp("datetime", ""); });
            yield return a("Display", "display", "Changes the desktop background and appearance.", delegate { Shell.RunApp("display", ""); });
            yield return a("Desktop Themes", "themes", "Changes the wallpaper, colors, sounds and mouse pointers together.", delegate { Shell.RunApp("themes", ""); });
            yield return a("Fonts", "fonts", "Views, adds and removes fonts.", delegate { Navigate(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), true); });
            yield return a("Game Controllers", "joystick", "Game Mode, Game Bar, captures and game controllers.", sheet("gaming"));
            yield return a("Keyboard", "keyboard", "Changes keyboard settings.", sheet("keyboard"));
            yield return a("Mouse", "mouse", "Changes mouse settings.", sheet("mouse"));
            yield return a("Network", "network", "Wi-Fi, network adapters and internet settings.", sheet("network"));
            yield return a("Personalization", "display", "Dark mode, colors, background, Start and taskbar.", sheet("personalize"));
            yield return a("Power", "power", "Changes power-saving settings and shows the battery.", sheet("power"));
            yield return a("Printers", "printers", "Adds, removes and changes printer settings.", delegate { Settings95.Open("devices", "Printers"); });
            yield return a("Privacy & Security", "key", "Chooses what apps may use, and Windows Security.", sheet("privacy"));
            yield return a("Regional Settings", "regional", "Changes language, number, currency, time and date formats, and the time zone.", sheet("regional"));
            yield return a("Sounds", "sound", "Changes the sounds, the speakers and the microphone.", sheet("sounds"));
            yield return a("System", "system", "Provides system information and changes advanced settings.", delegate { Shell.RunApp("system", ""); });
            yield return a("Taskbar", "taskbar", "Changes the Retro95 taskbar and Start menu.", delegate { Dialogs.TaskbarProperties(null); });
            yield return a("Users", "users", "Your account, sign-in, other users and backup.", sheet("users"));
            yield return a("Volume Control", "sound", "Changes the volume of the speakers and of each program.", delegate { Shell.RunApp("volume", ""); });
            yield return a("Windows Update", "update", "Checks for updates and shows the update history.", sheet("update"));
            yield return a("Windows Settings", "settings", "Opens the Windows 11 Settings app.", delegate { Shell.Launch("ms-settings:", ""); });
        }

        // ---- icons ----
        string IconKey(Entry e, ref int perFile)
        {
            string key;
            switch (e.Kind)
            {
                case Kind.Drive: return Retro(DriveIcon(new DriveInfo(e.Path)));
                case Kind.Folder: return Retro("folder");
                case Kind.Applet: return Retro(e.Type);
                case Kind.Special: return Retro(e.Name == "Control Panel" ? "control" : e.Name == "Printers" ? "printers" : "documents");
                case Kind.Recycled: return Retro(e.Type == "File folder" || e.Type == "File Folder" ? "folder" : "document");
            }
            string ext = Path.GetExtension(e.Path).ToLowerInvariant();
            switch (ext)
            {
                case ".txt": case ".log": case ".ini": case ".inf": case ".cfg": case ".md": return Retro("notepad");
                case ".rtf": case ".doc": case ".docx": case ".wri": return Retro("write");
                case ".bmp": case ".png": case ".jpg": case ".jpeg": case ".gif": case ".ico": return Retro("image");
                case ".bat": case ".cmd": return Retro("dos");
            }
            bool own = ext == ".exe" || ext == ".lnk" || ext == ".url" || ext == ".msc" || ext == ".cpl" || ext == ".scr";
            if (own && perFile++ < 400) key = "f:" + e.Path;
            else key = "x:" + ext;
            if (!large.Images.ContainsKey(key))
            {
                var bl = Native.ShellIcon(own ? e.Path : "x" + ext, true, !own);
                var bs = Native.ShellIcon(own ? e.Path : "x" + ext, false, !own);
                if (bl == null || bs == null) return Retro(own ? "app" : "blank");
                if (Icons.EraOn)
                {
                    large.Images.Add(key, Icons.Era(bl, Math.Max(16, large.ImageSize.Width / Look.S)));
                    small.Images.Add(key, Icons.Era(bs, Math.Max(16, small.ImageSize.Width / Look.S)));
                }
                else
                {
                    large.Images.Add(key, Flatten(bl.ToBitmap(), large.ImageSize));
                    small.Images.Add(key, Flatten(bs.ToBitmap(), small.ImageSize));
                    bl.Dispose(); bs.Dispose();
                }
            }
            return key;
        }
        string Retro(string name)
        {
            string key = "r:" + name;
            if (!large.Images.ContainsKey(key)) { large.Images.Add(key, Icons.Get(name, true)); small.Images.Add(key, Icons.Get(name, false)); }
            return key;
        }
        /// <summary>Classic list views can't do soft edges: blend semi-transparent pixels onto white and cut the rest.</summary>
        static Bitmap Flatten(Bitmap src, Size size)
        {
            var b = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(src, new Rectangle(0, 0, size.Width, size.Height)); }
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                {
                    var c = b.GetPixel(x, y);
                    if (c.A < 96) b.SetPixel(x, y, Color.Transparent);
                    else if (c.A < 255)
                    {
                        float a = c.A / 255f;
                        b.SetPixel(x, y, Color.FromArgb(255, (int)(c.R * a + 255 * (1 - a)), (int)(c.G * a + 255 * (1 - a)), (int)(c.B * a + 255 * (1 - a))));
                    }
                }
            src.Dispose();
            return b;
        }

        // ---- sorting ----
        void Sort() { list.ListViewItemSorter = new Sorter(sortColumn, sortDesc, location); }
        class Sorter : IComparer
        {
            readonly int col; readonly bool desc; readonly string where;
            public Sorter(int c, bool d, string w) { col = c; desc = d; where = w; }
            public int Compare(object x, object y)
            {
                var a = (Entry)((ListViewItem)x).Tag; var b = (Entry)((ListViewItem)y).Tag;
                if (where == Shell.MyComputer || where == Shell.ControlPanel) { if (col == 0 && a.Kind != b.Kind) return a.Kind == Kind.Drive ? -1 : 1; }
                bool fa = a.Kind == Kind.Folder, fb = b.Kind == Kind.Folder;
                if (fa != fb) return fa ? -1 : 1;
                int r;
                if (where == Shell.RecycleBin)
                    r = col == 2 ? a.Date.CompareTo(b.Date) : col == 4 ? a.Size.CompareTo(b.Size) : col == 1 ? string.Compare(a.Extra, b.Extra, StringComparison.OrdinalIgnoreCase) : col == 3 ? string.Compare(a.Type, b.Type, StringComparison.OrdinalIgnoreCase) : 0;
                else if (where == Shell.MyComputer)
                    r = col == 2 ? a.Size.CompareTo(b.Size) : col == 3 ? a.Free.CompareTo(b.Free) : col == 1 ? string.Compare(a.Type, b.Type, StringComparison.OrdinalIgnoreCase) : 0;
                else
                    r = col == 1 ? a.Size.CompareTo(b.Size) : col == 2 ? string.Compare(a.Type, b.Type, StringComparison.OrdinalIgnoreCase) : col == 3 ? a.Date.CompareTo(b.Date) : 0;
                if (r == 0) r = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return desc ? -r : r;
            }
        }

        // ---- status bar ----
        void UpdateStatus()
        {
            int n = list.SelectedItems.Count;
            long size = 0;
            var items = n > 0 ? list.SelectedItems.Cast<ListViewItem>() : list.Items.Cast<ListViewItem>();
            foreach (var it in items) { var e = (Entry)it.Tag; if (e.Kind == Kind.File) size += e.Size; }
            statusLeft.Text = n > 0 ? n + " object(s) selected" : list.Items.Count + " object(s)" + (IsFolderLocation && Prefs.Get("ShowHidden", false) == false ? "" : "");
            if (IsFolderLocation)
            {
                string free = "";
                try { var d = new DriveInfo(Path.GetPathRoot(location)); if (d.IsReady) free = " (Disk free space: " + FileOps.Size(d.AvailableFreeSpace) + ")"; } catch { }
                statusRight.Text = FileOps.Size(size) + (n == 0 ? free : "");
            }
            else statusRight.Text = "";
        }

        // ---- the address box ----
        class AddrItem { public string Path, Text, Icon; public int Indent; public override string ToString() { return Text; } }

        void FillAddress()
        {
            address.Items.Clear();
            address.Items.Add(new AddrItem { Path = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Text = "Desktop", Icon = "computer", Indent = 0 });
            address.Items.Add(new AddrItem { Path = Shell.MyComputer, Text = "My Computer", Icon = "computer", Indent = 1 });
            string root = IsFolderLocation ? Path.GetPathRoot(location) : null;
            foreach (var d in DriveInfo.GetDrives())
            {
                address.Items.Add(new AddrItem { Path = d.Name, Text = DriveLabel(d), Icon = DriveIcon(d), Indent = 2 });
                if (root != null && string.Equals(d.Name, root, StringComparison.OrdinalIgnoreCase) && location.Length > 3)
                {
                    var parts = location.Substring(3).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
                    string acc = d.Name;
                    for (int i = 0; i < parts.Length; i++)
                    {
                        acc = Path.Combine(acc, parts[i]);
                        address.Items.Add(new AddrItem { Path = acc, Text = parts[i], Icon = i == parts.Length - 1 ? "folderopen" : "folder", Indent = 3 + i });
                    }
                }
            }
            address.Items.Add(new AddrItem { Path = Shell.ControlPanel, Text = "Control Panel", Icon = "control", Indent = 2 });
            address.Items.Add(new AddrItem { Path = Shell.RecycleBin, Text = "Recycle Bin", Icon = "recycle", Indent = 1 });
            AddrItem cur = null;
            foreach (AddrItem it in address.Items) if (string.Equals(it.Path.TrimEnd('\\'), location.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) cur = it;
            if (cur != null) address.SelectedItem = cur;
            address.Text = location.StartsWith("::") ? TitleFor(location) : location;
        }

        void AddressDrawItem(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0) return;
            var it = (AddrItem)address.Items[e.Index];
            bool edit = (e.State & DrawItemState.ComboBoxEdit) != 0;
            int x = e.Bounds.X + Look.P(2) + (edit ? 0 : it.Indent * Look.P(10));
            var img = Icons.Get(it.Icon, false);
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            e.Graphics.DrawImage(img, new Rectangle(x, e.Bounds.Y + (e.Bounds.Height - img.Height) / 2, img.Width, img.Height));
            bool sel = (e.State & DrawItemState.Selected) != 0;
            Text95.Draw(e.Graphics, edit && location != null && !location.StartsWith("::") ? location : it.Text, Look.UI, sel ? Color.White : Color.Black, new Rectangle(x + img.Width + Look.P(3), e.Bounds.Y, e.Bounds.Width, e.Bounds.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        // ---- the folder tree ----
        void BuildTree()
        {
            tree.Nodes.Clear();
            var desk = Node("Desktop", "computer", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            var comp = Node("My Computer", "computer", Shell.MyComputer);
            foreach (var d in DriveInfo.GetDrives())
            {
                var n = Node(DriveLabel(d), DriveIcon(d), d.Name);
                n.Nodes.Add(new TreeNode("...") { Tag = null });
                comp.Nodes.Add(n);
            }
            comp.Nodes.Add(Node("Control Panel", "control", Shell.ControlPanel));
            desk.Nodes.Add(comp);
            var docs = Node("My Documents", "documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            docs.Nodes.Add(new TreeNode("..."));
            desk.Nodes.Add(docs);
            desk.Nodes.Add(Node("Recycle Bin", "recycle", Shell.RecycleBin));
            tree.Nodes.Add(desk);
            desk.Expand(); comp.Expand();
        }
        TreeNode Node(string text, string icon, string path)
        {
            string key = Retro(icon);
            string open = icon == "folder" ? Retro("folderopen") : key;
            return new TreeNode(text) { Tag = path, ImageKey = key, SelectedImageKey = open };
        }
        void TreeBeforeExpand(object sender, TreeViewCancelEventArgs e)
        {
            var n = e.Node;
            if (n.Nodes.Count != 1 || n.Nodes[0].Tag != null || n.Nodes[0].Text != "...") return;
            n.Nodes.Clear();
            string path = n.Tag as string;
            if (path == null || path.StartsWith("::")) return;
            try
            {
                bool hidden = Prefs.Get("ShowHidden", false);
                foreach (var d in new DirectoryInfo(path).GetDirectories().OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (!hidden && (d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    var c = Node(d.Name, "folder", d.FullName);
                    bool hasSub = false;
                    try { hasSub = Directory.EnumerateDirectories(d.FullName).Any(); } catch { }
                    if (hasSub) c.Nodes.Add(new TreeNode("..."));
                    n.Nodes.Add(c);
                }
            }
            catch { }
        }
        void SyncTree()
        {
            syncingTree = true;
            try
            {
                TreeNode found = FindNode(tree.Nodes, location);
                if (found == null && IsFolderLocation)
                {
                    // open the path from its drive down
                    TreeNode cur = FindNode(tree.Nodes, Path.GetPathRoot(location));
                    if (cur != null)
                    {
                        string acc = Path.GetPathRoot(location);
                        foreach (var part in location.Substring(acc.Length).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            cur.Expand();
                            acc = Path.Combine(acc, part);
                            TreeNode next = null;
                            foreach (TreeNode c in cur.Nodes) if (c.Tag is string && string.Equals((string)c.Tag, acc, StringComparison.OrdinalIgnoreCase)) next = c;
                            if (next == null) break;
                            cur = next;
                        }
                        found = cur;
                    }
                }
                if (found != null) { tree.SelectedNode = found; found.EnsureVisible(); }
            }
            finally { syncingTree = false; }
        }
        static TreeNode FindNode(TreeNodeCollection nodes, string path)
        {
            foreach (TreeNode n in nodes)
            {
                if (n.Tag is string && string.Equals(((string)n.Tag).TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return n;
                var f = FindNode(n.Nodes, path);
                if (f != null) return f;
            }
            return null;
        }

        // ---- doing things ----
        List<string> SelectedPaths()
        {
            var r = new List<string>();
            foreach (ListViewItem it in list.SelectedItems)
            {
                var e = (Entry)it.Tag;
                if ((e.Kind == Kind.File || e.Kind == Kind.Folder) && e.Path != null) r.Add(e.Path);
            }
            return r;
        }

        void OpenSelected()
        {
            var sel = list.SelectedItems.Cast<ListViewItem>().Select(i => (Entry)i.Tag).ToList();
            if (sel.Count == 0) return;
            foreach (var e in sel)
            {
                switch (e.Kind)
                {
                    case Kind.Drive:
                    case Kind.Folder:
                        if (sel.Count == 1) { Navigate(e.Path, true); return; }
                        Shell.OpenExplorer(e.Path, false); break;
                    case Kind.Special:
                        if (e.Run != null) e.Run();
                        else if (sel.Count == 1) { Navigate(e.Path, true); return; }
                        break;
                    case Kind.Applet: if (e.Run != null) e.Run(); break;
                    case Kind.Recycled: Dialogs.Message(this, "To use this file, first drag it out of the Recycle Bin, or choose Restore from the File menu.", e.Name, "info"); break;
                    default: Shell.OpenFile(e.Path); break;
                }
            }
        }

        void ShowProperties()
        {
            var paths = SelectedPaths();
            if (paths.Count > 0) { Dialogs.Properties(this, paths); return; }
            if (list.SelectedItems.Count == 1)
            {
                var e = (Entry)list.SelectedItems[0].Tag;
                if (e.Kind == Kind.Drive) { Dialogs.Properties(this, new List<string> { e.Path }); return; }
            }
            if (IsFolderLocation) Dialogs.Properties(this, new List<string> { location });
            else if (location == Shell.MyComputer) { if (SystemApps.On) Shell.RunApp("system", ""); else Shell.Launch("control.exe", "sysdm.cpl"); }
        }

        void DeleteSelected(bool permanent)
        {
            if (location == Shell.RecycleBin) { RecycleVerb("delete"); return; }
            var p = SelectedPaths();
            if (p.Count > 0 && FileOps.Delete(p, this, permanent)) RefreshView(false);
        }

        void PasteHere()
        {
            if (!IsFolderLocation) return;
            FileOps.Paste(location, this);
            RefreshView(true);
        }
        void PasteShortcut()
        {
            if (!IsFolderLocation) return;
            try
            {
                foreach (var f in Clipboard.GetFileDropList())
                    FileOps.CreateShortcut(f, FileOps.UniqueName(location, "Shortcut to " + Path.GetFileNameWithoutExtension(f), ".lnk"));
            }
            catch { }
            RefreshView(true);
        }

        void RecycleVerb(string verb)
        {
            foreach (ListViewItem it in list.SelectedItems)
            {
                var e = (Entry)it.Tag;
                if (e.Com != null) try { Com.Call(e.Com, "InvokeVerb", verb); } catch (Exception ex) { Program.Log(ex); }
            }
            RefreshView(false);
        }
        void EmptyRecycleBin()
        {
            try { if (Native.SHEmptyRecycleBin(Handle, null, 4) == 0) Sounds.Play("recycle"); } catch { }
            RefreshView(false);
        }

        void BeginRename()
        {
            if (list.SelectedItems.Count != 1) return;
            var e = (Entry)list.SelectedItems[0].Tag;
            if (e.Kind != Kind.File && e.Kind != Kind.Folder) return;
            list.LabelEdit = true;
            list.SelectedItems[0].BeginEdit();
        }
        void ListAfterLabelEdit(object sender, LabelEditEventArgs e)
        {
            list.LabelEdit = false;
            if (e.Label == null) return;
            var it = list.Items[e.Item];
            var en = (Entry)it.Tag;
            string name = e.Label;
            string ext = Path.GetExtension(en.Path);
            if (en.Kind == Kind.File && (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || ext.Equals(".url", StringComparison.OrdinalIgnoreCase) || (Prefs.Get("HideExt", false) && Path.GetExtension(name) == ""))) name += ext;
            string dest = FileOps.Rename(en.Path, name, this);
            if (dest == null) { e.CancelEdit = true; return; }
            en.Path = dest; en.Name = e.Label;
        }
        void SelectPath(string path, bool rename)
        {
            foreach (ListViewItem it in list.Items)
            {
                var e = (Entry)it.Tag;
                it.Selected = e.Path != null && string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase);
                if (it.Selected) { it.Focused = true; it.EnsureVisible(); }
            }
            if (rename) BeginRename();
        }

        void ListKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && e.Alt) { ShowProperties(); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Enter) { OpenSelected(); e.Handled = true; }
            else if (e.KeyCode == Keys.Back || (e.Alt && e.KeyCode == Keys.Up)) { Up(); e.Handled = true; }
            else if (e.Alt && e.KeyCode == Keys.Left) { if (back.Count > 0) Navigate(back.Pop(), false); e.Handled = true; }
            else if (e.KeyCode == Keys.Delete) { DeleteSelected(e.Shift); e.Handled = true; }
            else if (e.KeyCode == Keys.F2) { BeginRename(); e.Handled = true; }
            else if (e.KeyCode == Keys.F5) { RefreshView(false); e.Handled = true; }
        }

        void ListMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            var hit = list.GetItemAt(e.X, e.Y);
            var at = list.PointToScreen(e.Location);
            if (hit != null)
            {
                if (!hit.Selected) { list.SelectedItems.Clear(); hit.Selected = true; }
                var en = (Entry)hit.Tag;
                if (en.Kind == Kind.File || en.Kind == Kind.Folder) { FileOps.ItemMenu(SelectedPaths(), this, () => RefreshView(true), BeginRename).Show(at); return; }
                var m = Taskbar.NewMenu();
                m.Items.Add(new ToolStripMenuItem("&Open", null, delegate { OpenSelected(); }) { Font = Look.Bold });
                if (en.Kind == Kind.Drive)
                {
                    string drive = en.Path;
                    m.Items.Add(new ToolStripMenuItem("&Explore", null, delegate { Shell.OpenExplorer(drive, true); }));
                    m.Items.Add(new ToolStripMenuItem("&Find...", null, delegate { Shell.RunApp("find", drive); }));
                    m.Items.Add(new ToolStripSeparator());
                    m.Items.Add(new ToolStripMenuItem("&Paste", null, delegate { FileOps.Paste(drive, this); }) { Enabled = FileOps.CanPaste });
                    m.Items.Add(new ToolStripSeparator());
                    m.Items.Add(new ToolStripMenuItem("P&roperties", null, delegate { Dialogs.Properties(this, new List<string> { drive }); }));
                }
                if (en.Kind == Kind.Recycled)
                {
                    m.Items.Clear();
                    m.Items.Add(new ToolStripMenuItem("R&estore", null, delegate { RecycleVerb("undelete"); }) { Font = Look.Bold });
                    m.Items.Add(new ToolStripSeparator());
                    m.Items.Add(new ToolStripMenuItem("&Delete", null, delegate { RecycleVerb("delete"); }));
                }
                m.Show(at);
                return;
            }
            // empty space
            var bg = Taskbar.NewMenu();
            var view = new ToolStripMenuItem("&View"); view.DropDown.Renderer = Look.Renderer;
            foreach (var v in new[] { new { V = View.LargeIcon, T = "Lar&ge Icons" }, new { V = View.SmallIcon, T = "S&mall Icons" }, new { V = View.List, T = "&List" }, new { V = View.Details, T = "&Details" } })
            {
                var vv = v.V;
                view.DropDownItems.Add(new ToolStripMenuItem(v.T, null, delegate { SetView(vv); }) { Checked = list.View == vv, Tag = "radio" });
            }
            bg.Items.Add(view);
            bg.Items.Add(new ToolStripSeparator());
            var arrange = new ToolStripMenuItem("Arrange &Icons"); arrange.DropDown.Renderer = Look.Renderer;
            string[] by = { "by &Name", "by &Type", "by Si&ze", "by &Date" }; int[] col = { 0, 2, 1, 3 };
            for (int i = 0; i < by.Length; i++) { int c = col[i]; arrange.DropDownItems.Add(new ToolStripMenuItem(by[i], null, delegate { sortColumn = c; sortDesc = false; Sort(); })); }
            bg.Items.Add(arrange);
            bg.Items.Add(new ToolStripMenuItem("Line &up Icons", null, delegate { list.ArrangeIcons(ListViewAlignment.SnapToGrid); }));
            bg.Items.Add(new ToolStripMenuItem("R&efresh", null, delegate { RefreshView(false); }));
            if (IsFolderLocation)
            {
                bg.Items.Add(new ToolStripSeparator());
                bg.Items.Add(new ToolStripMenuItem("&Paste", null, delegate { PasteHere(); }) { Enabled = FileOps.CanPaste });
                bg.Items.Add(new ToolStripMenuItem("Paste &Shortcut", null, delegate { PasteShortcut(); }) { Enabled = FileOps.CanPaste });
                bg.Items.Add(new ToolStripSeparator());
                bg.Items.Add(FileOps.NewMenu(location, this, p => { RefreshView(true); SelectPath(p, true); }));
                bg.Items.Add(new ToolStripSeparator());
                bg.Items.Add(new ToolStripMenuItem("P&roperties", null, delegate { Dialogs.Properties(this, new List<string> { location }); }));
            }
            else if (location == Shell.RecycleBin)
            {
                bg.Items.Add(new ToolStripSeparator());
                bg.Items.Add(new ToolStripMenuItem("Empty Recycle &Bin", null, delegate { EmptyRecycleBin(); }));
            }
            bg.Show(at);
        }

        // ---- drag and drop ----
        void ListItemDrag(object sender, ItemDragEventArgs e)
        {
            var paths = SelectedPaths();
            if (paths.Count == 0) return;
            var data = new DataObject(DataFormats.FileDrop, paths.ToArray());
            list.DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
            BeginInvoke((MethodInvoker)delegate { RefreshView(true); });
        }

        string DropTarget(int x, int y)
        {
            var p = list.PointToClient(new Point(x, y));
            var it = list.GetItemAt(p.X, p.Y);
            if (it != null)
            {
                var e = (Entry)it.Tag;
                if (e.Kind == Kind.Folder || e.Kind == Kind.Drive) return e.Path;
                if (e.Kind == Kind.Special && e.Path != null && !e.Path.StartsWith("::")) return e.Path;
            }
            if (location == Shell.RecycleBin) return Shell.RecycleBin;
            return IsFolderLocation ? location : null;
        }

        void ListDragOver(object sender, DragEventArgs e)
        {
            string target = DropTarget(e.X, e.Y);
            if (target == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effect = DragDropEffects.None; return; }
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (target == Shell.RecycleBin) { e.Effect = DragDropEffects.Move; return; }
            if (files.Any(f => string.Equals(f.TrimEnd('\\'), target.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) { e.Effect = DragDropEffects.None; return; }
            bool sameDrive = files.Length > 0 && string.Equals(Path.GetPathRoot(files[0]), Path.GetPathRoot(target), StringComparison.OrdinalIgnoreCase);
            if ((e.KeyState & 8) != 0) e.Effect = DragDropEffects.Copy;            // Ctrl
            else if ((e.KeyState & 4) != 0) e.Effect = DragDropEffects.Move;       // Shift
            else e.Effect = sameDrive ? DragDropEffects.Move : DragDropEffects.Copy;
            if ((e.AllowedEffect & e.Effect) == 0) e.Effect = DragDropEffects.Copy & e.AllowedEffect;
            // highlight the folder under the mouse
            var p = list.PointToClient(new Point(e.X, e.Y));
            var it = list.GetItemAt(p.X, p.Y);
            foreach (ListViewItem i in list.Items) if (i != it && i.Selected && dropHighlight == i) i.Selected = false;
            dropHighlight = null;
        }
        ListViewItem dropHighlight;

        void ListDragDrop(object sender, DragEventArgs e)
        {
            string target = DropTarget(e.X, e.Y);
            if (target == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var files = ((string[])e.Data.GetData(DataFormats.FileDrop)).ToList();
            if (target == Shell.RecycleBin) { FileOps.Delete(files, this, false); RefreshView(false); return; }
            FileOps.Transfer(files, target, e.Effect == DragDropEffects.Move, this);
            RefreshView(true);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.F5) { RefreshView(false); e.Handled = true; }
            if (e.KeyCode == Keys.F4 && !e.Alt && toolbar.Visible) { address.Focus(); address.DroppedDown = true; e.Handled = true; }
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); list.Focus(); if (list.Items.Count > 0) list.Items[0].Focused = true; }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            watcher.EnableRaisingEvents = false; watcher.Dispose();
            base.OnFormClosed(e);
        }
    }
}
