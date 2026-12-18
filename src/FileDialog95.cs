// Retro95 - the 1995 Open and Save As boxes: "Look in" with the folder chain, Up One Level, Create New Folder,
// List and Details, the files, "File name" and "Files of type". Every Retro95 program uses these.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Retro95
{
    /// <summary>Works like Windows Forms' OpenFileDialog/SaveFileDialog (Title, Filter, FilterIndex, FileName,
    /// InitialDirectory, ShowDialog), but shows the 1995 box.</summary>
    internal class FileDialog95 : IDisposable
    {
        public string Title, Filter = "All Files (*.*)|*.*", FileName = "", InitialDirectory;
        public int FilterIndex = 1;
        public bool Save;
        public string DefaultExt;

        public DialogResult ShowDialog() { return ShowDialog(null); }
        public DialogResult ShowDialog(IWin32Window owner)
        {
            using (var box = new FileBox(this))
            {
                var r = box.ShowDialog(owner);
                return r;
            }
        }
        public void Dispose() { }

        /// <summary>The last folder used, so the next box opens there.</summary>
        internal static string LastFolder
        {
            get { string f = Prefs.Get("LastFileFolder", ""); return Directory.Exists(f) ? f : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); }
            set { Prefs.Set("LastFileFolder", value); }
        }
    }
    internal class OpenFile95 : FileDialog95 { public OpenFile95() { Title = "Open"; } }
    internal class SaveFile95 : FileDialog95 { public SaveFile95() { Title = "Save As"; Save = true; } }

    internal class FileBox : Window95
    {
        const string Computer = "::computer";
        readonly FileDialog95 opts;
        readonly ComboBox lookIn, types, nameBox;
        readonly ListView list;
        readonly ImageList icons = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(Look.P(16), Look.P(16)) };
        readonly List<string[]> filters = new List<string[]>();   // name, patterns
        string folder;
        bool filling;

        class Place { public string Name, Path, Icon; public int Indent; public override string ToString() { return Name; } }

        public FileBox(FileDialog95 o)
        {
            opts = o;
            Text = string.IsNullOrEmpty(o.Title) ? (o.Save ? "Save As" : "Open") : o.Title;
            IconName = o.Save ? "save" : "open";
            MakeDialog();
            HasHelp = true;
            SetInnerSize(Look.P(420), Look.P(232));
            var r = Inner;
            int x = r.X + Look.P(8), y = r.Y + Look.P(8);
            Controls.Add(new Label { Text = o.Save ? "Save &in:" : "Look &in:", Font = Look.UI, Location = new Point(x, y + Look.P(4)), AutoSize = true });
            lookIn = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = Look.P(16),
                Location = new Point(x + Look.P(58), y), Width = Look.P(226), MaxDropDownItems = 14 };
            lookIn.DrawItem += DrawPlace;
            lookIn.SelectionChangeCommitted += delegate { var p = lookIn.SelectedItem as Place; if (p != null) Go(p.Path); };
            Controls.Add(lookIn);
            int bx = lookIn.Right + Look.P(8);
            var tools = new[] {
                new { I = "up", T = "Up One Level", A = (Action)Up },
                new { I = "newfolder", T = "Create New Folder", A = (Action)NewFolder },
                new { I = "vlist", T = "List", A = (Action)delegate { list.View = View.List; } },
                new { I = "vdetails", T = "Details", A = (Action)delegate { list.View = View.Details; } } };
            var tip = new ToolTip();
            foreach (var t in tools)
            {
                var act = t.A;
                var b = new Button { Image = Icons.Get(t.I, false), Size = new Size(Look.P(23), Look.P(22)), Location = new Point(bx, y - Look.P(1)), FlatStyle = FlatStyle.Standard, BackColor = Look.Face, UseVisualStyleBackColor = false, TabStop = false };
                b.Click += delegate { act(); };
                tip.SetToolTip(b, t.T);
                Controls.Add(b);
                bx += b.Width + (t.I == "newfolder" ? Look.P(6) : 0);
            }
            y += Look.P(30);
            list = new ListView { View = View.List, Font = Look.UI, SmallImageList = icons, Location = new Point(x, y), Size = new Size(r.Width - Look.P(16), Look.P(118)),
                BorderStyle = BorderStyle.Fixed3D, HideSelection = false, MultiSelect = false, LabelEdit = true, FullRowSelect = true };
            list.Columns.Add("Name", Look.P(170)); list.Columns.Add("Size", Look.P(70), HorizontalAlignment.Right); list.Columns.Add("Type", Look.P(100)); list.Columns.Add("Modified", Look.P(110));
            list.HandleCreated += delegate { Native.Classic(list.Handle); };
            list.ItemActivate += delegate { Activate2(); };
            list.SelectedIndexChanged += delegate
            {
                if (list.SelectedItems.Count == 1 && !((bool)((object[])list.SelectedItems[0].Tag)[1])) nameBox.Text = list.SelectedItems[0].Text;
            };
            list.AfterLabelEdit += (s, e) =>
            {
                if (e.Label == null) return;
                string from = (string)((object[])list.Items[e.Item].Tag)[0];
                try
                {
                    string to = Path.Combine(Path.GetDirectoryName(from), e.Label);
                    if (Directory.Exists(from)) Directory.Move(from, to); else File.Move(from, to);
                    ((object[])list.Items[e.Item].Tag)[0] = to;
                }
                catch (Exception ex) { e.CancelEdit = true; Dialogs.Message(this, ex.Message, "Error Renaming File", "error"); }
            };
            Controls.Add(list);
            y = list.Bottom + Look.P(10);
            int lw = Look.P(80), fx = x + lw, fw = Look.P(232);
            Controls.Add(new Label { Text = "File &name:", Font = Look.UI, Location = new Point(x, y + Look.P(4)), AutoSize = true });
            nameBox = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDown, Location = new Point(fx, y), Width = fw };
            foreach (var recent in Prefs.Get("RecentFileNames", "").Split('|')) if (recent.Length > 0) nameBox.Items.Add(recent);
            Controls.Add(nameBox);
            var ok = new Button95(o.Save ? "&Save" : "&Open", delegate { Accept(); }) { Location = new Point(r.Right - Look.P(83), y - Look.P(1)) };
            Controls.Add(ok);
            y += Look.P(28);
            Controls.Add(new Label { Text = o.Save ? "Save as &type:" : "Files of &type:", Font = Look.UI, Location = new Point(x, y + Look.P(4)), AutoSize = true });
            types = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(fx, y), Width = fw };
            var parts = (o.Filter ?? "All Files (*.*)|*.*").Split('|');
            for (int i = 0; i + 1 < parts.Length; i += 2) { filters.Add(new[] { parts[i], parts[i + 1] }); types.Items.Add(parts[i]); }
            if (types.Items.Count > 0) types.SelectedIndex = Math.Max(0, Math.Min(types.Items.Count - 1, o.FilterIndex - 1));
            types.SelectedIndexChanged += delegate { if (!filling) Fill(); };
            Controls.Add(types);
            var cancel = new Button95("Cancel", delegate { DialogResult = DialogResult.Cancel; Close(); }) { Location = new Point(r.Right - Look.P(83), y - Look.P(1)) };
            Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;

            string start = o.InitialDirectory;
            string fn = o.FileName ?? "";
            if (fn.Length > 0 && Path.IsPathRooted(fn)) { start = Path.GetDirectoryName(fn); fn = Path.GetFileName(fn); }
            if (string.IsNullOrEmpty(start) || !Directory.Exists(start)) start = FileDialog95.LastFolder;
            nameBox.Text = fn.Length > 0 ? fn : (o.Save ? "" : Pattern.Split(';')[0]);
            Go(start);
            CenterOn(null);
            Shown += delegate { nameBox.Focus(); nameBox.SelectAll(); };
        }

        string Pattern { get { return types.SelectedIndex >= 0 ? filters[types.SelectedIndex][1] : "*.*"; } }

        // ---- the Look in list: Desktop, My Computer, the drives, and the way down to this folder ----
        static string DesktopPath { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }

        void FillPlaces()
        {
            filling = true;
            lookIn.Items.Clear();
            Place pick = null;
            var desk = new Place { Name = "Desktop", Path = DesktopPath, Icon = "computer", Indent = 0 };
            lookIn.Items.Add(desk);
            var comp = new Place { Name = "My Computer", Path = Computer, Icon = "computer", Indent = 1 };
            lookIn.Items.Add(comp);
            if (folder == Computer) pick = comp;
            if (string.Equals(folder, DesktopPath, StringComparison.OrdinalIgnoreCase)) pick = desk;
            foreach (var d in Drives())
            {
                var dp = new Place { Name = d.Item2, Path = d.Item1, Icon = d.Item3, Indent = 2 };
                lookIn.Items.Add(dp);
                if (folder != Computer && pick == null && folder.StartsWith(d.Item1, StringComparison.OrdinalIgnoreCase))
                {
                    // the folders on the way down from the drive
                    var chain = new List<string>();
                    for (var di = new DirectoryInfo(folder); di != null && di.FullName.Length > d.Item1.Length; di = di.Parent) chain.Insert(0, di.FullName);
                    int ind = 3;
                    Place last = dp;
                    foreach (var c in chain) { last = new Place { Name = Path.GetFileName(c), Path = c, Icon = "folderopen", Indent = ind++ }; lookIn.Items.Add(last); }
                    pick = last;
                }
            }
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            lookIn.Items.Add(new Place { Name = "My Documents", Path = docs, Icon = "documents", Indent = 1 });
            lookIn.SelectedItem = pick ?? desk;
            filling = false;
        }

        static IEnumerable<Tuple<string, string, string>> Drives()
        {
            DriveInfo[] all;
            try { all = DriveInfo.GetDrives(); } catch { yield break; }
            foreach (var d in all)
            {
                string label = "";
                try { if (d.IsReady) label = d.VolumeLabel; } catch { }
                string icon = d.DriveType == DriveType.CDRom ? "cdrom" : d.DriveType == DriveType.Removable ? "floppy" : d.DriveType == DriveType.Network ? "netdrive" : "drive";
                string root = d.Name;
                string shown = Native.IsWindows ? (string.IsNullOrEmpty(label) ? "" : label + " ") + "(" + root.TrimEnd('\\') + ")" : root;
                yield return Tuple.Create(root, shown, icon);
            }
        }

        void DrawPlace(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0) return;
            var p = (Place)lookIn.Items[e.Index];
            bool inBox = (e.State & DrawItemState.ComboBoxEdit) != 0;
            int x = e.Bounds.X + Look.P(2) + (inBox ? 0 : p.Indent * Look.P(10));
            var img = Icons.Get(p.Icon, false);
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            e.Graphics.DrawImage(img, new Rectangle(x, e.Bounds.Y + (e.Bounds.Height - Look.P(16)) / 2, Look.P(16), Look.P(16)));
            bool sel = (e.State & DrawItemState.Selected) != 0;
            Look.Text(e.Graphics, p.Name, Look.UI, sel ? Color.White : Color.Black, new Rectangle(x + Look.P(20), e.Bounds.Y, e.Bounds.Width - x - Look.P(20), e.Bounds.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        // ---- the files ----
        void Go(string where)
        {
            if (where != Computer && !Directory.Exists(where)) return;
            folder = where;
            FillPlaces();
            Fill();
        }

        void Fill()
        {
            list.BeginUpdate();
            list.Items.Clear();
            icons.Images.Clear();
            Action<string, string, bool, string, string, string> add = (name, path, dir, icon, size, type) =>
            {
                if (!icons.Images.ContainsKey(icon)) icons.Images.Add(icon, Icons.Get(icon.StartsWith("f:") ? "blank" : icon, false));
                var it = new ListViewItem(name, icon) { Tag = new object[] { path, dir } };
                it.SubItems.Add(size); it.SubItems.Add(type);
                string mod = "";
                try { if (path != Computer && path.Length > 3) mod = (dir ? Directory.GetLastWriteTime(path) : File.GetLastWriteTime(path)).ToString("g"); } catch { }
                it.SubItems.Add(mod);
                list.Items.Add(it);
            };
            if (folder == Computer)
            {
                foreach (var d in Drives()) add(d.Item2, d.Item1, true, d.Item3, "", "Disk");
            }
            else
            {
                if (string.Equals(folder, DesktopPath, StringComparison.OrdinalIgnoreCase)) add("My Computer", Computer, true, "computer", "", "System Folder");
                try
                {
                    var dirs = Directory.GetDirectories(folder).ToList(); dirs.Sort(StringComparer.OrdinalIgnoreCase);
                    foreach (var d in dirs)
                    {
                        try { if ((new DirectoryInfo(d).Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue; } catch { continue; }
                        add(Path.GetFileName(d), d, true, "folder", "", "Folder");
                    }
                    var pats = Pattern.Split(';').Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
                    var files = new List<string>();
                    foreach (var pat in pats) try { files.AddRange(Directory.GetFiles(folder, pat)); } catch { }
                    files = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList(); files.Sort(StringComparer.OrdinalIgnoreCase);
                    foreach (var f in files)
                    {
                        var fi = new FileInfo(f);
                        if ((fi.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        string key = "x:" + fi.Extension.ToLowerInvariant();
                        if (!icons.Images.ContainsKey(key))
                        {
                            Image img = Icons.Era(Native.ShellIcon("x" + fi.Extension, false, true), 16) ?? Icons.Get(fi.Extension.Length > 0 ? "document" : "blank", false);
                            icons.Images.Add(key, img);
                        }
                        var it = new ListViewItem(fi.Name, key) { Tag = new object[] { f, false } };
                        it.SubItems.Add(FileOps.Size(fi.Length)); it.SubItems.Add(fi.Extension.TrimStart('.').ToUpperInvariant() + " File"); it.SubItems.Add(fi.LastWriteTime.ToString("g"));
                        list.Items.Add(it);
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
            }
            list.EndUpdate();
        }

        void Up()
        {
            if (folder == Computer) { Go(DesktopPath); return; }
            if (string.Equals(folder, DesktopPath, StringComparison.OrdinalIgnoreCase)) return;
            var parent = Directory.GetParent(folder);
            Go(parent == null ? Computer : parent.FullName);
        }

        void NewFolder()
        {
            if (folder == Computer) return;
            string name = "New Folder"; int n = 2;
            while (Directory.Exists(Path.Combine(folder, name))) name = "New Folder (" + n++ + ")";
            try
            {
                Directory.CreateDirectory(Path.Combine(folder, name));
                Fill();
                foreach (ListViewItem it in list.Items) if (it.Text == name) { it.Selected = true; it.BeginEdit(); break; }
            }
            catch (Exception ex) { Dialogs.Message(this, ex.Message, "Create New Folder", "error"); }
        }

        void Activate2()
        {
            if (list.SelectedItems.Count == 0) return;
            var tag = (object[])list.SelectedItems[0].Tag;
            if ((bool)tag[1]) Go((string)tag[0]);
            else { nameBox.Text = list.SelectedItems[0].Text; Accept(); }
        }

        void Accept()
        {
            string t = nameBox.Text.Trim().Trim('"');
            if (t.Length == 0)
            {
                if (list.SelectedItems.Count == 1 && (bool)((object[])list.SelectedItems[0].Tag)[1]) Activate2();
                return;
            }
            // a pattern changes what is shown
            if (t.Contains("*") || t.Contains("?"))
            {
                filters.Add(new[] { t, t }); filling = true; types.Items.Add(t); types.SelectedIndex = types.Items.Count - 1; filling = false;
                Fill(); return;
            }
            string full = folder == Computer || Path.IsPathRooted(t) ? t : Path.Combine(folder, t);
            if (Directory.Exists(full)) { Go(Path.GetFullPath(full)); nameBox.Text = ""; return; }
            if (opts.Save)
            {
                if (Path.GetExtension(full).Length == 0)
                {
                    string ext = opts.DefaultExt;
                    if (string.IsNullOrEmpty(ext)) { var first = Pattern.Split(';')[0]; if (first.StartsWith("*.") && !first.Contains("*.*")) ext = first.Substring(2); }
                    if (!string.IsNullOrEmpty(ext)) full += "." + ext.TrimStart('.');
                }
                string dir = Path.GetDirectoryName(full);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { Dialogs.Message(this, "The folder " + dir + " doesn't exist.", Text, "warning"); return; }
                if (File.Exists(full) && !Dialogs.YesNo(this, Path.GetFileName(full) + " already exists.\nDo you want to replace it?", Text, "warning")) return;
            }
            else if (!File.Exists(full))
            {
                Dialogs.Message(this, Path.GetFileName(full) + "\nFile not found.\nPlease verify the correct filename was given.", Text, "warning");
                return;
            }
            opts.FileName = full;
            opts.FilterIndex = Math.Min(types.SelectedIndex, opts.Filter.Split('|').Length / 2 - 1) + 1;
            try { FileDialog95.LastFolder = Path.GetDirectoryName(full); } catch { }
            var recent = new List<string> { Path.GetFileName(full) };
            foreach (var x in Prefs.Get("RecentFileNames", "").Split('|')) if (x.Length > 0 && !recent.Contains(x) && recent.Count < 10) recent.Add(x);
            Prefs.Set("RecentFileNames", string.Join("|", recent.ToArray()));
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnHelpButtonClicked(System.ComponentModel.CancelEventArgs e) { Dialogs.HelpTopics(this); }
    }
}
