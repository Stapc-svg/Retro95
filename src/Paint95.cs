// Retro95 - Paint: the tool box, the colour box, pencil, brush, airbrush, fill, shapes, text, select/move,
// zoom, flip/rotate, undo, and "Set As Wallpaper".
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Retro95
{
    internal class Paint : Window95
    {
        enum Tool { Select, Eraser, Fill, Picker, Zoom, Pencil, Brush, Airbrush, Text, Line, Rect, Ellipse, RoundRect }
        static readonly string[] toolNames = { "Select", "Eraser/Color Eraser", "Fill With Color", "Pick Color", "Magnifier", "Pencil", "Brush", "Airbrush", "Text", "Line", "Rectangle", "Ellipse", "Rounded Rectangle" };

        Bitmap img;
        Tool tool = Tool.Pencil;
        Color fore = Color.Black, back = Color.White;
        int zoom = 1, lineWidth = 1, brushSize = 3, eraserSize = 8, airSize = 9, fillStyle = 0;  // 0 outline, 1 outline+fill, 2 fill
        string file; bool dirty;
        readonly Stack<Bitmap> undo = new Stack<Bitmap>(), redo = new Stack<Bitmap>();
        readonly Canvas canvas;
        readonly Panel scroller;
        readonly ToolBox toolbox;
        readonly ColorBox colorbox;
        readonly StatusStrip status;
        readonly ToolStripStatusLabel statusText, statusPos, statusSize;
        // the selection
        Rectangle sel = Rectangle.Empty; Bitmap floating; Point floatPos; bool selecting, moving; Point moveOffset;
        // drawing state
        Bitmap before; Point start, last; MouseButtons drawButton; bool drawing;
        readonly Timer airTimer = new Timer { Interval = 30 };
        readonly Random rnd = new Random();
        TextBox textBox; Font textFont = new Font("Arial", 12f);

        static readonly Color[] palette = {
            Color.Black, Color.FromArgb(128,128,128), Color.FromArgb(128,0,0), Color.FromArgb(128,128,0), Color.FromArgb(0,128,0), Color.FromArgb(0,128,128), Color.FromArgb(0,0,128), Color.FromArgb(128,0,128), Color.FromArgb(128,128,64), Color.FromArgb(0,64,64), Color.FromArgb(0,128,255), Color.FromArgb(0,64,128), Color.FromArgb(64,0,255), Color.FromArgb(128,64,0),
            Color.White, Color.FromArgb(192,192,192), Color.Red, Color.Yellow, Color.Lime, Color.Cyan, Color.Blue, Color.Magenta, Color.FromArgb(255,255,128), Color.FromArgb(0,255,128), Color.FromArgb(128,255,255), Color.FromArgb(128,128,255), Color.FromArgb(255,0,128), Color.FromArgb(255,128,64) };
        readonly Color[] colors = (Color[])palette.Clone();

        public Paint(string path)
        {
            IconName = "paint";
            Size = new Size(Look.P(640), Look.P(480));
            img = NewImage(Prefs.Get("PaintW", 400), Prefs.Get("PaintH", 300));

            scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Look.Shadow, BorderStyle = BorderStyle.Fixed3D };
            canvas = new Canvas(this) { Location = new Point(Look.P(4), Look.P(4)) };
            scroller.Controls.Add(canvas);
            toolbox = new ToolBox(this) { Dock = DockStyle.Left, Width = Look.P(56) };
            colorbox = new ColorBox(this) { Dock = DockStyle.Bottom, Height = Look.P(48) };
            status = MakeStatus();
            statusText = Pane("For Help, click Help Topics on the Help Menu.", true);
            statusPos = Pane("", false); statusPos.AutoSize = false; statusPos.Width = Look.P(80);
            statusSize = Pane("", false); statusSize.AutoSize = false; statusSize.Width = Look.P(80);
            status.Items.AddRange(new ToolStripItem[] { statusText, statusPos, statusSize });

            var menu = MakeMenu(this);
            AddMenu(menu, "&File",
                Item("&New", Keys.Control | Keys.N, delegate { if (AskSave()) { SetImage(NewImage(img.Width, img.Height)); file = null; dirty = false; undo.Clear(); redo.Clear(); UpdateTitle(); } }),
                Item("&Open...", Keys.Control | Keys.O, delegate { if (AskSave()) Open(); }),
                Item("&Save", Keys.Control | Keys.S, delegate { Save(false); }),
                Item("Save &As...", Keys.None, delegate { Save(true); }),
                new ToolStripSeparator(),
                Item("Set As Wallpaper (&Tiled)", Keys.None, delegate { Wallpaper("Tile"); }),
                Item("Set As Wallpaper (Ce&ntered)", Keys.None, delegate { Wallpaper("Center"); }),
                new ToolStripSeparator(),
                Item("E&xit", Keys.None, delegate { Close(); }));
            AddMenu(menu, "&Edit",
                Item("&Undo", Keys.Control | Keys.Z, delegate { Undo(); }),
                Item("&Repeat", Keys.Control | Keys.Y, delegate { Redo(); }),
                new ToolStripSeparator(),
                Item("Cu&t", Keys.Control | Keys.X, delegate { CopySel(true); }),
                Item("&Copy", Keys.Control | Keys.C, delegate { CopySel(false); }),
                Item("&Paste", Keys.Control | Keys.V, delegate { PasteImage(); }),
                Item("C&lear Selection", Keys.Delete, delegate { ClearSel(); }),
                Item("Select &All", Keys.Control | Keys.A, delegate { CommitFloat(); tool = Tool.Select; sel = new Rectangle(Point.Empty, img.Size); toolbox.Invalidate(); canvas.Invalidate(); }),
                new ToolStripSeparator(),
                Item("C&opy To...", Keys.None, delegate { CopyTo(); }),
                Item("Paste &From...", Keys.None, delegate { PasteFrom(); }));
            var view = AddMenu(menu, "&View",
                new ToolStripMenuItem("&Tool Box", null, (s, e) => { toolbox.Visible = !toolbox.Visible; ((ToolStripMenuItem)s).Checked = toolbox.Visible; }) { Checked = true, ShortcutKeys = Keys.Control | Keys.T },
                new ToolStripMenuItem("&Color Box", null, (s, e) => { colorbox.Visible = !colorbox.Visible; ((ToolStripMenuItem)s).Checked = colorbox.Visible; }) { Checked = true, ShortcutKeys = Keys.Control | Keys.L },
                new ToolStripMenuItem("&Status Bar", null, (s, e) => { status.Visible = !status.Visible; ((ToolStripMenuItem)s).Checked = status.Visible; }) { Checked = true },
                new ToolStripSeparator(),
                Item("&Normal Size", Keys.Control | Keys.PageUp, delegate { SetZoom(1); }),
                Item("&Large Size", Keys.Control | Keys.PageDown, delegate { SetZoom(4); }),
                Item("C&ustom Zoom...", Keys.None, delegate { var s = Dialogs.Input(this, "Custom Zoom", "Zoom to (1, 2, 4, 6 or 8):", zoom.ToString()); int z; if (s != null && int.TryParse(s.Trim().TrimEnd('x', '%'), out z)) SetZoom(z); }),
                new ToolStripSeparator(),
                Item("&View Bitmap", Keys.Control | Keys.F, delegate { ViewBitmap(); }));
            AddMenu(menu, "&Image",
                Item("&Flip/Rotate...", Keys.Control | Keys.R, delegate { FlipRotate(); }),
                Item("&Stretch...", Keys.Control | Keys.W, delegate { Stretch(); }),
                Item("&Invert Colors", Keys.Control | Keys.I, delegate { Invert(); }),
                Item("&Attributes...", Keys.Control | Keys.E, delegate { Attributes(); }),
                Item("&Clear Image", Keys.Control | Keys.Shift | Keys.N, delegate { Snapshot(); using (var g = Graphics.FromImage(img)) g.Clear(back); Changed(); }));
            AddMenu(menu, "&Options",
                Item("&Edit Colors...", Keys.None, delegate { EditColor(Array.IndexOf(colors, fore)); }),
                Item("Text &Font...", Keys.None, delegate { using (var fd = new FontDialog { Font = textFont }) if (fd.ShowDialog(this) == DialogResult.OK) textFont = fd.Font; }));
            AddMenu(menu, "&Help",
                Item("&Help Topics", Keys.F1, delegate { Dialogs.Message(this, "Pick a tool on the left and a colour at the bottom.\n\nLeft mouse button paints with the foreground colour, right button with the background colour. Click a colour to make it the foreground colour, right-click it for the background colour, double-click to change it.\n\nThe box under the tools shows the options for the chosen tool (line width, brush size, fill style...).", "Paint Help", "info"); }),
                new ToolStripSeparator(),
                Item("&About Paint", Keys.None, delegate { Dialogs.About(this); }));

            Controls.Add(scroller);
            Controls.Add(toolbox);
            Controls.Add(colorbox);
            Controls.Add(status);
            Controls.Add(menu);
            airTimer.Tick += delegate { Spray(last); };
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) Load2(path);
            SetImage(img);
            UpdateTitle();
        }

        static Bitmap NewImage(int w, int h)
        {
            var b = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) g.Clear(Color.White);
            return b;
        }
        void SetImage(Bitmap b)
        {
            if (img != b && img != null) img.Dispose();
            img = b;
            sel = Rectangle.Empty; floating = null;
            canvas.Size = new Size(img.Width * zoom, img.Height * zoom);
            statusSize.Text = img.Width + "x" + img.Height;
            canvas.Invalidate();
        }
        void SetZoom(int z)
        {
            z = Math.Max(1, Math.Min(8, z));
            zoom = z;
            canvas.Size = new Size(img.Width * zoom, img.Height * zoom);
            canvas.Invalidate();
            toolbox.Invalidate();
        }
        void UpdateTitle() { Text = (file == null ? "untitled" : Path.GetFileName(file)) + " - Paint"; }
        void Changed() { dirty = true; canvas.Invalidate(); }

        // ---- undo ----
        void Snapshot()
        {
            undo.Push(new Bitmap(img));
            while (undo.Count > 20) { var arr = undo.ToArray(); undo.Clear(); for (int i = arr.Length - 2; i >= 0; i--) undo.Push(arr[i]); arr[arr.Length - 1].Dispose(); }
            foreach (var b in redo) b.Dispose();
            redo.Clear();
        }
        void Undo()
        {
            if (floating != null) { CommitFloat(); }
            if (undo.Count == 0) return;
            redo.Push(img); img = undo.Pop();
            SetImage2();
        }
        void Redo()
        {
            if (redo.Count == 0) return;
            undo.Push(img); img = redo.Pop();
            SetImage2();
        }
        void SetImage2() { sel = Rectangle.Empty; floating = null; canvas.Size = new Size(img.Width * zoom, img.Height * zoom); statusSize.Text = img.Width + "x" + img.Height; Changed(); }

        // ---- files ----
        void Load2(string path)
        {
            try
            {
                using (var tmp = Image.FromFile(path))
                {
                    var b = new Bitmap(tmp.Width, tmp.Height, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(b)) { g.Clear(Color.White); g.DrawImage(tmp, 0, 0, tmp.Width, tmp.Height); }
                    SetImage(b);
                }
                file = path; dirty = false; undo.Clear(); redo.Clear();
                UpdateTitle();
            }
            catch (Exception ex) { Dialogs.Message(this, "Paint cannot read this file.\n\n" + ex.Message, "Paint", "error"); }
        }
        const string Filter = "24-bit Bitmap (*.bmp)|*.bmp|PNG (*.png)|*.png|JPEG (*.jpg)|*.jpg;*.jpeg|GIF (*.gif)|*.gif";
        void Open()
        {
            using (var d = new OpenFileDialog { Filter = "All Picture Files|*.bmp;*.png;*.jpg;*.jpeg;*.gif|" + Filter + "|All Files|*.*" })
                if (d.ShowDialog(this) == DialogResult.OK) Load2(d.FileName);
        }
        bool Save(bool ask)
        {
            CommitFloat();
            if (file == null || ask)
            {
                using (var d = new SaveFileDialog { Filter = Filter, FileName = file == null ? "untitled.bmp" : Path.GetFileName(file) })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    file = d.FileName;
                }
            }
            try
            {
                SaveTo(img, file);
                dirty = false; UpdateTitle(); return true;
            }
            catch (Exception ex) { Dialogs.Message(this, "Cannot save " + file + ".\n\n" + ex.Message, "Paint", "error"); return false; }
        }
        static void SaveTo(Bitmap b, string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            var fmt = ext == ".png" ? ImageFormat.Png : ext == ".jpg" || ext == ".jpeg" ? ImageFormat.Jpeg : ext == ".gif" ? ImageFormat.Gif : ImageFormat.Bmp;
            if (fmt == ImageFormat.Png) { b.Save(path, fmt); return; }
            using (var flat = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(flat)) { g.Clear(Color.White); g.DrawImage(b, 0, 0, b.Width, b.Height); }
                flat.Save(path, fmt);
            }
        }
        bool AskSave()
        {
            if (!dirty) return true;
            var r = Dialogs.YesNoCancel(this, "Save changes to " + (file == null ? "untitled" : Path.GetFileName(file)) + "?", "Paint");
            if (r == DialogResult.Cancel) return false;
            return r == DialogResult.No || Save(false);
        }
        protected override void OnFormClosing(FormClosingEventArgs e) { if (!AskSave()) e.Cancel = true; base.OnFormClosing(e); }

        void Wallpaper(string mode)
        {
            CommitFloat();
            try
            {
                Directory.CreateDirectory(Prefs.Folder);
                string p = Path.Combine(Prefs.Folder, "Paint Wallpaper.bmp");
                SaveTo(img, p);
                Prefs.Load();
                Prefs.Set("Wallpaper", p); Prefs.Set("WallpaperMode", mode);
                Shell.SignalReload();
            }
            catch (Exception ex) { Dialogs.Message(this, ex.Message, "Paint", "error"); }
        }

        // ---- selection ----
        Bitmap Crop(Rectangle r)
        {
            r.Intersect(new Rectangle(Point.Empty, img.Size));
            if (r.Width <= 0 || r.Height <= 0) return null;
            return img.Clone(r, PixelFormat.Format32bppArgb);
        }
        void Lift()
        {
            if (floating != null || sel.IsEmpty) return;
            Snapshot();
            floating = Crop(sel);
            if (floating == null) { sel = Rectangle.Empty; return; }
            floatPos = sel.Location;
            using (var g = Graphics.FromImage(img)) using (var b = new SolidBrush(back)) g.FillRectangle(b, sel);
        }
        void CommitFloat()
        {
            if (floating != null)
            {
                using (var g = Graphics.FromImage(img)) g.DrawImage(floating, floatPos.X, floatPos.Y, floating.Width, floating.Height);
                floating.Dispose(); floating = null;
                Changed();
            }
            sel = Rectangle.Empty;
            canvas.Invalidate();
        }
        void CopySel(bool cut)
        {
            Bitmap b = floating != null ? new Bitmap(floating) : !sel.IsEmpty ? Crop(sel) : null;
            if (b == null) return;
            try { Clipboard.SetImage(b); } catch { }
            b.Dispose();
            if (cut) ClearSel();
        }
        void ClearSel()
        {
            if (floating != null) { floating.Dispose(); floating = null; sel = Rectangle.Empty; Changed(); return; }
            if (sel.IsEmpty) return;
            Snapshot();
            using (var g = Graphics.FromImage(img)) using (var b = new SolidBrush(back)) g.FillRectangle(b, sel);
            sel = Rectangle.Empty; Changed();
        }
        void PasteImage()
        {
            Image clip = null;
            try { if (Clipboard.ContainsImage()) clip = Clipboard.GetImage(); } catch { }
            if (clip == null) return;
            PasteBitmap(clip);
        }
        void PasteBitmap(Image clip)
        {
            CommitFloat();
            if (clip.Width > img.Width || clip.Height > img.Height)
            {
                if (Dialogs.YesNo(this, "The image in the clipboard is larger than the bitmap.\nWould you like the bitmap enlarged?", "Paint", "question"))
                {
                    Snapshot();
                    var nb = NewImage(Math.Max(img.Width, clip.Width), Math.Max(img.Height, clip.Height));
                    using (var g = Graphics.FromImage(nb)) { g.Clear(back); g.DrawImage(img, 0, 0, img.Width, img.Height); }
                    img.Dispose(); img = nb; SetImage2();
                }
            }
            Snapshot();
            floating = new Bitmap(clip.Width, clip.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(floating)) g.DrawImage(clip, 0, 0, clip.Width, clip.Height);
            var vis = scroller.AutoScrollPosition;
            floatPos = new Point(-vis.X / zoom, -vis.Y / zoom);
            sel = new Rectangle(floatPos, floating.Size);
            tool = Tool.Select; toolbox.Invalidate();
            Changed();
        }
        void CopyTo()
        {
            Bitmap b = floating != null ? new Bitmap(floating) : !sel.IsEmpty ? Crop(sel) : null;
            if (b == null) { Dialogs.Message(this, "Select part of the picture first.", "Paint", "info"); return; }
            using (var d = new SaveFileDialog { Filter = Filter })
                if (d.ShowDialog(this) == DialogResult.OK) try { SaveTo(b, d.FileName); } catch (Exception ex) { Dialogs.Message(this, ex.Message, "Paint", "error"); }
            b.Dispose();
        }
        void PasteFrom()
        {
            using (var d = new OpenFileDialog { Filter = "All Picture Files|*.bmp;*.png;*.jpg;*.jpeg;*.gif" })
                if (d.ShowDialog(this) == DialogResult.OK) try { using (var i = Image.FromFile(d.FileName)) PasteBitmap(i); } catch (Exception ex) { Dialogs.Message(this, ex.Message, "Paint", "error"); }
        }

        // ---- image menu ----
        void FlipRotate()
        {
            var f = Dialogs.Make("Flip and Rotate", 260, 150);
            var inner = f.Inner;
            var g = new GroupBox { Text = "Flip or rotate", Font = Look.UI, Location = new Point(inner.X + Look.P(8), inner.Y + Look.P(8)), Size = new Size(Look.P(150), Look.P(130)) };
            var h = new RadioButton { Text = "&Flip horizontal", Font = Look.UI, Checked = true, Location = new Point(Look.P(10), Look.P(20)), AutoSize = true };
            var v = new RadioButton { Text = "Flip &vertical", Font = Look.UI, Location = new Point(Look.P(10), Look.P(42)), AutoSize = true };
            var r = new RadioButton { Text = "&Rotate by angle", Font = Look.UI, Location = new Point(Look.P(10), Look.P(64)), AutoSize = true };
            var angle = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(Look.P(28), Look.P(88)), Width = Look.P(70) };
            angle.Items.AddRange(new object[] { "90°", "180°", "270°" }); angle.SelectedIndex = 0;
            g.Controls.AddRange(new Control[] { h, v, r, angle });
            var ok = new Button95("OK") { DialogResult = DialogResult.OK, Location = new Point(inner.Right - Look.P(85), inner.Y + Look.P(14)) };
            var cancel = new Button95("Cancel") { DialogResult = DialogResult.Cancel, Location = new Point(inner.Right - Look.P(85), inner.Y + Look.P(44)) };
            f.Controls.AddRange(new Control[] { g, ok, cancel }); f.AcceptButton = ok; f.CancelButton = cancel;
            Dialogs.Run(f, this);
            if (f.DialogResult != DialogResult.OK) return;
            var how = h.Checked ? RotateFlipType.RotateNoneFlipX : v.Checked ? RotateFlipType.RotateNoneFlipY : angle.SelectedIndex == 0 ? RotateFlipType.Rotate90FlipNone : angle.SelectedIndex == 1 ? RotateFlipType.Rotate180FlipNone : RotateFlipType.Rotate270FlipNone;
            if (floating != null) { floating.RotateFlip(how); sel = new Rectangle(floatPos, floating.Size); canvas.Invalidate(); return; }
            Snapshot();
            img.RotateFlip(how);
            SetImage2();
        }
        void Stretch()
        {
            var s = Dialogs.Input(this, "Stretch", "Stretch to percent of the size (horizontal, vertical):", "100, 100");
            if (s == null) return;
            var p = s.Split(',');
            int hx, vy;
            if (p.Length != 2 || !int.TryParse(p[0].Trim().TrimEnd('%'), out hx) || !int.TryParse(p[1].Trim().TrimEnd('%'), out vy)) return;
            hx = Math.Max(1, Math.Min(500, hx)); vy = Math.Max(1, Math.Min(500, vy));
            CommitFloat(); Snapshot();
            var nb = new Bitmap(Math.Max(1, img.Width * hx / 100), Math.Max(1, img.Height * vy / 100), PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(nb)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(img, 0, 0, nb.Width, nb.Height); }
            img = nb; SetImage2();
        }
        void Invert()
        {
            Snapshot();
            var target = floating ?? img;
            var r = floating != null ? new Rectangle(Point.Empty, floating.Size) : sel.IsEmpty ? new Rectangle(Point.Empty, img.Size) : Rectangle.Intersect(sel, new Rectangle(Point.Empty, img.Size));
            var data = target.LockBits(r, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            var px = new int[data.Stride / 4 * r.Height];
            Marshal.Copy(data.Scan0, px, 0, px.Length);
            for (int i = 0; i < px.Length; i++) px[i] = (px[i] & unchecked((int)0xFF000000)) | (~px[i] & 0xFFFFFF);
            Marshal.Copy(px, 0, data.Scan0, px.Length);
            target.UnlockBits(data);
            Changed();
        }
        void Attributes()
        {
            var s = Dialogs.Input(this, "Attributes", "Width and height in pixels (for example 640, 480):", img.Width + ", " + img.Height);
            if (s == null) return;
            var p = s.Split(new[] { ',', 'x', 'X' });
            int w, h;
            if (p.Length != 2 || !int.TryParse(p[0].Trim(), out w) || !int.TryParse(p[1].Trim(), out h)) return;
            w = Math.Max(1, Math.Min(8000, w)); h = Math.Max(1, Math.Min(8000, h));
            CommitFloat(); Snapshot();
            var nb = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(nb)) { g.Clear(back); g.DrawImage(img, 0, 0, img.Width, img.Height); }
            img = nb; SetImage2();
            Prefs.Set("PaintW", w); Prefs.Set("PaintH", h);
        }
        void ViewBitmap()
        {
            CommitFloat();
            var f = new Form { FormBorderStyle = FormBorderStyle.None, WindowState = FormWindowState.Maximized, BackColor = Look.Face, TopMost = true, ShowInTaskbar = false };
            f.Paint += (s, e) => e.Graphics.DrawImage(img, 0, 0, img.Width, img.Height);
            f.KeyDown += delegate { f.Close(); };
            f.MouseDown += delegate { f.Close(); };
            f.ShowDialog(this);
        }

        void EditColor(int i)
        {
            if (i < 0) i = 0;
            using (var cd = new ColorDialog { Color = colors[i], FullOpen = true })
                if (cd.ShowDialog(this) == DialogResult.OK) { colors[i] = cd.Color; fore = cd.Color; colorbox.Invalidate(); }
        }

        // ---- painting on the picture ----
        Point ToImage(Point p) { return new Point(p.X / zoom, p.Y / zoom); }

        void Down(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left && e.Button != MouseButtons.Right) return;
            var p = ToImage(e.Location);
            Color c = e.Button == MouseButtons.Left ? fore : back;
            EndText(true);
            if (tool == Tool.Select)
            {
                if (!sel.IsEmpty && sel.Contains(p) && e.Button == MouseButtons.Left)
                {
                    Lift();
                    if ((ModifierKeys & Keys.Control) != 0 && floating != null)
                    {
                        // Ctrl+drag leaves a copy behind
                        using (var g = Graphics.FromImage(img)) g.DrawImage(floating, floatPos.X, floatPos.Y, floating.Width, floating.Height);
                    }
                    moving = true; moveOffset = new Point(p.X - floatPos.X, p.Y - floatPos.Y);
                    return;
                }
                CommitFloat();
                selecting = true; start = p; sel = Rectangle.Empty;
                return;
            }
            CommitFloat();
            if (tool == Tool.Zoom) { SetZoom(e.Button == MouseButtons.Left ? (zoom == 1 ? 4 : zoom) : 1); return; }
            if (tool == Tool.Picker)
            {
                if (p.X >= 0 && p.Y >= 0 && p.X < img.Width && p.Y < img.Height) { var px = img.GetPixel(p.X, p.Y); if (e.Button == MouseButtons.Left) fore = px; else back = px; colorbox.Invalidate(); }
                return;
            }
            if (tool == Tool.Text) { start = p; drawing = true; drawButton = e.Button; return; }
            Snapshot();
            if (tool == Tool.Fill) { Flood(p, c); Changed(); return; }
            drawing = true; drawButton = e.Button; start = last = p;
            before = new Bitmap(img);
            if (tool == Tool.Pencil || tool == Tool.Brush || tool == Tool.Eraser) Stroke(p, p, c);
            if (tool == Tool.Airbrush) { Spray(p); airTimer.Start(); }
            Changed();
        }

        void Move2(MouseEventArgs e)
        {
            var p = ToImage(e.Location);
            statusPos.Text = p.X + "," + p.Y;
            if (moving && floating != null) { floatPos = new Point(p.X - moveOffset.X, p.Y - moveOffset.Y); sel = new Rectangle(floatPos, floating.Size); canvas.Invalidate(); return; }
            if (selecting) { sel = Norm(start, p); sel.Intersect(new Rectangle(Point.Empty, img.Size)); statusSize.Text = sel.Width + "x" + sel.Height; canvas.Invalidate(); return; }
            if (!drawing) return;
            Color c = drawButton == MouseButtons.Left ? fore : back;
            switch (tool)
            {
                case Tool.Pencil: case Tool.Brush: case Tool.Eraser: Stroke(last, p, c); last = p; Changed(); break;
                case Tool.Airbrush: last = p; break;
                case Tool.Text: sel = Norm(start, p); canvas.Invalidate(); break;
                case Tool.Line: case Tool.Rect: case Tool.Ellipse: case Tool.RoundRect:
                    if ((ModifierKeys & Keys.Shift) != 0) p = Constrain(start, p, tool == Tool.Line);
                    using (var g = Graphics.FromImage(img)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(before, 0, 0, before.Width, before.Height); }
                    Shape(start, p, drawButton == MouseButtons.Left);
                    statusSize.Text = Math.Abs(p.X - start.X) + "x" + Math.Abs(p.Y - start.Y);
                    Changed();
                    break;
            }
        }

        void Up(MouseEventArgs e)
        {
            airTimer.Stop();
            if (moving) { moving = false; return; }
            if (selecting) { selecting = false; statusSize.Text = img.Width + "x" + img.Height; if (sel.Width < 1 || sel.Height < 1) sel = Rectangle.Empty; canvas.Invalidate(); return; }
            if (!drawing) return;
            drawing = false;
            if (tool == Tool.Text) { BeginText(Norm(start, ToImage(e.Location))); return; }
            if (before != null) { before.Dispose(); before = null; }
            statusSize.Text = img.Width + "x" + img.Height;
        }

        static Rectangle Norm(Point a, Point b) { return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)); }
        static Point Constrain(Point a, Point b, bool line)
        {
            int dx = b.X - a.X, dy = b.Y - a.Y;
            if (line)
            {
                if (Math.Abs(dx) > 2 * Math.Abs(dy)) return new Point(b.X, a.Y);
                if (Math.Abs(dy) > 2 * Math.Abs(dx)) return new Point(a.X, b.Y);
            }
            int m = Math.Max(Math.Abs(dx), Math.Abs(dy));
            return new Point(a.X + Math.Sign(dx) * m, a.Y + Math.Sign(dy) * m);
        }

        void Stroke(Point a, Point b, Color c)
        {
            using (var g = Graphics.FromImage(img))
            {
                g.SmoothingMode = SmoothingMode.None;
                if (tool == Tool.Pencil)
                {
                    if (a == b) img.SetPixel(Clamp(a.X, img.Width), Clamp(a.Y, img.Height), c);
                    else using (var p = new Pen(c, 1)) g.DrawLine(p, a, b);
                    return;
                }
                int size = tool == Tool.Eraser ? eraserSize : brushSize;
                Color col = tool == Tool.Eraser ? (drawButton == MouseButtons.Left ? back : back) : c;
                using (var br = new SolidBrush(col))
                {
                    int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y))));
                    for (int i = 0; i <= steps; i++)
                    {
                        int x = a.X + (b.X - a.X) * i / steps, y = a.Y + (b.Y - a.Y) * i / steps;
                        if (tool == Tool.Eraser) g.FillRectangle(br, x - size / 2, y - size / 2, size, size);
                        else g.FillEllipse(br, x - size / 2, y - size / 2, size, size);
                    }
                }
            }
        }
        static int Clamp(int v, int max) { return Math.Max(0, Math.Min(max - 1, v)); }

        void Spray(Point p)
        {
            Color c = drawButton == MouseButtons.Left ? fore : back;
            for (int i = 0; i < airSize; i++)
            {
                double a = rnd.NextDouble() * Math.PI * 2, r = Math.Sqrt(rnd.NextDouble()) * airSize;
                int x = p.X + (int)(Math.Cos(a) * r), y = p.Y + (int)(Math.Sin(a) * r);
                if (x >= 0 && y >= 0 && x < img.Width && y < img.Height) img.SetPixel(x, y, c);
            }
            Changed();
        }

        void Shape(Point a, Point b, bool left)
        {
            Color line = left ? fore : back, fill = left ? back : fore;
            using (var g = Graphics.FromImage(img))
            {
                g.SmoothingMode = SmoothingMode.None;
                g.PixelOffsetMode = PixelOffsetMode.None;
                using (var pen = new Pen(line, lineWidth) { Alignment = PenAlignment.Inset })
                using (var br = new SolidBrush(fill))
                {
                    if (tool == Tool.Line) { pen.Alignment = PenAlignment.Center; pen.StartCap = pen.EndCap = LineCap.Square; g.DrawLine(pen, a, b); return; }
                    var r = Norm(a, b);
                    if (r.Width < 1 || r.Height < 1) return;
                    using (var path = new GraphicsPath())
                    {
                        if (tool == Tool.Rect) path.AddRectangle(r);
                        else if (tool == Tool.Ellipse) path.AddEllipse(r);
                        else
                        {
                            int d = Math.Min(16, Math.Min(r.Width, r.Height));
                            if (d < 2) path.AddRectangle(r);
                            else
                            {
                                path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                                path.CloseFigure();
                            }
                        }
                        if (fillStyle == 1) g.FillPath(br, path);
                        if (fillStyle == 2) { using (var b2 = new SolidBrush(line)) g.FillPath(b2, path); }
                        else g.DrawPath(pen, path);
                    }
                }
            }
        }

        void Flood(Point p, Color c)
        {
            if (p.X < 0 || p.Y < 0 || p.X >= img.Width || p.Y >= img.Height) return;
            var rect = new Rectangle(Point.Empty, img.Size);
            var data = img.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int w = img.Width, h = img.Height, stride = data.Stride / 4;
            var px = new int[stride * h];
            Marshal.Copy(data.Scan0, px, 0, px.Length);
            int target = px[p.Y * stride + p.X], repl = c.ToArgb();
            if (target != repl)
            {
                var q = new Stack<Point>(); q.Push(p);
                while (q.Count > 0)
                {
                    var pt = q.Pop();
                    int x = pt.X, y = pt.Y;
                    while (x > 0 && px[y * stride + x - 1] == target) x--;
                    bool up = false, down = false;
                    for (; x < w && px[y * stride + x] == target; x++)
                    {
                        px[y * stride + x] = repl;
                        if (y > 0) { bool t = px[(y - 1) * stride + x] == target; if (t && !up) q.Push(new Point(x, y - 1)); up = t; }
                        if (y < h - 1) { bool t = px[(y + 1) * stride + x] == target; if (t && !down) q.Push(new Point(x, y + 1)); down = t; }
                    }
                }
            }
            Marshal.Copy(px, 0, data.Scan0, px.Length);
            img.UnlockBits(data);
        }

        // ---- the text tool ----
        void BeginText(Rectangle r)
        {
            if (r.Width < 10) r.Width = 120; if (r.Height < 10) r.Height = Math.Max(24, textFont.Height + 6);
            sel = r;
            textBox = new TextBox { Multiline = true, BorderStyle = BorderStyle.None, Font = new Font(textFont.FontFamily, textFont.Size * zoom, textFont.Style), ForeColor = fore, BackColor = back, Bounds = new Rectangle(r.X * zoom, r.Y * zoom, r.Width * zoom, r.Height * zoom) };
            textBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) EndText(false); };
            canvas.Controls.Add(textBox);
            textBox.Focus();
        }
        void EndText(bool commit)
        {
            if (textBox == null) return;
            var t = textBox; textBox = null;
            if (commit && t.Text.Length > 0)
            {
                Snapshot();
                using (var g = Graphics.FromImage(img))
                using (var b = new SolidBrush(fore))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                    g.DrawString(t.Text, textFont, b, new RectangleF(sel.X, sel.Y, sel.Width, sel.Height));
                }
                Changed();
            }
            canvas.Controls.Remove(t); t.Dispose();
            sel = Rectangle.Empty; canvas.Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && textBox == null) { if (floating != null || !sel.IsEmpty) { CommitFloat(); return true; } }
            if (keyData == Keys.Delete && textBox == null) { ClearSel(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---- the canvas ----
        class Canvas : Control
        {
            readonly Paint p;
            int ant;
            readonly Timer antTimer = new Timer { Interval = 150 };
            public Canvas(Paint paint)
            {
                p = paint; DoubleBuffered = true; Cursor = Cursors.Cross;
                antTimer.Tick += delegate { if (!p.sel.IsEmpty) { ant++; Invalidate(); } };
                antTimer.Start();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; int z = p.zoom;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(p.img, new Rectangle(0, 0, p.img.Width * z, p.img.Height * z));
                if (p.floating != null) g.DrawImage(p.floating, new Rectangle(p.floatPos.X * z, p.floatPos.Y * z, p.floating.Width * z, p.floating.Height * z));
                if (z >= 4 && Prefs.Get("PaintGrid", true))
                    using (var pen = new Pen(Color.FromArgb(60, 128, 128, 128)))
                    {
                        for (int x = 0; x <= p.img.Width; x++) g.DrawLine(pen, x * z, 0, x * z, p.img.Height * z);
                        for (int y = 0; y <= p.img.Height; y++) g.DrawLine(pen, 0, y * z, p.img.Width * z, y * z);
                    }
                if (!p.sel.IsEmpty)
                    using (var pen = new Pen(Color.Black) { DashStyle = DashStyle.Dash, DashOffset = ant % 8 })
                    using (var pw = new Pen(Color.White))
                    {
                        var r = new Rectangle(p.sel.X * z, p.sel.Y * z, p.sel.Width * z - 1, p.sel.Height * z - 1);
                        g.DrawRectangle(pw, r); g.DrawRectangle(pen, r);
                    }
            }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); p.Down(e); }
            protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); p.Move2(e); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); p.Up(e); }
            protected override void Dispose(bool disposing) { antTimer.Dispose(); base.Dispose(disposing); }
        }

        // ---- the tool box ----
        class ToolBox : Control
        {
            readonly Paint p;
            static readonly string[] glyphs = { "select", "eraser", "fill", "picker", "zoom", "pencil", "brush", "air", "text", "line", "rect", "ellipse", "rrect" };
            readonly ToolTip tip = new ToolTip();
            int hoverTool = -1;
            public ToolBox(Paint paint) { p = paint; DoubleBuffered = true; BackColor = Look.Face; }
            Rectangle ButtonRect(int i) { int s = Look.P(25); return new Rectangle(Look.P(3) + (i % 2) * s, Look.P(4) + (i / 2) * s, s, s); }
            Rectangle OptionsRect { get { var last = ButtonRect(12); return new Rectangle(Look.P(6), last.Bottom + Look.P(6), Look.P(44), Look.P(66)); } }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; int k = Look.S;
                for (int i = 0; i < 13; i++)
                {
                    var r = ButtonRect(i);
                    bool on = (int)p.tool == i;
                    if (on) { using (var d = Look.Dither(Look.White, Look.Face)) g.FillRectangle(d, r); Look.Pressed(g, r); }
                    else { using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r); Look.Raised(g, r); }
                    Glyph(g, i, r.X + (on ? k : 0) + Look.P(4), r.Y + (on ? k : 0) + Look.P(4));
                }
                var o = OptionsRect;
                Look.Sunken(g, o);
                var inner = Rectangle.Inflate(o, -2 * k, -2 * k);
                switch (p.tool)
                {
                    case Tool.Line: case Tool.Rect: case Tool.Ellipse: case Tool.RoundRect:
                        if (p.tool == Tool.Line) for (int i = 0; i < 5; i++) Option(g, inner, i, 5, (i + 1) == p.lineWidth, (gg, rr, sel) => { using (var b = new SolidBrush(sel ? Color.White : Color.Black)) gg.FillRectangle(b, rr.X + 4 * k, rr.Y + rr.Height / 2 - (i + 1) * k / 2, rr.Width - 8 * k, (i + 1) * k); });
                        else for (int i = 0; i < 3; i++) { int st = i; Option(g, inner, i, 3, i == p.fillStyle, (gg, rr, sel) => { var x = new Rectangle(rr.X + 6 * k, rr.Y + 4 * k, rr.Width - 12 * k, rr.Height - 8 * k); if (st == 1) gg.FillRectangle(Brushes.Gray, x); if (st == 2) gg.FillRectangle(sel ? Brushes.White : Brushes.Gray, x); else using (var pen = new Pen(sel ? Color.White : Color.Black, k)) gg.DrawRectangle(pen, x); }); }
                        break;
                    case Tool.Brush:
                        for (int i = 0; i < 3; i++) { int sz = new[] { 2, 4, 7 }[i]; Option(g, inner, i, 3, sz == p.brushSize, (gg, rr, sel) => { using (var b = new SolidBrush(sel ? Color.White : Color.Black)) gg.FillEllipse(b, rr.X + rr.Width / 2 - sz * k / 2, rr.Y + rr.Height / 2 - sz * k / 2, sz * k, sz * k); }); }
                        break;
                    case Tool.Eraser:
                        for (int i = 0; i < 4; i++) { int sz = new[] { 4, 6, 8, 10 }[i]; Option(g, inner, i, 4, sz == p.eraserSize, (gg, rr, sel) => { using (var b = new SolidBrush(sel ? Color.White : Color.Black)) gg.FillRectangle(b, rr.X + rr.Width / 2 - sz * k / 2, rr.Y + rr.Height / 2 - sz * k / 4, sz * k, sz * k / 2); }); }
                        break;
                    case Tool.Airbrush:
                        for (int i = 0; i < 3; i++) { int sz = new[] { 5, 9, 14 }[i]; Option(g, inner, i, 3, sz == p.airSize, (gg, rr, sel) => { var rnd = new Random(sz); for (int j = 0; j < sz * 2; j++) { double a = rnd.NextDouble() * 6.28, d = rnd.NextDouble() * sz / 2; gg.FillRectangle(sel ? Brushes.White : Brushes.Black, rr.X + rr.Width / 2 + (int)(Math.Cos(a) * d) * k, rr.Y + rr.Height / 2 + (int)(Math.Sin(a) * d) * k / 2, k, k); } }); }
                        break;
                    case Tool.Zoom:
                        for (int i = 0; i < 4; i++) { int z = new[] { 1, 2, 6, 8 }[i]; Option(g, inner, i, 4, z == p.zoom, (gg, rr, sel) => TextRenderer.DrawText(gg, z + "x", Look.UI, rr, sel ? Color.White : Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter)); }
                        break;
                }
            }
            static void Option(Graphics g, Rectangle area, int i, int n, bool on, Action<Graphics, Rectangle, bool> draw)
            {
                int h = area.Height / n;
                var r = new Rectangle(area.X + Look.S, area.Y + i * h, area.Width - 2 * Look.S, h);
                if (on) using (var b = new SolidBrush(Look.Navy)) g.FillRectangle(b, r);
                draw(g, r, on);
            }
            int OptionAt(Point pt, int n)
            {
                var inner = Rectangle.Inflate(OptionsRect, -2 * Look.S, -2 * Look.S);
                if (!inner.Contains(pt)) return -1;
                return Math.Min(n - 1, (pt.Y - inner.Y) / (inner.Height / n));
            }

            void Glyph(Graphics g, int i, int x, int y)
            {
                int k = Look.S;
                Func<int, int, int, int, Rectangle> R = (a, b, w, h) => new Rectangle(x + a * k, y + b * k, w * k, h * k);
                var bk = Brushes.Black;
                switch (glyphs[i])
                {
                    case "select": using (var pen = new Pen(Color.Black, k) { DashStyle = DashStyle.Dash }) g.DrawRectangle(pen, R(1, 2, 14, 12)); break;
                    case "eraser": g.FillRectangle(Brushes.White, R(2, 5, 12, 7)); g.DrawRectangle(Pens.Black, R(2, 5, 12, 7)); g.FillRectangle(Brushes.Yellow, R(3, 6, 4, 6)); break;
                    case "fill": g.FillPolygon(Brushes.White, new[] { new Point(x + 3 * k, y + 8 * k), new Point(x + 8 * k, y + 3 * k), new Point(x + 13 * k, y + 8 * k), new Point(x + 8 * k, y + 13 * k) }); g.DrawPolygon(Pens.Black, new[] { new Point(x + 3 * k, y + 8 * k), new Point(x + 8 * k, y + 3 * k), new Point(x + 13 * k, y + 8 * k), new Point(x + 8 * k, y + 13 * k) }); g.FillRectangle(Brushes.Blue, R(13, 9, 2, 5)); break;
                    case "picker": g.FillRectangle(bk, R(2, 12, 2, 2)); g.FillRectangle(bk, R(4, 10, 2, 2)); g.FillRectangle(bk, R(6, 8, 2, 2)); g.FillRectangle(bk, R(8, 4, 5, 5)); g.FillRectangle(Brushes.White, R(9, 5, 2, 2)); break;
                    case "zoom": using (var pen = new Pen(Color.Black, k)) { g.DrawEllipse(pen, R(2, 2, 8, 8)); g.DrawLine(new Pen(Color.Black, 2 * k), x + 9 * k, y + 9 * k, x + 14 * k, y + 14 * k); } break;
                    case "pencil": using (var pen = new Pen(Color.Black, k)) { g.FillPolygon(Brushes.Yellow, new[] { new Point(x + 3 * k, y + 13 * k), new Point(x + 12 * k, y + 2 * k), new Point(x + 14 * k, y + 4 * k), new Point(x + 5 * k, y + 14 * k) }); g.DrawPolygon(pen, new[] { new Point(x + 3 * k, y + 13 * k), new Point(x + 12 * k, y + 2 * k), new Point(x + 14 * k, y + 4 * k), new Point(x + 5 * k, y + 14 * k) }); } break;
                    case "brush": g.FillRectangle(Brushes.Olive, R(9, 1, 3, 8)); g.FillRectangle(bk, R(8, 9, 5, 2)); g.FillEllipse(bk, R(7, 10, 7, 5)); break;
                    case "air": g.FillRectangle(Brushes.Gray, R(4, 6, 6, 9)); g.DrawRectangle(Pens.Black, R(4, 6, 6, 9)); g.FillRectangle(bk, R(6, 3, 2, 3)); for (int j = 0; j < 6; j++) g.FillRectangle(bk, R(10 + (j * 3) % 5, 1 + j, 1, 1)); break;
                    case "text": TextRenderer.DrawText(g, "A", Look.MakeFont("Times New Roman", 16, FontStyle.Bold), R(1, 0, 15, 16), Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); break;
                    case "line": using (var pen = new Pen(Color.Black, k)) g.DrawLine(pen, x + 2 * k, y + 13 * k, x + 14 * k, y + 3 * k); break;
                    case "rect": using (var pen = new Pen(Color.Black, k)) g.DrawRectangle(pen, R(2, 3, 12, 10)); break;
                    case "ellipse": using (var pen = new Pen(Color.Black, k)) g.DrawEllipse(pen, R(1, 3, 14, 10)); break;
                    case "rrect": using (var pen = new Pen(Color.Black, k)) { var r = R(2, 3, 12, 10); int d = 5 * k; using (var gp = new GraphicsPath()) { gp.AddArc(r.X, r.Y, d, d, 180, 90); gp.AddArc(r.Right - d, r.Y, d, d, 270, 90); gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90); gp.CloseFigure(); g.DrawPath(pen, gp); } } break;
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                for (int i = 0; i < 13; i++)
                    if (ButtonRect(i).Contains(e.Location))
                    {
                        p.EndText(true);
                        if ((Tool)i != Tool.Select) p.CommitFloat();
                        p.tool = (Tool)i; p.statusText.Text = toolNames[i]; Invalidate(); return;
                    }
                switch (p.tool)
                {
                    case Tool.Line: { int o = OptionAt(e.Location, 5); if (o >= 0) p.lineWidth = o + 1; break; }
                    case Tool.Rect: case Tool.Ellipse: case Tool.RoundRect: { int o = OptionAt(e.Location, 3); if (o >= 0) p.fillStyle = o; break; }
                    case Tool.Brush: { int o = OptionAt(e.Location, 3); if (o >= 0) p.brushSize = new[] { 2, 4, 7 }[o]; break; }
                    case Tool.Eraser: { int o = OptionAt(e.Location, 4); if (o >= 0) p.eraserSize = new[] { 4, 6, 8, 10 }[o]; break; }
                    case Tool.Airbrush: { int o = OptionAt(e.Location, 3); if (o >= 0) p.airSize = new[] { 5, 9, 14 }[o]; break; }
                    case Tool.Zoom: { int o = OptionAt(e.Location, 4); if (o >= 0) p.SetZoom(new[] { 1, 2, 6, 8 }[o]); break; }
                }
                Invalidate();
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int h = -1;
                for (int i = 0; i < 13; i++) if (ButtonRect(i).Contains(e.Location)) h = i;
                if (h != hoverTool) { hoverTool = h; tip.SetToolTip(this, h >= 0 ? toolNames[h] : ""); }
            }
        }

        // ---- the colour box ----
        class ColorBox : Control
        {
            readonly Paint p;
            public ColorBox(Paint paint) { p = paint; DoubleBuffered = true; BackColor = Look.Face; }
            Rectangle Swatch(int i) { int s = Look.P(16); return new Rectangle(Look.P(40) + (i % 14) * s, Look.P(6) + (i / 14) * s, s, s); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; int k = Look.S;
                var cur = new Rectangle(Look.P(6), Look.P(6), Look.P(32), Look.P(32));
                using (var d = Look.Dither(Look.White, Look.Face)) g.FillRectangle(d, cur);
                Look.Sunken(g, cur);
                var bgR = new Rectangle(cur.X + Look.P(13), cur.Y + Look.P(13), Look.P(13), Look.P(13));
                var fgR = new Rectangle(cur.X + Look.P(6), cur.Y + Look.P(6), Look.P(13), Look.P(13));
                using (var b = new SolidBrush(p.back)) g.FillRectangle(b, bgR); Look.ThinRaised(g, bgR);
                using (var b = new SolidBrush(p.fore)) g.FillRectangle(b, fgR); Look.ThinRaised(g, fgR);
                for (int i = 0; i < p.colors.Length; i++)
                {
                    var r = Swatch(i);
                    Look.Sunken(g, r);
                    using (var b = new SolidBrush(p.colors[i])) g.FillRectangle(b, Rectangle.Inflate(r, -2 * k, -2 * k));
                }
            }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                for (int i = 0; i < p.colors.Length; i++)
                    if (Swatch(i).Contains(e.Location))
                    {
                        if (e.Clicks == 2) { p.EditColor(i); return; }
                        if (e.Button == MouseButtons.Left) p.fore = p.colors[i]; else p.back = p.colors[i];
                        if (p.textBox != null) { p.textBox.ForeColor = p.fore; p.textBox.BackColor = p.back; }
                        Invalidate(); return;
                    }
            }
        }
    }
}
