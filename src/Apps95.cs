// Retro95 - Notepad, Write (a WordPad-style word processor) and Calculator.
using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Retro95
{
    // ---------------- Notepad ----------------
    internal class Notepad : Window95
    {
        readonly TextBox text;
        string file;
        Encoding encoding = new UTF8Encoding(false);
        bool dirty;
        ToolStripMenuItem wrapItem;
        string lastFind = ""; bool findCase, findUp;

        public Notepad(string path)
        {
            IconName = "notepad";
            Size = new Size(Look.P(560), Look.P(400));
            text = new TextBox
            {
                Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Both, WordWrap = false, AcceptsTab = true, AcceptsReturn = true,
                Font = MakeFont(), BorderStyle = BorderStyle.Fixed3D, MaxLength = 0, HideSelection = false,
            };
            text.TextChanged += delegate { if (!dirty) { dirty = true; } };
            var menu = MakeMenu(this);
            AddMenu(menu, "&File",
                Item("&New", Keys.None, delegate { if (AskSave()) { text.Clear(); file = null; dirty = false; UpdateTitle(); } }),
                Item("&Open...", Keys.None, delegate { if (AskSave()) Open(); }),
                Item("&Save", Keys.None, delegate { Save(false); }),
                Item("Save &As...", Keys.None, delegate { Save(true); }),
                new ToolStripSeparator(),
                Item("Page Se&tup...", Keys.None, delegate { using (var d = new PageSetupDialog { Document = printDoc }) d.ShowDialog(this); }),
                Item("&Print", Keys.None, delegate { Print(); }),
                new ToolStripSeparator(),
                Item("E&xit", Keys.None, delegate { Close(); }));
            wrapItem = Item("&Word Wrap", Keys.None, delegate { SetWrap(!text.WordWrap); });
            var edit = AddMenu(menu, "&Edit",
                Item("&Undo", Keys.Control | Keys.Z, delegate { text.Undo(); }),
                new ToolStripSeparator(),
                Item("Cu&t", Keys.Control | Keys.X, delegate { text.Cut(); }),
                Item("&Copy", Keys.Control | Keys.C, delegate { text.Copy(); }),
                Item("&Paste", Keys.Control | Keys.V, delegate { text.Paste(); }),
                Item("De&lete", Keys.None, delegate { text.SelectedText = ""; }),
                new ToolStripSeparator(),
                Item("Select &All", Keys.None, delegate { text.SelectAll(); }),
                Item("Time/&Date", Keys.F5, delegate { text.SelectedText = DateTime.Now.ToString("h:mm tt M/d/yyyy"); }),
                new ToolStripSeparator(),
                wrapItem,
                Item("Set &Font...", Keys.None, delegate
                {
                    using (var fd = new FontDialog { Font = text.Font, ShowEffects = false })
                        if (fd.ShowDialog(this) == DialogResult.OK) { text.Font = fd.Font; Prefs.Set("NotepadFont", fd.Font.Name + "|" + fd.Font.SizeInPoints.ToString(CultureInfo.InvariantCulture)); }
                }));
            edit.DropDownOpening += delegate { edit.DropDownItems[2].Enabled = edit.DropDownItems[3].Enabled = edit.DropDownItems[5].Enabled = text.SelectionLength > 0; };
            AddMenu(menu, "&Search",
                Item("&Find...", Keys.Control | Keys.F, delegate { ShowFind(); }),
                Item("Find &Next", Keys.F3, delegate { if (lastFind.Length == 0) ShowFind(); else FindNext(lastFind, findCase, findUp); }));
            AddMenu(menu, "&Help",
                Item("&Help Topics", Keys.None, delegate { Dialogs.Message(this, "Notepad is a simple text editor.\n\nEdit > Word Wrap wraps long lines to the window. Search > Find looks for text; F3 finds the next one. F5 inserts the time and date.", "Notepad Help", "info"); }),
                new ToolStripSeparator(),
                Item("&About Notepad", Keys.None, delegate { Dialogs.About(this); }));
            Controls.Add(text);
            Controls.Add(menu);
            printDoc.PrintPage += PrintPage;
            SetWrap(Prefs.Get("NotepadWrap", false));
            if (!string.IsNullOrEmpty(path)) Load2(path);
            UpdateTitle();
        }

        static Font MakeFont()
        {
            var p = Prefs.Get("NotepadFont", "").Split('|');
            float size;
            if (p.Length == 2 && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out size)) try { return new Font(p[0], size); } catch { }
            return Look.Mono;
        }

        void SetWrap(bool on)
        {
            text.WordWrap = on;
            text.ScrollBars = on ? ScrollBars.Vertical : ScrollBars.Both;
            wrapItem.Checked = on;
            Prefs.Set("NotepadWrap", on);
        }

        void UpdateTitle() { Text = (file == null ? "Untitled" : Path.GetFileName(file)) + " - Notepad"; }

        void Load2(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    if (!Dialogs.YesNo(this, "Cannot find the " + path + " file.\n\nDo you want to create a new file?", "Notepad", "question")) return;
                    File.WriteAllText(path, "");
                }
                using (var r = new StreamReader(path, Encoding.Default, true))
                {
                    text.Text = r.ReadToEnd().Replace("\r\n", "\n").Replace("\n", "\r\n");
                    encoding = r.CurrentEncoding;
                }
                file = path; dirty = false;
                text.Select(0, 0);
                UpdateTitle();
            }
            catch (Exception ex) { Dialogs.Message(this, "Cannot open " + path + ".\n\n" + ex.Message, "Notepad", "error"); }
        }

        void Open()
        {
            using (var d = new OpenFile95 { Filter = "Text Documents (*.txt)|*.txt|All Files (*.*)|*.*", Title = "Open" })
                if (d.ShowDialog(this) == DialogResult.OK) Load2(d.FileName);
        }

        bool Save(bool ask)
        {
            if (file == null || ask)
            {
                using (var d = new SaveFile95 { Filter = "Text Documents (*.txt)|*.txt|All Files (*.*)|*.*", Title = "Save As", FileName = file == null ? "Untitled.txt" : Path.GetFileName(file) })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    file = d.FileName;
                }
            }
            try { File.WriteAllText(file, text.Text, encoding); dirty = false; UpdateTitle(); return true; }
            catch (Exception ex) { Dialogs.Message(this, "Cannot save " + file + ".\n\n" + ex.Message, "Notepad", "error"); return false; }
        }

        bool AskSave()
        {
            if (!dirty) return true;
            var r = Dialogs.YesNoCancel(this, "The text in the " + (file == null ? "Untitled" : file) + " file has changed.\n\nDo you want to save the changes?", "Notepad");
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) return Save(false);
            return true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e) { if (!AskSave()) e.Cancel = true; base.OnFormClosing(e); }

        void ShowFind()
        {
            var fd = new FindDialog(text, false) { FindText = text.SelectionLength > 0 ? text.SelectedText : lastFind };
            fd.Found += (s, mc, up) => { lastFind = s; findCase = mc; findUp = up; };
            fd.Show(this);
        }
        void FindNext(string s, bool mc, bool up) { if (!FindDialog.Find(text, s, mc, up)) Dialogs.Message(this, "Cannot find \"" + s + "\"", "Notepad", "info"); }

        // printing: plain lines, page by page
        readonly PrintDocument printDoc = new PrintDocument();
        int printLine; string[] printLines;
        void Print()
        {
            using (var d = new PrintDialog { Document = printDoc, UseEXDialog = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                printDoc.DocumentName = file == null ? "Untitled" : Path.GetFileName(file);
                printLines = text.Lines; printLine = 0;
                try { printDoc.Print(); } catch (Exception ex) { Dialogs.Message(this, ex.Message, "Print", "error"); }
            }
        }
        void PrintPage(object sender, PrintPageEventArgs e)
        {
            using (var f = new Font(text.Font.FontFamily, 10f))
            {
                float y = e.MarginBounds.Top, lh = f.GetHeight(e.Graphics);
                e.Graphics.DrawString(printDoc.DocumentName, f, Brushes.Black, e.MarginBounds.Left, e.MarginBounds.Top - lh * 2);
                while (printLine < printLines.Length && y + lh <= e.MarginBounds.Bottom)
                {
                    var r = new RectangleF(e.MarginBounds.Left, y, e.MarginBounds.Width, e.MarginBounds.Bottom - y);
                    var sz = e.Graphics.MeasureString(printLines[printLine], f, (int)r.Width);
                    if (y + sz.Height > e.MarginBounds.Bottom && y > e.MarginBounds.Top) break;
                    e.Graphics.DrawString(printLines[printLine], f, Brushes.Black, r);
                    y += Math.Max(lh, sz.Height);
                    printLine++;
                }
                e.HasMorePages = printLine < printLines.Length;
            }
        }
    }

    /// <summary>Find (and, for Write, Replace) for any text box.</summary>
    internal class FindDialog : Window95
    {
        readonly TextBoxBase target;
        readonly TextBox what, with;
        readonly CheckBox matchCase;
        readonly RadioButton up;
        public event Action<string, bool, bool> Found;
        public string FindText { set { what.Text = value; } }

        public FindDialog(TextBoxBase t, bool replace)
        {
            target = t;
            Text = replace ? "Replace" : "Find";
            MakeDialog();
            SetInnerSize(Look.P(350), Look.P(replace ? 118 : 90));
            var inner = Inner;
            Controls.Add(new Label { Text = "Fi&nd what:", Font = Look.UI, Location = new Point(inner.X + Look.P(8), inner.Y + Look.P(14)), AutoSize = true });
            what = new TextBox { Font = Look.UI, Location = new Point(inner.X + Look.P(80), inner.Y + Look.P(10)), Width = Look.P(170) };
            Controls.Add(what);
            int y = inner.Y + Look.P(40);
            if (replace)
            {
                Controls.Add(new Label { Text = "Re&place with:", Font = Look.UI, Location = new Point(inner.X + Look.P(8), y + Look.P(4)), AutoSize = true });
                with = new TextBox { Font = Look.UI, Location = new Point(inner.X + Look.P(80), y), Width = Look.P(170) };
                Controls.Add(with);
                y += Look.P(30);
            }
            matchCase = new CheckBox { Text = "Match &case", Font = Look.UI, Location = new Point(inner.X + Look.P(8), y + Look.P(16)), AutoSize = true };
            Controls.Add(matchCase);
            up = new RadioButton { Text = "&Up", Font = Look.UI, AutoSize = true, Location = new Point(Look.P(10), Look.P(18)) };
            var down = new RadioButton { Text = "&Down", Font = Look.UI, AutoSize = true, Checked = true, Location = new Point(Look.P(50), Look.P(18)) };
            if (!replace)
            {
                var g = new GroupBox { Text = "Direction", Font = Look.UI, Location = new Point(inner.X + Look.P(120), y), Size = new Size(Look.P(120), Look.P(44)) };
                g.Controls.AddRange(new Control[] { up, down });
                Controls.Add(g);
            }
            int bx = inner.Right - Look.P(88);
            var next = new Button95("&Find Next", delegate { Go(); }) { Location = new Point(bx, inner.Y + Look.P(8)), Width = Look.P(80) };
            Controls.Add(next);
            if (replace)
            {
                Controls.Add(new Button95("&Replace", delegate
                {
                    if (target.SelectionLength > 0 && string.Equals(target.SelectedText, what.Text, matchCase.Checked ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)) target.SelectedText = with.Text;
                    Go();
                }) { Location = new Point(bx, inner.Y + Look.P(36)), Width = Look.P(80) });
                Controls.Add(new Button95("Replace &All", delegate
                {
                    int n = 0; target.Select(0, 0);
                    while (Find(target, what.Text, matchCase.Checked, false)) { target.SelectedText = with.Text; n++; }
                    Dialogs.Message(this, n + " replacement(s) made.", "Replace", "info");
                }) { Location = new Point(bx, inner.Y + Look.P(64)), Width = Look.P(80) });
            }
            var cancel = new Button95("Cancel", delegate { Close(); }) { Location = new Point(bx, inner.Y + Look.P(replace ? 92 : 36)), Width = Look.P(80) };
            Controls.Add(cancel);
            AcceptButton = next; CancelButton = cancel;
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); CenterOn(Owner); what.Focus(); what.SelectAll(); }

        void Go()
        {
            if (what.Text.Length == 0) return;
            if (Found != null) Found(what.Text, matchCase.Checked, up.Checked);
            if (!Find(target, what.Text, matchCase.Checked, up.Checked)) Dialogs.Message(this, "Cannot find \"" + what.Text + "\"", Owner != null ? Owner.Text : "Find", "info");
        }

        public static bool Find(TextBoxBase t, string s, bool matchCase, bool upward)
        {
            var cmp = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            string all = t.Text;
            int i;
            if (upward) i = t.SelectionStart > 0 ? all.LastIndexOf(s, t.SelectionStart - 1, cmp) : -1;
            else i = all.IndexOf(s, Math.Min(all.Length, t.SelectionStart + t.SelectionLength), cmp);
            if (i < 0) return false;
            t.Select(i, s.Length);
            t.ScrollToCaret();
            return true;
        }
    }

    // ---------------- Write (a small word processor, like WordPad) ----------------
    internal class Write : Window95
    {
        readonly RichTextBox doc;
        readonly ToolStrip tools, format;
        readonly StatusStrip status;
        readonly ToolStripComboBox fontBox, sizeBox;
        readonly ToolStripButton bold, italic, underline, left, center, right, bullets;
        string file; bool dirty; bool updating;

        public Write(string path)
        {
            IconName = "write";
            Size = new Size(Look.P(620), Look.P(460));
            doc = new RichTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.Fixed3D, Font = new Font("Times New Roman", 10f), AcceptsTab = true, HideSelection = false, DetectUrls = true };
            doc.TextChanged += delegate { dirty = true; };
            doc.SelectionChanged += delegate { SyncFormat(); };
            doc.LinkClicked += (s, e) => Shell.Launch(e.LinkText, "");

            tools = MakeToolbar();
            tools.Items.AddRange(new ToolStripItem[] {
                ToolButton("new", "New", delegate { New(); }), ToolButton("open", "Open", delegate { Open(); }), ToolButton("save", "Save", delegate { Save(false); }),
                new ToolStripSeparator(),
                ToolButton("printer", "Print", delegate { Print(); }), ToolButton("preview", "Print Preview", delegate { PrintPreview(); }), ToolButton("find", "Find", delegate { new FindDialog(doc, false).Show(this); }),
                new ToolStripSeparator(),
                ToolButton("cut", "Cut", delegate { doc.Cut(); }), ToolButton("copy", "Copy", delegate { doc.Copy(); }), ToolButton("paste", "Paste", delegate { doc.Paste(); }), ToolButton("undo", "Undo", delegate { doc.Undo(); }),
                new ToolStripSeparator(),
                ToolButton("date", "Date/Time", delegate { doc.SelectedText = DateTime.Now.ToString("D"); }) });

            format = MakeToolbar();
            fontBox = new ToolStripComboBox { AutoSize = false, Width = Look.P(150), DropDownStyle = ComboBoxStyle.DropDown, Font = Look.UI, FlatStyle = FlatStyle.Standard };
            foreach (var ff in FontFamily.Families) fontBox.Items.Add(ff.Name);
            sizeBox = new ToolStripComboBox { AutoSize = false, Width = Look.P(45), DropDownStyle = ComboBoxStyle.DropDown, Font = Look.UI, FlatStyle = FlatStyle.Standard };
            foreach (var n in new[] { 8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24, 26, 28, 36, 48, 72 }) sizeBox.Items.Add(n.ToString());
            fontBox.SelectedIndexChanged += delegate { ApplyFont(); };
            fontBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { ApplyFont(); doc.Focus(); } };
            sizeBox.SelectedIndexChanged += delegate { ApplyFont(); };
            sizeBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { ApplyFont(); doc.Focus(); } };
            bold = ToolButton("bold", "Bold", delegate { Toggle(FontStyle.Bold); });
            italic = ToolButton("italic", "Italic", delegate { Toggle(FontStyle.Italic); });
            underline = ToolButton("underline", "Underline", delegate { Toggle(FontStyle.Underline); });
            left = ToolButton("aleft", "Align Left", delegate { doc.SelectionAlignment = HorizontalAlignment.Left; SyncFormat(); });
            center = ToolButton("acenter", "Center", delegate { doc.SelectionAlignment = HorizontalAlignment.Center; SyncFormat(); });
            right = ToolButton("aright", "Align Right", delegate { doc.SelectionAlignment = HorizontalAlignment.Right; SyncFormat(); });
            bullets = ToolButton("bullets", "Bullets", delegate { doc.SelectionBullet = !doc.SelectionBullet; SyncFormat(); });
            format.Items.AddRange(new ToolStripItem[] { fontBox, sizeBox, new ToolStripSeparator(), bold, italic, underline,
                ColorButton(),
                new ToolStripSeparator(), left, center, right, new ToolStripSeparator(), bullets });

            status = MakeStatus();
            status.Items.Add(Pane("For Help, press F1", true));
            ruler = new Ruler(doc);
            doc.SelectionChanged += delegate { ruler.Invalidate(); };
            doc.HScroll += delegate { ruler.Invalidate(); };

            var menu = MakeMenu(this);
            AddMenu(menu, "&File",
                Item("&New", Keys.Control | Keys.N, delegate { New(); }),
                Item("&Open...", Keys.Control | Keys.O, delegate { Open(); }),
                Item("&Save", Keys.Control | Keys.S, delegate { Save(false); }),
                Item("Save &As...", Keys.None, delegate { Save(true); }),
                new ToolStripSeparator(),
                Item("&Print...", Keys.Control | Keys.P, delegate { Print(); }),
                Item("Print Pre&view", Keys.None, delegate { PrintPreview(); }),
                Item("Page Set&up...", Keys.None, delegate { using (var d = new PageSetupDialog { Document = printDoc }) d.ShowDialog(this); }),
                new ToolStripSeparator(),
                Item("E&xit", Keys.None, delegate { Close(); }));
            AddMenu(menu, "&Edit",
                Item("&Undo", Keys.Control | Keys.Z, delegate { doc.Undo(); }),
                new ToolStripSeparator(),
                Item("Cu&t", Keys.Control | Keys.X, delegate { doc.Cut(); }),
                Item("&Copy", Keys.Control | Keys.C, delegate { doc.Copy(); }),
                Item("&Paste", Keys.Control | Keys.V, delegate { doc.Paste(); }),
                Item("Cle&ar", Keys.Delete, delegate { doc.SelectedText = ""; }),
                Item("Select A&ll", Keys.Control | Keys.A, delegate { doc.SelectAll(); }),
                new ToolStripSeparator(),
                Item("&Find...", Keys.Control | Keys.F, delegate { new FindDialog(doc, false).Show(this); }),
                Item("R&eplace...", Keys.Control | Keys.H, delegate { new FindDialog(doc, true).Show(this); }));
            AddMenu(menu, "&View",
                new ToolStripMenuItem("&Toolbar", null, (s, e) => { tools.Visible = !tools.Visible; ((ToolStripMenuItem)s).Checked = tools.Visible; }) { Checked = true },
                new ToolStripMenuItem("&Format Bar", null, (s, e) => { format.Visible = !format.Visible; ((ToolStripMenuItem)s).Checked = format.Visible; }) { Checked = true },
                new ToolStripMenuItem("&Ruler", null, (s, e) => { ruler.Visible = !ruler.Visible; ((ToolStripMenuItem)s).Checked = ruler.Visible; }) { Checked = true },
                new ToolStripMenuItem("&Status Bar", null, (s, e) => { status.Visible = !status.Visible; ((ToolStripMenuItem)s).Checked = status.Visible; }) { Checked = true });
            AddMenu(menu, "&Insert",
                Item("&Date and Time...", Keys.None, delegate { var s = Dialogs.Input(this, "Date and Time", "Available formats:", DateTime.Now.ToString("F")); if (s != null) doc.SelectedText = s; }),
                Item("&Picture...", Keys.None, delegate
                {
                    using (var d = new OpenFile95 { Filter = "Pictures|*.bmp;*.png;*.jpg;*.gif" })
                        if (d.ShowDialog(this) == DialogResult.OK)
                            try { var old = Clipboard.GetDataObject(); using (var img = Image.FromFile(d.FileName)) { Clipboard.SetImage(img); doc.Paste(); } if (old != null) Clipboard.SetDataObject(old); } catch { }
                }));
            AddMenu(menu, "F&ormat",
                Item("&Font...", Keys.None, delegate { using (var fd = new FontDialog { Font = doc.SelectionFont ?? doc.Font, ShowColor = true, Color = doc.SelectionColor }) if (fd.ShowDialog(this) == DialogResult.OK) { doc.SelectionFont = fd.Font; doc.SelectionColor = fd.Color; } }),
                Item("&Bullet Style", Keys.None, delegate { doc.SelectionBullet = !doc.SelectionBullet; }),
                Item("&Paragraph...", Keys.None, delegate
                {
                    var s = Dialogs.Input(this, "Paragraph", "Left indent (pixels):", doc.SelectionIndent.ToString());
                    int n; if (s != null && int.TryParse(s, out n)) doc.SelectionIndent = n;
                }));
            AddMenu(menu, "&Help",
                Item("&Help Topics", Keys.None, delegate { Dialogs.HelpTopics(this); }),
                new ToolStripSeparator(),
                Item("&About WordPad", Keys.None, delegate { Dialogs.About(this); }));

            Controls.Add(doc);
            Controls.Add(ruler);
            Controls.Add(format);
            Controls.Add(tools);
            Controls.Add(status);
            Controls.Add(menu);
            printDoc.BeginPrint += delegate { printPos = 0; };
            printDoc.PrintPage += PrintPage;
            if (!string.IsNullOrEmpty(path)) Load2(path);
            dirty = false;
            UpdateTitle();
            SyncFormat();
        }

        void UpdateTitle() { Text = (file == null ? "Document" : Path.GetFileName(file)) + " - WordPad"; }

        readonly Ruler ruler;

        /// <summary>The format bar's color button: a list of the 16 colors, like WordPad's.</summary>
        ToolStripItem ColorButton()
        {
            var b = new ToolStripDropDownButton { DisplayStyle = ToolStripItemDisplayStyle.Image, Image = Icons.Get("color", false), ToolTipText = "Color", ShowDropDownArrow = false };
            var names = new[] { "Black", "Maroon", "Green", "Olive", "Navy", "Purple", "Teal", "Gray", "Silver", "Red", "Lime", "Yellow", "Blue", "Fuchsia", "Aqua", "White" };
            var cols = new[] { Color.Black, Color.FromArgb(128, 0, 0), Color.FromArgb(0, 128, 0), Color.FromArgb(128, 128, 0), Color.FromArgb(0, 0, 128), Color.FromArgb(128, 0, 128), Color.FromArgb(0, 128, 128), Color.FromArgb(128, 128, 128),
                Color.FromArgb(192, 192, 192), Color.Red, Color.Lime, Color.Yellow, Color.Blue, Color.Fuchsia, Color.Aqua, Color.White };
            var auto = new ToolStripMenuItem("Automatic", null, delegate { doc.SelectionColor = SystemColors.WindowText; });
            b.DropDownItems.Add(auto);
            for (int i = 0; i < names.Length; i++)
            {
                var c = cols[i];
                var swatch = new Bitmap(Look.P(24), Look.P(12));
                using (var g = Graphics.FromImage(swatch)) { g.Clear(c); g.DrawRectangle(Pens.Black, 0, 0, swatch.Width - 1, swatch.Height - 1); }
                var it = new ToolStripMenuItem(names[i], swatch, delegate { doc.SelectionColor = c; });
                it.ImageScaling = ToolStripItemImageScaling.None;
                b.DropDownItems.Add(it);
            }
            b.DropDownOpening += delegate { foreach (ToolStripItem it in b.DropDownItems) { var m = it as ToolStripMenuItem; if (m == null) continue; int k = Array.IndexOf(names, m.Text); m.Checked = k >= 0 && cols[k].ToArgb() == doc.SelectionColor.ToArgb(); } };
            return b;
        }

        void PrintPreview()
        {
            using (var d = new PrintPreviewDialog { Document = printDoc, Width = Look.P(640), Height = Look.P(520), Text = "Print Preview - WordPad" })
                try { d.ShowDialog(this); } catch (Exception ex) { Dialogs.Message(this, ex.Message, "Print Preview", "error"); }
        }

        void ApplyFont()
        {
            if (updating) return;
            float size;
            var cur = doc.SelectionFont ?? doc.Font;
            if (!float.TryParse(sizeBox.Text, out size) || size < 1 || size > 1600) size = cur.Size;
            string name = string.IsNullOrEmpty(fontBox.Text) ? cur.FontFamily.Name : fontBox.Text;
            try { doc.SelectionFont = new Font(name, size, cur.Style); } catch { }
        }
        void Toggle(FontStyle st)
        {
            var cur = doc.SelectionFont ?? doc.Font;
            try { doc.SelectionFont = new Font(cur, cur.Style ^ st); } catch { }
            SyncFormat();
        }
        void SyncFormat()
        {
            updating = true;
            var f = doc.SelectionFont;
            if (f != null)
            {
                fontBox.Text = f.FontFamily.Name; sizeBox.Text = f.SizeInPoints.ToString("0.#");
                bold.Checked = f.Bold; italic.Checked = f.Italic; underline.Checked = f.Underline;
            }
            left.Checked = doc.SelectionAlignment == HorizontalAlignment.Left;
            center.Checked = doc.SelectionAlignment == HorizontalAlignment.Center;
            right.Checked = doc.SelectionAlignment == HorizontalAlignment.Right;
            bullets.Checked = doc.SelectionBullet;
            updating = false;
        }

        void New() { if (AskSave()) { doc.Clear(); file = null; dirty = false; UpdateTitle(); } }
        void Load2(string path)
        {
            try
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".rtf") doc.LoadFile(path, RichTextBoxStreamType.RichText);
                else doc.Text = File.ReadAllText(path);
                file = path; dirty = false; UpdateTitle();
            }
            catch (Exception ex) { Dialogs.Message(this, "Cannot open " + path + ".\n\n" + ex.Message, "WordPad", "error"); }
        }
        void Open()
        {
            if (!AskSave()) return;
            using (var d = new OpenFile95 { Filter = "Rich Text Format (*.rtf)|*.rtf|Text Documents (*.txt)|*.txt|All Documents (*.*)|*.*" })
                if (d.ShowDialog(this) == DialogResult.OK) Load2(d.FileName);
        }
        bool Save(bool ask)
        {
            if (file == null || ask)
            {
                using (var d = new SaveFile95 { Filter = "Rich Text Format (*.rtf)|*.rtf|Text Document (*.txt)|*.txt", FileName = file == null ? "Document.rtf" : Path.GetFileName(file) })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    file = d.FileName;
                }
            }
            try
            {
                if (Path.GetExtension(file).ToLowerInvariant() == ".txt") File.WriteAllText(file, doc.Text);
                else doc.SaveFile(file, RichTextBoxStreamType.RichText);
                dirty = false; UpdateTitle(); return true;
            }
            catch (Exception ex) { Dialogs.Message(this, "Cannot save " + file + ".\n\n" + ex.Message, "WordPad", "error"); return false; }
        }
        bool AskSave()
        {
            if (!dirty) return true;
            var r = Dialogs.YesNoCancel(this, "Save changes to " + (file == null ? "Document" : Path.GetFileName(file)) + "?", "WordPad");
            if (r == DialogResult.Cancel) return false;
            return r == DialogResult.No || Save(false);
        }
        protected override void OnFormClosing(FormClosingEventArgs e) { if (!AskSave()) e.Cancel = true; base.OnFormClosing(e); }

        readonly PrintDocument printDoc = new PrintDocument();
        int printPos;
        void Print()
        {
            using (var d = new PrintDialog { Document = printDoc, UseEXDialog = true })
                if (d.ShowDialog(this) == DialogResult.OK) try { printDoc.Print(); } catch (Exception ex) { Dialogs.Message(this, ex.Message, "Print", "error"); }
        }
        void PrintPage(object sender, PrintPageEventArgs e)
        {
            // plain-text printing of the document, page by page
            string all = doc.Text;
            using (var f = new Font("Times New Roman", 11f))
            {
                int chars, lines;
                e.Graphics.MeasureString(all.Substring(printPos), f, e.MarginBounds.Size, StringFormat.GenericTypographic, out chars, out lines);
                e.Graphics.DrawString(all.Substring(printPos, chars), f, Brushes.Black, e.MarginBounds, StringFormat.GenericTypographic);
                printPos += chars;
                e.HasMorePages = printPos < all.Length && chars > 0;
            }
        }
    }

    /// <summary>WordPad's ruler: inches on a white strip, with the left indent and right margin marks.</summary>
    internal class Ruler : Control
    {
        readonly RichTextBox doc;
        public Ruler(RichTextBox d)
        {
            doc = d; Dock = DockStyle.Top; Height = Look.P(26);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; int s = Look.S;
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, ClientRectangle);
            int dpi; using (var gg = CreateGraphics()) dpi = (int)gg.DpiX;
            int x0 = Look.P(4) + Look.P(2);                  // where the text starts inside the document box
            int width = Math.Max(dpi, doc.ClientSize.Width);
            var strip = new Rectangle(x0, Look.P(4), width, Look.P(14));
            using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, strip);
            Look.Sunken(g, Rectangle.Inflate(strip, s, s));
            int ticks = width * 8 / dpi;
            for (int i = 1; i <= ticks; i++)
            {
                int x = x0 + i * dpi / 8;
                if (i % 8 == 0)
                    Look.Text(g, (i / 8).ToString(), Look.UI, Color.Black, new Rectangle(x - Look.P(10), strip.Y, Look.P(20), strip.Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                else using (var p = new Pen(Color.Black, s)) { int h = i % 4 == 0 ? Look.P(4) : Look.P(2); g.DrawLine(p, x, strip.Y + strip.Height / 2 - h / 2, x, strip.Y + strip.Height / 2 + h / 2); }
            }
            // the left indent (two small triangles) and the right margin
            int li = x0 + doc.SelectionIndent, fi = li + doc.SelectionHangingIndent * 0;
            Mark(g, fi, strip.Y, true);
            Mark(g, li, strip.Bottom, false);
            int ri = x0 + width - doc.SelectionRightIndent - Look.P(2);
            Mark(g, ri, strip.Bottom, false);
        }
        void Mark(Graphics g, int x, int y, bool down)
        {
            int s = Look.S, h = Look.P(4);
            var pts = down ? new[] { new Point(x - h, y - h), new Point(x + h, y - h), new Point(x, y) } : new[] { new Point(x, y - h), new Point(x + h, y), new Point(x - h, y) };
            using (var b = new SolidBrush(Look.Face)) g.FillPolygon(b, pts);
            using (var p = new Pen(Color.Black, s)) g.DrawPolygon(p, pts);
        }
    }

    // ---------------- Calculator ----------------
    /// <summary>A calculator key: a 1995 push button whose label keeps its color (Windows' own buttons only draw black).</summary>
    internal class CalcKey : Control
    {
        bool down, inside;
        public CalcKey(string text, Color color)
        {
            Text = text; ForeColor = color; Font = Look.UI;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width, Height);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
            bool pressed = down && inside;
            if (pressed) Look.Pressed(g, r, Look.S); else Look.Raised(g, r);
            int o = pressed ? Look.S : 0;
            Look.Text(g, Text, Look.UI, ForeColor, new Rectangle(o, o, Width, Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { down = inside = true; Capture = true; Invalidate(); } }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!down) return;
            bool i = ClientRectangle.Contains(e.Location);
            if (i != inside) { inside = i; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool fire = down && inside;
            down = false; Capture = false; Invalidate();
            base.OnMouseUp(e);
        }
        protected override void OnClick(EventArgs e)
        {
            if (!ClientRectangle.Contains(PointToClient(Cursor.Position))) return;
            base.OnClick(e);
        }
        /// <summary>Shows the key going down and up (when it was pressed on the keyboard).</summary>
        public void Flash()
        {
            down = inside = true; Invalidate(); Update();
            var t = new Timer { Interval = 90 };
            t.Tick += delegate { t.Stop(); t.Dispose(); down = false; Invalidate(); };
            t.Start();
        }
    }

    internal class Calculator : Window95
    {
        readonly Label display;
        readonly Label memLabel;
        string entry = "0";
        double acc, memory;
        char op = ' ';
        bool fresh = true, error;
        double lastOperand; char lastOp = ' ';

        public Calculator()
        {
            Text = "Calculator";
            IconName = "calc";
            HasMaximize = false; Resizable = false;
            int bw = Look.P(34), bh = Look.P(29), gap = Look.P(5);
            SetInnerSize(Look.P(254), Look.P(230));
            var menu = MakeMenu(this);
            AddMenu(menu, "&Edit",
                Item("&Copy", Keys.Control | Keys.C, delegate { try { Clipboard.SetText(entry); } catch { } }),
                Item("&Paste", Keys.Control | Keys.V, delegate
                {
                    try { foreach (char c in Clipboard.GetText()) Key(c); } catch { }
                }));
            var digits = new ToolStripMenuItem("&Digit grouping") { Checked = Prefs.Get("CalcGroup", false) };
            digits.Click += delegate { digits.Checked = !digits.Checked; Prefs.Set("CalcGroup", digits.Checked); Show2(); };
            AddMenu(menu, "&View", new ToolStripMenuItem("S&tandard") { Checked = true, Tag = "radio" }, new ToolStripSeparator(), digits);
            AddMenu(menu, "&Help", Item("&About Calculator", Keys.None, delegate { Dialogs.About(this); }));
            Controls.Add(menu);

            int x0 = Inner.X + Look.P(8), y0 = Inner.Y + menu.Height + Look.P(8);
            display = new Label { Text = "0.", Font = Look.UI, TextAlign = ContentAlignment.MiddleRight, BackColor = Color.White, BorderStyle = BorderStyle.Fixed3D, Location = new Point(x0, y0), Size = new Size(Look.P(238), Look.P(22)), UseMnemonic = false };
            Controls.Add(display);
            int y1 = y0 + Look.P(32);
            memLabel = new Label { Text = "", Font = Look.UI, TextAlign = ContentAlignment.MiddleCenter, BorderStyle = BorderStyle.Fixed3D, Location = new Point(x0 + Look.P(2), y1 + Look.P(2)), Size = new Size(Look.P(28), Look.P(24)) };
            Controls.Add(memLabel);
            int xr = x0 + Look.P(48);
            // 1995 colors: dark red for Back/CE/C, red for memory and operators, blue for digits and functions
            var darkRed = Color.FromArgb(128, 0, 0);
            Add("Back", xr, y1, Look.P(62), bh, darkRed, delegate { Back(); });
            Add("CE", xr + Look.P(64), y1, Look.P(62), bh, darkRed, delegate { entry = "0"; fresh = true; error = false; Show2(); });
            Add("C", xr + Look.P(128), y1, Look.P(62), bh, darkRed, delegate { Clear(); });
            string[,] grid = {
                { "MC", "7", "8", "9", "/", "sqrt" },
                { "MR", "4", "5", "6", "*", "%" },
                { "MS", "1", "2", "3", "-", "1/x" },
                { "M+", "0", "+/-", ".", "+", "=" } };
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 6; c++)
                {
                    string t = grid[r, c];
                    int x = c == 0 ? x0 : xr + (c - 1) * (bw + gap) + (c >= 1 ? 0 : 0);
                    int y = y1 + (r + 1) * (bh + gap) + Look.P(4);
                    Color col = c == 0 || t == "/" || t == "*" || t == "-" || t == "+" || t == "=" ? Color.Red : Color.Blue;
                    if (c == 0) Add(t, x, y, bw, bh, col, delegate { Mem(t); });
                    else Add(t, x, y, bw, bh, col, delegate { Press(t); });
                }
            KeyPreview = true;
            ClientSize = new Size(ClientSize.Width, bottom + Look.P(10) + Padding.Bottom);
        }

        int bottom;
        void Add(string t, int x, int y, int w, int h, Color c, EventHandler click)
        {
            var b = new CalcKey(t, c) { Location = new Point(x, y), Size = new Size(w, h) };
            b.Click += click;
            Controls.Add(b);
            bottom = Math.Max(bottom, y + h);
        }

        string Format(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) { error = true; return "Cannot divide by zero."; }
            string s = v.ToString("G15", CultureInfo.InvariantCulture);
            if (s.Contains("E")) return s;
            return s;
        }
        void Show2()
        {
            string s = error ? entry : entry;
            if (!error && !s.Contains("E"))
            {
                if (!s.Contains(".")) s += ".";
                if (Prefs.Get("CalcGroup", false))
                {
                    int dot = s.IndexOf('.');
                    string ip = s.Substring(0, dot), fp = s.Substring(dot);
                    bool neg = ip.StartsWith("-"); if (neg) ip = ip.Substring(1);
                    var sb = new StringBuilder();
                    for (int i = 0; i < ip.Length; i++) { if (i > 0 && (ip.Length - i) % 3 == 0) sb.Append(','); sb.Append(ip[i]); }
                    s = (neg ? "-" : "") + sb + fp;
                }
            }
            display.Text = s + " ";
            memLabel.Text = memory != 0 ? "M" : "";
        }
        double Value { get { double v; return double.TryParse(entry, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0; } }

        void Clear() { entry = "0"; acc = 0; op = ' '; fresh = true; error = false; lastOp = ' '; Show2(); }
        void Back() { if (fresh || error) return; entry = entry.Length > 1 ? entry.Substring(0, entry.Length - 1) : "0"; if (entry == "-") entry = "0"; Show2(); }

        void Press(string t)
        {
            if (error && t != "C") { Clear(); }
            if (t.Length == 1 && char.IsDigit(t[0]))
            {
                if (fresh) { entry = t; fresh = false; }
                else if (entry.Replace("-", "").Replace(".", "").Length < 16) entry = entry == "0" ? t : entry + t;
                Show2(); return;
            }
            switch (t)
            {
                case ".": if (fresh) { entry = "0."; fresh = false; } else if (!entry.Contains(".")) entry += "."; break;
                case "+/-": if (entry != "0") entry = entry.StartsWith("-") ? entry.Substring(1) : "-" + entry; break;
                case "sqrt": if (Value < 0) { entry = "Invalid input for function."; error = true; } else { entry = Format(Math.Sqrt(Value)); fresh = true; } break;
                case "1/x": if (Value == 0) { entry = "Cannot divide by zero."; error = true; } else { entry = Format(1 / Value); fresh = true; } break;
                case "%": entry = Format(acc * Value / 100); fresh = true; break;
                case "+": case "-": case "*": case "/":
                    if (!fresh || op == ' ') Compute();
                    op = t[0]; fresh = true; lastOp = ' ';
                    break;
                case "=":
                    if (op != ' ') { lastOperand = Value; lastOp = op; Compute(); op = ' '; }
                    else if (lastOp != ' ') { acc = Value; Apply(lastOp, lastOperand); entry = Format(acc); }
                    fresh = true;
                    break;
            }
            Show2();
        }
        void Compute()
        {
            double v = Value;
            if (op == ' ') acc = v;
            else Apply(op, v);
            if (!error) entry = Format(acc);
        }
        void Apply(char o, double v)
        {
            switch (o)
            {
                case '+': acc += v; break;
                case '-': acc -= v; break;
                case '*': acc *= v; break;
                case '/': if (v == 0) { entry = "Cannot divide by zero."; error = true; return; } acc /= v; break;
            }
        }
        void Mem(string t)
        {
            switch (t)
            {
                case "MC": memory = 0; break;
                case "MR": entry = Format(memory); fresh = true; break;
                case "MS": memory = Value; fresh = true; break;
                case "M+": memory += Value; fresh = true; break;
            }
            Show2();
        }

        void Key(char c)
        {
            if (char.IsDigit(c)) Press(c.ToString());
            else if (c == '.' || c == ',') Press(".");
            else if ("+-*/".IndexOf(c) >= 0) Press(c.ToString());
            else if (c == '=' || c == '\r') Press("=");
            else if (c == '%') Press("%");
            else if (c == '@') Press("sqrt");
            else if (c == 'r' || c == 'R') Press("1/x");
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape: Clear(); return true;
                case Keys.Back: Back(); return true;
                case Keys.Delete: entry = "0"; fresh = true; error = false; Show2(); return true;
                case Keys.Enter: Press("="); return true;
                case Keys.F9: Press("+/-"); return true;
                case Keys.Control | Keys.L: Mem("MC"); return true;
                case Keys.Control | Keys.R: Mem("MR"); return true;
                case Keys.Control | Keys.M: Mem("MS"); return true;
                case Keys.Control | Keys.P: Mem("M+"); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnKeyPress(KeyPressEventArgs e) { base.OnKeyPress(e); Key(e.KeyChar); e.Handled = true; }
    }
}
