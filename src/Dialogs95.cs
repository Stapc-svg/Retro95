// Retro95 - the dialog boxes: messages, questions, Properties, Taskbar Properties, Shut Down, Welcome, About and Help.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Retro95
{
    internal static class Dialogs
    {
        /// <summary>A plain dialog window: grey, fixed size, Escape closes it.</summary>
        public static Window95 Make(string title, int w, int h)
        {
            var f = new Window95 { Text = title };
            f.MakeDialog();
            f.SetInnerSize(Look.P(w), Look.P(h));
            return f;
        }
        public static void Run(Window95 f, Form owner)
        {
            f.CenterOn(owner);
            if (owner != null && owner.Visible) f.ShowDialog(owner); else { f.ShowInTaskbar = true; f.TopMost = owner == null && Application.OpenForms.Count == 0 ? false : f.TopMost; f.ShowDialog(); }
        }
        static Label Text(string s, int x, int y, int w, int h)
        {
            return new Label { Text = s, Location = new Point(Look.P(x), Look.P(y)), Size = new Size(Look.P(w), Look.P(h)), Font = Look.UI, BackColor = Color.Transparent, UseMnemonic = true };
        }
        static PictureBox Pic(string icon, int x, int y)
        {
            return new PictureBox { Image = Icons.Get(icon, true), Location = new Point(Look.P(x), Look.P(y)), Size = new Size(Look.P(32), Look.P(32)), BackColor = Color.Transparent };
        }

        // ---- message boxes ----
        static DialogResult Box(Form owner, string text, string title, string icon, string[] buttons, DialogResult[] results)
        {
            int textW;
            Size sz;
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
            {
                sz = Text95.Measure(text, Look.UI, new Size(Look.P(330), 2000), TextFormatFlags.WordBreak);
                textW = Math.Max(sz.Width, Look.P(120));
            }
            int iconW = icon != null ? Look.P(32 + 14) : 0;
            int btnW = Look.P(75), gap = Look.P(6);
            int buttonsW = buttons.Length * btnW + (buttons.Length - 1) * gap;
            int w = Math.Max(iconW + textW + Look.P(24), buttonsW + Look.P(24));
            int textH = Math.Max(sz.Height, icon != null ? Look.P(32) : 0);
            int h = Look.P(12) + textH + Look.P(16) + Look.P(23) + Look.P(10);
            var f = new Window95 { Text = title };
            f.MakeDialog();
            f.SetInnerSize(w, h);
            var inner = f.Inner;
            if (icon != null) { var p = Pic(icon, 0, 0); p.Location = new Point(inner.X + Look.P(12), inner.Y + Look.P(12)); f.Controls.Add(p); }
            var l = new Label { Text = text, Font = Look.UI, Location = new Point(inner.X + Look.P(12) + iconW, inner.Y + Look.P(12) + Math.Max(0, (textH - sz.Height) / 2)), Size = new Size(textW + Look.P(4), sz.Height + Look.P(2)), UseMnemonic = false };
            f.Controls.Add(l);
            int x = inner.X + (inner.Width - buttonsW) / 2, y = inner.Y + Look.P(12) + textH + Look.P(16);
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = new Button95(buttons[i]) { DialogResult = results[i], Location = new Point(x + i * (btnW + gap), y) };
                f.Controls.Add(b);
                if (i == 0) f.AcceptButton = b;
                if (results[i] == DialogResult.Cancel || results[i] == DialogResult.No || buttons.Length == 1) f.CancelButton = b;
            }
            if (icon == "error" || icon == "warning") Sounds.Play("chord");
            else if (icon == "question" || icon == "recycle") Sounds.Play("question");
            else if (icon == "info") Sounds.Play("asterisk");
            Run(f, owner);
            return f.DialogResult;
        }

        public static void Message(Form owner, string text, string title, string icon)
        {
            Box(owner, text, title, icon, new[] { "OK" }, new[] { DialogResult.OK });
        }
        public static bool YesNo(Form owner, string text, string title, string icon)
        {
            return Box(owner, text, title, icon ?? "question", new[] { "&Yes", "&No" }, new[] { DialogResult.Yes, DialogResult.No }) == DialogResult.Yes;
        }
        /// <summary>Yes / No / Cancel: returns Yes, No or Cancel.</summary>
        public static DialogResult YesNoCancel(Form owner, string text, string title)
        {
            return Box(owner, text, title, "warning", new[] { "&Yes", "&No", "Cancel" }, new[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel });
        }

        public static string Input(Form owner, string title, string prompt, string value)
        {
            var f = Make(title, 320, 96);
            var inner = f.Inner;
            var l = Text(prompt, 0, 0, 300, 16); l.Location = new Point(inner.X + Look.P(10), inner.Y + Look.P(10));
            var t = new TextBox { Text = value ?? "", Font = Look.UI, Location = new Point(inner.X + Look.P(10), inner.Y + Look.P(30)), Width = inner.Width - Look.P(20) };
            var ok = new Button95("OK") { DialogResult = DialogResult.OK, Location = new Point(inner.Right - Look.P(166), inner.Y + Look.P(62)) };
            var cancel = new Button95("Cancel") { DialogResult = DialogResult.Cancel, Location = new Point(inner.Right - Look.P(85), inner.Y + Look.P(62)) };
            f.Controls.AddRange(new Control[] { l, t, ok, cancel });
            f.AcceptButton = ok; f.CancelButton = cancel;
            Run(f, owner);
            return f.DialogResult == DialogResult.OK ? t.Text : null;
        }

        // ---- About / Help / Welcome ----
        public static void About(Form owner)
        {
            var f = Make("About Retro95", 360, 250);
            var inner = f.Inner;
            var logo = new PictureBox { Image = Icons.Get("logo", Look.P(64)), Size = new Size(Look.P(64), Look.P(64)), Location = new Point(inner.X + Look.P(14), inner.Y + Look.P(14)) };
            f.Controls.Add(logo);
            string mem = "";
            try
            {
                var ci = new Microsoft.VisualBasic.Devices.ComputerInfo();
                mem = "Physical memory available to Windows: " + (ci.TotalPhysicalMemory / 1024).ToString("N0") + " KB";
            }
            catch { }
            int x = inner.X + Look.P(92);
            var lines = new[] {
                "Retro95 Shell",
                "Version " + typeof(Dialogs).Assembly.GetName().Version.ToString(3),
                "A 1995-style desktop for Windows 11",
                "Free and open source (MIT license)",
                "",
                "Running on: " + Environment.OSVersion.VersionString,
                mem,
                "Resources: plenty. It's not 1995 any more.",
            };
            var l = new Label { Text = string.Join("\n", lines), Font = Look.UI, Location = new Point(x, inner.Y + Look.P(14)), Size = new Size(inner.Right - x - Look.P(10), Look.P(150)) };
            f.Controls.Add(l);
            f.Controls.Add(new EtchLine { Location = new Point(x, inner.Y + Look.P(170)), Width = inner.Right - x - Look.P(10) });
            var ok = new Button95("OK") { DialogResult = DialogResult.OK, Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(33)) };
            f.Controls.Add(ok); f.AcceptButton = ok; f.CancelButton = ok;
            Run(f, owner);
        }

        static readonly string[][] tips = {
            new[] { "Start", "To open a program, click the Start button, point to Programs, and then click the program. Your real Windows 11 programs are all there, under Programs." },
            new[] { "Windows key", "Press the Windows key (or Ctrl+Esc) to open the Start menu. Win+E, Win+R and other shortcuts still do what Windows 11 does." },
            new[] { "Switching", "Every open window has a button on the taskbar. Click it to switch to that window; click it again to minimize the window. Right-click it for Restore, Minimize, Maximize and Close." },
            new[] { "Explorer", "Double-click My Computer to browse your drives. Choose View > Details to see sizes and dates, or right-click a file to copy, rename or delete it. Drag files between windows to move them." },
            new[] { "Explore view", "Right-click My Computer or a folder and choose Explore to see the folder tree on the left, like the 1995 Windows Explorer." },
            new[] { "Recycle Bin", "Deleted files go to the real Windows Recycle Bin. Open the Recycle Bin on the desktop to restore them. Hold Shift while deleting to delete for good." },
            new[] { "Display", "Right-click the desktop and choose Properties to change the desktop colour, pattern or wallpaper, or to turn on 1998-style gradient title bars." },
            new[] { "Going back", "To get the Windows 11 taskbar back, click Start > Shut Down and choose \"Return to Windows 11\". If Retro95 ever stops unexpectedly, run Retro95.exe --restore." },
            new[] { "Apps", "Retro95 comes with Notepad, Write, Paint, Calculator and Mines, under Start > Programs > Accessories." },
        };

        public static void Welcome()
        {
            var f = Make("Welcome", 470, 270);
            var inner = f.Inner;
            int k = new Random().Next(tips.Length);
            var head = new Label { Text = "Welcome to Retro95", Font = Look.MakeFont("Times New Roman", 24, FontStyle.Bold), Location = new Point(inner.X + Look.P(14), inner.Y + Look.P(10)), AutoSize = true };
            var panel = new Panel { Location = new Point(inner.X + Look.P(14), inner.Y + Look.P(52)), Size = new Size(Look.P(340), Look.P(170)), BackColor = Look.InfoBack, BorderStyle = BorderStyle.Fixed3D };
            var bulb = new PictureBox { Image = Icons.Get("info", true), Location = new Point(Look.P(10), Look.P(10)), Size = new Size(Look.P(32), Look.P(32)) };
            var did = new Label { Text = "Did you know...", Font = Look.MakeFont("Microsoft Sans Serif", 14, FontStyle.Bold), Location = new Point(Look.P(52), Look.P(16)), AutoSize = true };
            var tip = new Label { Text = tips[k][1], Font = Look.UI, Location = new Point(Look.P(52), Look.P(48)), Size = new Size(Look.P(276), Look.P(110)) };
            panel.Controls.AddRange(new Control[] { bulb, did, tip });
            int bx = inner.Right - Look.P(95);
            var b1 = new Button95("&What's New", delegate { k = Array.FindIndex(tips, t => t[0] == "Going back"); tip.Text = tips[k][1]; }) { Location = new Point(bx, inner.Y + Look.P(52)), Width = Look.P(85) };
            var b2 = new Button95("&Online Help", delegate { HelpTopics(f); }) { Location = new Point(bx, inner.Y + Look.P(80)), Width = Look.P(85) };
            var b4 = new Button95("Retro95 &Tour", delegate { f.Close(); Tour.Open(); }) { Location = new Point(bx, inner.Y + Look.P(108)), Width = Look.P(85) };
            var b3 = new Button95("&Next Tip", delegate { k = (k + 1) % tips.Length; tip.Text = tips[k][1]; }) { Location = new Point(bx, inner.Y + Look.P(136)), Width = Look.P(85) };
            var close = new Button95("Close") { DialogResult = DialogResult.OK, Location = new Point(bx, inner.Y + Look.P(194)), Width = Look.P(85) };
            var show = new CheckBox { Text = "&Show this Welcome Screen next time you start Retro95", Font = Look.UI, Checked = Prefs.Get("WelcomeAtStart", false), Location = new Point(inner.X + Look.P(14), inner.Y + Look.P(232)), AutoSize = true };
            f.Controls.AddRange(new Control[] { head, panel, b1, b2, b4, b3, close, show });
            f.AcceptButton = close; f.CancelButton = close;
            f.ShowInTaskbar = true;
            f.CenterOn(null);
            f.ShowDialog();
            Prefs.Set("WelcomeAtStart", show.Checked);
        }

        public static void HelpTopics(Form owner)
        {
            var f = Make("Help Topics: Retro95 Help", 520, 330);
            var inner = f.Inner;
            var list = new ListBox { Font = Look.UI, Location = new Point(inner.X + Look.P(10), inner.Y + Look.P(10)), Size = new Size(Look.P(150), Look.P(270)), IntegralHeight = false };
            var text = new TextBox { Font = Look.UI, Multiline = true, ReadOnly = true, BackColor = Color.White, ScrollBars = ScrollBars.Vertical, Location = new Point(inner.X + Look.P(168), inner.Y + Look.P(10)), Size = new Size(inner.Width - Look.P(178), Look.P(270)) };
            foreach (var t in tips) list.Items.Add(t[0]);
            list.SelectedIndexChanged += delegate { if (list.SelectedIndex >= 0) text.Text = tips[list.SelectedIndex][1]; };
            var close = new Button95("Close") { DialogResult = DialogResult.OK, Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(33)) };
            f.Controls.AddRange(new Control[] { list, text, close });
            f.AcceptButton = close; f.CancelButton = close;
            list.SelectedIndex = 0;
            Run(f, owner);
        }

        // ---- Properties ----
        public static void Properties(Form owner, List<string> paths)
        {
            if (paths == null || paths.Count == 0) return;
            string first = paths[0];
            bool isDrive = paths.Count == 1 && first.Length <= 3 && first.EndsWith(":\\");
            string title = paths.Count == 1 ? (isDrive ? Explorer.TitleFor(first) : FileOps.DisplayName(first)) + " Properties" : "Properties";
            var f = Make(title, 360, 400);
            var inner = f.Inner;
            var tabs = new TabControl { Font = Look.UI, Location = new Point(inner.X + Look.P(6), inner.Y + Look.P(6)), Size = new Size(inner.Width - Look.P(12), inner.Height - Look.P(44)) };
            var page = new TabPage("General") { BackColor = Look.Face, UseVisualStyleBackColor = false };
            tabs.TabPages.Add(page);
            f.Controls.Add(tabs);
            int y = Look.P(12), lx = Look.P(12), vx = Look.P(100), vw = tabs.Width - Look.P(120);
            Action<string, string> row = (label, value) =>
            {
                page.Controls.Add(new Label { Text = label, Font = Look.UI, Location = new Point(lx, y), Size = new Size(vx - lx, Look.P(16)) });
                page.Controls.Add(new Label { Text = value, Font = Look.UI, Location = new Point(vx, y), Size = new Size(vw, Look.P(16)), AutoEllipsis = true, UseMnemonic = false });
                y += Look.P(20);
            };
            Action etch = () => { page.Controls.Add(new EtchLine { Location = new Point(lx, y + Look.P(2)), Width = tabs.Width - Look.P(30) }); y += Look.P(10); };
            var attrs = new List<CheckBox>();
            Action apply = null;

            if (isDrive)
            {
                var d = new DriveInfo(first);
                page.Controls.Add(Pic(Explorer.DriveIcon(d), 12, 10));
                var label = new TextBox { Font = Look.UI, Location = new Point(vx, Look.P(16)), Width = vw };
                try { label.Text = d.IsReady ? d.VolumeLabel : ""; } catch { }
                page.Controls.Add(label);
                y = Look.P(52); etch();
                row("Type:", d.DriveType == DriveType.Fixed ? "Local Disk" : d.DriveType.ToString());
                try { row("File system:", d.IsReady ? d.DriveFormat : ""); } catch { }
                etch();
                long total = 0, free = 0;
                try { if (d.IsReady) { total = d.TotalSize; free = d.TotalFreeSpace; } } catch { }
                var pie = new DrivePie { Used = total - free, Free = free, Location = new Point(lx, y), Size = new Size(tabs.Width - Look.P(30), Look.P(150)) };
                page.Controls.Add(pie);
                string origLabel = label.Text;
                apply = delegate { if (label.Text != origLabel) try { d.VolumeLabel = label.Text; } catch (Exception ex) { Message(f, "Cannot change the label: " + ex.Message, "Error", "error"); } };
            }
            else if (paths.Count == 1)
            {
                bool dir = Directory.Exists(first);
                string ext = Path.GetExtension(first).ToLowerInvariant();
                var ic = dir ? null : Native.ShellIcon(first, true, false);
                if (ic != null) { page.Controls.Add(new PictureBox { Image = Icons.Era(ic, 32), Location = new Point(lx, Look.P(10)), Size = new Size(Look.P(32), Look.P(32)), SizeMode = PictureBoxSizeMode.Zoom }); }
                else page.Controls.Add(Pic(dir ? "folder" : "blank", 12, 10));
                page.Controls.Add(new Label { Text = FileOps.DisplayName(first), Font = Look.UI, Location = new Point(vx, Look.P(20)), Size = new Size(vw, Look.P(16)), UseMnemonic = false });
                y = Look.P(52); etch();
                string tn = dir ? "" : Native.TypeName(first, false);
                row("Type:", dir ? "File Folder" : (tn.Length > 0 ? tn : ext.TrimStart('.').ToUpperInvariant() + " File"));
                row("Location:", Path.GetDirectoryName(first.TrimEnd('\\')) ?? "");
                var sizeLabel = new Label { Font = Look.UI, Location = new Point(vx, y), Size = new Size(vw, Look.P(16)) };
                page.Controls.Add(new Label { Text = "Size:", Font = Look.UI, Location = new Point(lx, y), Size = new Size(vx - lx, Look.P(16)) });
                page.Controls.Add(sizeLabel); y += Look.P(20);
                Label contains = null;
                if (dir)
                {
                    contains = new Label { Font = Look.UI, Location = new Point(vx, y), Size = new Size(vw, Look.P(16)) };
                    page.Controls.Add(new Label { Text = "Contains:", Font = Look.UI, Location = new Point(lx, y), Size = new Size(vx - lx, Look.P(16)) });
                    page.Controls.Add(contains); y += Look.P(20);
                    MeasureFolder(f, first, sizeLabel, contains);
                }
                else { long len = new FileInfo(first).Length; sizeLabel.Text = FileOps.Size(len) + " (" + len.ToString("N0") + " bytes)"; }
                if (ext == ".lnk") { string target = FileOps.ShortcutTarget(first); if (!string.IsNullOrEmpty(target)) row("Target:", target); }
                etch();
                var info = dir ? (FileSystemInfo)new DirectoryInfo(first) : new FileInfo(first);
                row("Created:", info.CreationTime.ToString("dddd, MMMM d, yyyy h:mm:ss tt"));
                row("Modified:", info.LastWriteTime.ToString("dddd, MMMM d, yyyy h:mm:ss tt"));
                row("Accessed:", info.LastAccessTime.ToString("dddd, MMMM d, yyyy"));
                etch();
                page.Controls.Add(new Label { Text = "Attributes:", Font = Look.UI, Location = new Point(lx, y), Size = new Size(vx - lx, Look.P(16)) });
                var a = info.Attributes;
                var names = new[] { "&Read-only", "Hi&dden", "Ar&chive", "S&ystem" };
                var flags = new[] { FileAttributes.ReadOnly, FileAttributes.Hidden, FileAttributes.Archive, FileAttributes.System };
                for (int i = 0; i < 4; i++)
                {
                    var cb = new CheckBox { Text = names[i], Font = Look.UI, Checked = (a & flags[i]) != 0, Location = new Point(vx + (i % 2) * Look.P(110), y + (i / 2) * Look.P(20)), AutoSize = true, Tag = flags[i] };
                    attrs.Add(cb); page.Controls.Add(cb);
                }
                apply = delegate
                {
                    try
                    {
                        var na = info.Attributes;
                        foreach (var cb in attrs) { var fl = (FileAttributes)cb.Tag; na = cb.Checked ? na | fl : na & ~fl; }
                        if (na != info.Attributes) File.SetAttributes(first, na);
                    }
                    catch (Exception ex) { Message(f, "Cannot change the attributes: " + ex.Message, "Error", "error"); }
                };
                if (ext == ".exe" || ext == ".lnk")
                {
                    var b = new Button95("Windows Properties...", delegate { try { Process.Start(new ProcessStartInfo(first) { Verb = "properties", UseShellExecute = true }); } catch { } }) { Width = Look.P(130), Location = new Point(lx, tabs.Height - Look.P(60)) };
                    page.Controls.Add(b);
                }
            }
            else
            {
                page.Controls.Add(Pic("documents", 12, 10));
                int files = paths.Count(File.Exists), dirs = paths.Count(Directory.Exists);
                page.Controls.Add(new Label { Text = files + " File(s), " + dirs + " Folder(s)", Font = Look.UI, Location = new Point(vx, Look.P(20)), Size = new Size(vw, Look.P(16)) });
                y = Look.P(52); etch();
                row("Type:", "Multiple types");
                row("Location:", "All in " + Path.GetDirectoryName(first.TrimEnd('\\')));
                var sizeLabel = new Label { Font = Look.UI, Location = new Point(vx, y), Size = new Size(vw, Look.P(16)) };
                page.Controls.Add(new Label { Text = "Size:", Font = Look.UI, Location = new Point(lx, y), Size = new Size(vx - lx, Look.P(16)) });
                page.Controls.Add(sizeLabel);
                long total = 0;
                foreach (var p in paths) if (File.Exists(p)) total += new FileInfo(p).Length;
                sizeLabel.Text = FileOps.Size(total) + " (" + total.ToString("N0") + " bytes)" + (dirs > 0 ? " + folders" : "");
            }

            var ok = new Button95("OK", delegate { if (apply != null) apply(); f.Close(); }) { Location = new Point(inner.Right - Look.P(247), inner.Bottom - Look.P(31)) };
            var cancel = new Button95("Cancel") { DialogResult = DialogResult.Cancel, Location = new Point(inner.Right - Look.P(166), inner.Bottom - Look.P(31)) };
            var applyB = new Button95("&Apply", delegate { if (apply != null) apply(); }) { Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(31)) };
            f.Controls.AddRange(new Control[] { ok, cancel, applyB });
            f.AcceptButton = ok; f.CancelButton = cancel;
            Run(f, owner);
        }

        static void MeasureFolder(Form f, string dir, Label size, Label contains)
        {
            size.Text = "Calculating..."; contains.Text = "";
            var t = new Thread(delegate ()
            {
                long total = 0; int files = 0, folders = 0;
                var stack = new Stack<string>(); stack.Push(dir);
                var last = DateTime.Now;
                while (stack.Count > 0 && !f.IsDisposed)
                {
                    string d = stack.Pop();
                    try
                    {
                        foreach (var s in Directory.EnumerateDirectories(d)) { folders++; stack.Push(s); }
                        foreach (var fi in new DirectoryInfo(d).EnumerateFiles()) { files++; total += fi.Length; }
                    }
                    catch { }
                    if ((DateTime.Now - last).TotalMilliseconds > 250) { last = DateTime.Now; Show(f, size, contains, total, files, folders, false); }
                }
                Show(f, size, contains, total, files, folders, true);
            }) { IsBackground = true };
            t.Start();
        }
        static void Show(Form f, Label size, Label contains, long total, int files, int folders, bool done)
        {
            try
            {
                if (f.IsDisposed || !f.IsHandleCreated) return;
                f.BeginInvoke((MethodInvoker)delegate
                {
                    size.Text = FileOps.Size(total) + " (" + total.ToString("N0") + " bytes)" + (done ? "" : "...");
                    contains.Text = files.ToString("N0") + " Files, " + folders.ToString("N0") + " Folders";
                });
            }
            catch { }
        }

        // ---- folder options ----
        public static bool FolderOptions(Form owner)
        {
            var f = Make("Options", 340, 200);
            var inner = f.Inner;
            var tabs = new TabControl { Font = Look.UI, Location = new Point(inner.X + Look.P(6), inner.Y + Look.P(6)), Size = new Size(inner.Width - Look.P(12), inner.Height - Look.P(44)) };
            var page = new TabPage("View") { BackColor = Look.Face };
            tabs.TabPages.Add(page);
            var hidden = new CheckBox { Text = "Show &all files (including hidden and system files)", Font = Look.UI, Checked = Prefs.Get("ShowHidden", false), Location = new Point(Look.P(12), Look.P(16)), AutoSize = true };
            var ext = new CheckBox { Text = "&Hide MS-DOS file extensions for file types", Font = Look.UI, Checked = Prefs.Get("HideExt", false), Location = new Point(Look.P(12), Look.P(40)), AutoSize = true };
            var own = new CheckBox { Text = "Open text, RTF and BMP files with Retro95's &own apps", Font = Look.UI, Checked = Prefs.Get("OwnApps", true), Location = new Point(Look.P(12), Look.P(64)), AutoSize = true };
            page.Controls.AddRange(new Control[] { hidden, ext, own });
            var ok = new Button95("OK") { DialogResult = DialogResult.OK, Location = new Point(inner.Right - Look.P(166), inner.Bottom - Look.P(31)) };
            var cancel = new Button95("Cancel") { DialogResult = DialogResult.Cancel, Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(31)) };
            f.Controls.AddRange(new Control[] { tabs, ok, cancel });
            f.AcceptButton = ok; f.CancelButton = cancel;
            Run(f, owner);
            if (f.DialogResult != DialogResult.OK) return false;
            Prefs.Set("ShowHidden", hidden.Checked); Prefs.Set("HideExt", ext.Checked); Prefs.Set("OwnApps", own.Checked);
            return true;
        }

        // ---- Taskbar Properties ----
        public static Window95 TaskbarProperties(Shell shell)
        {
            var f = Make("Taskbar Properties", 400, 552);
            var inner = f.Inner;
            var tabs = new TabControl { Font = Look.UI, Location = new Point(inner.X + Look.P(6), inner.Y + Look.P(6)), Size = new Size(inner.Width - Look.P(12), inner.Height - Look.P(44)) };
            var page = new TabPage("Taskbar Options") { BackColor = Look.Face };
            var page2 = new TabPage("Start Menu Programs") { BackColor = Look.Face };
            var page3 = new TabPage("Classic Look") { BackColor = Look.Face };
            tabs.TabPages.Add(page); tabs.TabPages.Add(page2); tabs.TabPages.Add(page3);
            page.Controls.Add(new TaskbarPreview { Location = new Point(Look.P(12), Look.P(10)), Size = new Size(tabs.Width - Look.P(30), Look.P(70)) });
            int y = Look.P(92);
            var boxes = new List<KeyValuePair<string, CheckBox>>();
            Action<string, string, bool, bool> add = (key, text, def, enabled) =>
            {
                var cb = new CheckBox { Text = text, Font = Look.UI, Checked = key == null ? def : Prefs.Get(key, def), Enabled = enabled, Location = new Point(Look.P(12), y), AutoSize = true };
                page.Controls.Add(cb); y += Look.P(21);
                if (key != null) boxes.Add(new KeyValuePair<string, CheckBox>(key, cb));
            };
            add(null, "Always on &top", true, false);
            add("AutoHide", "A&uto hide", false, true);
            add("WinKey", "The &Windows key opens the Retro95 Start menu", true, true);
            add("ReplaceTaskbar", "&Hide the Windows 11 taskbar while Retro95 runs", true, true);
            add("Desktop", "Show the Retro95 &desktop (icons and wallpaper)", true, true);
            add("DeskDocs", "Show My D&ocuments on the desktop", true, true);
            add("DeskInternet", "Show The &Internet on the desktop", true, true);
            add("Sound", "Play the start-up &sound", true, true);
            add("Gradient", "&Gradient title bars (the 1998 look)", false, true);
            add("ClassicAnimation", "1995 minimize and restore a&nimation", true, Native.IsWindows);
            add("OutlineDrag", "Move and size windows as an out&line, like 1995", true, Native.IsWindows);
            add("RetroIcons", "&16-color 1995 icons for other programs", true, true);
            add("TrayIcons", "Show background programs' i&cons next to the clock", true, Native.IsWindows);
            add("ClassicBalloons", "Show their messages as 1995 &pop-ups", true, Native.IsWindows);
            add("ClassicScreenshot", "Print Screen and Windows+Shift+S open the 1995 S&creenshot", true, Native.IsWindows);
            add("ClassicAltTab", "Alt+Tab shows the 1995 &window switcher", true, Native.IsWindows);
            add("ClassicSystemApps", "Open Windows' Notepad, Paint, Task Manager... as the 1995 &ones", true, Native.IsWindows);
            add("DeveloperMode", "De&veloper mode: open folders in the regular Windows Explorer", false, Native.IsWindows);
            var startup = new CheckBox { Text = "Start Retro95 when I sign &in to Windows", Font = Look.UI, Checked = AutoStart, Location = new Point(Look.P(12), y), AutoSize = true };
            page.Controls.Add(startup);

            page2.Controls.Add(new Label { Text = "Customize Start Menu\n\nYou can customize your Start menu by adding or removing items from it. The Programs menu shows the shortcuts in your Start Menu folders.", Font = Look.UI, Location = new Point(Look.P(12), Look.P(12)), Size = new Size(tabs.Width - Look.P(40), Look.P(80)) });
            page2.Controls.Add(new Button95("&Advanced...", delegate { Shell.OpenExplorer(StartMenu.UserStartMenu, true); }) { Location = new Point(Look.P(12), Look.P(100)) });
            page2.Controls.Add(new Button95("A&dd...", delegate { Shell.OpenExplorer(Path.Combine(StartMenu.UserStartMenu, "Programs"), false); }) { Location = new Point(Look.P(95), Look.P(100)) });
            page2.Controls.Add(new EtchLine { Location = new Point(Look.P(12), Look.P(140)), Width = tabs.Width - Look.P(40) });
            page2.Controls.Add(new Label { Text = "Documents Menu\n\nTo remove the contents of the Documents menu, click Clear.", Font = Look.UI, Location = new Point(Look.P(12), Look.P(150)), Size = new Size(tabs.Width - Look.P(40), Look.P(50)) });
            page2.Controls.Add(new Button95("&Clear", delegate
            {
                try { foreach (var l in Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.Recent), "*.lnk")) File.Delete(l); } catch { }
            }) { Location = new Point(Look.P(12), Look.P(205)) });
            page2.Controls.Add(new EtchLine { Location = new Point(Look.P(12), Look.P(242)), Width = tabs.Width - Look.P(40) });
            page2.Controls.Add(new Label { Text = "Pinned Programs\n\nRetro95's own programs (Internet Explorer, Explorer, Notepad, Paint...) are pinned to the top of the Start menu. Right-click any program in the Start menu to pin or unpin it.", Font = Look.UI, Location = new Point(Look.P(12), Look.P(252)), Size = new Size(tabs.Width - Look.P(40), Look.P(84)) });
            page2.Controls.Add(new Button95("&Pin Retro95 Programs", delegate { Pins.PinShellApps(); }) { Location = new Point(Look.P(12), Look.P(340)), Width = Look.P(130) });
            page2.Controls.Add(new Button95("U&npin Them", delegate { Pins.UnpinShellApps(); }) { Location = new Point(Look.P(150), Look.P(340)), Width = Look.P(90) });

            // ---- Classic Look: the real font, and the original icons from the user's own Windows 95 files ----
            int pw = tabs.Width - Look.P(40);
            var classicFont = new CheckBox { Text = "Use the classic &MS Sans Serif bitmap font (no smoothing)", Font = Look.UI, Checked = Prefs.Get("ClassicFont", true), Location = new Point(Look.P(12), Look.P(12)), AutoSize = true, Enabled = Native.IsWindows };
            page3.Controls.Add(classicFont);
            var classicButtons = new CheckBox { Text = "Put 1995 &close, minimize and maximize buttons on all apps", Font = Look.UI, Checked = Prefs.Get("ClassicButtons", true), Location = new Point(Look.P(12), Look.P(68)), AutoSize = true, Enabled = Native.IsWindows };
            page3.Controls.Add(classicButtons);
            var classicTitles = new CheckBox { Text = "...and 1995 &title bars where the app lets Windows draw its title", Font = Look.UI, Checked = Prefs.Get("ClassicTitles", true), Location = new Point(Look.P(28), Look.P(88)), AutoSize = true, Enabled = Native.IsWindows };
            page3.Controls.Add(classicTitles);
            var classicBorders = new CheckBox { Text = "...and a 1995 window &frame all the way around them", Font = Look.UI, Checked = Prefs.Get("ClassicBorders", true), Location = new Point(Look.P(28), Look.P(106)), AutoSize = true, Enabled = Native.IsWindows };
            page3.Controls.Add(classicBorders);
            page3.Controls.Add(new Label { Text = Text95.HasRaster || !Native.IsWindows ? "Windows draws Retro95's text in the original 1995 font. Open windows change when you open them again."
                : "MS Sans Serif isn't installed, so Retro95 uses Microsoft Sans Serif without smoothing.", Font = Look.UI, Location = new Point(Look.P(28), Look.P(34)), Size = new Size(pw - Look.P(16), Look.P(30)) });
            page3.Controls.Add(new EtchLine { Location = new Point(Look.P(12), Look.P(130)), Width = pw });
            page3.Controls.Add(new Label { Text = "Original icons\n\nRetro95 can't include Microsoft's icons, but it can use ones you have: click Import Icon Pack for a .zip of icons (like win95-winxp_icons), or copy SHELL32.DLL, EXPLORER.EXE, NOTEPAD.EXE and the .CPL files (or the whole WINDOWS folder) into this folder. A picture named like an icon (logo.png, folder.ico, banner.png) replaces just that one.", Font = Look.UI, Location = new Point(Look.P(12), Look.P(138)), Size = new Size(pw, Look.P(112)) });
            var iconDir = new TextBox { Text = Classic.Folder, Font = Look.UI, Location = new Point(Look.P(12), Look.P(254)), Width = pw - Look.P(82) };
            page3.Controls.Add(iconDir);
            page3.Controls.Add(new Button95("&Browse...", delegate
            {
                using (var fb = new FolderBrowserDialog { SelectedPath = iconDir.Text, Description = "Choose the folder with your Windows 95 files or icons." })
                    if (fb.ShowDialog(f) == DialogResult.OK) iconDir.Text = fb.SelectedPath;
            }) { Location = new Point(Look.P(12) + pw - Look.P(75), Look.P(252)) });
            var found = new Label { Text = "", Font = Look.UI, Location = new Point(Look.P(12), Look.P(282)), Size = new Size(pw, Look.P(30)) };
            Action check = delegate
            {
                string old = Prefs.Get("IconFolder", "");
                Prefs.Set("IconFolder", iconDir.Text.Trim() == Classic.DefaultFolder ? "" : iconDir.Text.Trim());
                found.Text = Classic.Summary();
                Prefs.Set("IconFolder", old);
                Icons.Reset();
            };
            page3.Controls.Add(found);
            page3.Controls.Add(new Button95("&Open Folder", delegate
            {
                try { Directory.CreateDirectory(iconDir.Text); Shell.OpenExplorer(iconDir.Text, false); } catch (Exception ex) { Message(f, ex.Message, "Taskbar Properties", "error"); }
            }) { Location = new Point(Look.P(12), Look.P(310)) });
            page3.Controls.Add(new Button95("&Check", delegate { check(); }) { Location = new Point(Look.P(93), Look.P(310)) });
            page3.Controls.Add(new Button95("&Import Icon Pack...", delegate
            {
                using (var d = new OpenFileDialog { Title = "Import Icon Pack", Filter = "Icon packs (*.zip)|*.zip|All files (*.*)|*.*" })
                {
                    string guess = Classic.FindPack();
                    if (guess != null) { d.InitialDirectory = Path.GetDirectoryName(guess); d.FileName = Path.GetFileName(guess); }
                    if (d.ShowDialog(f) != DialogResult.OK) return;
                    try
                    {
                        int n = Classic.ImportPack(d.FileName);
                        iconDir.Text = Classic.DefaultFolder;
                        check();
                        Message(f, n > 0 ? "Copied " + n + " icons from the pack. Open windows show them when you open them again." : "No icons Retro95 knows were found in that file.", "Import Icon Pack", n > 0 ? "info" : "warning");
                    }
                    catch (Exception ex) { Message(f, "The icon pack couldn't be read.\n\n" + ex.Message, "Import Icon Pack", "error"); }
                }
            }) { Location = new Point(Look.P(174), Look.P(310)), Width = Look.P(120) });
            check();

            Action apply = delegate
            {
                Prefs.Set("ClassicFont", classicFont.Checked);
                Prefs.Set("ClassicButtons", classicButtons.Checked);
                Prefs.Set("ClassicTitles", classicTitles.Checked);
                Prefs.Set("ClassicBorders", classicBorders.Checked);
                Prefs.Set("IconFolder", iconDir.Text.Trim() == Classic.DefaultFolder ? "" : iconDir.Text.Trim());
                Icons.Reset();
                foreach (var kv in boxes) Prefs.Set(kv.Key, kv.Value.Checked);
                if (startup.Checked != AutoStart) AutoStart = startup.Checked;
                if (shell != null) shell.Reload(); else Shell.SignalReload();
            };
            var ok = new Button95("OK", delegate { apply(); f.Close(); }) { Location = new Point(inner.Right - Look.P(247), inner.Bottom - Look.P(31)) };
            var cancel = new Button95("Cancel") { DialogResult = DialogResult.Cancel, Location = new Point(inner.Right - Look.P(166), inner.Bottom - Look.P(31)) };
            var applyB = new Button95("&Apply", delegate { apply(); }) { Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(31)) };
            f.Controls.AddRange(new Control[] { tabs, ok, cancel, applyB });
            f.AcceptButton = ok; f.CancelButton = cancel;
            f.ShowInTaskbar = true;
            f.CenterOn(null);
            f.Show();
            f.Activate();
            return f;
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool AutoStart
        {
            get { try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Retro95") != null; } catch { return false; } }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) k.SetValue("Retro95", "\"" + Application.ExecutablePath + "\"");
                        else k.DeleteValue("Retro95", false);
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
            }
        }

        // ---- Shut Down ----
        /// <summary>The Shut Down dialog over a dimmed (checkerboarded) screen. 0 shut down, 1 restart, 2 log off, 3 back to Windows 11, -1 cancel.</summary>
        public static int ShutDown()
        {
            Form dim = null;
            try
            {
                var vs = SystemInformation.VirtualScreen;
                var shot = new Bitmap(vs.Width, vs.Height);
                using (var g = Graphics.FromImage(shot))
                {
                    g.CopyFromScreen(vs.Location, Point.Empty, vs.Size);
                    using (var d = new HatchBrush(HatchStyle.Percent50, Color.Black, Color.Transparent)) g.FillRectangle(d, 0, 0, vs.Width, vs.Height);
                }
                dim = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = vs, ShowInTaskbar = false, BackgroundImage = shot, TopMost = true };
                dim.Show();
            }
            catch { }
            var f = Make("Shut Down Windows", 340, 172);
            var inner = f.Inner;
            f.TopMost = true;
            f.Controls.Add(new PictureBox { Image = Icons.Get("shutdown", true), Location = new Point(inner.X + Look.P(14), inner.Y + Look.P(14)), Size = new Size(Look.P(32), Look.P(32)) });
            f.Controls.Add(new Label { Text = "Are you sure you want to:", Font = Look.UI, Location = new Point(inner.X + Look.P(62), inner.Y + Look.P(14)), AutoSize = true });
            string[] opts = { "&Shut down the computer?", "&Restart the computer?", "&Close all programs and log on as a different user?", "Return to &Windows 11 (close Retro95)?" };
            var radios = new RadioButton[opts.Length];
            for (int i = 0; i < opts.Length; i++)
            {
                radios[i] = new RadioButton { Text = opts[i], Font = Look.UI, Location = new Point(inner.X + Look.P(62), inner.Y + Look.P(36 + i * 20)), AutoSize = true, Checked = i == Prefs.Get("LastShutdown", 0) };
                f.Controls.Add(radios[i]);
            }
            var yes = new Button95("&Yes") { DialogResult = DialogResult.OK, Location = new Point(inner.X + Look.P(62), inner.Bottom - Look.P(33)) };
            var no = new Button95("&No") { DialogResult = DialogResult.Cancel, Location = new Point(inner.X + Look.P(143), inner.Bottom - Look.P(33)) };
            var help = new Button95("&Help", delegate { HelpTopics(f); }) { Location = new Point(inner.X + Look.P(224), inner.Bottom - Look.P(33)) };
            f.Controls.AddRange(new Control[] { yes, no, help });
            f.AcceptButton = yes; f.CancelButton = no;
            f.CenterOn(null);
            f.ShowDialog();
            if (dim != null) { dim.Close(); dim.Dispose(); }
            if (f.DialogResult != DialogResult.OK) return -1;
            for (int i = 0; i < radios.Length; i++) if (radios[i].Checked) { Prefs.Set("LastShutdown", i); return i; }
            return -1;
        }
    }

    /// <summary>An etched horizontal line (separates groups in dialogs).</summary>
    internal class EtchLine : Control
    {
        public EtchLine() { Height = Look.P(2); SetStyle(ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; }
        protected override void OnPaint(PaintEventArgs e) { Look.EtchH(e.Graphics, 0, Width - 1, 0); }
    }

    /// <summary>The used / free pie chart of a drive's Properties.</summary>
    internal class DrivePie : Control
    {
        public long Used, Free;
        public DrivePie() { DoubleBuffered = true; BackColor = Look.Face; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; int s = Look.S;
            int ly = 0;
            Action<Color, string, long> legend = (c, name, v) =>
            {
                using (var b = new SolidBrush(c)) g.FillRectangle(b, 0, ly + 2 * s, 12 * s, 12 * s);
                g.DrawRectangle(Pens.Black, 0, ly + 2 * s, 12 * s, 12 * s);
                Text95.Draw(g, name, Look.UI, Color.Black, new Rectangle(18 * s, ly + 2 * s, 200 * s, 16 * s), TextFormatFlags.Default);
                Text95.Draw(g, v.ToString("N0") + " bytes", Look.UI, Color.Black, new Rectangle(80 * s, ly + 2 * s, 120 * s, 16 * s), TextFormatFlags.Right);
                Text95.Draw(g, FileOps.Size(v), Look.UI, Color.Black, new Rectangle(205 * s, ly + 2 * s, 70 * s, 16 * s), TextFormatFlags.Right);
                ly += 20 * s;
            };
            legend(Color.Blue, "Used space:", Used);
            legend(Color.Magenta, "Free space:", Free);
            Look.EtchH(g, 0, Width - 1, ly + 2 * s); ly += 8 * s;
            Text95.Draw(g, "Capacity:", Look.UI, Color.Black, new Rectangle(18 * s, ly, 200 * s, 16 * s), TextFormatFlags.Default);
            Text95.Draw(g, (Used + Free).ToString("N0") + " bytes", Look.UI, Color.Black, new Rectangle(80 * s, ly, 120 * s, 16 * s), TextFormatFlags.Right);
            Text95.Draw(g, FileOps.Size(Used + Free), Look.UI, Color.Black, new Rectangle(205 * s, ly, 70 * s, 16 * s), TextFormatFlags.Right);
            ly += 22 * s;
            // the 3D pie
            int pw = 110 * s, ph = 40 * s, depth = 10 * s, px = (Width - pw) / 2, py = ly;
            float usedAngle = Used + Free > 0 ? 360f * Used / (Used + Free) : 0;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int d = depth; d > 0; d--)
            {
                using (var b = new SolidBrush(Color.FromArgb(128, 0, 128))) g.FillPie(b, px, py + d, pw, ph, 0, 360);
                if (usedAngle > 0) using (var b = new SolidBrush(Color.FromArgb(0, 0, 128))) g.FillPie(b, px, py + d, pw, ph, 0, usedAngle);
            }
            using (var b = new SolidBrush(Color.Magenta)) g.FillPie(b, px, py, pw, ph, 0, 360);
            if (usedAngle > 0) using (var b = new SolidBrush(Color.Blue)) g.FillPie(b, px, py, pw, ph, 0, usedAngle);
            g.DrawEllipse(Pens.Black, px, py, pw, ph);
        }
    }

    /// <summary>The little picture of the taskbar in Taskbar Properties.</summary>
    internal class TaskbarPreview : Control
    {
        public TaskbarPreview() { DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; int s = Look.S;
            var r = new Rectangle(0, 0, Width, Height);
            using (var b = new SolidBrush(Prefs.DesktopColor)) g.FillRectangle(b, r);
            Look.Sunken(g, r);
            var win = new Rectangle(20 * s, 8 * s, Width / 2, Height - 34 * s);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, win);
            Look.Frame(g, win);
            using (var b = new SolidBrush(Look.Navy)) g.FillRectangle(b, win.X + 3 * s, win.Y + 3 * s, win.Width - 6 * s, 10 * s);
            var bar = new Rectangle(2 * s, Height - 22 * s, Width - 4 * s, 20 * s);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, bar);
            using (var b = new SolidBrush(Look.White)) g.FillRectangle(b, bar.X, bar.Y, bar.Width, s);
            var st = new Rectangle(bar.X + 2 * s, bar.Y + 3 * s, 44 * s, bar.Height - 5 * s);
            Look.Raised(g, st);
            Look.Text(g, "Start", Look.Bold, Color.Black, new Rectangle(st.X + 4 * s, st.Y, st.Width, st.Height), TextFormatFlags.VerticalCenter);
            var tb = new Rectangle(st.Right + 4 * s, st.Y, 90 * s, st.Height);
            Look.Pressed(g, tb);
            var tray = new Rectangle(bar.Right - 56 * s, st.Y, 54 * s, st.Height);
            Look.Thin(g, tray);
            Look.Text(g, DateTime.Now.ToString("h:mm tt"), Look.UI, Color.Black, tray, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
    }
}
