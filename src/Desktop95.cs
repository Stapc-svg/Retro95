// Retro95 - the desktop: teal (or your colour / wallpaper), My Computer, Recycle Bin and the files on your desktop,
// as 1995 icons with white labels. It always stays behind every other window.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Retro95
{
    internal class Desktop : Form
    {
        class Item { public string Name, Path, Icon; public Image Img; public bool Shortcut; public Rectangle Cell; public bool Selected; }

        readonly Shell shell;
        readonly List<Item> items = new List<Item>();
        readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        readonly Timer refreshSoon = new Timer { Interval = 500 };
        readonly Timer recycleCheck = new Timer { Interval = 4000 };
        Image wallpaper;
        Point? bandStart; Rectangle band;
        Point dragStart; Item dragItem;
        TextBox renameBox; Item renaming;
        int focusIndex = -1;

        static string UserDesktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        static string PublicDesktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory); } }

        public Desktop(Shell s)
        {
            shell = s;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen.Bounds;
            DoubleBuffered = true;
            AllowDrop = true;
            KeyPreview = true;
            Text = "Retro95 Desktop";
            Font = Look.UI;
            refreshSoon.Tick += delegate { refreshSoon.Stop(); LoadItems(); };
            recycleCheck.Tick += delegate
            {
                var bin = items.Find(i => i.Path == Shell.RecycleBin);
                string want = RecycleFull() ? "recyclefull" : "recycle";
                if (bin != null && bin.Icon != want) { bin.Icon = want; Invalidate(bin.Cell); }
            };
            if (Native.IsWindows) recycleCheck.Start();
            foreach (var dir in new[] { UserDesktop, PublicDesktop })
            {
                try
                {
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                    var w = new FileSystemWatcher(dir) { IncludeSubdirectories = false, SynchronizingObject = this, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName };
                    FileSystemEventHandler h = delegate { refreshSoon.Stop(); refreshSoon.Start(); };
                    w.Created += h; w.Deleted += h; w.Renamed += delegate { refreshSoon.Stop(); refreshSoon.Start(); };
                    w.EnableRaisingEvents = true;
                    watchers.Add(w);
                }
                catch { }
            }
            Reload();
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; return cp; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (Native.IsWindows)
            {
                // Windows draws its wallpaper and icons in "Progman", a full-screen window at the very back.
                // Sitting at the very back would put us behind it (invisible), so we sit just above it instead,
                // and belong to it, which keeps us there.
                IntPtr pm = Progman;
                if (pm != IntPtr.Zero) Native.SetOwner(Handle, pm);
                Native.SetWindowPos(Handle, BackPlace(), 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
        }

        static IntPtr Progman { get { return Native.FindWindow("Progman", null); } }

        /// <summary>The window to sit under: the one just above Progman (so we end up directly above Progman).</summary>
        IntPtr BackPlace()
        {
            IntPtr pm = Progman;
            if (pm == IntPtr.Zero) return Native.HWND_BOTTOM;
            IntPtr above = Native.GetWindow(pm, Native.GW_HWNDPREV);
            if (above == IntPtr.Zero) return IntPtr.Zero; // HWND_TOP: Progman is the only window
            return above;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_WINDOWPOSCHANGING && Native.IsWindows)
            {
                // stay at the very back, whatever happens
                var wp = (Native.WINDOWPOS)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(Native.WINDOWPOS));
                IntPtr place = BackPlace();
                if (place == Handle) wp.flags |= Native.SWP_NOZORDER;     // already right above Progman
                else { wp.hwndInsertAfter = place; wp.flags &= ~Native.SWP_NOZORDER; }
                System.Runtime.InteropServices.Marshal.StructureToPtr(wp, m.LParam, false);
            }
            if (m.Msg == 0x7E /* WM_DISPLAYCHANGE */) BeginInvoke((MethodInvoker)delegate { Bounds = Screen.PrimaryScreen.Bounds; LayoutItems(); Invalidate(); });
            base.WndProc(ref m);
        }

        public void Reload()
        {
            BackColor = Prefs.DesktopColor;
            if (wallpaper != null) { wallpaper.Dispose(); wallpaper = null; }
            string wp = Prefs.Get("Wallpaper", "");
            if (wp.Length > 0 && File.Exists(wp)) try { using (var tmp = Image.FromFile(wp)) wallpaper = new Bitmap(tmp); } catch { }
            else if (wp.StartsWith("pattern:")) wallpaper = Patterns.Make(wp.Substring(8), Prefs.DesktopColor);
            LoadItems();
        }

        void LoadItems()
        {
            var selected = new HashSet<string>(items.Where(i => i.Selected).Select(i => i.Path ?? i.Name));
            items.Clear();
            items.Add(new Item { Name = "My Computer", Path = Shell.MyComputer, Icon = "computer" });
            if (Prefs.Get("DeskDocs", true)) items.Add(new Item { Name = "My Documents", Path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Icon = "documents" });
            items.Add(new Item { Name = "Recycle Bin", Path = Shell.RecycleBin, Icon = RecycleFull() ? "recyclefull" : "recycle" });
            if (Prefs.Get("DeskInternet", true)) items.Add(new Item { Name = "The Internet", Path = Shell.Internet, Icon = "globe" });
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var dir in new[] { UserDesktop, PublicDesktop })
            {
                try
                {
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                    foreach (var d in Directory.GetDirectories(dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    {
                        if ((new DirectoryInfo(d).Attributes & FileAttributes.Hidden) != 0 || !seen.Add(Path.GetFileName(d))) continue;
                        items.Add(new Item { Name = Path.GetFileName(d), Path = d, Icon = "folder" });
                    }
                    foreach (var f in Directory.GetFiles(dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    {
                        var fi = new FileInfo(f);
                        if ((fi.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || !seen.Add(fi.Name)) continue;
                        string ext = fi.Extension.ToLowerInvariant();
                        var it = new Item { Name = FileOps.DisplayName(f), Path = f, Shortcut = ext == ".lnk" || ext == ".url" };
                        it.Icon = RetroFor(ext);
                        if (it.Icon == null)
                        {
                            var ic = Native.ShellIcon(f, true, false);
                            if (ic != null) it.Img = Icons.Era(ic, 32); else it.Icon = "blank";
                        }
                        items.Add(it);
                    }
                }
                catch { }
            }
            foreach (var i in items) i.Selected = selected.Contains(i.Path ?? i.Name);
            LayoutItems();
            Invalidate();
        }

        static string RetroFor(string ext)
        {
            switch (ext)
            {
                case ".txt": case ".log": case ".ini": case ".md": return "notepad";
                case ".rtf": case ".doc": case ".docx": return "write";
                case ".bmp": case ".png": case ".jpg": case ".jpeg": case ".gif": return "image";
                case ".bat": case ".cmd": return "dos";
            }
            return null;
        }

        static bool RecycleFull()
        {
            try
            {
                object folder = Com.Call(Com.Shell(), "NameSpace", 10);
                object list = Com.Call(folder, "Items");
                return (int)Com.Get(list, "Count") > 0;
            }
            catch { return false; }
        }

        int CellW { get { return Look.P(75); } }
        int CellH { get { return Look.P(70); } }

        /// <summary>Where the desktop icons (My Computer, Recycle Bin...) are on the screen, for the tour.</summary>
        public Rectangle IconsOnScreen()
        {
            var r = Rectangle.Empty;
            foreach (var it in items)
                if (it.Path != null && it.Path.StartsWith("::") || it.Icon == "documents")
                    r = r.IsEmpty ? it.Cell : Rectangle.Union(r, it.Cell);
            return r.IsEmpty || !IsHandleCreated ? Rectangle.Empty : RectangleToScreen(r);
        }

        void LayoutItems()
        {
            var wa = Screen.PrimaryScreen.WorkingArea;
            int top = wa.Y - Bounds.Y + Look.P(2), bottom = wa.Bottom - Bounds.Y;
            int x = wa.X - Bounds.X + Look.P(2), y = top;
            foreach (var it in items)
            {
                if (y + CellH > bottom && y > top) { y = top; x += CellW; }
                it.Cell = new Rectangle(x, y, CellW, CellH);
                y += CellH;
            }
        }

        Rectangle IconRect(Item it) { int s = Look.P(32); return new Rectangle(it.Cell.X + (it.Cell.Width - s) / 2, it.Cell.Y + Look.P(4), s, s); }
        Rectangle LabelRect(Graphics g, Item it, out string text)
        {
            text = it.Name;
            int maxW = it.Cell.Width - Look.P(4);
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            var sz = Text95.Measure(text, Look.UI, new Size(maxW, 1000), flags);
            int lineH = Text95.Measure("Ag", Look.UI).Height;
            int h = it.Selected ? sz.Height : Math.Min(sz.Height, lineH * 2);
            int w = Math.Min(maxW, sz.Width) + Look.P(2);
            var ir = IconRect(it);
            return new Rectangle(it.Cell.X + (it.Cell.Width - w) / 2, ir.Bottom + Look.P(3), w, h);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            if (wallpaper == null) return;
            string mode = Prefs.Get("WallpaperMode", "Center");
            var wa = new Rectangle(Point.Empty, Size);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (mode == "Tile" || Prefs.Get("Wallpaper", "").StartsWith("pattern:"))
                using (var tb = new TextureBrush(wallpaper)) g.FillRectangle(tb, wa);
            else if (mode == "Stretch") g.DrawImage(wallpaper, wa);
            else if (mode == "Fill")
            {
                float k = Math.Max(wa.Width / (float)wallpaper.Width, wa.Height / (float)wallpaper.Height);
                int w = (int)(wallpaper.Width * k), h = (int)(wallpaper.Height * k);
                g.DrawImage(wallpaper, (wa.Width - w) / 2, (wa.Height - h) / 2, w, h);
            }
            else g.DrawImage(wallpaper, (wa.Width - wallpaper.Width) / 2, (wa.Height - wallpaper.Height) / 2, wallpaper.Width, wallpaper.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (!e.ClipRectangle.IntersectsWith(Rectangle.Inflate(it.Cell, 0, it.Selected ? Look.P(60) : 0))) continue;
                var ir = IconRect(it);
                var img = it.Img ?? Icons.Get(it.Icon, true);
                if (it.Selected) Icons.DrawSelected(g, img, ir);
                else
                {
                    if (it.Img != null) { g.InterpolationMode = Icons.EraOn ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic; g.DrawImage(img, ir); g.InterpolationMode = InterpolationMode.NearestNeighbor; }
                    else g.DrawImage(img, ir);
                }
                if (it.Shortcut) Icons.DrawShortcut(g, ir, true);
                if (it == renaming) continue;
                string text;
                var lr = LabelRect(g, it, out text);
                var flags = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                if (it.Selected) using (var b = new SolidBrush(Look.Navy)) g.FillRectangle(b, lr);
                else if (Skin.Modern) { var sh = lr; sh.Offset(Look.S, Look.S); Text95.Draw(g, text, Look.UI, Color.Black, sh, flags); }   // the later looks: a shadow, no box
                else if (wallpaper != null && !Prefs.Get("Wallpaper", "").StartsWith("pattern:")) using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, lr);
                Text95.Draw(g, text, Look.UI, Color.White, lr, flags);
                if (i == focusIndex && ContainsFocus) Look.Focus(g, lr);
            }
            if (band.Width > 0 && band.Height > 0)
                using (var p = new Pen(Color.Black) { DashStyle = DashStyle.Dot }) g.DrawRectangle(p, band);
        }

        Item ItemAt(Point p)
        {
            using (var g = CreateGraphics())
                foreach (var it in items)
                {
                    string t;
                    if (IconRect(it).Contains(p) || LabelRect(g, it, out t).Contains(p)) return it;
                }
            return null;
        }
        List<Item> Selection { get { return items.Where(i => i.Selected).ToList(); } }
        List<string> SelectedFiles { get { return Selection.Where(i => i.Path != null && !i.Path.StartsWith("::") && (File.Exists(i.Path) || Directory.Exists(i.Path))).Select(i => i.Path).ToList(); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            EndRename(true);
            shell.CloseStartMenu();
            var it = ItemAt(e.Location);
            bool ctrl = (ModifierKeys & Keys.Control) != 0;
            if (it == null)
            {
                if (!ctrl) foreach (var i in items) i.Selected = false;
                if (e.Button == MouseButtons.Left) { bandStart = e.Location; band = Rectangle.Empty; Capture = true; }
                Invalidate();
                return;
            }
            focusIndex = items.IndexOf(it);
            if (ctrl && e.Button == MouseButtons.Left) it.Selected = !it.Selected;
            else if (!it.Selected) { foreach (var i in items) i.Selected = false; it.Selected = true; }
            if (e.Button == MouseButtons.Left) { dragStart = e.Location; dragItem = it; }
            Invalidate();
            if (e.Button == MouseButtons.Left && e.Clicks == 2) { dragItem = null; Open(it); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (bandStart != null)
            {
                var s = bandStart.Value;
                var old = band;
                band = Rectangle.FromLTRB(Math.Min(s.X, e.X), Math.Min(s.Y, e.Y), Math.Max(s.X, e.X), Math.Max(s.Y, e.Y));
                foreach (var it in items) it.Selected = band.IntersectsWith(IconRect(it)) || ((ModifierKeys & Keys.Control) != 0 && it.Selected);
                Invalidate();
                return;
            }
            if (dragItem != null && e.Button == MouseButtons.Left && (Math.Abs(e.X - dragStart.X) > Look.P(4) || Math.Abs(e.Y - dragStart.Y) > Look.P(4)))
            {
                dragItem = null;
                var files = SelectedFiles;
                if (files.Count > 0) DoDragDrop(new DataObject(DataFormats.FileDrop, files.ToArray()), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragItem = null;
            if (bandStart != null) { bandStart = null; band = Rectangle.Empty; Capture = false; Invalidate(); }
            if (e.Button != MouseButtons.Right) return;
            var it = ItemAt(e.Location);
            var at = PointToScreen(e.Location);
            if (it == null) { BackgroundMenu(at); return; }
            if (it.Path == Shell.MyComputer)
            {
                var m = Taskbar.NewMenu();
                m.Items.Add(new ToolStripMenuItem("&Open", null, delegate { Open(it); }) { Font = Look.Bold });
                m.Items.Add(new ToolStripMenuItem("&Explore", null, delegate { Shell.OpenExplorer(Shell.MyComputer, true); }));
                m.Items.Add(new ToolStripMenuItem("&Find...", null, delegate { Shell.RunApp("find", ""); }));
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(new ToolStripMenuItem("Map &Network Drive...", null, delegate { Shell.Launch("rundll32.exe", "shell32.dll,SHHelpShortcuts_RunDLL Connect"); }));
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(new ToolStripMenuItem("P&roperties", null, delegate { if (SystemApps.On) Shell.RunApp("system", ""); else Shell.Launch("control.exe", "sysdm.cpl"); }));
                m.Show(at);
            }
            else if (it.Path == Shell.Internet)
            {
                var m = Taskbar.NewMenu();
                m.Items.Add(new ToolStripMenuItem("&Open", null, delegate { Open(it); }) { Font = Look.Bold });
                m.Items.Add(new ToolStripMenuItem("Open &Favorites", null, delegate { try { Directory.CreateDirectory(Browser.FavoritesFolder); } catch { } Shell.OpenExplorer(Browser.FavoritesFolder, false); }));
                m.Show(at);
            }
            else if (it.Path == Shell.RecycleBin)
            {
                var m = Taskbar.NewMenu();
                m.Items.Add(new ToolStripMenuItem("&Open", null, delegate { Open(it); }) { Font = Look.Bold });
                m.Items.Add(new ToolStripMenuItem("&Explore", null, delegate { Shell.OpenExplorer(Shell.RecycleBin, true); }));
                m.Items.Add(new ToolStripMenuItem("Empty Recycle &Bin", null, delegate { try { if (Native.SHEmptyRecycleBin(Handle, null, 4) == 0) Sounds.Play("recycle"); } catch { } LoadItems(); }));
                m.Show(at);
            }
            else
            {
                var files = SelectedFiles;
                if (files.Count > 0) FileOps.ItemMenu(files, this, LoadItems, delegate { BeginRename(it); }).Show(at);
            }
        }

        void BackgroundMenu(Point at)
        {
            var m = Taskbar.NewMenu();
            var arrange = new ToolStripMenuItem("Arrange &Icons"); arrange.DropDown.Renderer = Look.Renderer;
            arrange.DropDownItems.Add(new ToolStripMenuItem("by &Name", null, delegate { LoadItems(); }));
            arrange.DropDownItems.Add(new ToolStripMenuItem("by &Type", null, delegate { SortBy(i => Path.GetExtension(i.Path ?? "")); }));
            arrange.DropDownItems.Add(new ToolStripMenuItem("by Si&ze", null, delegate { SortBy(i => { try { return File.Exists(i.Path) ? new FileInfo(i.Path).Length.ToString("D15") : ""; } catch { return ""; } }); }));
            arrange.DropDownItems.Add(new ToolStripMenuItem("by &Date", null, delegate { SortBy(i => { try { return File.GetLastWriteTime(i.Path).ToString("s"); } catch { return ""; } }); }));
            m.Items.Add(arrange);
            m.Items.Add(new ToolStripMenuItem("Line &up Icons", null, delegate { LayoutItems(); Invalidate(); }));
            m.Items.Add(new ToolStripMenuItem("R&efresh", null, delegate { Reload(); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("&Paste", null, delegate { FileOps.Paste(UserDesktop, this); LoadItems(); }) { Enabled = FileOps.CanPaste });
            m.Items.Add(new ToolStripMenuItem("Paste &Shortcut", null, delegate
            {
                try { foreach (var f in Clipboard.GetFileDropList()) FileOps.CreateShortcut(f, FileOps.UniqueName(UserDesktop, "Shortcut to " + Path.GetFileNameWithoutExtension(f), ".lnk")); } catch { }
                LoadItems();
            }) { Enabled = FileOps.CanPaste });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(FileOps.NewMenu(UserDesktop, this, p => { LoadItems(); var it = items.FirstOrDefault(i => string.Equals(i.Path, p, StringComparison.OrdinalIgnoreCase)); if (it != null) { foreach (var i in items) i.Selected = false; it.Selected = true; BeginRename(it); } }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("P&roperties", null, delegate { Shell.RunApp("display", ""); }));
            m.Show(at);
        }

        void SortBy(Func<Item, string> key)
        {
            var fixedItems = items.Where(i => i.Path != null && i.Path.StartsWith("::") || i.Icon == "documents").ToList();
            var rest = items.Except(fixedItems).OrderBy(key, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            items.Clear(); items.AddRange(fixedItems); items.AddRange(rest);
            LayoutItems(); Invalidate();
        }

        void Open(Item it)
        {
            if (it.Path == Shell.Internet) Shell.RunApp("iexplore", "");
            else if (it.Path == Shell.MyComputer || it.Path == Shell.RecycleBin) Shell.OpenExplorer(it.Path, false);
            else Shell.OpenFile(it.Path);
        }

        // ---- renaming in place ----
        void BeginRename(Item it)
        {
            if (it.Path == null || it.Path.StartsWith("::")) return;
            EndRename(true);
            renaming = it;
            string t;
            Rectangle lr;
            using (var g = CreateGraphics()) lr = LabelRect(g, it, out t);
            renameBox = new TextBox { Text = it.Name, Font = Look.UI, BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center, Multiline = false };
            renameBox.Bounds = new Rectangle(it.Cell.X, lr.Y, it.Cell.Width, lr.Height + Look.P(4));
            renameBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; EndRename(true); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; EndRename(false); }
            };
            renameBox.LostFocus += delegate { BeginInvoke((MethodInvoker)delegate { EndRename(true); }); };
            Controls.Add(renameBox);
            renameBox.Focus();
            string ext = Path.GetExtension(it.Name);
            renameBox.Select(0, ext.Length > 0 && File.Exists(it.Path) ? it.Name.Length - ext.Length : it.Name.Length);
            Invalidate();
        }
        void EndRename(bool commit)
        {
            if (renameBox == null) return;
            var box = renameBox; var it = renaming;
            renameBox = null; renaming = null;
            string newName = box.Text;
            Controls.Remove(box); box.Dispose();
            if (commit && it != null && newName != it.Name)
            {
                string ext = Path.GetExtension(it.Path);
                if (it.Shortcut) newName += ext;
                FileOps.Rename(it.Path, newName, this);
                LoadItems();
            }
            Invalidate();
        }

        // ---- keyboard ----
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (renameBox != null) return;
            var sel = Selection;
            if (e.KeyCode == Keys.Enter) { foreach (var it in sel) Open(it); }
            else if (e.KeyCode == Keys.Delete) { if (FileOps.Delete(SelectedFiles, this, e.Shift)) LoadItems(); }
            else if (e.KeyCode == Keys.F2 && sel.Count == 1) BeginRename(sel[0]);
            else if (e.KeyCode == Keys.F5) Reload();
            else if (e.Control && e.KeyCode == Keys.A) { foreach (var it in items) it.Selected = true; Invalidate(); }
            else if (e.Control && e.KeyCode == Keys.C) FileOps.ToClipboard(SelectedFiles, false);
            else if (e.Control && e.KeyCode == Keys.X) FileOps.ToClipboard(SelectedFiles, true);
            else if (e.Control && e.KeyCode == Keys.V) { FileOps.Paste(UserDesktop, this); LoadItems(); }
            else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down || e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                if (items.Count == 0) return;
                int perCol = 1;
                for (int i = 1; i < items.Count && items[i].Cell.X == items[0].Cell.X; i++) perCol++;
                int f = Math.Max(0, focusIndex);
                if (e.KeyCode == Keys.Up) f--; else if (e.KeyCode == Keys.Down) f++; else if (e.KeyCode == Keys.Left) f -= perCol; else f += perCol;
                f = Math.Max(0, Math.Min(items.Count - 1, f));
                focusIndex = f;
                foreach (var it in items) it.Selected = false;
                items[f].Selected = true;
                Invalidate();
            }
            else if (e.Alt && e.KeyCode == Keys.F4) { e.Handled = true; shell.ShutDown(); }
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Alt | Keys.F4)) { shell.ShutDown(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---- files dropped on the desktop ----
        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effect = DragDropEffects.None; return; }
            var it = ItemAt(PointToClient(new Point(e.X, e.Y)));
            if (it != null && it.Path == Shell.RecycleBin) { e.Effect = DragDropEffects.Move; return; }
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            string target = it != null && it.Path != null && Directory.Exists(it.Path) ? it.Path : UserDesktop;
            if (files.Any(f => string.Equals(Path.GetDirectoryName(f), target, StringComparison.OrdinalIgnoreCase) || string.Equals(f, target, StringComparison.OrdinalIgnoreCase)))
            { e.Effect = DragDropEffects.None; return; }
            bool same = files.Length > 0 && string.Equals(Path.GetPathRoot(files[0]), Path.GetPathRoot(target), StringComparison.OrdinalIgnoreCase);
            e.Effect = (e.KeyState & 8) != 0 ? DragDropEffects.Copy : (e.KeyState & 4) != 0 || same ? DragDropEffects.Move : DragDropEffects.Copy;
            if ((e.AllowedEffect & e.Effect) == 0) e.Effect = e.AllowedEffect & DragDropEffects.Copy;
        }
        protected override void OnDragEnter(DragEventArgs e) { OnDragOver(e); }
        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var files = ((string[])e.Data.GetData(DataFormats.FileDrop)).ToList();
            var it = ItemAt(PointToClient(new Point(e.X, e.Y)));
            if (it != null && it.Path == Shell.RecycleBin) FileOps.Delete(files, this, false);
            else
            {
                string target = it != null && it.Path != null && Directory.Exists(it.Path) ? it.Path : UserDesktop;
                FileOps.Transfer(files, target, e.Effect == DragDropEffects.Move, this);
            }
            LoadItems();
        }

        protected override void OnActivated(EventArgs e) { base.OnActivated(e); Invalidate(); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Invalidate(); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Alt+F4 on the desktop means "shut down", not "close the desktop"
            if (e.CloseReason == CloseReason.UserClosing && !shellClosing) { e.Cancel = true; shell.ShutDown(); return; }
            foreach (var w in watchers) w.Dispose();
            base.OnFormClosing(e);
        }
        bool shellClosing;
        public new void Close() { shellClosing = true; base.Close(); }
    }

    /// <summary>The little 8 x 8 desktop patterns of 1995 (drawn in black over your desktop colour).</summary>
    internal static class Patterns
    {
        public static readonly string[] Names = { "(None)", "Boxes", "Paisley", "Weave", "Scottie", "Diamonds", "Bricks", "Waffle", "Zigzag", "50% Gray" };
        static readonly Dictionary<string, byte[]> bits = new Dictionary<string, byte[]>
        {
            { "Boxes", new byte[] { 0x7F, 0x41, 0x41, 0x41, 0x41, 0x41, 0x7F, 0x00 } },
            { "Paisley", new byte[] { 0x02, 0x07, 0x07, 0x02, 0x20, 0x50, 0x50, 0x20 } },
            { "Weave", new byte[] { 0x88, 0x54, 0x22, 0x45, 0x88, 0x15, 0x22, 0x51 } },
            { "Scottie", new byte[] { 0x40, 0xC0, 0xC8, 0x78, 0x78, 0x48, 0x00, 0x00 } },
            { "Diamonds", new byte[] { 0x20, 0x50, 0x88, 0x50, 0x20, 0x00, 0x00, 0x00 } },
            { "Bricks", new byte[] { 0xFF, 0x80, 0x80, 0x80, 0xFF, 0x08, 0x08, 0x08 } },
            { "Waffle", new byte[] { 0x00, 0x00, 0x00, 0x00, 0x80, 0x80, 0x80, 0xF8 } },
            { "Zigzag", new byte[] { 0x81, 0x42, 0x24, 0x18, 0x81, 0x42, 0x24, 0x18 } },
            { "50% Gray", new byte[] { 0xAA, 0x55, 0xAA, 0x55, 0xAA, 0x55, 0xAA, 0x55 } },
        };
        public static Bitmap Make(string name, Color back)
        {
            byte[] b;
            if (!bits.TryGetValue(name, out b)) return null;
            int s = Look.S;
            var bmp = new Bitmap(8 * s, 8 * s);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(back);
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 8; x++)
                        if ((b[y] & (0x80 >> x)) != 0) g.FillRectangle(Brushes.Black, x * s, y * s, s, s);
            }
            return bmp;
        }
    }
}
