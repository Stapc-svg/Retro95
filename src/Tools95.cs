// Retro95 - Run, Find: All Files, and Display Properties.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Retro95
{
    // ---------------- Run ----------------
    internal class RunDialog : Window95
    {
        readonly ComboBox box;
        public RunDialog()
        {
            Text = "Run";
            MakeDialog();
            ShowInTaskbar = true;
            IconName = "run";
            SetInnerSize(Look.P(350), Look.P(130));
            var inner = Inner;
            Controls.Add(new PictureBox { Image = Icons.Get("run", true), Location = new Point(inner.X + Look.P(12), inner.Y + Look.P(14)), Size = new Size(Look.P(32), Look.P(32)) });
            Controls.Add(new Label { Text = "Type the name of a program, folder, or document, and Windows will open it for you.", Font = Look.UI, Location = new Point(inner.X + Look.P(56), inner.Y + Look.P(14)), Size = new Size(inner.Width - Look.P(66), Look.P(32)) });
            Controls.Add(new Label { Text = "&Open:", Font = Look.UI, Location = new Point(inner.X + Look.P(12), inner.Y + Look.P(62)), AutoSize = true });
            box = new ComboBox { Font = Look.UI, Location = new Point(inner.X + Look.P(56), inner.Y + Look.P(58)), Width = inner.Width - Look.P(66), DropDownStyle = ComboBoxStyle.DropDown };
            foreach (var s in Prefs.Get("RunMRU", "").Split('|')) if (s.Length > 0) box.Items.Add(s);
            if (box.Items.Count > 0) box.Text = (string)box.Items[0];
            Controls.Add(box);
            var ok = new Button95("OK", delegate { if (Go(box.Text)) Close(); }) { Location = new Point(inner.Right - Look.P(247), inner.Bottom - Look.P(33)) };
            var cancel = new Button95("Cancel", delegate { Close(); }) { Location = new Point(inner.Right - Look.P(166), inner.Bottom - Look.P(33)) };
            var browse = new Button95("&Browse...", delegate
            {
                using (var d = new OpenFile95 { Title = "Browse", Filter = "Programs|*.exe;*.com;*.bat;*.cmd;*.lnk|All Files|*.*" })
                    if (d.ShowDialog(this) == DialogResult.OK) box.Text = d.FileName.Contains(" ") ? "\"" + d.FileName + "\"" : d.FileName;
            }) { Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(33)) };
            Controls.AddRange(new Control[] { ok, cancel, browse });
            AcceptButton = ok; CancelButton = cancel;
            var wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.X + Look.P(6), wa.Bottom - Height - Look.P(6));
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); box.Focus(); box.SelectAll(); }

        bool Go(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return false;
            var mru = new List<string> { text };
            foreach (var s in Prefs.Get("RunMRU", "").Split('|')) if (s.Length > 0 && !s.Equals(text, StringComparison.OrdinalIgnoreCase) && mru.Count < 12) mru.Add(s);
            Prefs.Set("RunMRU", string.Join("|", mru));

            string file, args;
            Split(text, out file, out args);
            // Windows' own settings names ("main.cpl", "control mmsys.cpl", "ms-settings:printers") open the 1995 windows
            if (Settings95.OpenClassic(text)) return true;
            if (Prefs.Get("IEOpensLinks", true) && (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("www.", StringComparison.OrdinalIgnoreCase)))
            { Shell.RunApp("iexplore", text); return true; }
            if ((file.Equals("control", StringComparison.OrdinalIgnoreCase) || file.Equals("control.exe", StringComparison.OrdinalIgnoreCase)) && args.Length > 0 && Settings95.OpenClassic(args)) return true;
            switch (file.ToLowerInvariant())
            {
                case "notepad": case "notepad.exe": Shell.RunApp("notepad", args); return true;
                case "iexplore": case "iexplore.exe": case "iexplorer": Shell.RunApp("iexplore", args); return true;
                case "calc": case "calc.exe": Shell.RunApp("calc", ""); return true;
                case "write": case "write.exe": case "wordpad": Shell.RunApp("write", args); return true;
                case "pbrush": case "pbrush.exe": case "paint": Shell.RunApp("paint", args); return true;
                case "winmine": case "winmine.exe": case "mines": Shell.RunApp("mines", ""); return true;
                case "explorer": case "explorer.exe": if (args.Length == 0) { Shell.OpenExplorer(Shell.MyComputer, true); return true; } break;
                case "control": case "control.exe": if (args.Length == 0) { Shell.OpenControlPanel(); return true; } break;
                case "command": case "command.com": Shell.Launch("cmd.exe", args); return true;
                case "mspaint": case "mspaint.exe": Shell.RunApp("paint", args); return true;
                case "snapshot": case "snippingtool": case "snippingtool.exe": Shell.RunApp("snapshot", ""); return true;
                case "taskmgr": case "taskmgr.exe": if (SystemApps.On) { SystemApps.Open("taskmgr"); return true; } break;
                case "sndvol": case "sndvol.exe": case "sndvol32": case "sndvol32.exe": if (SystemApps.On) { Shell.RunApp("volume", ""); return true; } break;
                case "timedate.cpl": if (SystemApps.On) { Shell.RunApp("datetime", ""); return true; } break;
                case "sysdm.cpl": if (SystemApps.On) { Shell.RunApp("system", ""); return true; } break;
            }
            string expanded = Environment.ExpandEnvironmentVariables(text.Trim('"'));
            if (Directory.Exists(expanded)) { Shell.OpenExplorer(expanded, false); return true; }
            if (File.Exists(expanded)) { Shell.Launch(expanded, ""); return true; }
            return Shell.Launch(Environment.ExpandEnvironmentVariables(file), args);
        }

        static void Split(string text, out string file, out string args)
        {
            if (text.StartsWith("\""))
            {
                int end = text.IndexOf('"', 1);
                if (end > 0) { file = text.Substring(1, end - 1); args = text.Substring(end + 1).Trim(); return; }
            }
            int sp = text.IndexOf(' ');
            if (sp < 0 || text.Contains("://")) { file = text; args = ""; return; }
            file = text.Substring(0, sp); args = text.Substring(sp + 1).Trim();
        }
    }

    // ---------------- Find ----------------
    internal class FindFiles : Window95
    {
        readonly ComboBox named, lookIn;
        readonly TextBox containing;
        readonly CheckBox subfolders;
        readonly ListView results;
        readonly Button95 findNow, stop, newSearch;
        readonly ToolStripStatusLabel status;
        readonly StatusStrip statusStrip;
        readonly Panel top;
        Thread worker;
        volatile bool cancel;
        int found;
        readonly ImageList small = new ImageList { ColorDepth = ColorDepth.Depth32Bit };

        public FindFiles(string where)
        {
            Text = "Find: All Files";
            IconName = "find";
            if (Native.IsWindows) ProgramsCache.Refresh();   // read the Start menu in the background, for "programs with that name"
            HasMaximize = true;
            small.ImageSize = new Size(Look.P(16), Look.P(16));
            small.Images.Add("folder", Icons.Get("folder", false));
            small.Images.Add("file", Icons.Get("blank", false));
            small.Images.Add("app", Icons.Get("app", false));
            small.Images.Add("setting", Icons.Get("control", false));
            Size = new Size(Look.P(520), Look.P(240));

            top = new Panel { Dock = DockStyle.Top, Height = Look.P(150), BackColor = Look.Face };
            var tabs = new TabControl { Font = Look.UI, Location = new Point(Look.P(6), Look.P(6)), Size = new Size(Look.P(400), Look.P(138)) };
            var page = new TabPage("Name && Location") { BackColor = Look.Face };
            var page2 = new TabPage("Advanced") { BackColor = Look.Face };
            tabs.TabPages.Add(page); tabs.TabPages.Add(page2);
            page.Controls.Add(new Label { Text = "&Named:", Font = Look.UI, Location = new Point(Look.P(10), Look.P(16)), AutoSize = true });
            named = new ComboBox { Font = Look.UI, Location = new Point(Look.P(80), Look.P(12)), Width = Look.P(290) };
            foreach (var s in Prefs.Get("FindMRU", "").Split('|')) if (s.Length > 0) named.Items.Add(s);
            page.Controls.Add(named);
            page.Controls.Add(new Label { Text = "&Look in:", Font = Look.UI, Location = new Point(Look.P(10), Look.P(46)), AutoSize = true });
            lookIn = new ComboBox { Font = Look.UI, Location = new Point(Look.P(80), Look.P(42)), Width = Look.P(200) };
            lookIn.Items.Add("My Computer");
            foreach (var d in DriveInfo.GetDrives()) lookIn.Items.Add(d.Name);
            lookIn.Items.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            lookIn.Items.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            lookIn.Text = string.IsNullOrEmpty(where) || where.StartsWith("::") ? "My Computer" : where;
            page.Controls.Add(lookIn);
            page.Controls.Add(new Button95("&Browse...", delegate
            {
                using (var d = new FolderBrowserDialog { Description = "Select the folder to search in:" })
                    if (d.ShowDialog(this) == DialogResult.OK) lookIn.Text = d.SelectedPath;
            }) { Location = new Point(Look.P(290), Look.P(41)) });
            subfolders = new CheckBox { Text = "Include &subfolders", Font = Look.UI, Checked = true, Location = new Point(Look.P(80), Look.P(76)), AutoSize = true };
            page.Controls.Add(subfolders);
            page2.Controls.Add(new Label { Text = "&Containing text:", Font = Look.UI, Location = new Point(Look.P(10), Look.P(16)), AutoSize = true });
            containing = new TextBox { Font = Look.UI, Location = new Point(Look.P(110), Look.P(12)), Width = Look.P(260) };
            page2.Controls.Add(containing);
            top.Controls.Add(tabs);

            findNow = new Button95("F&ind Now", delegate { Start(); }) { Location = new Point(Look.P(418), Look.P(28)), Width = Look.P(80) };
            stop = new Button95("S&top", delegate { cancel = true; }) { Location = new Point(Look.P(418), Look.P(56)), Width = Look.P(80), Enabled = false };
            newSearch = new Button95("Ne&w Search", delegate { results.Items.Clear(); named.Text = ""; containing.Text = ""; Collapse(); }) { Location = new Point(Look.P(418), Look.P(84)), Width = Look.P(80) };
            var mag = new PictureBox { Image = Icons.Get("find", true), Location = new Point(Look.P(440), Look.P(114)), Size = new Size(Look.P(32), Look.P(32)) };
            top.Controls.AddRange(new Control[] { findNow, stop, newSearch, mag });

            results = new ListView { Dock = DockStyle.Fill, View = View.Details, Font = Look.UI, SmallImageList = small, FullRowSelect = false, BorderStyle = BorderStyle.Fixed3D, Visible = false, HideSelection = false };
            results.HandleCreated += delegate { Native.Classic(results.Handle); };
            int w = Look.P(1);
            results.Columns.Add("Name", 160 * w); results.Columns.Add("In Folder", 200 * w); results.Columns.Add("Size", 70 * w, HorizontalAlignment.Right); results.Columns.Add("Type", 100 * w); results.Columns.Add("Modified", 110 * w);
            results.DoubleClick += delegate { foreach (ListViewItem it in results.SelectedItems) OpenResult(it); };
            results.MouseUp += (s, e) =>
            {
                if (e.Button != MouseButtons.Right) return;
                var paths = results.SelectedItems.Cast<ListViewItem>().Where(i => i.Tag is string).Select(i => (string)i.Tag).ToList();
                if (paths.Count > 0) FileOps.ItemMenu(paths, this, null, null).Show(results.PointToScreen(e.Location));
            };
            results.ItemDrag += delegate
            {
                var paths = results.SelectedItems.Cast<ListViewItem>().Where(i => i.Tag is string).Select(i => (string)i.Tag).ToArray();
                if (paths.Length > 0) results.DoDragDrop(new DataObject(DataFormats.FileDrop, paths), DragDropEffects.Copy | DragDropEffects.Move);
            };
            statusStrip = MakeStatus();
            status = Pane("", true);
            statusStrip.Items.Add(status);
            statusStrip.Visible = false;

            var menu = MakeMenu(this);
            AddMenu(menu, "&File", Item("&Open", Keys.None, delegate { foreach (ListViewItem it in results.SelectedItems) OpenResult(it); }),
                Item("Open &Containing Folder", Keys.None, delegate { foreach (ListViewItem it in results.SelectedItems) if (it.Tag is string) Shell.OpenExplorer(Path.GetDirectoryName((string)it.Tag), false); }),
                new ToolStripSeparator(), Item("&Close", Keys.None, delegate { Close(); }));
            AddMenu(menu, "&Edit", Item("Select &All", Keys.Control | Keys.A, delegate { foreach (ListViewItem it in results.Items) it.Selected = true; }));
            AddMenu(menu, "&Options", new ToolStripMenuItem("&Case Sensitive") { CheckOnClick = true, Name = "case" });
            AddMenu(menu, "&Help", Item("&About Retro95", Keys.None, delegate { Dialogs.About(this); }));

            Controls.Add(results);
            Controls.Add(top);
            Controls.Add(statusStrip);
            Controls.Add(menu);
            AcceptButton = findNow;
            MinimumSize = new Size(Look.P(520), Look.P(240));
        }

        void Collapse()
        {
            results.Visible = false; statusStrip.Visible = false;
            if (WindowState == FormWindowState.Normal) Height = Look.P(240);
        }

        static void OpenResult(ListViewItem it)
        {
            var a = it.Tag as Action;
            if (a != null) { try { a(); } catch (Exception ex) { Program.Log(ex); } return; }
            var p = it.Tag as string;
            if (p != null) Shell.OpenFile(p);
        }

        void Start()
        {
            string pattern = named.Text.Trim(), text = containing.Text.Trim(), root = lookIn.Text.Trim();
            if (pattern.Length == 0 && text.Length == 0) pattern = "*";
            if (root == "My Computer" || root.Length == 0) root = "";
            else if (!Directory.Exists(root)) { Dialogs.Message(this, "The folder '" + root + "' was not found.", "Find", "error"); return; }
            var mru = new List<string> { pattern };
            foreach (var s in Prefs.Get("FindMRU", "").Split('|')) if (s.Length > 0 && s != pattern && mru.Count < 10) mru.Add(s);
            Prefs.Set("FindMRU", string.Join("|", mru));

            results.Items.Clear(); found = 0;
            results.Visible = true; statusStrip.Visible = true;
            if (WindowState == FormWindowState.Normal && Height < Look.P(420)) Height = Look.P(420);
            findNow.Enabled = false; stop.Enabled = true; cancel = false;
            var m = new Matcher(pattern);
            // 1. programs and settings with that name (searching the whole computer only)
            if (root.Length == 0 && text.Length == 0 && pattern != "*") AddProgramsAndSettings(m);
            status.Text = "Searching...";
            var roots = new List<string>();
            if (root.Length > 0) roots.Add(root);
            else
            {
                // your own files first, then the rest of every hard disk
                roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
                foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType == DriveType.Fixed && d.IsReady) roots.Add(d.Name); } catch { }
            }
            bool deep = subfolders.Checked;
            worker = new Thread(delegate () { Search(roots, root, m, pattern, text, deep); }) { IsBackground = true };
            worker.Start();
        }

        /// <summary>Matches names: wildcards (*.txt; report?.doc) or plain words, which must all be in the name, in any order.</summary>
        class Matcher
        {
            readonly Regex rx;
            readonly string[] words;
            public readonly bool Wild;
            public readonly string[] Words;
            public Matcher(string pattern)
            {
                Wild = pattern.IndexOfAny(new[] { '*', '?', ';', ',' }) >= 0;
                if (Wild)
                {
                    var parts = pattern.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
                    if (parts.Count == 0) parts.Add("*");
                    var alts = parts.Select(p => (!p.Contains("*") && !p.Contains("?")) ? ".*" + Regex.Escape(p) + ".*" : Regex.Escape(p).Replace(@"\*", ".*").Replace(@"\?", "."));
                    rx = new Regex("^(" + string.Join("|", alts) + ")$", RegexOptions.IgnoreCase);
                    words = new string[0];
                }
                else words = pattern.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                Words = words;
            }
            public bool IsMatch(string name)
            {
                if (rx != null) return rx.IsMatch(name);
                foreach (var w in words) if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0) return false;
                return true;
            }
        }

        void AddProgramsAndSettings(Matcher m)
        {
            results.BeginUpdate();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<List<PEntry>, string> walk = null;
            walk = (list, where) =>
            {
                if (list == null) return;
                foreach (var e in list)
                {
                    if (e.IsFolder) { walk(e.Kids, where + "\\" + e.Name); continue; }
                    if (!m.IsMatch(e.Name) || !seen.Add(e.Name)) continue;
                    var key = e.Key;
                    var it = new ListViewItem(e.Name) { Tag = (Action)delegate { Pins.Run(key); }, ImageKey = "app" };
                    it.SubItems.Add(where); it.SubItems.Add(""); it.SubItems.Add("Program"); it.SubItems.Add("");
                    results.Items.Add(it); found++;
                }
            };
            try { walk(ProgramsCache.Programs, "Start Menu\\Programs"); } catch (Exception ex) { Program.Log(ex); }
            try { walk(ProgramsCache.Apps, "Apps"); } catch (Exception ex) { Program.Log(ex); }
            foreach (var st in SettingsIndex.All)
            {
                if (!m.IsMatch(st.Name) && !(m.Words.Length > 0 && m.Words.All(w => st.Keywords.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0))) continue;
                var run = st.Run;
                var it = new ListViewItem(st.Name) { Tag = run, ImageKey = "setting" };
                it.SubItems.Add(st.Where); it.SubItems.Add(""); it.SubItems.Add("Setting"); it.SubItems.Add("");
                results.Items.Add(it); found++;
            }
            results.EndUpdate();
        }

        static readonly HashSet<string> skipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "WinSxS", "$Recycle.Bin", "System Volume Information", "Installer", "servicing", "assembly", "Prefetch",
            "$WinREAgent", "Config.Msi", "DriverStore", "$SysReset", "$Windows.~BT", "$Windows.~WS", "CbsTemp", "SoftwareDistribution",
        };

        void Search(List<string> roots, string scope, Matcher m, string pattern, string text, bool deep)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // 2. Windows' own search index: instant for your files (Documents, Desktop, Downloads, Pictures...)
            if (deep) SearchIndex(scope, m, pattern, text, seen);
            // 3. a walk through the folders, the shallow ones first, so the results you'd expect come early
            var batch = new List<FileSystemInfo>();
            var last = DateTime.Now;
            var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var root in roots)
            {
                if (cancel) break;
                var queue = new Queue<string>();
                queue.Enqueue(root);
                while (queue.Count > 0 && !cancel)
                {
                    string dir = queue.Dequeue();
                    if (!done.Add(dir.TrimEnd('\\'))) continue;
                    try
                    {
                        var di = new DirectoryInfo(dir);
                        foreach (var fsi in di.EnumerateFileSystemInfos())
                        {
                            if (cancel) break;
                            bool isDir = (fsi.Attributes & FileAttributes.Directory) != 0;
                            if (isDir && deep && (fsi.Attributes & FileAttributes.ReparsePoint) == 0 && !skipDirs.Contains(fsi.Name)) queue.Enqueue(fsi.FullName);
                            if (!m.IsMatch(fsi.Name)) continue;
                            if (text.Length > 0 && (isDir || !Contains(fsi.FullName, text))) continue;
                            if (!seen.Add(fsi.FullName)) continue;
                            batch.Add(fsi);
                        }
                    }
                    catch { }
                    if ((DateTime.Now - last).TotalMilliseconds > 200) { Flush(batch, dir); batch = new List<FileSystemInfo>(); last = DateTime.Now; }
                }
            }
            Flush(batch, null);
            try { BeginInvoke((MethodInvoker)delegate { findNow.Enabled = true; stop.Enabled = false; status.Text = found + " item(s) found" + (cancel ? " (stopped)" : ""); }); } catch { }
        }

        /// <summary>Asks the Windows Search index (the one the Windows 11 search box uses).</summary>
        void SearchIndex(string scope, Matcher m, string pattern, string text, HashSet<string> seen)
        {
            if (!Native.IsWindows) return;
            try { BeginInvoke((MethodInvoker)delegate { status.Text = "Searching the Windows index..."; }); } catch { }
            var where = new List<string>();
            where.Add(scope.Length > 0 ? "SCOPE='file:" + scope.Replace("'", "''").Replace('\\', '/') + "'" : "SCOPE='file:'");
            if (m.Wild)
            {
                var ors = pattern.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0)
                    .Select(p => "System.FileName LIKE '" + (p.Contains("*") || p.Contains("?") ? p : "*" + p + "*").Replace("'", "''").Replace("%", "[%]").Replace("_", "[_]").Replace('*', '%').Replace('?', '_') + "'");
                where.Add("(" + string.Join(" OR ", ors) + ")");
            }
            else foreach (var w in m.Words) where.Add("System.FileName LIKE '%" + w.Replace("'", "''").Replace("%", "[%]").Replace("_", "[_]") + "%'");
            if (text.Length > 0) where.Add("CONTAINS(*, '\"" + text.Replace("'", "''").Replace("\"", "") + "\"')");
            string sql = "SELECT TOP 2000 System.ItemPathDisplay FROM SystemIndex WHERE " + string.Join(" AND ", where);
            var batch = new List<FileSystemInfo>();
            try
            {
                using (var conn = new System.Data.OleDb.OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';"))
                {
                    conn.Open();
                    using (var cmd = new System.Data.OleDb.OleDbCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                        while (r.Read() && !cancel)
                        {
                            string p = r[0] as string;
                            if (string.IsNullOrEmpty(p) || !seen.Add(p)) continue;
                            try
                            {
                                if (Directory.Exists(p)) batch.Add(new DirectoryInfo(p));
                                else if (File.Exists(p)) batch.Add(new FileInfo(p));
                            }
                            catch { }
                            if (batch.Count >= 50) { Flush(batch, "the Windows index"); batch = new List<FileSystemInfo>(); }
                        }
                }
            }
            catch (Exception ex) { Program.Log("The Windows search index didn't answer: " + ex.Message); }
            Flush(batch, "the Windows index");
        }

        static bool Contains(string file, string text)
        {
            try
            {
                var fi = new FileInfo(file);
                if (fi.Length > 20 * 1024 * 1024) return false;
                return File.ReadAllText(file).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        void Flush(List<FileSystemInfo> batch, string now)
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    results.BeginUpdate();
                    foreach (var f in batch)
                    {
                        bool isDir = (f.Attributes & FileAttributes.Directory) != 0;
                        var it = new ListViewItem(f.Name) { Tag = f.FullName, ImageKey = isDir ? "folder" : "file" };
                        it.SubItems.Add(Path.GetDirectoryName(f.FullName));
                        long len = 0;
                        try { if (!isDir) len = ((FileInfo)f).Length; } catch { }
                        it.SubItems.Add(isDir ? "" : FileOps.Size(len));
                        it.SubItems.Add(isDir ? "File Folder" : (f.Extension.Length > 0 ? f.Extension.TrimStart('.').ToUpperInvariant() + " File" : "File"));
                        string when = "";
                        try { when = f.LastWriteTime.ToString("M/d/yy h:mm tt"); } catch { }
                        it.SubItems.Add(when);
                        results.Items.Add(it);
                        found++;
                    }
                    results.EndUpdate();
                    if (now != null) status.Text = found + " item(s) found - searching " + now;
                });
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e) { cancel = true; base.OnFormClosing(e); }
    }

    // ---------------- Display Properties ----------------
    internal class DisplayProperties : Window95
    {
        Color color = Prefs.DesktopColor;
        string wallpaper = Prefs.Get("Wallpaper", "");
        string mode = Prefs.Get("WallpaperMode", "Center");
        bool gradient = Prefs.Get("Gradient", false);
        readonly MonitorPreview preview;
        readonly ListBox patterns, wallpapers;
        readonly RadioButton tile, center, stretch, fill;
        readonly List<string> wallpaperFiles = new List<string>();

        public DisplayProperties()
        {
            Text = "Display Properties";
            IconName = "display";
            MakeDialog();
            ShowInTaskbar = true;
            SetInnerSize(Look.P(400), Look.P(440));
            var inner = Inner;
            var tabs = new TabControl { Font = Look.UI, Location = new Point(inner.X + Look.P(6), inner.Y + Look.P(6)), Size = new Size(inner.Width - Look.P(12), inner.Height - Look.P(44)) };
            var bg = new TabPage("Background") { BackColor = Look.Face };
            var saver = new TabPage("Screen Saver") { BackColor = Look.Face };
            var look = new TabPage("Appearance") { BackColor = Look.Face };
            var set = new TabPage("Settings") { BackColor = Look.Face };
            tabs.TabPages.AddRange(new[] { bg, saver, look, set });
            Controls.Add(tabs);

            // Background
            preview = new MonitorPreview { Location = new Point((tabs.Width - Look.P(190)) / 2, Look.P(10)), Size = new Size(Look.P(190), Look.P(170)) };
            bg.Controls.Add(preview);
            var g1 = new GroupBox { Text = "Pattern", Font = Look.UI, Location = new Point(Look.P(10), Look.P(186)), Size = new Size(Look.P(170), Look.P(150)) };
            patterns = new ListBox { Font = Look.UI, Location = new Point(Look.P(10), Look.P(20)), Size = new Size(Look.P(150), Look.P(120)), IntegralHeight = false };
            patterns.Items.AddRange(Patterns.Names);
            g1.Controls.Add(patterns);
            var g2 = new GroupBox { Text = "Wallpaper", Font = Look.UI, Location = new Point(Look.P(190), Look.P(186)), Size = new Size(tabs.Width - Look.P(208), Look.P(150)) };
            wallpapers = new ListBox { Font = Look.UI, Location = new Point(Look.P(10), Look.P(20)), Size = new Size(g2.Width - Look.P(20), Look.P(80)), IntegralHeight = false };
            wallpapers.Items.Add("(None)"); wallpaperFiles.Add("");
            FindWallpapers();
            g2.Controls.Add(wallpapers);
            tile = new RadioButton { Text = "&Tile", Font = Look.UI, Location = new Point(Look.P(10), Look.P(104)), Size = new Size(Look.P(70), Look.P(18)) };
            center = new RadioButton { Text = "&Center", Font = Look.UI, Location = new Point(Look.P(84), Look.P(104)), Size = new Size(Look.P(70), Look.P(18)) };
            stretch = new RadioButton { Text = "St&retch", Font = Look.UI, Location = new Point(Look.P(10), Look.P(124)), Size = new Size(Look.P(70), Look.P(18)) };
            fill = new RadioButton { Text = "&Fill", Font = Look.UI, Location = new Point(Look.P(84), Look.P(124)), Size = new Size(Look.P(70), Look.P(18)) };
            g2.Controls.AddRange(new Control[] { tile, center, stretch, fill });
            var browse = new Button95("&Browse...", delegate
            {
                using (var d = new OpenFile95 { Title = "Browse", Filter = "Pictures|*.bmp;*.jpg;*.jpeg;*.png;*.gif|All Files|*.*" })
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        wallpaperFiles.Add(d.FileName); wallpapers.Items.Add(Path.GetFileName(d.FileName));
                        wallpapers.SelectedIndex = wallpapers.Items.Count - 1;
                    }
            }) { Location = new Point(g2.Right - Look.P(75), Look.P(338)) };
            bg.Controls.AddRange(new Control[] { g1, g2, browse });

            if (wallpaper.StartsWith("pattern:")) { patterns.SelectedItem = wallpaper.Substring(8); wallpapers.SelectedIndex = 0; }
            else
            {
                patterns.SelectedIndex = 0;
                int i = wallpaperFiles.FindIndex(p => string.Equals(p, wallpaper, StringComparison.OrdinalIgnoreCase));
                if (i < 0 && wallpaper.Length > 0) { wallpaperFiles.Add(wallpaper); wallpapers.Items.Add(Path.GetFileName(wallpaper)); i = wallpapers.Items.Count - 1; }
                wallpapers.SelectedIndex = Math.Max(0, i);
            }
            (mode == "Tile" ? tile : mode == "Stretch" ? stretch : mode == "Fill" ? fill : center).Checked = true;
            patterns.SelectedIndexChanged += delegate { if (patterns.SelectedIndex > 0) wallpapers.SelectedIndex = 0; Changed(); };
            wallpapers.SelectedIndexChanged += delegate { if (wallpapers.SelectedIndex > 0) patterns.SelectedIndex = 0; Changed(); };
            foreach (var r in new[] { tile, center, stretch, fill }) r.CheckedChanged += delegate { Changed(); };

            // Screen saver: Windows' own
            saver.Controls.Add(new MonitorPreview { Location = new Point((tabs.Width - Look.P(190)) / 2, Look.P(10)), Size = new Size(Look.P(190), Look.P(170)), Blank = true });
            saver.Controls.Add(new Label { Text = "Screen savers are set by Windows. Click the button below to choose one.", Font = Look.UI, Location = new Point(Look.P(14), Look.P(196)), Size = new Size(tabs.Width - Look.P(30), Look.P(32)) });
            saver.Controls.Add(new Button95("&Screen Saver Settings...", delegate { Shell.Launch("rundll32.exe", "shell32.dll,Control_RunDLL desk.cpl,,1"); }) { Location = new Point(Look.P(14), Look.P(232)), Width = Look.P(150) });
            saver.Controls.Add(new Button95("Energy &Saving...", delegate { Shell.Launch("control.exe", "powercfg.cpl"); }) { Location = new Point(Look.P(174), Look.P(232)), Width = Look.P(110) });

            // Appearance
            var sample = new AppearancePreview { Location = new Point(Look.P(10), Look.P(10)), Size = new Size(tabs.Width - Look.P(28), Look.P(170)) };
            look.Controls.Add(sample);
            look.Controls.Add(new Label { Text = "&Desktop colour:", Font = Look.UI, Location = new Point(Look.P(10), Look.P(198)), AutoSize = true });
            var swatch = new ColorSwatch { Color = color, Location = new Point(Look.P(120), Look.P(194)), Size = new Size(Look.P(44), Look.P(22)) };
            swatch.Click += delegate
            {
                using (var cd = new ColorDialog { Color = color, FullOpen = false, AnyColor = true })
                    if (cd.ShowDialog(this) == DialogResult.OK) { color = cd.Color; swatch.Color = color; Changed(); sample.Invalidate(); }
            };
            look.Controls.Add(swatch);
            look.Controls.Add(new Label { Text = "&Scheme:", Font = Look.UI, Location = new Point(Look.P(10), Look.P(232)), AutoSize = true });
            var scheme = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(Look.P(120), Look.P(228)), Width = Look.P(200) };
            var schemes = new[] { new { N = "Retro95 Standard", C = Color.FromArgb(0, 128, 128) }, new { N = "Desert", C = Color.FromArgb(162, 141, 104) }, new { N = "Eggplant", C = Color.FromArgb(88, 152, 128) }, new { N = "Lilac", C = Color.FromArgb(128, 128, 192) }, new { N = "Marine", C = Color.FromArgb(0, 64, 64) }, new { N = "Plum", C = Color.FromArgb(64, 0, 64) }, new { N = "Rainy Day", C = Color.FromArgb(128, 128, 128) }, new { N = "Slate", C = Color.FromArgb(56, 88, 120) }, new { N = "Storm", C = Color.Black } };
            foreach (var s in schemes) scheme.Items.Add(s.N);
            scheme.SelectedIndexChanged += delegate { if (scheme.SelectedIndex >= 0) { color = schemes[scheme.SelectedIndex].C; swatch.Color = color; Changed(); sample.Invalidate(); } };
            look.Controls.Add(scheme);
            var grad = new CheckBox { Text = "&Gradient title bars (the 1998 look)", Font = Look.UI, Checked = gradient, Location = new Point(Look.P(10), Look.P(266)), AutoSize = true };
            grad.CheckedChanged += delegate { gradient = grad.Checked; sample.Gradient = gradient; sample.Invalidate(); };
            sample.Gradient = gradient;
            look.Controls.Add(grad);

            // Plus!
            var plus = new TabPage("Plus!") { BackColor = Look.Face };
            tabs.TabPages.Insert(3, plus);
            BuildPlus(plus, tabs.Width);

            // Settings
            BuildSettings(set, tabs.Width);

            var ok = new Button95("OK", delegate { Apply(); Close(); }) { Location = new Point(inner.Right - Look.P(247), inner.Bottom - Look.P(31)) };
            var cancel = new Button95("Cancel", delegate { Close(); }) { Location = new Point(inner.Right - Look.P(166), inner.Bottom - Look.P(31)) };
            var apply = new Button95("&Apply", delegate { Apply(); }) { Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(31)) };
            Controls.AddRange(new Control[] { ok, cancel, apply });
            AcceptButton = ok; CancelButton = cancel;
            CenterOn(null);
            Changed();
        }

        void FindWallpapers()
        {
            var dirs = new[] {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Web\Wallpaper"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Wallpapers"),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) };
            foreach (var d in dirs)
            {
                try
                {
                    if (!Directory.Exists(d)) continue;
                    foreach (var f in Directory.EnumerateFiles(d, "*.*", d.EndsWith("Wallpaper") ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Take(60))
                    {
                        string e = Path.GetExtension(f).ToLowerInvariant();
                        if (e != ".jpg" && e != ".jpeg" && e != ".png" && e != ".bmp" && e != ".gif") continue;
                        wallpaperFiles.Add(f); wallpapers.Items.Add(Path.GetFileName(f));
                    }
                }
                catch { }
            }
        }

        string ChosenWallpaper
        {
            get
            {
                if (patterns.SelectedIndex > 0) return "pattern:" + patterns.SelectedItem;
                return wallpapers.SelectedIndex > 0 ? wallpaperFiles[wallpapers.SelectedIndex] : "";
            }
        }
        string ChosenMode { get { return tile.Checked ? "Tile" : stretch.Checked ? "Stretch" : fill.Checked ? "Fill" : "Center"; } }

        void Changed() { preview.Set(color, ChosenWallpaper, ChosenMode); }

        void Apply()
        {
            Prefs.Load();
            Prefs.DesktopColor = color;
            Prefs.Set("Wallpaper", ChosenWallpaper);
            Prefs.Set("WallpaperMode", ChosenMode);
            Prefs.Set("Gradient", gradient);
            if (plusApply != null) plusApply();
            Shell.SignalReload();
            Invalidate();
            if (wantedMode != Size.Empty && wantedMode != ScreenModes.Current())
            {
                var before = ScreenModes.Current();
                try
                {
                    ScreenModes.Set(wantedMode);
                    if (!ScreenModes.Confirm(this)) { ScreenModes.Set(before); wantedMode = before; if (modeSlider != null) modeSlider.Value = Math.Max(0, modes.IndexOf(before)); }
                }
                catch (Exception ex) { Dialogs.Message(this, ex.Message, "Display Properties", "error"); }
            }
        }

        // ---- Settings tab, like 1995: color palette, desktop area slider, font size ----
        Size wantedMode = Size.Empty;
        List<Size> modes;
        Slider95 modeSlider;

        void BuildSettings(TabPage set, int W)
        {
            set.Controls.Add(new MonitorPreview { Location = new Point((W - Look.P(190)) / 2, Look.P(8)), Size = new Size(Look.P(190), Look.P(160)) });
            int y = Look.P(176), half = (W - Look.P(36)) / 2;
            var pal = new GroupBox { Text = "&Color palette", Font = Look.UI, Location = new Point(Look.P(8), y), Size = new Size(half, Look.P(72)) };
            var palBox = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(Look.P(10), Look.P(18)), Width = half - Look.P(20) };
            int bpp = Screen.PrimaryScreen.BitsPerPixel;
            palBox.Items.AddRange(new object[] { "16 Color", "256 Color", "High Color (16 bit)", "True Color (" + (bpp >= 32 ? 32 : 24) + " bit)" });
            palBox.SelectedIndex = bpp <= 4 ? 0 : bpp <= 8 ? 1 : bpp <= 16 ? 2 : 3;
            int keep = palBox.SelectedIndex;
            palBox.SelectedIndexChanged += delegate
            {
                if (palBox.SelectedIndex == keep) return;
                palBox.SelectedIndex = keep;
                Dialogs.Message(this, "Windows 11 always shows all colors, so the palette can't be changed. Retro95 can draw other programs' icons with only 16 colors: see the Plus! tab.", "Display Properties", "info");
            };
            pal.Controls.Add(palBox);
            var spectrum = new Control { Location = new Point(Look.P(10), Look.P(46)), Size = new Size(half - Look.P(20), Look.P(16)) };
            spectrum.Paint += (s, e) =>
            {
                var r = spectrum.ClientRectangle;
                int steps = palBox.SelectedIndex == 0 ? 16 : palBox.SelectedIndex == 1 ? 64 : r.Width;
                for (int i = 0; i < steps; i++)
                {
                    int x0 = r.Width * i / steps, x1 = r.Width * (i + 1) / steps;
                    using (var b = new SolidBrush(Hue(i / (double)steps))) e.Graphics.FillRectangle(b, x0, 0, Math.Max(1, x1 - x0), r.Height);
                }
                Look.Sunken(e.Graphics, r);
            };
            pal.Controls.Add(spectrum);
            set.Controls.Add(pal);

            var area = new GroupBox { Text = "&Desktop area", Font = Look.UI, Location = new Point(pal.Right + Look.P(12), y), Size = new Size(half, Look.P(72)) };
            modes = ScreenModes.List();
            modes.Reverse();                                   // smallest first: Less ... More
            var cur = ScreenModes.Current();
            modeSlider = new Slider95 { Location = new Point(Look.P(30), Look.P(16)), Size = new Size(half - Look.P(60), Look.P(26)), Minimum = 0, Maximum = Math.Max(1, modes.Count - 1), TickFrequency = 1, LargeChange = 1, Ticks = TickSide.After };
            modeSlider.Value = Math.Max(0, modes.IndexOf(cur));
            modeSlider.Enabled = modes.Count > 1;
            area.Controls.Add(new Label { Text = "Less", Font = Look.UI, Location = new Point(Look.P(4), Look.P(20)), Size = new Size(Look.P(26), Look.P(14)) });
            area.Controls.Add(new Label { Text = "More", Font = Look.UI, Location = new Point(half - Look.P(30), Look.P(20)), Size = new Size(Look.P(28), Look.P(14)) });
            var areaText = new Label { Font = Look.UI, Location = new Point(Look.P(4), Look.P(48)), Size = new Size(half - Look.P(8), Look.P(14)), TextAlign = ContentAlignment.MiddleCenter };
            Action showMode = delegate { var m = modes.Count == 0 ? cur : modes[Math.Min(modes.Count - 1, modeSlider.Value)]; areaText.Text = m.Width + " by " + m.Height + " pixels"; };
            modeSlider.ValueChanged += delegate { showMode(); wantedMode = modes[Math.Min(modes.Count - 1, modeSlider.Value)]; };
            showMode();
            area.Controls.Add(modeSlider);
            area.Controls.Add(areaText);
            set.Controls.Add(area);

            y += Look.P(80);
            set.Controls.Add(new Label { Text = "&Font size:", Font = Look.UI, Location = new Point(Look.P(10), y), AutoSize = true });
            var fonts = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(Look.P(10), y + Look.P(16)), Width = W - Look.P(120) };
            fonts.Items.Add(Look.S <= 1 ? "Small Fonts" : "Large Fonts (" + (Look.S * 100) + "%)");
            fonts.SelectedIndex = 0; fonts.Enabled = false;
            set.Controls.Add(fonts);
            set.Controls.Add(new Button95("C&ustom...", delegate { Shell.Launch("ms-settings:display", ""); }) { Location = new Point(fonts.Right + Look.P(8), y + Look.P(15)) });
            set.Controls.Add(new Button95("Change Display &Type...", delegate { Shell.Launch("ms-settings:display-advanced", ""); }) { Location = new Point(W - Look.P(172), y + Look.P(48)), Width = Look.P(150) });
        }

        static Color Hue(double h)
        {
            double r = Math.Max(0, Math.Min(1, Math.Abs(h * 6 - 3) - 1)), g = Math.Max(0, Math.Min(1, 2 - Math.Abs(h * 6 - 2))), b = Math.Max(0, Math.Min(1, 2 - Math.Abs(h * 6 - 4)));
            return Color.FromArgb((int)(r * 255), (int)(g * 255), (int)(b * 255));
        }

        // ---- Plus! tab: desktop icons and visual settings ----
        Action plusApply;

        void BuildPlus(TabPage plus, int W)
        {
            plus.Controls.Add(new MonitorPreview { Location = new Point((W - Look.P(190)) / 2, Look.P(8)), Size = new Size(Look.P(190), Look.P(104)), Icons = true });
            var gi = new GroupBox { Text = "Desktop icons", Font = Look.UI, Location = new Point(Look.P(8), Look.P(114)), Size = new Size(W - Look.P(24), Look.P(120)) };
            var names = new[] { "computer", "network", "recyclefull", "recycle" };
            var labels = new[] { "My Computer", "Network Neighborhood", "Recycle Bin (full)", "Recycle Bin (empty)" };
            var list = new ListView { View = View.LargeIcon, Location = new Point(Look.P(10), Look.P(18)), Size = new Size(gi.Width - Look.P(20), Look.P(68)), MultiSelect = false, HideSelection = false, Font = Look.UI, Scrollable = false };
            var il = new ImageList { ImageSize = new Size(Look.P(32), Look.P(32)), ColorDepth = ColorDepth.Depth32Bit };
            Action refill = delegate
            {
                il.Images.Clear(); list.Items.Clear();
                for (int i = 0; i < names.Length; i++) { il.Images.Add(Icons.Get(names[i], true)); list.Items.Add(new ListViewItem(labels[i], i)); }
            };
            list.LargeImageList = il;
            refill();
            if (list.Items.Count > 0) list.Items[0].Selected = true;
            gi.Controls.Add(list);
            Func<string> chosen = () => list.SelectedIndices.Count == 0 ? null : names[list.SelectedIndices[0]];
            gi.Controls.Add(new Button95("C&hange Icon...", delegate
            {
                string n = chosen(); if (n == null) return;
                using (var d = new OpenFile95 { Title = "Change Icon", Filter = "Icons and pictures (*.ico;*.png;*.bmp;*.gif)|*.ico;*.png;*.bmp;*.gif" })
                    if (d.ShowDialog(this) == DialogResult.OK) { SetIcon(n, d.FileName); refill(); }
            }) { Location = new Point(gi.Width - Look.P(220), Look.P(90)), Width = Look.P(100) });
            gi.Controls.Add(new Button95("De&fault Icon", delegate { string n = chosen(); if (n != null) { SetIcon(n, null); refill(); } }) { Location = new Point(gi.Width - Look.P(112), Look.P(90)), Width = Look.P(100) });
            plus.Controls.Add(gi);

            var gv = new GroupBox { Text = "Visual settings", Font = Look.UI, Location = new Point(Look.P(8), Look.P(238)), Size = new Size(W - Look.P(24), Look.P(124)) };
            int y = Look.P(18);
            Func<string, bool, CheckBox> check = (text, on) =>
            {
                var c = new CheckBox { Text = text, Font = Look.UI, Checked = on, Location = new Point(Look.P(12), y), Size = new Size(gv.Width - Look.P(24), Look.P(19)) };
                gv.Controls.Add(c); y += Look.P(20); return c;
            };
            var contents = check("Show window &contents while dragging", !OutlineDrag.Wanted);
            bool smoothNow = true; try { if (Native.IsWindows) smoothNow = Sys.Get(0x4A) != 0; } catch { }
            var smooth = check("Smooth &edges of screen fonts", smoothNow);
            var colors = check("Show icons using all possible c&olors", !Icons.EraOn);
            var stretchIt = check("&Stretch desktop wallpaper to fit the screen", stretch.Checked || fill.Checked);
            var banner = new Button95("Start Menu &Banner...", delegate { ChooseBanner(); }) { Location = new Point(gv.Width - Look.P(142), y - Look.P(2)), Width = Look.P(130) };
            gv.Controls.Add(new Label { Text = "Your own Start menu picture:", Font = Look.UI, Location = new Point(Look.P(12), y + Look.P(4)), AutoSize = true });
            gv.Controls.Add(banner);
            stretchIt.CheckedChanged += delegate { if (stretchIt.Checked) stretch.Checked = true; else if (stretch.Checked || fill.Checked) center.Checked = true; };
            foreach (var r in new[] { tile, center, stretch, fill }) r.CheckedChanged += delegate { stretchIt.Checked = stretch.Checked || fill.Checked; };
            plus.Controls.Add(gv);
            plusApply = delegate
            {
                if (Prefs.Get("OutlineDrag", true) == contents.Checked) { Prefs.Set("OutlineDrag", !contents.Checked); OutlineDrag.Set(!contents.Checked); }
                if (Prefs.Get("RetroIcons", true) == colors.Checked) { Prefs.Set("RetroIcons", !colors.Checked); }
                if (Native.IsWindows && smooth.Checked != smoothNow) try { Sys.SetParam(0x4B, smooth.Checked ? 1 : 0); smoothNow = smooth.Checked; } catch (Exception ex) { Program.Log(ex); }
            };
        }

        /// <summary>Puts a picture of the user's own in the Retro95 icon folder under this name (null: takes it away).</summary>
        static void SetIcon(string name, string from)
        {
            try
            {
                string dir = Classic.Folder;
                Directory.CreateDirectory(dir);
                foreach (var ext in new[] { ".ico", ".png", ".bmp", ".gif" }) { string old = Path.Combine(dir, name + ext); if (File.Exists(old)) File.Delete(old); }
                if (from != null) File.Copy(from, Path.Combine(dir, name + Path.GetExtension(from).ToLowerInvariant()), true);
                Classic.Reset();
                Icons.Reset();
                Shell.SignalReload();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        void ChooseBanner()
        {
            using (var d = new OpenFile95 { Title = "Start Menu Banner", Filter = "Pictures (*.png;*.bmp;*.gif;*.jpg)|*.png;*.bmp;*.gif;*.jpg" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string dir = Classic.Folder; Directory.CreateDirectory(dir);
                    using (var img = Image.FromFile(d.FileName)) using (var b = new Bitmap(img)) b.Save(Path.Combine(dir, "banner.png"), System.Drawing.Imaging.ImageFormat.Png);
                    Classic.Reset(); Shell.SignalReload();
                    Dialogs.Message(this, "The Start menu now shows your picture down its left side. A tall, narrow picture looks best.", "Start Menu Banner", "info");
                }
                catch (Exception ex) { Dialogs.Message(this, ex.Message, "Start Menu Banner", "error"); }
            }
        }
    }

    /// <summary>The little monitor with a miniature of your desktop.</summary>
    internal class MonitorPreview : Control
    {
        Color color = Prefs.DesktopColor; Image pic; string mode = "Center"; bool pattern;
        public bool Blank, Icons;
        public MonitorPreview() { DoubleBuffered = true; BackColor = Look.Face; Set(Prefs.DesktopColor, Prefs.Get("Wallpaper", ""), Prefs.Get("WallpaperMode", "Center")); }
        public void Set(Color c, string wallpaper, string m)
        {
            color = c; mode = m; pattern = false;
            if (pic != null) { pic.Dispose(); pic = null; }
            if (wallpaper.StartsWith("pattern:")) { pic = Patterns.Make(wallpaper.Substring(8), c); pattern = true; }
            else if (wallpaper.Length > 0 && File.Exists(wallpaper)) try { using (var i = Image.FromFile(wallpaper)) pic = new Bitmap(i, new Size(Math.Max(1, i.Width / 8), Math.Max(1, i.Height / 8))); } catch { }
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; int s = Look.S;
            int w = Width, h = Height;
            var body = new Rectangle(0, 0, w, h - 28 * s);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, body);
            Look.Raised(g, body);
            var stand = new Rectangle(w / 2 - 30 * s, h - 28 * s, 60 * s, 14 * s);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, stand);
            Look.Raised(g, stand);
            var foot = new Rectangle(w / 2 - 60 * s, h - 14 * s, 120 * s, 12 * s);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, foot);
            Look.Raised(g, foot);
            var screen = new Rectangle(14 * s, 12 * s, w - 28 * s, body.Height - 30 * s);
            Look.Sunken(g, screen);
            screen.Inflate(-2 * s, -2 * s);
            using (var b = new SolidBrush(Blank ? Color.Black : color)) g.FillRectangle(b, screen);
            if (!Blank && pic != null)
            {
                g.SetClip(screen);
                if (pattern || mode == "Tile") using (var tb = new TextureBrush(pic)) { tb.TranslateTransform(screen.X, screen.Y); g.FillRectangle(tb, screen); }
                else if (mode == "Stretch" || mode == "Fill") g.DrawImage(pic, screen);
                else g.DrawImage(pic, screen.X + (screen.Width - pic.Width) / 2, screen.Y + (screen.Height - pic.Height) / 2, pic.Width, pic.Height);
                g.ResetClip();
            }
            if (Icons)
            {
                int iy = screen.Y + 3 * s;
                foreach (var n in new[] { "computer", "network", "recycle" })
                {
                    var ic = global::Retro95.Icons.Get(n, false); if (ic != null) g.DrawImage(ic, screen.X + 3 * s, iy, 16 * s, 16 * s);
                    iy += 19 * s;
                }
            }
            if (!Blank)
            {
                var tb2 = new Rectangle(screen.X, screen.Bottom - 6 * s, screen.Width, 6 * s);
                using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, tb2);
            }
            using (var b = new SolidBrush(Color.Lime)) g.FillRectangle(b, body.Right - 16 * s, body.Bottom - 10 * s, 4 * s, 3 * s);
        }
    }

    /// <summary>The sample windows on the Appearance tab.</summary>
    internal class AppearancePreview : Control
    {
        public bool Gradient;
        public AppearancePreview() { DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; int s = Look.S;
            var r = new Rectangle(0, 0, Width, Height);
            using (var b = new SolidBrush(Prefs.DesktopColor)) g.FillRectangle(b, r);
            Look.Sunken(g, r);
            Win(g, new Rectangle(10 * s, 10 * s, Width - 60 * s, 80 * s), "Inactive Window", false);
            Win(g, new Rectangle(24 * s, 34 * s, Width - 60 * s, 110 * s), "Active Window", true);
        }
        void Win(Graphics g, Rectangle r, string title, bool active)
        {
            int s = Look.S;
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
            Look.Frame(g, r);
            var t = new Rectangle(r.X + 3 * s, r.Y + 3 * s, r.Width - 6 * s, 18 * s);
            Color c1 = active ? Look.Navy : Look.Shadow, c2 = Gradient ? (active ? Look.NavyLight : Look.Face) : c1;
            using (var b = new LinearGradientBrush(t, c1, c2, 0f)) g.FillRectangle(b, t);
            Look.Text(g, title, Look.Bold, active ? Color.White : Look.Face, new Rectangle(t.X + 4 * s, t.Y, t.Width, t.Height), TextFormatFlags.VerticalCenter);
            if (!active) return;
            var body = new Rectangle(r.X + 6 * s, t.Bottom + 6 * s, r.Width - 12 * s, r.Bottom - t.Bottom - 12 * s);
            using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, body);
            Look.Sunken(g, body);
            Look.Text(g, "Window Text", Look.UI, Color.Black, new Rectangle(body.X + 6 * s, body.Y + 4 * s, 200 * s, 16 * s), TextFormatFlags.Left);
            var sel = new Rectangle(body.X + 6 * s, body.Y + 22 * s, 70 * s, 16 * s);
            using (var b = new SolidBrush(Look.Navy)) g.FillRectangle(b, sel);
            Look.Text(g, "Selected", Look.UI, Color.White, sel, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            var btn = new Rectangle(body.Right - 80 * s, body.Bottom - 28 * s, 70 * s, 22 * s);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, btn);
            Look.Raised(g, btn);
            Look.Text(g, "OK", Look.UI, Color.Black, btn, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    internal class ColorSwatch : Control
    {
        Color c;
        public Color Color { get { return c; } set { c = value; Invalidate(); } }
        public ColorSwatch() { DoubleBuffered = true; Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; int s = Look.S;
            var r = new Rectangle(0, 0, Width, Height);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
            Look.Raised(g, r);
            using (var b = new SolidBrush(c)) g.FillRectangle(b, 5 * s, 5 * s, Width - 22 * s, Height - 10 * s);
            g.DrawRectangle(Pens.Black, 5 * s, 5 * s, Width - 22 * s, Height - 10 * s);
            Look.Arrow(g, Color.Black, Width - 9 * s, Height / 2, 4, 'd');
        }
    }
}
