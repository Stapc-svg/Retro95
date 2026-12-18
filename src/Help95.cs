// Retro95 - "Help Topics" like 1995: Contents (books), Index and Find tabs, and the topic window.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Retro95
{
    internal static class Help95
    {
        class Topic { public string Book, Title, Text, Keys; }

        static readonly Topic[] topics = {
            T("Introducing Retro95", "Welcome to Retro95", "Retro95 dresses Windows 11 in the 1995 look: the Start button, the taskbar, the desktop, Windows Explorer and the classic programs. Your files, programs and settings are the real Windows ones.", "welcome;about;introduction"),
            T("Introducing Retro95", "Going back to Windows 11", "To get the Windows 11 taskbar back, click Start, click Shut Down, and then choose \"Return to Windows 11\". Or click Start > Close Shell. If Retro95 ever stops unexpectedly, the Windows 11 taskbar comes back by itself.", "windows 11;quit;exit;close shell"),
            T("Introducing Retro95", "What's new", "Media Player, Sound Recorder and WordPad; a 1995 Volume Control; the Plus! tab in Display Properties; the \"Welcome to Windows\" log-on box (Start > Lock Computer); and the Retro95 folder in Start > Programs with all of Retro95's own programs.", "new;features"),
            T("How To...\\Use the Start menu", "Open a program", "Click the Start button, point to Programs, and then click the program. Retro95's own programs are in Programs > Retro95. Your Windows 11 programs are there too.", "start;programs;open;run"),
            T("How To...\\Use the Start menu", "Pin a program to the Start menu", "Right-click a program in the Start menu and choose Pin to Start Menu. Pinned programs are shown at the top of the Start menu.", "pin;start;favorites"),
            T("How To...\\Use the Start menu", "Lock the computer", "Click Start > Lock Computer. The 1995 \"Welcome to Windows\" box appears; type your Windows password and click OK. Click Cancel to use the Windows 11 lock screen instead (for example if you sign in with a PIN).", "lock;password;log on;logon;welcome"),
            T("How To...\\Use the Start menu", "Shut down the computer", "Click Start > Shut Down, choose Shut down the computer, and then click Yes. Retro95 shows the \"Please wait\" screen while Windows shuts down.", "shut down;restart;turn off"),
            T("How To...\\Work with files", "Browse your files", "Double-click My Computer to browse your drives. Choose View > Details to see sizes and dates, or right-click a file to copy, rename or delete it.", "explorer;files;folders;my computer"),
            T("How To...\\Work with files", "The Explore view", "Right-click My Computer or a folder and choose Explore to see the folder tree on the left, like the 1995 Windows Explorer.", "explore;tree"),
            T("How To...\\Work with files", "The Recycle Bin", "Deleted files go to the real Windows Recycle Bin. Open the Recycle Bin on the desktop to restore them. Hold Shift while deleting to delete for good.", "recycle bin;delete;restore"),
            T("How To...\\Change settings", "Change the desktop", "Right-click the desktop and choose Properties. Background sets the pattern or wallpaper, Appearance the colors, Plus! the desktop icons and visual settings, Settings the screen size.", "display;wallpaper;background;colors;plus"),
            T("How To...\\Change settings", "Desktop Themes", "Start > Settings > Control Panel > Desktop Themes sets the wallpaper, colors, sounds and pointers together: Space, Under the Sea, Desert, Forest, Arcade or Rain.", "themes;desktop themes;sounds;pointers"),
            T("How To...\\Change settings", "The volume", "Click the speaker next to the clock to set the volume. Double-click it for Volume Control, where every program playing sound has its own column with Balance, Volume and Mute.", "volume;sound;mute;balance;speaker"),
            T("How To...\\Use the programs", "WordPad", "WordPad writes documents with fonts, colors, bullets and pictures. Start > Programs > Accessories > WordPad. It saves .rtf and .txt files.", "wordpad;write;documents"),
            T("How To...\\Use the programs", "Media Player", "Media Player plays sound and video files (.wav, .mp3, .mid, .avi, .wmv, .mp4). Open a file with File > Open, then use the Play, Stop and Eject buttons. Mark a part with the Start Selection and End Selection buttons.", "media player;music;video;play"),
            T("How To...\\Use the programs", "Sound Recorder", "Sound Recorder records from your microphone. Click the red button to record and the square button to stop. The Effects menu makes a sound louder, faster, adds an echo or plays it backwards.", "sound recorder;record;microphone;wav;echo"),
            T("How To...\\Use the programs", "Calculator", "Calculator does sums. Type with the keyboard or click the keys; red keys are the operators and memory, dark red keys clear.", "calculator;calc"),
            T("How To...\\Use the programs", "Paint", "Paint draws pictures. Choose a tool on the left and a color at the bottom.", "paint;draw;picture"),
            T("Tips and Tricks", "The Windows key", "Press the Windows key (or Ctrl+Esc) to open the Start menu. Win+E, Win+R and other shortcuts still do what Windows 11 does.", "windows key;keyboard;shortcuts"),
            T("Tips and Tricks", "Switching between windows", "Every open window has a button on the taskbar. Click it to switch to that window; click it again to minimize it. Alt+Tab shows the 1995 window switcher.", "switch;taskbar;alt+tab"),
            T("Tips and Tricks", "Moving windows", "Drag a window's title bar to move it, or its edge to size it. Like 1995, an outline shows where it goes. Turn on \"Show window contents while dragging\" in Display Properties > Plus! to see the window itself.", "move;drag;size;outline"),
            T("Troubleshooting", "If a program doesn't start", "Click Start > Run, type the program's name and click OK. If Retro95 is stuck, press Ctrl+Alt+Del and choose Task Manager.", "troubleshooting;stuck;problem"),
            T("Troubleshooting", "If there is no sound", "Check the speaker next to the clock is not muted, and that Volume Control shows the right device in its status bar.", "no sound;audio;troubleshooting"),
            T("Troubleshooting", "If the password isn't accepted", "The \"Welcome to Windows\" box checks your Windows account password (not a PIN). Click Cancel to sign in with the Windows 11 lock screen.", "password;pin;lock;troubleshooting"),
        };

        static Topic T(string book, string title, string text, string keys) { return new Topic { Book = book.Replace("\\\\", "\\"), Title = title, Text = text, Keys = keys }; }

        public static void Show(Form owner)
        {
            var f = Dialogs.Make("Help Topics: Retro95 Help", 380, 400);
            f.HasHelp = true;
            var inner = f.Inner;
            var tabs = new TabControl { Font = Look.UI, Location = new Point(inner.X + Look.P(6), inner.Y + Look.P(6)), Size = new Size(inner.Width - Look.P(12), inner.Height - Look.P(44)) };
            f.Controls.Add(tabs);
            Topic chosen = null;
            var display = new Button95("&Display") { Location = new Point(inner.Right - Look.P(247), inner.Bottom - Look.P(31)) };
            var print = new Button95("&Print...", delegate { if (chosen != null) Dialogs.Message(f, "To print \"" + chosen.Title + "\", open it and copy the text into WordPad.", "Print", "info"); }) { Location = new Point(inner.Right - Look.P(166), inner.Bottom - Look.P(31)) };
            var cancel = new Button95("Cancel") { DialogResult = DialogResult.Cancel, Location = new Point(inner.Right - Look.P(85), inner.Bottom - Look.P(31)) };
            f.Controls.AddRange(new Control[] { display, print, cancel });
            f.CancelButton = cancel;
            int W = tabs.Width - Look.P(8), H = tabs.Height - Look.P(30);

            // ---- Contents ----
            var contents = new TabPage("Contents") { BackColor = Look.Face };
            contents.Controls.Add(new Label { Text = "Click a book, and then click Open. Or click another tab, such as Index.", Font = Look.UI, Location = new Point(Look.P(8), Look.P(8)), Size = new Size(W - Look.P(16), Look.P(30)) });
            var tree = new TreeView { Font = Look.UI, Location = new Point(Look.P(8), Look.P(40)), Size = new Size(W - Look.P(16), H - Look.P(48)), ShowLines = false, ShowPlusMinus = false, ShowRootLines = false, HideSelection = false, ItemHeight = Look.P(18), Indent = Look.P(18) };
            var il = new ImageList { ImageSize = new Size(Look.P(16), Look.P(16)), ColorDepth = ColorDepth.Depth32Bit };
            il.Images.Add(Icons.Get("book", false)); il.Images.Add(Icons.Get("bookopen", false)); il.Images.Add(Icons.Get("helppage", false));
            tree.ImageList = il;
            var books = new Dictionary<string, TreeNode>();
            Func<string, TreeNode> book = null;
            book = path =>
            {
                TreeNode n;
                if (books.TryGetValue(path, out n)) return n;
                int cut = path.LastIndexOf('\\');
                n = new TreeNode(cut < 0 ? path : path.Substring(cut + 1), 0, 0);
                if (cut < 0) tree.Nodes.Add(n); else book(path.Substring(0, cut)).Nodes.Add(n);
                books[path] = n;
                return n;
            };
            foreach (var t in topics) book(t.Book).Nodes.Add(new TreeNode(t.Title, 2, 2) { Tag = t });
            tree.AfterExpand += (s, e) => { if (e.Node.Tag == null) e.Node.ImageIndex = e.Node.SelectedImageIndex = 1; };
            tree.AfterCollapse += (s, e) => { if (e.Node.Tag == null) e.Node.ImageIndex = e.Node.SelectedImageIndex = 0; };
            Action syncButton = delegate
            {
                var n = tree.SelectedNode;
                if (n == null) { display.Text = "&Open"; return; }
                display.Text = n.Tag != null ? "&Display" : n.IsExpanded ? "&Close" : "&Open";
            };
            tree.AfterSelect += delegate { chosen = tree.SelectedNode == null ? null : tree.SelectedNode.Tag as Topic; syncButton(); };
            tree.AfterExpand += delegate { syncButton(); };
            tree.AfterCollapse += delegate { syncButton(); };
            tree.NodeMouseDoubleClick += (s, e) => { if (e.Node.Tag != null) Open(f, (Topic)e.Node.Tag); };
            contents.Controls.Add(tree);

            // ---- Index ----
            var index = new TabPage("Index") { BackColor = Look.Face };
            index.Controls.Add(new Label { Text = "&1  Type the first few letters of the word you're looking for.", Font = Look.UI, Location = new Point(Look.P(8), Look.P(8)), Size = new Size(W - Look.P(16), Look.P(16)) });
            var word = new TextBox { Font = Look.UI, Location = new Point(Look.P(8), Look.P(26)), Width = W - Look.P(16) };
            index.Controls.Add(word);
            index.Controls.Add(new Label { Text = "&2  Click the index entry you want, and then click Display.", Font = Look.UI, Location = new Point(Look.P(8), Look.P(54)), Size = new Size(W - Look.P(16), Look.P(16)) });
            var entries = new ListBox { Font = Look.UI, Location = new Point(Look.P(8), Look.P(72)), Size = new Size(W - Look.P(16), H - Look.P(80)), IntegralHeight = false };
            var keyTopics = new SortedDictionary<string, Topic>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in topics) foreach (var k in t.Keys.Split(';')) if (!keyTopics.ContainsKey(k)) keyTopics[k] = t;
            foreach (var k in keyTopics.Keys) entries.Items.Add(k);
            word.TextChanged += delegate
            {
                for (int i = 0; i < entries.Items.Count; i++)
                    if (((string)entries.Items[i]).StartsWith(word.Text, StringComparison.OrdinalIgnoreCase)) { entries.SelectedIndex = i; entries.TopIndex = i; return; }
            };
            entries.SelectedIndexChanged += delegate { if (entries.SelectedIndex >= 0) chosen = keyTopics[(string)entries.SelectedItem]; };
            entries.DoubleClick += delegate { if (chosen != null) Open(f, chosen); };
            index.Controls.Add(entries);

            // ---- Find ----
            var find = new TabPage("Find") { BackColor = Look.Face };
            find.Controls.Add(new Label { Text = "&1  Type the word(s) you want to find", Font = Look.UI, Location = new Point(Look.P(8), Look.P(8)), Size = new Size(W - Look.P(16), Look.P(16)) });
            var words = new TextBox { Font = Look.UI, Location = new Point(Look.P(8), Look.P(26)), Width = W - Look.P(16) };
            find.Controls.Add(words);
            find.Controls.Add(new Label { Text = "&2  Click a topic, then click Display", Font = Look.UI, Location = new Point(Look.P(8), Look.P(54)), Size = new Size(W - Look.P(16), Look.P(16)) });
            var found = new ListBox { Font = Look.UI, Location = new Point(Look.P(8), Look.P(72)), Size = new Size(W - Look.P(16), H - Look.P(104)), IntegralHeight = false };
            var count = new Label { Font = Look.UI, Location = new Point(Look.P(8), H - Look.P(26)), Size = new Size(W - Look.P(16), Look.P(18)), BorderStyle = BorderStyle.Fixed3D };
            var hits = new List<Topic>();
            Action search = delegate
            {
                found.Items.Clear(); hits.Clear();
                var ws = words.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var t in topics)
                {
                    string all = t.Title + " " + t.Text + " " + t.Keys;
                    if (ws.All(w => all.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)) { hits.Add(t); found.Items.Add(t.Title); }
                }
                count.Text = " " + hits.Count + " Topic" + (hits.Count == 1 ? "" : "s") + " Found";
            };
            words.TextChanged += delegate { search(); };
            found.SelectedIndexChanged += delegate { if (found.SelectedIndex >= 0) chosen = hits[found.SelectedIndex]; };
            found.DoubleClick += delegate { if (chosen != null) Open(f, chosen); };
            find.Controls.AddRange(new Control[] { found, count });
            search();

            tabs.TabPages.AddRange(new[] { contents, index, find });
            tabs.SelectedIndexChanged += delegate
            {
                chosen = null;
                if (tabs.SelectedTab == contents) { chosen = tree.SelectedNode == null ? null : tree.SelectedNode.Tag as Topic; syncButton(); }
                else display.Text = "&Display";
                if (tabs.SelectedTab == index) { word.Focus(); if (entries.SelectedIndex >= 0) chosen = keyTopics[(string)entries.SelectedItem]; }
                if (tabs.SelectedTab == find) { words.Focus(); if (found.SelectedIndex >= 0) chosen = hits[found.SelectedIndex]; }
            };
            display.Click += delegate
            {
                if (tabs.SelectedTab == contents && tree.SelectedNode != null && tree.SelectedNode.Tag == null)
                {
                    var n = tree.SelectedNode;
                    if (n.IsExpanded) n.Collapse(); else n.Expand();
                    return;
                }
                if (chosen != null) Open(f, chosen);
            };
            f.AcceptButton = display;
            if (tree.Nodes.Count > 0) tree.SelectedNode = tree.Nodes[0];
            Dialogs.Run(f, owner);
        }

        /// <summary>The topic window: Help Topics, Back and Options buttons, then the words.</summary>
        static void Open(Form owner, Topic t)
        {
            var w = new Window95 { Text = "Retro95 Help", IconName = "help", ShowInTaskbar = true };
            w.SetInnerSize(Look.P(360), Look.P(260));
            var inner = w.Inner;
            var bar = new Panel { Location = new Point(inner.X, inner.Y), Size = new Size(inner.Width, Look.P(30)), BackColor = Look.Face, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
            var history = new Stack<Topic>();
            var text = new RichTextBox { ReadOnly = true, BorderStyle = BorderStyle.Fixed3D, BackColor = Color.White, Font = Look.UI, Location = new Point(inner.X + Look.P(2), inner.Y + Look.P(32)), Size = new Size(inner.Width - Look.P(4), inner.Height - Look.P(34)), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom };
            Topic current = null;
            Action<Topic> show = topic =>
            {
                current = topic;
                text.Clear();
                text.SelectionFont = Look.Bold; text.AppendText(topic.Title + "\n\n");
                text.SelectionFont = Look.UI; text.AppendText(topic.Text);
                var related = topics.Where(o => o != topic && o.Book == topic.Book).ToList();
                if (related.Count > 0)
                {
                    text.SelectionFont = Look.Bold; text.AppendText("\n\nRelated Topics\n");
                    text.SelectionFont = Look.UI;
                    foreach (var o in related) text.AppendText("  \u25BA " + o.Title + "\n");
                }
                text.Select(0, 0);
            };
            text.MouseUp += delegate
            {
                // a click on a "Related Topics" line opens that topic
                int line = text.GetLineFromCharIndex(text.SelectionStart);
                if (line < 0 || line >= text.Lines.Length || text.SelectionLength > 0) return;
                string l = text.Lines[line].Trim().TrimStart('\u25BA').Trim();
                var o = topics.FirstOrDefault(x => x.Title == l && x != current);
                if (o != null) { history.Push(current); show(o); }
            };
            int bx = Look.P(2);
            Func<string, EventHandler, Button95> btn = (label, click) =>
            {
                var b = new Button95(label, click) { Location = new Point(bx, Look.P(3)), Width = Look.P(84) };
                bar.Controls.Add(b); bx += b.Width + Look.P(2); return b;
            };
            btn("Help &Topics", delegate { w.Close(); Show(owner); });
            btn("&Back", delegate { if (history.Count > 0) show(history.Pop()); });
            btn("&Options", delegate { Clipboard.SetText(text.Text); Dialogs.Message(w, "The topic was copied. Paste it into WordPad to print it.", "Options", "info"); });
            w.Controls.Add(text); w.Controls.Add(bar);
            show(t);
            w.CenterOn(owner);
            w.Show();
        }
    }
}
