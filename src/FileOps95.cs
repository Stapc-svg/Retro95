// Retro95 - the things you do to files: cut, copy, paste, delete (to the Recycle Bin), rename, new folder,
// shortcuts, and the right-click menu that offers them. Shared by Explorer and the desktop.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

namespace Retro95
{
    internal static class FileOps
    {
        // ---- the clipboard (in the same format Windows Explorer uses, so you can paste between them) ----
        public static void ToClipboard(IList<string> paths, bool cut)
        {
            if (paths.Count == 0) return;
            var data = new DataObject();
            var list = new StringCollection();
            foreach (var p in paths) list.Add(p);
            data.SetFileDropList(list);
            data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(cut ? 2 : 5)));
            try { Clipboard.SetDataObject(data, true); } catch { }
        }
        public static bool CanPaste { get { try { return Clipboard.ContainsFileDropList(); } catch { return false; } } }

        public static void Paste(string targetDir, IWin32Window owner)
        {
            if (!Directory.Exists(targetDir)) return;
            StringCollection files;
            bool cut = false;
            try
            {
                var data = Clipboard.GetDataObject();
                if (data == null || !data.GetDataPresent(DataFormats.FileDrop)) return;
                files = Clipboard.GetFileDropList();
                var effect = data.GetData("Preferred DropEffect") as MemoryStream;
                if (effect != null) { var b = new byte[4]; effect.Read(b, 0, 4); cut = (BitConverter.ToInt32(b, 0) & 2) != 0; }
            }
            catch { return; }
            var list = new List<string>();
            foreach (var f in files) list.Add(f);
            Transfer(list, targetDir, cut, owner);
            if (cut) try { Clipboard.Clear(); } catch { }
        }

        /// <summary>Copies or moves files and folders into a folder (Windows shows the progress and asks about clashes).</summary>
        public static void Transfer(IList<string> sources, string targetDir, bool move, IWin32Window owner)
        {
            foreach (var src in sources)
            {
                try
                {
                    string name = Path.GetFileName(src.TrimEnd('\\'));
                    if (string.IsNullOrEmpty(name)) continue;
                    string parent = Path.GetDirectoryName(src.TrimEnd('\\'));
                    bool same = string.Equals(Path.GetFullPath(parent ?? "").TrimEnd('\\'), Path.GetFullPath(targetDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                    if (same && move) continue;                                   // moving into the folder it's already in
                    if (Directory.Exists(src) && IsInside(targetDir, src))
                    {
                        Dialogs.Message(owner as Form, "Cannot " + (move ? "move" : "copy") + " " + name + ": The destination folder is a subfolder of the source folder.", "Error " + (move ? "Moving" : "Copying") + " File or Folder", "error");
                        continue;
                    }
                    string dest = Path.Combine(targetDir, name);
                    if (same) dest = CopyName(targetDir, name);                   // "Copy of ..." like 1995
                    if (Directory.Exists(src))
                    {
                        if (move) FileSystem.MoveDirectory(src, dest, UIOption.AllDialogs, UICancelOption.ThrowException);
                        else FileSystem.CopyDirectory(src, dest, UIOption.AllDialogs, UICancelOption.ThrowException);
                    }
                    else if (File.Exists(src))
                    {
                        if (move) FileSystem.MoveFile(src, dest, UIOption.AllDialogs, UICancelOption.ThrowException);
                        else FileSystem.CopyFile(src, dest, UIOption.AllDialogs, UICancelOption.ThrowException);
                    }
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex) { Dialogs.Message(owner as Form, ex.Message, move ? "Error Moving File" : "Error Copying File", "error"); }
            }
        }

        static bool IsInside(string path, string folder)
        {
            string a = Path.GetFullPath(path).TrimEnd('\\') + "\\", b = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
            return a.StartsWith(b, StringComparison.OrdinalIgnoreCase);
        }

        static string CopyName(string dir, string name)
        {
            string p = Path.Combine(dir, "Copy of " + name);
            for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(dir, "Copy (" + i + ") of " + name);
            return p;
        }

        public static string UniqueName(string dir, string baseName, string ext)
        {
            string p = Path.Combine(dir, baseName + ext);
            for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(dir, baseName + " (" + i + ")" + ext);
            return p;
        }

        // ---- delete ----
        public static bool Delete(IList<string> paths, Form owner, bool permanent)
        {
            if (paths.Count == 0) return false;
            string what = paths.Count == 1 ? "'" + Path.GetFileName(paths[0].TrimEnd('\\')) + "'" : "these " + paths.Count + " items";
            string q = permanent ? "Are you sure you want to delete " + what + "?" : "Are you sure you want to send " + what + " to the Recycle Bin?";
            string title = paths.Count == 1 ? (Directory.Exists(paths[0]) ? "Confirm Folder Delete" : "Confirm File Delete") : "Confirm Multiple File Delete";
            if (!Dialogs.YesNo(owner, q, title, permanent ? "warning" : "recycle")) return false;
            foreach (var p in paths)
            {
                try
                {
                    var rec = permanent ? RecycleOption.DeletePermanently : RecycleOption.SendToRecycleBin;
                    if (Directory.Exists(p)) FileSystem.DeleteDirectory(p, UIOption.OnlyErrorDialogs, rec, UICancelOption.ThrowException);
                    else if (File.Exists(p)) FileSystem.DeleteFile(p, UIOption.OnlyErrorDialogs, rec, UICancelOption.ThrowException);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { Dialogs.Message(owner, "Cannot delete " + Path.GetFileName(p) + ": " + ex.Message, "Error Deleting File", "error"); }
            }
            return true;
        }

        // ---- rename / new ----
        public static string Rename(string path, string newName, Form owner)
        {
            newName = (newName ?? "").Trim();
            if (newName.Length == 0) return null;
            if (newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                Dialogs.Message(owner, "A filename cannot contain any of the following characters:\n\\ / : * ? \" < > |", "Rename", "error");
                return null;
            }
            string dir = Path.GetDirectoryName(path.TrimEnd('\\'));
            string dest = Path.Combine(dir, newName);
            if (string.Equals(dest, path, StringComparison.Ordinal)) return null;
            try
            {
                if (Directory.Exists(path))
                {
                    if (string.Equals(dest, path, StringComparison.OrdinalIgnoreCase)) { Directory.Move(path, path + ".~r95"); Directory.Move(path + ".~r95", dest); }
                    else Directory.Move(path, dest);
                }
                else
                {
                    if (string.Equals(dest, path, StringComparison.OrdinalIgnoreCase)) { File.Move(path, path + ".~r95"); File.Move(path + ".~r95", dest); }
                    else File.Move(path, dest);
                }
                return dest;
            }
            catch (Exception ex) { Dialogs.Message(owner, "Cannot rename " + Path.GetFileName(path) + ": " + ex.Message, "Error Renaming File", "error"); return null; }
        }

        public static string NewFolder(string dir, Form owner)
        {
            try { string p = UniqueName(dir, "New Folder", ""); Directory.CreateDirectory(p); return p; }
            catch (Exception ex) { Dialogs.Message(owner, "Unable to create the folder: " + ex.Message, "Error", "error"); return null; }
        }
        public static string NewFile(string dir, string baseName, string ext, Form owner)
        {
            try { string p = UniqueName(dir, baseName, ext); File.WriteAllBytes(p, new byte[0]); return p; }
            catch (Exception ex) { Dialogs.Message(owner, "Unable to create the file: " + ex.Message, "Error", "error"); return null; }
        }

        // ---- shortcuts ----
        public static bool CreateShortcut(string target, string linkPath)
        {
            if (!Native.IsWindows) return false;
            try
            {
                var link = (IShellLinkW)new ShellLink();
                link.SetPath(target);
                try { link.SetWorkingDirectory(Path.GetDirectoryName(target)); } catch { }
                ((IPersistFile)link).Save(linkPath, true);
                Marshal.ReleaseComObject(link);
                return true;
            }
            catch (Exception ex) { Program.Log(ex); return false; }
        }
        public static string ShortcutTarget(string linkPath)
        {
            if (!Native.IsWindows) return null;
            try
            {
                var link = (IShellLinkW)new ShellLink();
                ((IPersistFile)link).Load(linkPath, 0);
                var sb = new StringBuilder(1024);
                link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                Marshal.ReleaseComObject(link);
                return sb.ToString();
            }
            catch { return null; }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr fd, int flags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int max);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int cmd);
            void SetShowCmd(int cmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int max, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, int reserved);
            void Resolve(IntPtr hwnd, int flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
        interface IPersistFile
        {
            void GetClassID(out Guid id);
            [PreserveSig] int IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string file, int mode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string file, [MarshalAs(UnmanagedType.Bool)] bool remember);
            void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string file);
            void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string file);
        }

        // ---- sizes and names ----
        public static string Size(long bytes)
        {
            if (bytes < 1024) return bytes + " bytes";
            if (bytes < 1024L * 1024) return Math.Ceiling(bytes / 1024.0).ToString("0") + "KB";
            if (bytes < 1024L * 1024 * 1024) return (bytes / 1048576.0).ToString("0.0") + "MB";
            return (bytes / 1073741824.0).ToString("0.0") + "GB";
        }
        public static string DisplayName(string path)
        {
            string n = Path.GetFileName(path.TrimEnd('\\'));
            if (string.IsNullOrEmpty(n)) return path;
            string ext = Path.GetExtension(n).ToLowerInvariant();
            if (ext == ".lnk" || ext == ".url") return Path.GetFileNameWithoutExtension(n);
            return n;
        }

        // ---- the right-click menu ----
        /// <summary>The menu for one or more files/folders. rename is called to start renaming the first one in place.</summary>
        public static ContextMenuStrip ItemMenu(List<string> paths, Form owner, Action refresh, Action rename)
        {
            var m = Taskbar.NewMenu();
            if (paths.Count == 0) return m;
            string first = paths[0];
            bool dir = Directory.Exists(first);
            m.Items.Add(new ToolStripMenuItem("&Open", null, delegate { foreach (var p in paths) Shell.OpenFile(p); }) { Font = Look.Bold });
            if (dir) m.Items.Add(new ToolStripMenuItem("&Explore", null, delegate { Shell.OpenExplorer(first, true); }));
            if (!dir && paths.Count == 1)
            {
                string ext = Path.GetExtension(first).ToLowerInvariant();
                if (ext != ".exe" && ext != ".lnk")
                {
                    m.Items.Add(new ToolStripMenuItem("Open Wit&h...", null, delegate { Shell.Launch("rundll32.exe", "shell32.dll,OpenAs_RunDLL " + first); }));
                    if (ext == ".txt" || ext == ".log" || ext == ".ini" || ext == ".bat" || ext == ".cfg" || ext == ".md" || ext == ".xml" || ext == ".json" || ext == ".csv")
                        m.Items.Add(new ToolStripMenuItem("Edit in &Notepad", null, delegate { Shell.RunApp("notepad", first); }));
                    if (ext == ".bmp" || ext == ".png" || ext == ".jpg" || ext == ".gif")
                        m.Items.Add(new ToolStripMenuItem("Edit in &Paint", null, delegate { Shell.RunApp("paint", first); }));
                }
            }
            if (dir) m.Items.Add(new ToolStripMenuItem("&Find...", null, delegate { Shell.RunApp("find", first); }));
            if (!dir && paths.Count == 1)
            {
                string key = "file:" + first;
                bool pinned = Pins.Has(key);
                m.Items.Add(new ToolStripMenuItem(pinned ? "Unpin from Start Men&u" : "Pin to Start Men&u", null, delegate
                {
                    if (pinned) Pins.Remove(key); else Pins.Add(DisplayName(first), key);
                }));
            }
            m.Items.Add(new ToolStripSeparator());
            var send = new ToolStripMenuItem("Se&nd To");
            send.DropDown.Renderer = Look.Renderer;
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            send.DropDownItems.Add(new ToolStripMenuItem("Desktop (create shortcut)", Icons.Get("computer", false), delegate
            {
                foreach (var p in paths) CreateShortcut(p, UniqueName(desk, "Shortcut to " + Path.GetFileNameWithoutExtension(p.TrimEnd('\\')), ".lnk"));
            }));
            send.DropDownItems.Add(new ToolStripMenuItem("My Documents", Icons.Get("documents", false), delegate { Transfer(paths, docs, false, owner); if (refresh != null) refresh(); }));
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Removable || !d.IsReady) continue;
                    string root = d.RootDirectory.FullName;
                    send.DropDownItems.Add(new ToolStripMenuItem(Explorer.DriveLabel(d), Icons.Get("floppy", false), delegate { Transfer(paths, root, false, owner); }));
                }
                catch { }
            }
            m.Items.Add(send);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("Cu&t", null, delegate { ToClipboard(paths, true); }));
            m.Items.Add(new ToolStripMenuItem("&Copy", null, delegate { ToClipboard(paths, false); }));
            if (dir && paths.Count == 1) m.Items.Add(new ToolStripMenuItem("&Paste", null, delegate { Paste(first, owner); if (refresh != null) refresh(); }) { Enabled = CanPaste });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("Create &Shortcut", null, delegate
            {
                foreach (var p in paths)
                {
                    string d = Path.GetDirectoryName(p.TrimEnd('\\'));
                    CreateShortcut(p, UniqueName(d, "Shortcut to " + Path.GetFileNameWithoutExtension(p.TrimEnd('\\')), ".lnk"));
                }
                if (refresh != null) refresh();
            }));
            m.Items.Add(new ToolStripMenuItem("&Delete", null, delegate { if (Delete(paths, owner, (Control.ModifierKeys & Keys.Shift) != 0) && refresh != null) refresh(); }));
            m.Items.Add(new ToolStripMenuItem("Rena&me", null, delegate { if (rename != null) rename(); }) { Enabled = paths.Count == 1 && rename != null });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("P&roperties", null, delegate { Dialogs.Properties(owner, paths); }));
            m.Closed += delegate { var t = new Timer { Interval = 100 }; t.Tick += delegate { t.Stop(); t.Dispose(); m.Dispose(); }; t.Start(); };
            return m;
        }

        /// <summary>The "New" submenu (Folder, Shortcut, Text Document, Bitmap Image, Rich Text Document).</summary>
        public static ToolStripMenuItem NewMenu(string dir, Form owner, Action<string> created)
        {
            var nm = new ToolStripMenuItem("Ne&w");
            nm.DropDown.Renderer = Look.Renderer;
            ((ToolStripDropDownMenu)nm.DropDown).ImageScalingSize = new System.Drawing.Size(Look.P(16), Look.P(16));
            nm.DropDownItems.Add(new ToolStripMenuItem("&Folder", Icons.Get("folder", false), delegate { var p = NewFolder(dir, owner); if (p != null && created != null) created(p); }));
            nm.DropDownItems.Add(new ToolStripMenuItem("&Shortcut", Icons.Get("shortcut", false), delegate { Shell.Launch("rundll32.exe", "appwiz.cpl,NewLinkHere " + Path.Combine(dir, "")); }));
            nm.DropDownItems.Add(new ToolStripSeparator());
            nm.DropDownItems.Add(new ToolStripMenuItem("Text Document", Icons.Get("notepad", false), delegate { var p = NewFile(dir, "New Text Document", ".txt", owner); if (p != null && created != null) created(p); }));
            nm.DropDownItems.Add(new ToolStripMenuItem("Bitmap Image", Icons.Get("paint", false), delegate
            {
                try
                {
                    string p = UniqueName(dir, "New Bitmap Image", ".bmp");
                    using (var b = new Bitmap(Look.P(1) * 0 + 1, 1)) { b.SetPixel(0, 0, Color.White); b.Save(p, System.Drawing.Imaging.ImageFormat.Bmp); }
                    if (created != null) created(p);
                }
                catch (Exception ex) { Dialogs.Message(owner, ex.Message, "Error", "error"); }
            }));
            nm.DropDownItems.Add(new ToolStripMenuItem("Rich Text Document", Icons.Get("write", false), delegate
            {
                try { string p = UniqueName(dir, "New Rich Text Document", ".rtf"); File.WriteAllText(p, @"{\rtf1\ansi }"); if (created != null) created(p); }
                catch (Exception ex) { Dialogs.Message(owner, ex.Message, "Error", "error"); }
            }));
            return nm;
        }
    }
}
