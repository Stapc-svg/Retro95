// Retro95 - the 1995 "Welcome to Windows" log-on box (the Retro95 lock screen) and the
// "Please wait while your computer shuts down." screen.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Retro95
{
    /// <summary>A full-screen desktop-colored backdrop with the "Welcome to Windows" box. The password is checked by
    /// Windows itself (LogonUser). Cancel, or a password Windows can't check (a PIN-only account), uses Windows' own lock.</summary>
    internal static class LogonScreen
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool LogonUser(string user, string domain, string password, int type, int provider, out IntPtr token);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        static bool showing;

        /// <summary>1 the password is right, 0 it is wrong, -1 Windows can't say (no password, PIN only...).</summary>
        public static int Check(string user, string password)
        {
            if (!Native.IsWindows) return -1;
            IntPtr token;
            string domain = ".";
            if (user.Contains("\\")) { domain = user.Substring(0, user.IndexOf('\\')); user = user.Substring(user.IndexOf('\\') + 1); }
            else if (user.Contains("@")) domain = null;
            // LOGON32_LOGON_INTERACTIVE = 2, LOGON32_PROVIDER_DEFAULT = 0
            if (LogonUser(user, domain, password, 2, 0, out token)) { CloseHandle(token); return 1; }
            int err = Marshal.GetLastWin32Error();
            Program.Log("Log-on check: error " + err);
            if (err == 1326) return 0;                                    // ERROR_LOGON_FAILURE: wrong name or password
            if (err == 1327 && password.Length == 0) return 1;            // ERROR_ACCOUNT_RESTRICTION: an account with no password
            return -1;
        }

        public static string UserName { get { return Environment.UserName; } }

        /// <summary>Shows the log-on box until the right password is typed (or Windows' own lock takes over).</summary>
        public static void Show()
        {
            if (showing) return;
            showing = true;
            Form back = null;
            try
            {
                var vs = SystemInformation.VirtualScreen;
                back = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = vs, ShowInTaskbar = false, TopMost = true, BackColor = Prefs.DesktopColor, Text = "Welcome to Windows" };
                bool done = false;
                back.FormClosing += (s, e) => { if (!done) e.Cancel = true; };
                back.Show();
                while (true)
                {
                    var box = MakeBox();
                    box.TopMost = true;
                    box.CenterOn(null);
                    box.ShowDialog(back);
                    var user = (TextBox)box.Controls["user"];
                    var pass = (TextBox)box.Controls["pass"];
                    if (box.DialogResult != DialogResult.OK) { if (Native.IsWindows) Native.LockWorkStation(); break; }
                    int r = Check(user.Text.Trim(), pass.Text);
                    if (r == 1) break;
                    if (r == 0) { Dialogs.Message(back, "The Windows password you typed is incorrect.", "Windows Networking", "error"); continue; }
                    // Windows can't check it (a PIN or Windows Hello account): let Windows' own lock screen do it
                    if (Native.IsWindows) Native.LockWorkStation();
                    break;
                }
                done = true;
            }
            catch (Exception ex) { Program.Log(ex); }
            finally
            {
                if (back != null) { back.Close(); back.Dispose(); }
                showing = false;
            }
        }

        /// <summary>The "Welcome to Windows" box itself.</summary>
        public static Window95 MakeBox()
        {
            var f = Dialogs.Make("Welcome to Windows", 384, 136);
            f.HasHelp = true;
            var inner = f.Inner;
            int x = inner.X + Look.P(64);
            f.Controls.Add(new PictureBox { Image = Icons.Get("key", true), Location = new Point(inner.X + Look.P(14), inner.Y + Look.P(14)), Size = new Size(Look.P(32), Look.P(32)) });
            f.Controls.Add(new Label { Text = "Type a user name and password to log on to Windows.", Font = Look.UI, Location = new Point(x, inner.Y + Look.P(14)), Size = new Size(Look.P(220), Look.P(30)) });
            f.Controls.Add(new Label { Text = "&User name:", Font = Look.UI, Location = new Point(x, inner.Y + Look.P(56)), Size = new Size(Look.P(70), Look.P(16)) });
            var user = new TextBox { Name = "user", Font = Look.UI, Text = UserName, Location = new Point(x + Look.P(74), inner.Y + Look.P(53)), Width = Look.P(146) };
            f.Controls.Add(new Label { Text = "&Password:", Font = Look.UI, Location = new Point(x, inner.Y + Look.P(84)), Size = new Size(Look.P(70), Look.P(16)) });
            var pass = new TextBox { Name = "pass", Font = Look.UI, PasswordChar = '*', Location = new Point(x + Look.P(74), inner.Y + Look.P(81)), Width = Look.P(146) };
            f.Controls.Add(user); f.Controls.Add(pass);
            var ok = new Button95("OK") { DialogResult = DialogResult.OK, Location = new Point(inner.Right - Look.P(87), inner.Y + Look.P(12)) };
            var cancel = new Button95("Cancel") { DialogResult = DialogResult.Cancel, Location = new Point(inner.Right - Look.P(87), inner.Y + Look.P(40)) };
            new ToolTip().SetToolTip(cancel, "Use the Windows lock screen instead");
            f.Controls.Add(ok); f.Controls.Add(cancel);
            f.AcceptButton = ok; f.CancelButton = cancel;
            f.Shown += delegate { pass.Focus(); };
            return f;
        }
    }

    /// <summary>"Please wait while your computer shuts down." over a sky with clouds.</summary>
    internal class ShutdownScreen : Form
    {
        readonly Bitmap sky;
        public ShutdownScreen()
        {
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen.Bounds; ShowInTaskbar = false; TopMost = true; BackColor = Color.Black;
            DoubleBuffered = true;
            sky = Paint(Width, Height);
            Cursor = Cursors.WaitCursor;
        }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.DrawImageUnscaled(sky, 0, 0); }
        protected override void Dispose(bool disposing) { if (disposing) sky.Dispose(); base.Dispose(disposing); }

        /// <summary>Shows the screen over everything (it stays until Windows turns the computer off).</summary>
        public static ShutdownScreen ShowNow()
        {
            var s = new ShutdownScreen();
            s.Show();
            s.Refresh();
            Application.DoEvents();
            return s;
        }

        /// <summary>The picture: a blue sky with soft clouds (drawn small, then made big and blocky like 320x400), the
        /// Retro95 name in the middle and the orange words at the bottom.</summary>
        public static Bitmap Paint(int w, int h)
        {
            int lw = 320, lh = Math.Max(200, 320 * h / Math.Max(1, w));
            var small = new Bitmap(lw, lh);
            using (var g = Graphics.FromImage(small))
            {
                using (var b = new LinearGradientBrush(new Rectangle(0, 0, lw, lh), Color.FromArgb(24, 72, 176), Color.FromArgb(120, 168, 232), 90f)) g.FillRectangle(b, 0, 0, lw, lh);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rnd = new Random(95);
                for (int c = 0; c < 9; c++)
                {
                    float cx = (float)(rnd.NextDouble() * lw), cy = (float)(rnd.NextDouble() * lh * 0.9), size = 18 + (float)rnd.NextDouble() * 34;
                    for (int p = 0; p < 26; p++)
                    {
                        float px = cx + (float)(rnd.NextDouble() - 0.5) * size * 2.6f, py = cy + (float)(rnd.NextDouble() - 0.5) * size * 0.7f;
                        float r = size * (0.35f + (float)rnd.NextDouble() * 0.45f);
                        using (var br = new SolidBrush(Color.FromArgb(46, 255, 255, 255))) g.FillEllipse(br, px - r, py - r * 0.7f, r * 2, r * 1.4f);
                    }
                }
            }
            var big = new Bitmap(w, h);
            using (var g = Graphics.FromImage(big))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(small, new Rectangle(0, 0, w, h));
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                // the Retro95 name (not Microsoft's logo)
                float k = h / 600f;
                using (var f1 = new Font("Arial", 26 * k, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel))
                using (var f2 = new Font("Arial Black", 64 * k, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    var s1 = g.MeasureString("Retro", f1); var s2 = g.MeasureString("95", f2);
                    float x = (w - s1.Width - s2.Width) / 2, y = h * 0.36f;
                    using (var sh = new SolidBrush(Color.FromArgb(90, 0, 0, 40)))
                    {
                        g.DrawString("Retro", f1, sh, x + 3 * k, y + s2.Height - s1.Height - 6 * k + 3 * k);
                        g.DrawString("95", f2, sh, x + s1.Width + 3 * k, y + 3 * k);
                    }
                    g.DrawString("Retro", f1, Brushes.White, x, y + s2.Height - s1.Height - 6 * k);
                    g.DrawString("95", f2, Brushes.White, x + s1.Width, y);
                }
                using (var f3 = new Font("Arial", 30 * k, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center })
                {
                    var r = new RectangleF(0, h * 0.82f, w, 60 * k);
                    using (var sh = new SolidBrush(Color.FromArgb(120, 60, 20, 0))) g.DrawString("Please wait while your computer shuts down.", f3, sh, new RectangleF(r.X + 2 * k, r.Y + 2 * k, r.Width, r.Height), fmt);
                    using (var o = new SolidBrush(Color.FromArgb(255, 160, 32))) g.DrawString("Please wait while your computer shuts down.", f3, o, r, fmt);
                }
            }
            small.Dispose();
            return big;
        }
    }

    /// <summary>Start > Suspend: puts the computer to sleep.</summary>
    internal static class Power95
    {
        [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernate, bool force, bool wakeupEventsDisabled);
        public static void Suspend()
        {
            if (!Native.IsWindows) return;
            try { if (!SetSuspendState(false, false, false)) Dialogs.Message(null, "Windows did not let the computer suspend.", "Suspend", "warning"); }
            catch (Exception ex) { Program.Log(ex); }
        }
    }
}
