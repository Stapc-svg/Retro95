// Retro95 - every message the tray programs showed, in one list: click the clock to see them all.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Retro95
{
    /// <summary>One message a program showed.</summary>
    internal class Notice
    {
        public DateTime When = DateTime.Now;
        public string App = "", Title = "", Text = "";
        public uint Kind;                 // 1 info, 2 warning, 3 error, 4 the program's own picture
        public Bitmap Picture;            // the program's tray picture (not kept after Retro95 quits)
        public TrayIcon Source;           // still in the tray? Clicking the message tells the program
    }

    /// <summary>The list of messages, newest first. Kept in %APPDATA%\Retro95\notifications.txt so they are
    /// still there after a restart.</summary>
    internal static class Notices
    {
        static List<Notice> all;
        public static event Action Changed;
        const int Most = 100;
        static string FilePath { get { return Path.Combine(Prefs.Folder, "notifications.txt"); } }

        public static List<Notice> All { get { if (all == null) Load(); return all; } }

        /// <summary>How many came since the list was last opened.</summary>
        public static int Unseen { get { return Prefs.Get("NoticesUnseen", 0); } }

        public static void Add(TrayIcon icon, string title, string text, uint kind)
        {
            var n = new Notice { Title = title ?? "", Text = text ?? "", Kind = kind & 0xF, Source = icon };
            if (icon != null)
            {
                n.App = icon.Tip.Length > 0 ? icon.Tip.Split('\n')[0].Trim() : "";
                if (icon.Image != null) try { n.Picture = new Bitmap(icon.Image); } catch { }
            }
            if (n.Title.Length == 0) n.Title = n.App.Length > 0 ? n.App : "Message";
            All.Insert(0, n);
            while (all.Count > Most) all.RemoveAt(all.Count - 1);
            Prefs.Set("NoticesUnseen", Unseen + 1);
            Save();
            if (Changed != null) Changed();
        }

        public static void Seen() { if (Unseen != 0) { Prefs.Set("NoticesUnseen", 0); if (Changed != null) Changed(); } }

        public static void Remove(Notice n) { All.Remove(n); Save(); if (Changed != null) Changed(); }

        public static void Clear()
        {
            All.Clear();
            Prefs.Set("NoticesUnseen", 0);
            Save();
            if (Changed != null) Changed();
        }

        static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n"); }
        static string Unesc(string s)
        {
            var b = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length) { char c = s[++i]; b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c); }
                else b.Append(s[i]);
            }
            return b.ToString();
        }

        static void Load()
        {
            all = new List<Notice>();
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var p = line.Split('\t');
                    if (p.Length < 5) continue;
                    long ticks; uint kind;
                    if (!long.TryParse(p[0], out ticks) || !uint.TryParse(p[1], out kind)) continue;
                    all.Add(new Notice { When = new DateTime(ticks), Kind = kind, App = Unesc(p[2]), Title = Unesc(p[3]), Text = Unesc(p[4]) });
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        static void Save()
        {
            try
            {
                Directory.CreateDirectory(Prefs.Folder);
                var lines = new List<string>();
                foreach (var n in all) lines.Add(n.When.Ticks + "\t" + n.Kind + "\t" + Esc(n.App) + "\t" + Esc(n.Title) + "\t" + Esc(n.Text));
                File.WriteAllLines(FilePath, lines.ToArray());
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>"9:21 PM" today, "Yesterday 9:21 PM", else the date.</summary>
        public static string When(DateTime t)
        {
            var today = DateTime.Today;
            if (t.Date == today) return t.ToString("h:mm tt");
            if (t.Date == today.AddDays(-1)) return "Yesterday " + t.ToString("h:mm tt");
            return t.ToString("MMM d, h:mm tt");
        }
    }

    /// <summary>The list above the clock: a 1995 window with every message, newest at the top.</summary>
    internal class NotificationsPopup : Form
    {
        static NotificationsPopup open;
        readonly Panel list;
        readonly Label empty;

        public static bool IsOpen { get { return open != null && !open.IsDisposed; } }

        public static void Toggle(Taskbar tb, Rectangle clockOnScreen)
        {
            if (IsOpen) { CloseIt(); return; }
            open = new NotificationsPopup();
            var sb = Screen.FromPoint(clockOnScreen.Location).WorkingArea;
            int x = Math.Max(sb.X, Math.Min(sb.Right - open.Width - Look.P(2), clockOnScreen.Right - open.Width));
            int y = (tb != null && tb.Visible ? tb.Top : Screen.PrimaryScreen.WorkingArea.Bottom) - open.Height - Look.P(2);
            open.Location = new Point(x, y);
            open.FormClosed += delegate { open = null; };
            open.Show();
            open.Activate();
            Notices.Seen();
        }
        public static void CloseIt() { if (IsOpen) open.Close(); open = null; }

        NotificationsPopup()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Look.Face;
            Font = Look.UI;
            DoubleBuffered = true;
            Text = "Notifications";
            Size = new Size(Look.P(330), Look.P(380));
            int f = Look.P(3), top = f + Look.P(18) + Look.P(6);
            list = new Panel
            {
                Location = new Point(Look.P(8), top), Size = new Size(Width - Look.P(16), Height - top - Look.P(40)),
                AutoScroll = true, BackColor = Color.White, BorderStyle = BorderStyle.Fixed3D
            };
            empty = new Label { Text = "No notifications.", Font = Look.UI, BackColor = Color.White, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill };
            Controls.Add(list);
            var clear = new Button95("&Clear All", delegate { Notices.Clear(); }) { Location = new Point(Look.P(8), Height - Look.P(32)) };
            var windows = new Button95("&Windows Notifications...", delegate
            {
                Close();
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-actioncenter:") { UseShellExecute = true }); }
                catch (Exception ex) { Program.Log(ex); }
            }) { Location = new Point(Width - Look.P(8) - Look.P(150), Height - Look.P(32)), Width = Look.P(150), Enabled = Native.IsWindows };
            Controls.Add(clear); Controls.Add(windows);
            Fill();
            Notices.Changed += Fill;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            Deactivate += delegate { BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) Close(); }); };
        }

        protected override void OnFormClosed(FormClosedEventArgs e) { Notices.Changed -= Fill; base.OnFormClosed(e); }

        void Fill()
        {
            if (IsDisposed) return;
            list.SuspendLayout();
            foreach (Control c in new List<Control>(OfType(list))) { list.Controls.Remove(c); if (c != empty) c.Dispose(); }
            if (Notices.All.Count == 0) list.Controls.Add(empty);
            int y = 0, w = list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth;
            foreach (var n in Notices.All)
            {
                var item = new NoticeItem(n, w) { Location = new Point(0, y) };
                item.Clicked += delegate { Close(); };
                list.Controls.Add(item);
                y += item.Height;
            }
            list.ResumeLayout();
        }
        static IEnumerable<Control> OfType(Control c) { foreach (Control k in c.Controls) yield return k; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            Look.Raised(g, ClientRectangle);
            int f = Look.P(3);
            var t = new Rectangle(f, f, Width - 2 * f, Look.P(18));
            Look.FillTitle(g, t, true);
            Look.Text(g, "Notifications", Look.Bold, Look.TitleText(true), new Rectangle(t.X + Look.P(4), t.Y, t.Width - Look.P(8), t.Height),
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            int n = Notices.All.Count;
            Look.Text(g, n == 1 ? "1 message" : n + " messages", Look.UI, Look.TitleText(true), new Rectangle(t.X + Look.P(4), t.Y, t.Width - Look.P(8), t.Height),
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.Right);
        }
    }

    /// <summary>One message in the list: the picture, the program and time, the title in bold, the text.</summary>
    internal class NoticeItem : Control
    {
        readonly Notice n;
        bool hot;
        public event Action Clicked;

        public NoticeItem(Notice n, int width)
        {
            this.n = n;
            DoubleBuffered = true;
            BackColor = Color.White;
            Font = Look.UI;
            int textW = width - Look.P(52);
            int h = Look.P(6) + Text95.Measure("Ag", Look.UI).Height + Text95.Measure(n.Title, Look.Bold, new Size(textW, 0), TextFormatFlags.WordBreak).Height
                + (n.Text.Length > 0 ? Text95.Measure(n.Text, Look.UI, new Size(textW, 0), TextFormatFlags.WordBreak).Height : 0) + Look.P(8);
            Size = new Size(width, Math.Max(Look.P(48), h));
            var menu = new ContextMenuStrip { Renderer = Look.Renderer, Font = Look.UI };
            menu.Items.Add("&Remove", null, delegate { Notices.Remove(n); });
            ContextMenuStrip = menu;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            // tell the program its message was clicked, if it is still running (it usually opens itself)
            if (n.Source != null && Native.IsWindows && Native.IsWindow(n.Source.Owner))
                TrayHost.Send(n.Source, TrayHost.NIN_BALLOONUSERCLICK, Cursor.Position);
            if (Clicked != null) Clicked();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var back = hot ? Color.FromArgb(232, 232, 240) : Color.White;
            using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
            using (var p = new SolidBrush(Look.Light)) g.FillRectangle(p, 0, Height - Look.S, Width, Look.S);
            var ir = new Rectangle(Look.P(8), Look.P(8), Look.P(32), Look.P(32));
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            if (n.Kind == 4 && n.Picture != null) g.DrawImage(n.Picture, ir);
            else
            {
                g.DrawImage(Icons.Get(n.Kind == 2 ? "warning" : n.Kind == 3 ? "error" : "info", true), ir);
                if (n.Picture != null) g.DrawImage(n.Picture, new Rectangle(ir.Right - Look.P(12), ir.Bottom - Look.P(12), Look.P(16), Look.P(16)));
            }
            int x = ir.Right + Look.P(10), w = Width - x - Look.P(6), y = Look.P(4);
            var grey = Look.Shadow;
            int lh = Text95.Measure("Ag", Look.UI).Height;
            Look.Text(g, n.App, Look.UI, grey, new Rectangle(x, y, w - Look.P(90), lh), TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            Look.Text(g, Notices.When(n.When), Look.UI, grey, new Rectangle(x, y, w, lh), TextFormatFlags.SingleLine | TextFormatFlags.Right);
            y += lh + Look.P(2);
            var th = Text95.Measure(n.Title, Look.Bold, new Size(w, 0), TextFormatFlags.WordBreak).Height;
            Look.Text(g, n.Title, Look.Bold, Color.Black, new Rectangle(x, y, w, th), TextFormatFlags.WordBreak);
            y += th;
            if (n.Text.Length > 0) Look.Text(g, n.Text, Look.UI, Color.Black, new Rectangle(x, y, w, Height - y), TextFormatFlags.WordBreak);
        }
    }
}
