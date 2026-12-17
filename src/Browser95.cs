// Retro95 - Internet Explorer, the 1995-98 way: menus, big toolbar buttons with words under them, a spinning
// globe while pages load, an Address bar, Favorites (your real Favorites folder) and a status bar.
// The pages themselves are drawn by Microsoft Edge WebView2 (see Web95.cs), so today's websites work.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Retro95
{
    /// <summary>What the browser window needs from the thing that shows web pages.</summary>
    internal interface IWebEngine
    {
        Control View { get; }
        string Url { get; }
        string Title { get; }
        bool CanBack { get; }
        bool CanForward { get; }
        bool Loading { get; }
        int Progress { get; }
        string StatusText { get; }
        bool FullScreen { get; }
        double Zoom { get; set; }
        string Version { get; }
        bool PopupsInNewWindow { get; set; }
        event EventHandler Changed;
        event EventHandler FullScreenChanged;
        Func<IWebEngine> OpenWindow { get; set; }
        Action CloseWindow { get; set; }
        void Navigate(string url);
        void Back();
        void Forward();
        void Stop();
        void Reload();
        void Print();
        void SaveAs();
        void DevTools();
        void Command(string keys);
        void GetSource(Action<string> done);
        void Clear(string what, Action done);
        void Dispose();
    }

    internal class Browser : Window95
    {
        public const string AppName = "Internet Explorer";
        public static string HomePage { get { return Prefs.Get("IEHome", "https://www.google.com/"); } }
        static readonly string[][] Engines =
        {
            new[] { "Google", "https://www.google.com/search?q=" },
            new[] { "Bing", "https://www.bing.com/search?q=" },
            new[] { "DuckDuckGo", "https://duckduckgo.com/?q=" },
            new[] { "Yahoo!", "https://search.yahoo.com/search?p=" },
        };
        public static string SearchUrl
        {
            get { int i = Prefs.Get("IESearch", 0); return Engines[Math.Max(0, Math.Min(Engines.Length - 1, i))][1]; }
        }
        static int open;
        static string runtime;          // the WebView2 Runtime version, "" when there is none
        readonly List<string> visited = new List<string>();   // this window's pages, for the Go menu

        readonly IWebEngine web;
        readonly MenuStrip menu;
        readonly Panel toolRow, addressRow;
        readonly ToolStrip bar;
        readonly ComboBox address;
        readonly Throbber globe;
        readonly StatusStrip status;
        readonly ToolStripStatusLabel statusText, zone;
        readonly ToolStripProgressBar progress;
        ToolStripButton backB, forwardB, stopB;
        ToolStripMenuItem goMenu, favMenu, viewMenu;
        bool full; Rectangle normalBounds; Padding normalPadding; FormWindowState normalState;
        bool typing;

        /// <summary>"--app iexplore [url]": opens a window and runs until the last browser window closes.</summary>
        public static int Run(string url)
        {
            var first = new Browser(string.IsNullOrEmpty(url) ? HomePage : url, false);
            first.Show();
            Application.Run();
            return 0;
        }

        static IWebEngine MakeEngine(string url, out string why)
        {
            why = null;
            if (runtime == null) runtime = WebRuntime.Installed() ?? "";
            if (runtime.Length == 0)
            {
                why = Native.IsWindows ? "the Microsoft Edge WebView2 Runtime isn't installed" : "it needs Windows";
                return new OfflinePage(url, why);
            }
            try { return WebRuntime.Make(url); }
            catch (Exception ex) { Program.Log(ex); why = ex.Message; return new OfflinePage(url, why); }
        }

        public Browser(string url, bool popup)
        {
            IconName = "globe";
            Text = AppName;
            open++;
            var wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(wa.Width - Look.P(60), Look.P(800)), Math.Min(wa.Height - Look.P(40), Look.P(600)));
            string why;
            web = MakeEngine(popup ? null : url, out why);

            menu = MakeMenu(this);
            BuildMenus();

            // ---- the big toolbar, with the globe on the right ----
            bar = new ToolStrip
            {
                Renderer = Look.Renderer, Font = Look.UI, GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Fill, AutoSize = false,
                ImageScalingSize = new Size(Look.P(16), Look.P(16)), Padding = new Padding(Look.P(2), 0, 0, 0), CanOverflow = false, BackColor = Look.Face,
            };
            backB = Big("back", "Back", delegate { web.Back(); });
            forwardB = Big("forward", "Forward", delegate { web.Forward(); });
            stopB = Big("stop", "Stop", delegate { web.Stop(); });
            bar.Items.AddRange(new ToolStripItem[] {
                backB, forwardB, stopB,
                Big("refresh", "Refresh", delegate { web.Reload(); }),
                Big("home", "Home", delegate { GoHome(); }),
                new ToolStripSeparator(),
                Big("find", "Search", delegate { Search(); }),
                Big("favorites", "Favorites", delegate { ShowFavoritesMenu(); }),
                Big("history", "History", delegate { ShowHistoryMenu(); }),
                new ToolStripSeparator(),
                Big("printer", "Print", delegate { web.Print(); }),
                Big("fonts", "Font", delegate { NextTextSize(); }),
            });
            globe = new Throbber { Dock = DockStyle.Right, Width = Look.P(44) };
            globe.Click += delegate { GoHome(); };
            toolRow = new BandPanel { Dock = DockStyle.Top, Height = Look.P(44) };
            toolRow.Controls.Add(bar);
            toolRow.Controls.Add(globe);

            // ---- the Address bar ----
            addressRow = new BandPanel { Dock = DockStyle.Top, Height = Look.P(26) };
            var label = new Label { Text = "Ad&dress", Font = Look.UI, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Left, Width = Look.P(50), Padding = new Padding(Look.P(4), 0, 0, 0) };
            address = new ComboBox { Font = Look.UI, DropDownStyle = ComboBoxStyle.DropDown, FlatStyle = FlatStyle.Standard };
            foreach (var u in Typed) address.Items.Add(u);
            address.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; Go(address.Text); }
                else if (e.KeyCode == Keys.Escape) { e.Handled = e.SuppressKeyPress = true; typing = false; address.Text = web.Url; web.View.Focus(); }
                else typing = true;
            };
            address.SelectionChangeCommitted += delegate { if (address.SelectedItem != null) Go(address.SelectedItem.ToString()); };
            address.Enter += delegate { BeginInvoke((MethodInvoker)delegate { address.SelectAll(); }); };
            address.Leave += delegate { typing = false; };
            var addressHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, Look.P(2), Look.P(4), 0) };
            address.Dock = DockStyle.Top;
            addressHost.Controls.Add(address);
            addressRow.Controls.Add(addressHost);
            addressRow.Controls.Add(label);

            // ---- the status bar ----
            status = MakeStatus();
            statusText = Pane("", true);
            progress = new ToolStripProgressBar { Style = ProgressBarStyle.Blocks, AutoSize = false, Width = Look.P(110), Height = Look.P(14), Margin = new Padding(0, Look.P(2), Look.P(2), 0) };
            zone = Pane("Internet zone", false);
            zone.Image = Icons.Get("globe", false);
            zone.ImageScaling = ToolStripItemImageScaling.None;
            zone.AutoSize = false; zone.Width = Look.P(120);
            status.Items.AddRange(new ToolStripItem[] { statusText, progress, zone });

            var page = new SunkenPanel { Dock = DockStyle.Fill, BackColor = Color.White };
            page.Controls.Add(web.View);
            Controls.Add(page);
            Controls.Add(addressRow);
            Controls.Add(toolRow);
            Controls.Add(menu);
            Controls.Add(status);
            toolRow.Visible = Prefs.Get("IEToolbar", true);
            addressRow.Visible = Prefs.Get("IEAddress", true);
            status.Visible = Prefs.Get("IEStatus", true);

            web.Changed += delegate { if (!IsDisposed) BeginInvoke((MethodInvoker)UpdateUi); };
            web.FullScreenChanged += delegate { if (!IsDisposed) BeginInvoke((MethodInvoker)delegate { SetFullScreen(web.FullScreen); }); };
            web.OpenWindow = delegate
            {
                var w = new Browser(null, true);
                w.Location = new Point(Left + Look.P(22), Top + Look.P(22));
                w.Show();
                return w.web;
            };
            web.CloseWindow = delegate { if (!IsDisposed) BeginInvoke((MethodInvoker)Close); };
            web.PopupsInNewWindow = Prefs.Get("IEPopups", true);
            if (!popup && url != null) address.Text = url;
            UpdateUi();
            if (why != null) statusText.Text = "Internet Explorer can't show pages here: " + why + ".";
        }

        ToolStripButton Big(string icon, string text, EventHandler click)
        {
            return new ToolStripButton(text, Icons.Get(icon, false), click)
            {
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, TextImageRelation = TextImageRelation.ImageAboveText,
                ImageScaling = ToolStripItemImageScaling.None, AutoSize = false,
                Size = new Size(Math.Max(Look.P(50), TextRenderer.MeasureText(text, Look.UI).Width + Look.P(10)), Look.P(40)),
                ToolTipText = text, Margin = new Padding(0, Look.P(2), 0, 0),
            };
        }

        void BuildMenus()
        {
            AddMenu(menu, "&File",
                Item("&New Window", Keys.Control | Keys.N, delegate { new Browser(web.Url.Length > 0 ? web.Url : HomePage, false).Show(); }),
                Item("&Open...", Keys.Control | Keys.O, delegate { OpenDialog(); }),
                Item("Save &As...", Keys.Control | Keys.S, delegate { web.SaveAs(); }),
                new ToolStripSeparator(),
                Item("&Print...", Keys.Control | Keys.P, delegate { web.Print(); }),
                new ToolStripSeparator(),
                Item("Create Shor&tcut", Keys.None, delegate { CreateShortcut(); }),
                Item("P&roperties", Keys.None, delegate { PageProperties(); }),
                new ToolStripSeparator(),
                Item("&Close", Keys.None, delegate { Close(); }));
            AddMenu(menu, "&Edit",
                Item("Cu&t", Keys.None, delegate { web.Command("^x"); }),
                Item("&Copy", Keys.None, delegate { web.Command("^c"); }),
                Item("&Paste", Keys.None, delegate { web.Command("^v"); }),
                new ToolStripSeparator(),
                Item("Select &All", Keys.None, delegate { web.Command("^a"); }),
                new ToolStripSeparator(),
                Item("&Find (on this page)...\tCtrl+F", Keys.None, delegate { web.Command("^f"); }));
            var bars = new ToolStripMenuItem("&Toolbars");
            bars.DropDown.Renderer = Look.Renderer;
            var tb = Item("&Standard Buttons", Keys.None, delegate { Toggle(toolRow, "IEToolbar"); });
            var ab = Item("&Address Bar", Keys.None, delegate { Toggle(addressRow, "IEAddress"); });
            bars.DropDownItems.AddRange(new ToolStripItem[] { tb, ab });
            var sb = Item("Status &Bar", Keys.None, delegate { Toggle(status, "IEStatus"); });
            var size = new ToolStripMenuItem("Te&xt Size");
            size.DropDown.Renderer = Look.Renderer;
            foreach (var z in new[] { new object[] { "&Largest", 1.5 }, new object[] { "L&arger", 1.25 }, new object[] { "&Medium", 1.0 }, new object[] { "&Smaller", 0.85 }, new object[] { "Smalles&t", 0.7 } })
            {
                double f = (double)z[1];
                var it = Item((string)z[0], Keys.None, delegate { web.Zoom = f; });
                it.Tag = f;
                size.DropDownItems.Add(it);
            }
            size.DropDownOpening += delegate { foreach (ToolStripMenuItem it in size.DropDownItems) it.Checked = Math.Abs((double)it.Tag - web.Zoom) < 0.01; };
            viewMenu = AddMenu(menu, "&View",
                bars, sb,
                new ToolStripSeparator(),
                size,
                new ToolStripSeparator(),
                Item("&Stop", Keys.None, delegate { web.Stop(); }),
                Item("&Refresh", Keys.F5, delegate { web.Reload(); }),
                new ToolStripSeparator(),
                Item("Sour&ce", Keys.None, delegate { ViewSource(); }),
                Item("F&ull Screen", Keys.F11, delegate { SetFullScreen(!full); }),
                Item("&Developer Tools", Keys.F12, delegate { web.DevTools(); }),
                new ToolStripSeparator(),
                Item("Internet &Options...", Keys.None, delegate { Options(); }));
            viewMenu.DropDownOpening += delegate { tb.Checked = toolRow.Visible; ab.Checked = addressRow.Visible; sb.Checked = status.Visible; };
            goMenu = AddMenu(menu, "&Go");
            goMenu.DropDownOpening += delegate { FillGo(goMenu.DropDownItems); };
            FillGo(goMenu.DropDownItems);
            favMenu = AddMenu(menu, "F&avorites");
            favMenu.DropDownOpening += delegate { FillFavorites(favMenu.DropDownItems); };
            FillFavorites(favMenu.DropDownItems);
            AddMenu(menu, "&Help",
                Item("&Help Topics", Keys.None, delegate { Help(); }),
                new ToolStripSeparator(),
                Item("&About Internet Explorer", Keys.None, delegate { About(); }));
            // keys that work from anywhere in the window (menu items can only hold one each)
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Alt && e.KeyCode == Keys.Left) { web.Back(); e.Handled = true; }
                else if (e.Alt && e.KeyCode == Keys.Right) { web.Forward(); e.Handled = true; }
                else if (e.Alt && e.KeyCode == Keys.Home) { GoHome(); e.Handled = true; }
                else if (e.KeyCode == Keys.Escape && full) { SetFullScreen(false); e.Handled = true; }
                else if (e.KeyCode == Keys.Escape && web.Loading) { web.Stop(); e.Handled = true; }
                else if ((e.Control && e.KeyCode == Keys.L) || (e.Alt && e.KeyCode == Keys.D) || e.KeyCode == Keys.F4 && !e.Alt) { FocusAddress(); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.D) { AddFavorite(); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.H) { ShowHistoryMenu(); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.R) { web.Reload(); e.Handled = true; }
            };
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // the page has the keyboard: WebView2 hands Windows' accelerator keys to us through here
            var e = new KeyEventArgs(keyData);
            if ((e.Alt && (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Home || e.KeyCode == Keys.D)) ||
                (e.Control && (e.KeyCode == Keys.L || e.KeyCode == Keys.D || e.KeyCode == Keys.H || e.KeyCode == Keys.R)) ||
                (keyData == Keys.Escape && (full || web.Loading)) || keyData == Keys.F4)
            {
                OnKeyDown(e);
                if (e.Handled) return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---- going places ----
        public static string Fix(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return null;
            if (text.StartsWith("?")) return SearchUrl + Uri.EscapeDataString(text.Substring(1).Trim());
            Uri u;
            if (Path.IsPathRooted(text) && (File.Exists(text) || Directory.Exists(text))) return new Uri(text).AbsoluteUri;
            if (text.Contains("://") || text.StartsWith("about:") || text.StartsWith("edge:") || text.StartsWith("view-source:") || text.StartsWith("file:") || text.StartsWith("data:") || text.StartsWith("mailto:"))
                return text;
            bool looksLikeHost = !text.Contains(" ") && (text.Contains(".") || text.StartsWith("localhost") || text.Contains(":")) && !text.EndsWith(".");
            if (looksLikeHost && Uri.TryCreate("https://" + text, UriKind.Absolute, out u) && u.Host.Length > 0)
                return (text.StartsWith("localhost") || System.Text.RegularExpressions.Regex.IsMatch(u.Host, @"^\d+\.\d+\.\d+\.\d+$") ? "http://" : "https://") + text;
            return SearchUrl + Uri.EscapeDataString(text);
        }

        public void Go(string text)
        {
            string url = Fix(text);
            if (url == null) return;
            typing = false;
            Remember(text.Trim());
            web.Navigate(url);
            address.Text = url;
            web.View.Focus();
        }

        void GoHome() { web.Navigate(HomePage); }
        void Search()
        {
            string q = Dialogs.Input(this, "Search the Web", "Find web pages about:", "");
            if (!string.IsNullOrEmpty(q)) web.Navigate(SearchUrl + Uri.EscapeDataString(q));
        }
        void FocusAddress() { if (!addressRow.Visible) Toggle(addressRow, "IEAddress"); address.Focus(); address.SelectAll(); }

        static List<string> Typed { get { return Prefs.Get("IETyped", "").Split('|').Where(s => s.Length > 0).ToList(); } }
        void Remember(string text)
        {
            var list = new List<string> { text };
            foreach (var s in Typed) if (!s.Equals(text, StringComparison.OrdinalIgnoreCase) && list.Count < 25) list.Add(s);
            Prefs.Set("IETyped", string.Join("|", list.Select(s => s.Replace("|", "%7C"))));
            address.Items.Clear();
            foreach (var s in list) address.Items.Add(s);
        }

        void OpenDialog()
        {
            string t = Dialogs.Input(this, "Open", "Type the Internet address of a page, or a file on your computer:", web.Url);
            if (t != null) Go(t);
        }

        // ---- keeping the window up to date ----
        void UpdateUi()
        {
            if (IsDisposed) return;
            string title = web.Title;
            Text = string.IsNullOrEmpty(title) || title == web.Url ? AppName : title + " - " + AppName;
            if (!typing && !address.Focused) address.Text = web.Url;
            backB.Enabled = web.CanBack;
            forwardB.Enabled = web.CanForward;
            stopB.Enabled = web.Loading;
            globe.Spinning = web.Loading;
            progress.Value = Math.Max(0, Math.Min(100, web.Progress));
            progress.Visible = web.Loading;
            statusText.Text = web.StatusText;
            zone.Text = web.Url.StartsWith("file:") ? "My Computer" : web.Url.StartsWith("https:") ? "Internet (secure)" : "Internet zone";
            string u = web.Url;
            if (!web.Loading && u.Length > 0 && !u.StartsWith("about:") && (visited.Count == 0 || visited[visited.Count - 1] != u))
            {
                visited.Add(u);
                if (visited.Count > 30) visited.RemoveAt(0);
                titles[u] = string.IsNullOrEmpty(title) ? u : title;
            }
        }
        readonly Dictionary<string, string> titles = new Dictionary<string, string>();

        void Toggle(Control c, string pref)
        {
            c.Visible = !c.Visible;
            Prefs.Set(pref, c.Visible);
        }

        void NextTextSize()
        {
            double[] steps = { 0.7, 0.85, 1.0, 1.25, 1.5 };
            int i = 0;
            while (i < steps.Length && steps[i] <= web.Zoom + 0.01) i++;
            web.Zoom = steps[i % steps.Length];
        }

        void SetFullScreen(bool on)
        {
            if (on == full) return;
            full = on;
            SuspendLayout();
            if (on)
            {
                normalState = WindowState; normalBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; normalPadding = Padding;
                WindowState = FormWindowState.Normal;
                menu.Visible = false; toolRow.Visible = false; addressRow.Visible = false; status.Visible = false;
                Padding = new Padding(0);
                Bounds = Screen.FromControl(this).Bounds;
                TopMost = true;
            }
            else
            {
                TopMost = false;
                Padding = normalPadding;
                menu.Visible = true;
                toolRow.Visible = Prefs.Get("IEToolbar", true); addressRow.Visible = Prefs.Get("IEAddress", true); status.Visible = Prefs.Get("IEStatus", true);
                Bounds = normalBounds;
                WindowState = normalState;
            }
            ResumeLayout(true);
            Invalidate();
        }

        // ---- the Go menu and History ----
        void FillGo(ToolStripItemCollection items)
        {
            items.Clear();
            items.Add(Item("&Back\tAlt+Left", Keys.None, delegate { web.Back(); }));
            items[0].Enabled = web.CanBack;
            items.Add(Item("&Forward\tAlt+Right", Keys.None, delegate { web.Forward(); }));
            items[1].Enabled = web.CanForward;
            items.Add(new ToolStripSeparator());
            items.Add(Item("&Home Page\tAlt+Home", Keys.None, delegate { GoHome(); }));
            items.Add(Item("&Search the Web...", Keys.None, delegate { Search(); }));
            items.Add(Item("Open His&tory Folder", Keys.None, delegate { web.Navigate("edge://history/"); }));
            if (visited.Count > 0) items.Add(new ToolStripSeparator());
            int n = 1;
            for (int i = visited.Count - 1; i >= 0 && n <= 9; i--, n++)
            {
                string u = visited[i];
                string t; if (!titles.TryGetValue(u, out t)) t = u;
                if (t.Length > 50) t = t.Substring(0, 47) + "...";
                var it = Item("&" + n + " " + t.Replace("&", "&&"), Keys.None, delegate { web.Navigate(u); });
                it.Checked = u == web.Url;
                items.Add(it);
            }
        }

        void ShowHistoryMenu()
        {
            var m = new ContextMenuStrip { Renderer = Look.Renderer, Font = Look.UI };
            FillGo(m.Items);
            m.Show(bar, new Point(Look.P(2), bar.Height));
        }

        // ---- Favorites: the real Favorites folder, as .url files ----
        public static string FavoritesFolder
        {
            get
            {
                string f = Environment.GetFolderPath(Environment.SpecialFolder.Favorites);
                if (string.IsNullOrEmpty(f)) f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Favorites");
                return f;
            }
        }

        void FillFavorites(ToolStripItemCollection items)
        {
            items.Clear();
            items.Add(Item("&Add to Favorites...\tCtrl+D", Keys.None, delegate { AddFavorite(); }));
            items.Add(Item("&Organize Favorites...", Keys.None, delegate { try { Directory.CreateDirectory(FavoritesFolder); } catch { } Shell.OpenExplorer(FavoritesFolder, false); }));
            var list = new List<ToolStripItem>();
            AddFavoriteItems(list, FavoritesFolder, 0);
            if (list.Count > 0) { items.Add(new ToolStripSeparator()); items.AddRange(list.ToArray()); }
        }

        void AddFavoriteItems(List<ToolStripItem> into, string dir, int depth)
        {
            if (depth > 4) return;
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (var d in Directory.GetDirectories(dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    if ((new DirectoryInfo(d).Attributes & FileAttributes.Hidden) != 0) continue;
                    var sub = new ToolStripMenuItem(Path.GetFileName(d).Replace("&", "&&"), Icons.Get("folder", false));
                    sub.DropDown.Renderer = Look.Renderer;
                    string path = d;
                    sub.DropDownItems.Add(new ToolStripMenuItem("(Empty)") { Enabled = false });
                    sub.DropDownOpening += delegate
                    {
                        var kids = new List<ToolStripItem>();
                        AddFavoriteItems(kids, path, depth + 1);
                        sub.DropDownItems.Clear();
                        if (kids.Count == 0) sub.DropDownItems.Add(new ToolStripMenuItem("(Empty)") { Enabled = false });
                        else sub.DropDownItems.AddRange(kids.ToArray());
                    };
                    into.Add(sub);
                }
                foreach (var f in Directory.GetFiles(dir, "*.url").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    string url = ReadUrl(f);
                    if (url == null) continue;
                    var it = new ToolStripMenuItem(Path.GetFileNameWithoutExtension(f).Replace("&", "&&"), Icons.Get("globe", false), delegate { web.Navigate(url); }) { ToolTipText = url };
                    into.Add(it);
                }
            }
            catch { }
        }

        public static string ReadUrl(string file)
        {
            try
            {
                foreach (var line in File.ReadAllLines(file))
                    if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) return line.Substring(4).Trim();
            }
            catch { }
            return null;
        }

        static string SafeName(string title)
        {
            var sb = new StringBuilder();
            foreach (char c in title ?? "") sb.Append(Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c);
            string s = sb.ToString().Trim();
            if (s.Length > 80) s = s.Substring(0, 80).Trim();
            return s.Length == 0 ? "Page" : s;
        }

        static void WriteUrl(string file, string url)
        {
            File.WriteAllText(file, "[InternetShortcut]\r\nURL=" + url + "\r\n");
        }

        void AddFavorite()
        {
            string url = web.Url;
            if (string.IsNullOrEmpty(url)) return;
            string name = Dialogs.Input(this, "Add to Favorites", "Internet Explorer will add this page to your Favorites list.\nName:", SafeName(web.Title.Length > 0 ? web.Title : url));
            if (string.IsNullOrEmpty(name)) return;
            try
            {
                Directory.CreateDirectory(FavoritesFolder);
                WriteUrl(FileOps.UniqueName(FavoritesFolder, SafeName(name), ".url"), url);
            }
            catch (Exception ex) { Dialogs.Message(this, "The favorite couldn't be saved.\n\n" + ex.Message, AppName, "error"); }
        }

        void ShowFavoritesMenu()
        {
            var m = new ContextMenuStrip { Renderer = Look.Renderer, Font = Look.UI };
            FillFavorites(m.Items);
            m.Show(bar, new Point(Look.P(2) + bar.Items[7].Bounds.X, bar.Height));
        }

        void CreateShortcut()
        {
            if (string.IsNullOrEmpty(web.Url)) return;
            try
            {
                string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                WriteUrl(FileOps.UniqueName(desk, SafeName(web.Title.Length > 0 ? web.Title : web.Url), ".url"), web.Url);
                Dialogs.Message(this, "A shortcut to this page was put on your desktop.", AppName, "info");
            }
            catch (Exception ex) { Dialogs.Message(this, ex.Message, AppName, "error"); }
        }

        void PageProperties()
        {
            string u = web.Url;
            string proto = u.Contains(":") ? u.Substring(0, u.IndexOf(':')).ToUpperInvariant() : "";
            Dialogs.Message(this, (web.Title.Length > 0 ? web.Title : "(no title)") + "\n\nProtocol: " + (proto == "HTTPS" ? "HyperText Transfer Protocol with Privacy" : proto == "HTTP" ? "HyperText Transfer Protocol" : proto)
                + "\nAddress (URL): " + u + "\nZone: " + zone.Text, "Properties", "info");
        }

        void ViewSource()
        {
            web.GetSource(delegate (string html)
            {
                try
                {
                    string dir = Path.Combine(Path.GetTempPath(), "Retro95");
                    Directory.CreateDirectory(dir);
                    string file = Path.Combine(dir, SafeName(web.Title.Length > 0 ? web.Title : "page") + ".htm.txt");
                    File.WriteAllText(file, html.Replace("\n", "\r\n").Replace("\r\r\n", "\r\n"), Encoding.UTF8);
                    Shell.RunApp("notepad", file);
                }
                catch (Exception ex) { Dialogs.Message(this, ex.Message, AppName, "error"); }
            });
        }

        // ---- Internet Options ----
        void Options()
        {
            var sheet = new Sheet("Internet Options", "globe", 420, 400);
            var g = sheet.Tab("General");
            g.Group("Home page");
            g.Note("You can choose which page to use for your home page.");
            var home = new TextBox { Text = HomePage, Font = Look.UI, Width = g.InnerWidth };
            g.Add(home, 24);
            home.Leave += delegate { string u = Fix(home.Text); if (u != null) { Prefs.Set("IEHome", u); home.Text = u; } };
            g.Buttons("Use &Current", (Action)delegate { if (web.Url.Length > 0) { home.Text = web.Url; Prefs.Set("IEHome", web.Url); } },
                      "Use &Default", (Action)delegate { home.Text = "https://www.google.com/"; Prefs.Set("IEHome", home.Text); },
                      "Use &Blank", (Action)delegate { home.Text = "about:blank"; Prefs.Set("IEHome", home.Text); });
            g.EndGroup();
            g.Group("Temporary Internet files");
            g.Note("Pages you view on the Internet are stored on your computer so they open faster later.");
            g.Buttons("Delete &Files", (Action)delegate { web.Clear("cache", delegate { Dialogs.Message(this, "Temporary Internet files were deleted.", "Internet Options", "info"); }); },
                      "Delete Coo&kies", (Action)delegate
                      {
                          if (Dialogs.YesNo(this, "Delete all cookies? Websites will forget that you signed in.", "Internet Options", "question"))
                              web.Clear("cookies", delegate { Dialogs.Message(this, "Cookies were deleted.", "Internet Options", "info"); });
                      });
            g.EndGroup();
            g.Group("History");
            g.Note("The History folder has links to pages you've visited.");
            g.Buttons("Clear &History", (Action)delegate
            {
                visited.Clear();
                Prefs.Set("IETyped", ""); address.Items.Clear();
                web.Clear("history", delegate { Dialogs.Message(this, "History was cleared.", "Internet Options", "info"); });
            });
            g.EndGroup();

            var s = sheet.Tab("Search");
            s.Group("Search");
            s.Choice("Search the Web with:", Engines.Select(e => e[0]).ToArray(), () => Prefs.Get("IESearch", 0), v => Prefs.Set("IESearch", v));
            s.Note("Type words in the Address bar (or start with ?) to search for them.");
            s.EndGroup();

            var a = sheet.Tab("Advanced");
            a.Group("Browsing");
            a.Check("Open pop-up windows in a new window", () => Prefs.Get("IEPopups", true), v => { Prefs.Set("IEPopups", v); web.PopupsInNewWindow = v; });
            a.Check("Open web shortcuts and pages from Retro95 here", () => Prefs.Get("IEOpensLinks", true), v => Prefs.Set("IEOpensLinks", v));
            a.Check("Allow developer tools (F12)", () => Prefs.Get("IEDevTools", true), v => Prefs.Set("IEDevTools", v));
            a.EndGroup();
            a.Group("Engine");
            a.Value("Pages are drawn by:", runtime.Length > 0 ? "Microsoft Edge WebView2 " + runtime : "(not installed)");
            a.Value("Browser data:", WebRuntime.UserData);
            if (runtime.Length == 0) a.Links("Get the WebView2 Runtime|" + WebRuntime.DownloadPage);
            a.EndGroup();
            sheet.Show(this);
        }

        void Help()
        {
            Dialogs.Message(this, "Type an address in the Address bar and press Enter, or type words to search for them.\n\n"
                + "Back, Forward: the pages you've seen. Stop (Esc): stop loading. Refresh (F5): load the page again. Home: your home page.\n"
                + "Favorites (Ctrl+D adds one) are kept in your Favorites folder. Full Screen: F11. Text size: the Font button.\n\n"
                + "Internet Options (View menu) sets the home page, the search engine and clears history and cookies.", AppName + " Help", "info");
        }

        void About()
        {
            Dialogs.Message(this, "Internet Explorer for Retro95\n\nA 1995-style web browser.\nWeb pages are drawn by "
                + (runtime.Length > 0 ? "Microsoft Edge WebView2 " + runtime : "Microsoft Edge WebView2 (not installed)") + ".\n\nRetro95 is not made by or connected with Microsoft.", "About " + AppName, "info");
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            try { web.Dispose(); } catch { }
            if (--open <= 0) Application.ExitThread();
        }
    }

    /// <summary>The raised band behind the toolbar and the Address bar.</summary>
    internal class BandPanel : Panel
    {
        public BandPanel() { DoubleBuffered = true; BackColor = Look.Face; Padding = new Padding(Look.P(2), Look.P(2), Look.P(2), Look.P(2)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Look.EtchH(e.Graphics, 0, Width, 0);
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
    }

    /// <summary>The globe in the corner: it turns while a page is loading.</summary>
    internal class Throbber : Control
    {
        static readonly string[] Land =
        {
            "................................",
            "......GG..............GGG.......",
            "....GGGGG...GG.......GGGGGG.....",
            "...GGGGGGG..GGG....GGGGGGGGGG...",
            "...GGGGGG....G.....GGGGGGGGGGG..",
            "....GGGG..........GGGGGGGGGGG...",
            ".....GGG..........GGGGGGG..GG...",
            "......GG...........GGGGG........",
            ".......GGG..........GGG....GG...",
            ".......GGGG.........GG....GGGG..",
            "........GGG..........G....GGGG..",
            "........GG.....................G",
            "........G.......................",
            "................................",
            "..........GGGGGGGGGGG...........",
            "................................",
        };
        readonly Timer timer = new Timer { Interval = 90 };
        int frame;
        bool spinning;

        public Throbber()
        {
            DoubleBuffered = true;
            BackColor = Color.Black;
            Cursor = Cursors.Hand;
            timer.Tick += delegate { frame = (frame + 1) % 32; Invalidate(); };
        }

        public bool Spinning
        {
            get { return spinning; }
            set { if (spinning == value) return; spinning = value; timer.Enabled = value; if (!value) frame = 0; Invalidate(); }
        }

        public static Bitmap Frame(int frame)
        {
            var bmp = new Bitmap(16, 16, PixelFormat.Format32bppArgb);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    double dx = x - 7.5, dy = y - 7.5, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > 7.6) continue;
                    if (d > 6.6) { bmp.SetPixel(x, y, Color.Black); continue; }
                    // squeeze the map toward the edges so it looks round
                    double sx = dx / Math.Sqrt(Math.Max(0.01, 49 - dy * dy)) * 8;
                    int tx = (int)Math.Floor(sx + 8 + frame) & 31;
                    bool land = Land[y][tx] == 'G';
                    bool lit = dx + dy < -3;
                    Color c = land ? (lit ? Color.Lime : Color.FromArgb(0, 128, 0)) : (lit ? Color.Blue : Color.FromArgb(0, 0, 128));
                    if (x == 5 && y == 4 || x == 4 && y == 5) c = Color.White;
                    bmp.SetPixel(x, y, c);
                }
            return bmp;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
            var box = Rectangle.Inflate(r, -Look.P(2), -Look.P(2));
            Look.Sunken(g, box);
            var inner = Rectangle.Inflate(box, -Look.P(2), -Look.P(2));
            g.FillRectangle(Brushes.Black, inner);
            int size = Math.Min(inner.Width, inner.Height) / 16 * 16;
            if (size < 16) size = 16;
            using (var bmp = Frame(frame))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(bmp, new Rectangle(inner.X + (inner.Width - size) / 2, inner.Y + (inner.Height - size) / 2, size, size));
            }
        }
        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Shown in place of the page when WebView2 can't be used: the 1995 "cannot be displayed" page.</summary>
    internal class OfflinePage : Panel, IWebEngine
    {
        string url;
        readonly string why;
        readonly LinkLabel link;
        public event EventHandler Changed;
        public event EventHandler FullScreenChanged;
        public Func<IWebEngine> OpenWindow { get; set; }
        public Action CloseWindow { get; set; }
        public bool PopupsInNewWindow { get; set; }

        public OfflinePage(string url, string why)
        {
            this.url = url ?? "";
            this.why = why;
            BackColor = Color.White;
            Dock = DockStyle.Fill;
            DoubleBuffered = true;
            link = new LinkLabel { Text = "Get the Microsoft Edge WebView2 Runtime", Font = Look.UI, AutoSize = true, BackColor = Color.White, Visible = Native.IsWindows };
            link.LinkClicked += delegate { try { Process.Start(WebRuntime.DownloadPage); } catch { } };
            Controls.Add(link);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            int x = Look.P(24), y = Look.P(24);
            g.DrawImage(Icons.Get("warning", true), x, y);
            using (var big = new Font(Look.UI.FontFamily, Look.UI.Size * 1.6f, FontStyle.Bold))
                TextRenderer.DrawText(g, "The page cannot be displayed", big, new Point(x + Look.P(44), y + Look.P(4)), Color.Black);
            y += Look.P(52);
            int w = Math.Max(Look.P(200), Width - x * 2);
            string text = "The page you are looking for" + (url.Length > 0 ? " (" + url + ")" : "") + " can't be shown because " + (why ?? "the browser isn't ready") + ".\n\n"
                + (Native.IsWindows ? "Internet Explorer draws pages with the Microsoft Edge WebView2 Runtime, which comes with Windows 11. Install it with the link below, then open Internet Explorer again."
                                    : "Internet Explorer draws pages with the Microsoft Edge WebView2 Runtime, which only exists on Windows.");
            var r = new Rectangle(x, y, w, Look.P(120));
            TextRenderer.DrawText(g, text, Look.UI, r, Color.Black, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            link.Location = new Point(x, y + Look.P(110));
            using (var p = new Pen(Color.FromArgb(128, 128, 128))) g.DrawLine(p, x, y - Look.P(10), x + w, y - Look.P(10));
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }

        public Control View { get { return this; } }
        public string Url { get { return url; } }
        public string Title { get { return url.Length > 0 ? "Cannot find server" : ""; } }
        public bool CanBack { get { return false; } }
        public bool CanForward { get { return false; } }
        public bool Loading { get { return false; } }
        public int Progress { get { return 0; } }
        public string StatusText { get { return "Done"; } }
        public bool FullScreen { get { return false; } }
        public double Zoom { get { return 1; } set { } }
        public string Version { get { return ""; } }
        public void Navigate(string u) { url = u ?? ""; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        public void Back() { }
        public void Forward() { }
        public void Stop() { }
        public void Reload() { Invalidate(); }
        public void Print() { }
        public void SaveAs() { }
        public void DevTools() { }
        public void Command(string keys) { }
        public void GetSource(Action<string> done) { }
        public void Clear(string what, Action done) { if (done != null) done(); }
        void IWebEngine.Dispose() { Dispose(); }
        void Unused() { if (FullScreenChanged != null) FullScreenChanged(this, EventArgs.Empty); }
    }
}
