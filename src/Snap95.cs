// Retro95 - Screenshot: Print Screen (whole screen), Alt+Print Screen (the active window) and Windows+Shift+S
// (drag a box) take a picture, put it on the clipboard, save it in Pictures\Screenshots and show it in a 1995 window.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Retro95
{
    internal enum SnapMode { Full, Window, Region }

    internal static class Snapshot
    {
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Native.RECT r, int size);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Native.RECT r);

        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots"); }
        }

        static bool busy;
        /// <summary>The last screenshot being written to its file (wait for it before reading the file).</summary>
        public static System.Threading.Thread Saving;
        public static void WaitSaved() { var t = Saving; if (t != null) try { t.Join(5000); } catch { } }

        /// <summary>Takes a screenshot; done gets the picture and the file it was saved to (by default it opens the Screenshot window).</summary>
        public static void Take(SnapMode mode, Action<Bitmap, string> done, Action cancelled = null)
        {
            if (busy) return;
            busy = true;
            try
            {
                if (done == null) done = delegate (Bitmap b, string file)
                {
                    // inside the shell, open the window right here with the picture it already has: no new program
                    // to start and no file to read back, so it shows at once
                    if (Shell.Current != null)
                    {
                        try { var v = new SnapshotViewer(b, file); v.Show(); v.Activate(); return; }
                        catch (Exception ex) { Program.Log(ex); }
                    }
                    b.Dispose(); Shell.RunApp("snapshot", file);
                };
                var vs = SystemInformation.VirtualScreen;
                Rectangle area = vs;
                if (mode == SnapMode.Window)
                {
                    var h = Native.GetForegroundWindow();
                    Native.RECT r;
                    if (h != IntPtr.Zero && (DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(Native.RECT))) == 0 || GetWindowRect(h, out r)))
                        area = Rectangle.Intersect(r.ToRect(), vs);
                    if (area.Width < 2 || area.Height < 2) area = vs;
                }
                var shot = Grab(area);
                if (mode != SnapMode.Region) { Finish(shot, done); busy = false; return; }
                var picker = new RegionPicker(shot, vs);
                picker.FormClosed += delegate
                {
                    busy = false;
                    if (picker.Chosen.Width >= 2 && picker.Chosen.Height >= 2)
                    {
                        var part = shot.Clone(picker.Chosen, PixelFormat.Format32bppArgb);
                        shot.Dispose();
                        Finish(part, done);
                    }
                    else { shot.Dispose(); if (cancelled != null) cancelled(); }
                };
                picker.Show();
                picker.Activate();
            }
            catch (Exception ex) { busy = false; Program.Log(ex); }
        }

        static Bitmap Grab(Rectangle area)
        {
            var b = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) g.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy);
            return b;
        }

        static void Finish(Bitmap b, Action<Bitmap, string> done)
        {
            try { Clipboard.SetImage(b); } catch { }
            string file = null;
            try
            {
                Directory.CreateDirectory(Folder);
                file = Path.Combine(Folder, "Screenshot " + DateTime.Now.ToString("yyyy-MM-dd HHmmss") + ".png");
                // a big screen takes a while to pack into a .png: do it on the side, from a copy
                var copy = new Bitmap(b);
                string target = file;
                Saving = new System.Threading.Thread(delegate ()
                {
                    try { copy.Save(target, ImageFormat.Png); } catch (Exception ex) { Program.Log(ex); }
                    finally { copy.Dispose(); }
                }) { IsBackground = false };
                Saving.Start();
            }
            catch (Exception ex) { Program.Log(ex); }
            if (Prefs.Get("Sound", true)) try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
            done(b, file);
        }

        /// <summary>The frozen screen, dimmed; drag a box to keep that part. Esc or a right-click cancels.</summary>
        class RegionPicker : Form
        {
            readonly Bitmap shot;
            Point start; bool dragging;
            Rectangle box;
            public Rectangle Chosen = Rectangle.Empty;

            public RegionPicker(Bitmap shot, Rectangle screen)
            {
                this.shot = shot;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                Bounds = screen;
                TopMost = true;
                ShowInTaskbar = false;
                DoubleBuffered = true;
                Cursor = Cursors.Cross;
                KeyPreview = true;
                KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.DrawImageUnscaled(shot, 0, 0);
                using (var dim = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
                {
                    var outside = new Region(ClientRectangle);
                    if (!box.IsEmpty) outside.Exclude(box);
                    g.FillRegion(dim, outside);
                }
                // the hint, in a 1995 tooltip
                string hint = box.IsEmpty ? "Drag a box around what you want. Esc cancels." : box.Width + " x " + box.Height;
                var sz = Text95.Measure(hint, Look.UI);
                var tip = box.IsEmpty ? new Rectangle(Look.P(12), Look.P(12), sz.Width + Look.P(8), sz.Height + Look.P(6))
                    : new Rectangle(box.X, Math.Max(0, box.Y - sz.Height - Look.P(10)), sz.Width + Look.P(8), sz.Height + Look.P(6));
                using (var b = new SolidBrush(Look.InfoBack)) g.FillRectangle(b, tip);
                g.DrawRectangle(Pens.Black, tip.X, tip.Y, tip.Width - 1, tip.Height - 1);
                Look.Text(g, hint, Look.UI, Color.Black, tip, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                if (!box.IsEmpty)
                    using (var p = new Pen(Color.White, Look.S) { DashStyle = DashStyle.Dash })
                    {
                        g.DrawRectangle(Pens.Black, box.X - 1, box.Y - 1, box.Width + 1, box.Height + 1);
                        g.DrawRectangle(p, box.X - 1, box.Y - 1, box.Width + 1, box.Height + 1);
                    }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) { Close(); return; }
                if (e.Button != MouseButtons.Left) return;
                start = e.Location; dragging = true; box = Rectangle.Empty; Invalidate();
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (!dragging) return;
                box = Rectangle.FromLTRB(Math.Min(start.X, e.X), Math.Min(start.Y, e.Y), Math.Max(start.X, e.X), Math.Max(start.Y, e.Y));
                box.Intersect(ClientRectangle);
                Invalidate();
            }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                if (!dragging) return;
                dragging = false;
                Chosen = box;
                Close();
            }
        }
    }

    /// <summary>The Screenshot window: the picture, with Save As, Copy, Edit in Paint and New.</summary>
    internal class SnapshotViewer : Window95
    {
        Bitmap image;
        string file;
        readonly PictureBox pic;
        readonly Panel scroller;
        readonly ToolStripStatusLabel status;

        /// <summary>A screenshot just taken: shows the picture it was given (it takes it over).</summary>
        public SnapshotViewer(Bitmap shot, string path) : this(null) { Show(shot, path); }

        void Show(Bitmap shot, string path)
        {
            Load2(null);
            image = shot; file = path;
            pic.Image = image;
            Text = (file != null ? Path.GetFileNameWithoutExtension(file) : "Screenshot") + " - Screenshot";
            status.Text = string.Format("{0} x {1} pixels.  Saved as {2}.  Also copied to the clipboard.", image.Width, image.Height, file);
        }

        public SnapshotViewer(string path)
        {
            Group = "snapshot";
            IconName = "image";
            Size = new Size(Look.P(640), Look.P(480));
            var menu = MakeMenu(this);
            AddMenu(menu, "&File",
                Item("&New Screenshot", Keys.Control | Keys.N, delegate { New(SnapMode.Full); }),
                Item("New &Window Screenshot", Keys.None, delegate { New(SnapMode.Window); }),
                Item("New &Area Screenshot", Keys.None, delegate { New(SnapMode.Region); }),
                new ToolStripSeparator(),
                Item("Save &As...", Keys.Control | Keys.S, delegate { SaveAs(); }),
                Item("Open &Folder", Keys.None, delegate { Shell.OpenExplorer(Snapshot.Folder, false); }),
                new ToolStripSeparator(),
                Item("E&xit", Keys.None, delegate { Close(); }));
            AddMenu(menu, "&Edit",
                Item("&Copy", Keys.Control | Keys.C, delegate { if (image != null) try { Clipboard.SetImage(image); } catch { } }),
                Item("Edit in &Paint", Keys.Control | Keys.E, delegate { if (file != null) { Snapshot.WaitSaved(); Shell.RunApp("paint", file); } }),
                new ToolStripSeparator(),
                Item("&Delete Screenshot", Keys.None, delegate
                {
                    if (file == null || !Dialogs.YesNo(this, "Delete this screenshot?\n\n" + file, "Screenshot", "question")) return;
                    var f = file; Load2(null);
                    Snapshot.WaitSaved();
                    try { File.Delete(f); } catch (Exception ex) { Dialogs.Message(this, ex.Message, "Screenshot", "error"); }
                }));
            AddMenu(menu, "&Help",
                Item("&How to Take Screenshots", Keys.None, delegate
                {
                    Dialogs.Message(this, "Print Screen takes the whole screen.\nAlt+Print Screen takes the active window.\nWindows+Shift+S lets you drag a box around part of the screen.\n\nEvery screenshot is copied to the clipboard and saved in your Pictures\\Screenshots folder.", "Screenshot Help", "info");
                }));

            var bar = new Panel { Dock = DockStyle.Top, Height = Look.P(32), BackColor = Look.Face };
            int x = Look.P(4);
            Func<string, Action, Button95> b = (t, a) => { var btn = new Button95(t, delegate { a(); }) { Location = new Point(x, Look.P(4)), Width = Look.P(88) }; x += Look.P(92); bar.Controls.Add(btn); return btn; };
            b("&New", delegate { New(SnapMode.Full); });
            b("A&rea...", delegate { New(SnapMode.Region); });
            b("&Save As...", SaveAs);
            b("&Copy", delegate { if (image != null) try { Clipboard.SetImage(image); } catch { } });
            b("Edit in &Paint", delegate { if (file != null) { Snapshot.WaitSaved(); Shell.RunApp("paint", file); } });

            scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Look.Shadow, BorderStyle = BorderStyle.Fixed3D };
            pic = new PictureBox { SizeMode = PictureBoxSizeMode.AutoSize, Location = new Point(Look.P(4), Look.P(4)) };
            scroller.Controls.Add(pic);
            var strip = new StatusStrip { Renderer = Look.Renderer, Font = Look.UI, SizingGrip = false };
            status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            strip.Items.Add(status);
            Controls.Add(scroller);
            Controls.Add(bar);
            Controls.Add(menu);
            Controls.Add(strip);
            Load2(path);
        }

        void Load2(string path)
        {
            if (image != null) { pic.Image = null; image.Dispose(); image = null; }
            file = null;
            if (!string.IsNullOrEmpty(path)) Snapshot.WaitSaved();
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                try { using (var tmp = Image.FromFile(path)) image = new Bitmap(tmp); file = path; } catch (Exception ex) { Program.Log(ex); }
            pic.Image = image;
            Text = (file != null ? Path.GetFileNameWithoutExtension(file) : "(No picture)") + " - Screenshot";
            status.Text = image != null ? string.Format("{0} x {1} pixels.  Saved as {2}.  Also copied to the clipboard.", image.Width, image.Height, file) : "Press New to take a screenshot.";
        }

        void New(SnapMode mode)
        {
            // get out of the way first, so the screenshot doesn't show this window
            WindowState = FormWindowState.Minimized;
            var t = new Timer { Interval = 450 };
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                Snapshot.Take(mode, (b, f) => { Show(b, f); WindowState = FormWindowState.Normal; Activate(); },
                    delegate { WindowState = FormWindowState.Normal; Activate(); });
            };
            t.Start();
        }

        void SaveAs()
        {
            if (image == null) return;
            using (var d = new SaveFile95 { Title = "Save As", Filter = "PNG picture (*.png)|*.png|Bitmap (*.bmp)|*.bmp|JPEG picture (*.jpg)|*.jpg", FileName = file != null ? Path.GetFileName(file) : "Screenshot.png", InitialDirectory = Snapshot.Folder })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var fmt = d.FilterIndex == 2 ? ImageFormat.Bmp : d.FilterIndex == 3 ? ImageFormat.Jpeg : ImageFormat.Png;
                    image.Save(d.FileName, fmt);
                    status.Text = "Saved as " + d.FileName + ".";
                }
                catch (Exception ex) { Dialogs.Message(this, ex.Message, "Screenshot", "error"); }
            }
        }
    }
}
