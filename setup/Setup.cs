// Retro95 Setup - installs Retro95 for the current user, with a normal Windows wizard and progress bar.
// Retro95.exe and README.md are packed inside this program. Run with /uninstall (Settings > Apps does) to remove it.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Retro95 Setup")]
[assembly: AssemblyProduct("Retro95")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace Retro95Setup
{
    internal static class Program
    {
        public const string Version = "1.0.0";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Retro95";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        /// <summary>The screen's scale (1 at 100%, 2 at 200%). Every size in Setup is multiplied by it.</summary>
        public static float K = 1f;
        public static int P(int v) { return (int)Math.Round(v * K); }

        [STAThread]
        static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) K = Math.Max(1f, g.DpiX / 96f); } catch { }
            float forced;
            if (float.TryParse(Environment.GetEnvironmentVariable("RETRO95_SCALE") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out forced) && forced >= 1) K = forced;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool uninstall = false, quiet = false;
            foreach (var a in args)
            {
                string x = a.ToLowerInvariant().TrimStart('/', '-');
                if (x == "uninstall") uninstall = true;
                if (x == "quiet" || x == "s" || x == "silent") quiet = true;
            }
            if (uninstall) return Uninstaller.Run(quiet);
            var wizard = new Wizard();
            var back = new Backdrop();
            back.Show();
            wizard.Owner = back;
            // minimizing Setup takes the backdrop with it
            wizard.Resize += delegate { back.WindowState = wizard.WindowState == FormWindowState.Minimized ? FormWindowState.Minimized : FormWindowState.Normal; if (back.WindowState == FormWindowState.Normal) back.Bounds = Screen.FromControl(wizard).Bounds; };
            wizard.FormClosed += delegate { back.Close(); };
            Application.Run(wizard);
            return 0;
        }

        public static string DefaultFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Retro95"); }
        }
        public static string InstalledFolder
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(UninstallKey)) if (k != null) return k.GetValue("InstallLocation") as string; }
                catch { }
                return null;
            }
        }
        public static string StartMenuFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Retro95"); }
        }
        public static string DesktopLink
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Retro95.lnk"); }
        }

        /// <summary>Closes a running Retro95 and gives Windows its taskbar back, so its files can be replaced.</summary>
        public static void StopRetro95(string folder)
        {
            bool any = false;
            foreach (var p in Process.GetProcessesByName("Retro95"))
            {
                try { any = true; p.Kill(); p.WaitForExit(5000); } catch { }
                p.Dispose();
            }
            if (!any || folder == null) return;
            string exe = Path.Combine(folder, "Retro95.exe");
            if (!File.Exists(exe)) return;
            try { using (var r = Process.Start(new ProcessStartInfo(exe, "--restore") { UseShellExecute = false })) r.WaitForExit(10000); }
            catch { }
        }

        // ---- shortcuts ----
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

        public static void Shortcut(string target, string args, string description, string linkPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(linkPath));
            var link = (IShellLinkW)new ShellLink();
            try
            {
                link.SetPath(target);
                if (!string.IsNullOrEmpty(args)) link.SetArguments(args);
                link.SetWorkingDirectory(Path.GetDirectoryName(target));
                link.SetDescription(description);
                link.SetIconLocation(target, 0);
                ((IPersistFile)link).Save(linkPath, true);
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        public static Stream Packed(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        public static Icon AppIcon
        {
            get { try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { return null; } }
        }
    }

    /// <summary>The 1995 setup backdrop: the whole screen fading from blue to black in bands, with the
    /// program's name in big white letters at the top left.</summary>
    internal class Backdrop : Form
    {
        public Backdrop()
        {
            Text = "Retro95 Setup";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen.Bounds;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            // 64 bands from bright blue to black, like 256-color setup screens
            const int bands = 64;
            for (int i = 0; i < bands; i++)
            {
                int y0 = r.Height * i / bands, y1 = r.Height * (i + 1) / bands;
                int blue = 255 - 255 * i / bands;
                using (var b = new SolidBrush(Color.FromArgb(0, 0, blue))) g.FillRectangle(b, 0, y0, r.Width, y1 - y0);
            }
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            float k = Program.K;
            using (var big = new Font("Times New Roman", 40f, FontStyle.Bold | FontStyle.Italic))
            using (var small = new Font("Times New Roman", 14f, FontStyle.Italic))
            {
                float x = 24 * k, y = 16 * k;
                g.DrawString("Retro95 Setup", big, Brushes.Black, x + 4 * k, y + 4 * k);
                g.DrawString("Retro95 Setup", big, Brushes.White, x, y);
                float y2 = y + big.GetHeight(g) + 2 * k;
                g.DrawString("The 1995 desktop for Windows 11", small, Brushes.Black, x + 2 * k, y2 + 2 * k);
                g.DrawString("The 1995 desktop for Windows 11", small, Brushes.White, x, y2);
            }
        }
    }

    /// <summary>The install wizard: Welcome, Options, Installing (progress bar), Finished.</summary>
    internal class Wizard : Form
    {
        static int P(int v) { return Program.P(v); }
        readonly Panel banner, body;
        readonly Button back, next, cancel;
        int page;
        bool installing, done;

        // options page
        TextBox folderBox;
        CheckBox desktopBox, startMenuBox, autoStartBox;
        // progress page
        ProgressBar bar;
        Label status;
        ListBox log;
        // finish page
        CheckBox launchBox;
        string installedExe;
        string error;

        public Wizard()
        {
            Text = "Retro95 Setup";
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;     // sizes are scaled by hand (P), so pages added later fit too
            ClientSize = new Size(P(560), P(380));
            var ic = Program.AppIcon;
            if (ic != null) Icon = ic;

            banner = new Panel { Dock = DockStyle.Left, Width = P(170) };
            banner.Paint += PaintBanner;

            var bottom = new Panel { Dock = DockStyle.Bottom, Size = new Size(P(560), P(52)) };
            bottom.Paint += (s, e) => e.Graphics.DrawLine(SystemPens.ControlDark, 0, 0, bottom.Width, 0);
            back = new Button { Text = "< &Back", Size = new Size(P(88), P(28)), Location = new Point(P(560 - 3 * 96 - 8), P(12)), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            next = new Button { Text = "&Next >", Size = new Size(P(88), P(28)), Location = new Point(P(560 - 2 * 96 - 8), P(12)), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            cancel = new Button { Text = "Cancel", Size = new Size(P(88), P(28)), Location = new Point(P(560 - 96 - 4), P(12)), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            back.Click += delegate { GoTo(page - 1); };
            next.Click += delegate { Next(); };
            cancel.Click += delegate { Close(); };
            bottom.Controls.AddRange(new Control[] { back, next, cancel });

            body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(P(24), P(20), P(24), P(8)), BackColor = SystemColors.Window };
            Controls.Add(body);
            Controls.Add(banner);
            Controls.Add(bottom);
            AcceptButton = next;
            GoTo(0);
        }

        static Bitmap logo;

        void PaintBanner(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = banner.ClientRectangle;
            using (var b = new LinearGradientBrush(r, Color.FromArgb(0, 128, 128), Color.FromArgb(0, 0, 128), 90f)) g.FillRectangle(b, r);
            // the Retro95 logo, big and sharp
            int sz = r.Width / 2;
            if (logo == null)
                try { using (var st = Program.Packed("logo.png")) if (st != null) logo = new Bitmap(st); } catch { }
            if (logo != null)
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(logo, new Rectangle((r.Width - sz) / 2, P(40), sz, sz));
            }
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var f = new Font("Arial", 20f, FontStyle.Bold))
            using (var thin = new Font("Arial", 20f))
            {
                var fmt = StringFormat.GenericTypographic;
                var w1 = g.MeasureString("Retro", f, 1000, fmt);
                var w2 = g.MeasureString("95", thin, 1000, fmt);
                float x = (r.Width - w1.Width - w2.Width - 2) / 2f, y = P(40) + sz + P(16);
                g.DrawString("Retro", f, Brushes.White, x, y, fmt);
                using (var b = new SolidBrush(Color.FromArgb(192, 192, 192))) g.DrawString("95", thin, b, x + w1.Width + 2, y, fmt);
            }
            using (var f = new Font("Segoe UI", 8.5f))
            using (var b = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
                g.DrawString("Version " + Program.Version, f, b, new RectangleF(0, r.Height - P(30), r.Width, P(20)), new StringFormat { Alignment = StringAlignment.Center });
        }

        Label Heading(string text)
        {
            return new Label { Text = text, Font = new Font("Segoe UI", 13f, FontStyle.Bold), AutoSize = true, Location = new Point(P(24), P(20)) };
        }
        Label Para(string text, int y, int h)
        {
            return new Label { Text = text, Location = new Point(P(24), P(y)), Size = new Size(body.ClientSize.Width - P(48), P(h)) };
        }

        void GoTo(int p)
        {
            page = p;
            body.Controls.Clear();
            back.Enabled = p == 1;
            next.Enabled = true;
            cancel.Enabled = true;
            switch (p)
            {
                case 0:
                    next.Text = "&Next >";
                    body.Controls.Add(Heading("Welcome to Retro95 Setup"));
                    body.Controls.Add(Para("This will install Retro95 on your computer.\n\n" +
                        "Retro95 gives Windows 11 the look of 1995: a grey taskbar with a Start button, a classic desktop, " +
                        "Windows Explorer, Notepad, WordPad, Paint, Calculator, Media Player and more, with 1995 title bars on your other apps.\n\n" +
                        "Retro95 doesn't change any Windows files. To get the Windows 11 taskbar back at any time, choose " +
                        "Start > Shut Down > Return to Windows 11.\n\n" +
                        "Click Next to continue.", 64, 220));
                    break;
                case 1:
                    next.Text = "&Install";
                    body.Controls.Add(Heading("Choose where to install"));
                    body.Controls.Add(Para("Setup will put Retro95 in this folder. To use a different one, click Browse.", 60, 36));
                    folderBox = new TextBox { Text = folderBox != null ? folderBox.Text : (Program.InstalledFolder ?? Program.DefaultFolder), Location = new Point(P(24), P(100)), Width = body.ClientSize.Width - P(48 + 96) };
                    var browse = new Button { Text = "B&rowse...", Location = new Point(folderBox.Right + P(8), P(98)), Size = new Size(P(88), P(26)) };
                    browse.Click += delegate
                    {
                        using (var d = new FolderBrowserDialog { Description = "Choose a folder for Retro95.", SelectedPath = folderBox.Text })
                            if (d.ShowDialog(this) == DialogResult.OK) folderBox.Text = Path.Combine(d.SelectedPath, d.SelectedPath.EndsWith("Retro95", StringComparison.OrdinalIgnoreCase) ? "" : "Retro95");
                    };
                    desktopBox = new CheckBox { Text = "Put a Retro95 shortcut on the &desktop", Checked = desktopBox == null || desktopBox.Checked, Location = new Point(P(24), P(148)), AutoSize = true };
                    startMenuBox = new CheckBox { Text = "Add Retro95 to the &Start menu", Checked = startMenuBox == null || startMenuBox.Checked, Location = new Point(P(24), P(174)), AutoSize = true };
                    autoStartBox = new CheckBox { Text = "Start Retro95 &automatically when I sign in to Windows", Checked = autoStartBox != null && autoStartBox.Checked, Location = new Point(P(24), P(200)), AutoSize = true };
                    body.Controls.AddRange(new Control[] { folderBox, browse, desktopBox, startMenuBox, autoStartBox });
                    body.Controls.Add(Para("Space needed: about 1 MB. No administrator rights are needed.", 240, 40));
                    break;
                case 2:
                    back.Enabled = false; next.Enabled = false; cancel.Enabled = false;
                    body.Controls.Add(Heading("Installing Retro95"));
                    status = Para("Getting ready...", 64, 20);
                    bar = new ProgressBar { Location = new Point(P(24), P(92)), Size = new Size(body.ClientSize.Width - P(48), P(22)), Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Continuous };
                    log = new ListBox { Location = new Point(P(24), P(128)), Size = new Size(body.ClientSize.Width - P(48), P(140)), IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle };
                    body.Controls.AddRange(new Control[] { status, bar, log });
                    StartInstall();
                    break;
                case 3:
                    back.Enabled = false; cancel.Enabled = false;
                    next.Text = "&Finish";
                    if (error == null)
                    {
                        body.Controls.Add(Heading("Retro95 is installed"));
                        body.Controls.Add(Para("Setup has finished installing Retro95.\n\n" +
                            "Retro95 hides the Windows 11 taskbar while it runs. To get it back, choose Start > Shut Down > " +
                            "Return to Windows 11, or use \"Restore Windows Taskbar\" in the Start menu's Retro95 folder.\n\n" +
                            "To remove Retro95, go to Settings > Apps > Installed apps.", 64, 150));
                        launchBox = new CheckBox { Text = "&Start Retro95 now", Checked = true, Location = new Point(P(24), P(230)), AutoSize = true };
                        body.Controls.Add(launchBox);
                    }
                    else
                    {
                        body.Controls.Add(Heading("Setup couldn't finish"));
                        body.Controls.Add(Para("Retro95 wasn't installed:\n\n" + error + "\n\nTry another folder, or close any program using it, and run Setup again.", 64, 200));
                    }
                    done = true;
                    break;
            }
            next.Focus();
        }

        void Next()
        {
            if (page == 1)
            {
                string dir = folderBox.Text.Trim();
                if (dir.Length == 0 || !Path.IsPathRooted(dir))
                {
                    MessageBox.Show(this, "Please type the full path of a folder, like C:\\Retro95.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            if (page == 3)
            {
                if (error == null && launchBox != null && launchBox.Checked && installedExe != null)
                    try { Process.Start(new ProcessStartInfo(installedExe) { WorkingDirectory = Path.GetDirectoryName(installedExe) }); } catch { }
                Close();
                return;
            }
            GoTo(page + 1);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (installing) { e.Cancel = true; return; }
            if (!done && e.CloseReason == CloseReason.UserClosing &&
                MessageBox.Show(this, "Retro95 isn't installed yet. Do you want to quit Setup?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                e.Cancel = true;
            base.OnFormClosing(e);
        }

        // ---- installing ----
        void StartInstall()
        {
            installing = true;
            string dir = folderBox.Text.Trim();
            bool desktop = desktopBox.Checked, startMenu = startMenuBox.Checked, autoStart = autoStartBox.Checked;
            var worker = new BackgroundWorker { WorkerReportsProgress = true };
            worker.ProgressChanged += (s, e) =>
            {
                bar.Value = Math.Min(100, Math.Max(0, e.ProgressPercentage));
                var msg = e.UserState as string;
                if (msg != null) { status.Text = msg; log.Items.Add(msg); log.TopIndex = log.Items.Count - 1; }
            };
            worker.RunWorkerCompleted += (s, e) =>
            {
                installing = false;
                if (e.Error != null) error = e.Error.Message;
                GoTo(3);
            };
            worker.DoWork += delegate { Install(worker, dir, desktop, startMenu, autoStart); };
            worker.RunWorkerAsync();
        }

        void Step(BackgroundWorker w, int percent, string msg)
        {
            w.ReportProgress(percent, msg);
            Thread.Sleep(220); // long enough to read each step
        }

        void Install(BackgroundWorker w, string dir, bool desktop, bool startMenu, bool autoStart)
        {
            Step(w, 2, "Closing Retro95 if it's running...");
            Program.StopRetro95(Program.InstalledFolder ?? dir);

            Step(w, 8, "Creating " + dir);
            Directory.CreateDirectory(dir);

            // Retro95.exe, copied in small pieces so the bar moves with it
            string exe = Path.Combine(dir, "Retro95.exe");
            w.ReportProgress(10, "Copying Retro95.exe");
            using (var src = Program.Packed("Retro95.exe"))
            {
                if (src == null) throw new InvalidOperationException("This Setup program is damaged (Retro95.exe is missing from it). Download it again.");
                string tmp = exe + ".new";
                using (var dst = File.Create(tmp))
                {
                    var buf = new byte[16384];
                    long total = src.Length, copied = 0;
                    int n;
                    while ((n = src.Read(buf, 0, buf.Length)) > 0)
                    {
                        dst.Write(buf, 0, n);
                        copied += n;
                        w.ReportProgress(10 + (int)(45 * copied / Math.Max(1, total)), null);
                        Thread.Sleep(25);
                    }
                }
                if (File.Exists(exe)) File.Delete(exe);
                File.Move(tmp, exe);
            }
            installedExe = exe;

            Step(w, 58, "Copying README.txt");
            using (var src = Program.Packed("README.md"))
                if (src != null) using (var dst = File.Create(Path.Combine(dir, "README.txt"))) src.CopyTo(dst);

            Step(w, 64, "Copying the uninstaller");
            string uninstaller = Path.Combine(dir, "Uninstall.exe");
            if (!string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(uninstaller), StringComparison.OrdinalIgnoreCase))
                File.Copy(Application.ExecutablePath, uninstaller, true);

            Step(w, 70, "Making the folder for your own Windows 95 icons");
            Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Retro95", "Icons"));

            if (startMenu)
            {
                Step(w, 76, "Adding Retro95 to the Start menu");
                Program.Shortcut(exe, null, "The 1995 desktop for Windows 11", Path.Combine(Program.StartMenuFolder, "Retro95.lnk"));
                Program.Shortcut(exe, "--restore", "Brings the Windows 11 taskbar back", Path.Combine(Program.StartMenuFolder, "Restore Windows Taskbar.lnk"));
                Program.Shortcut(uninstaller, "/uninstall", "Removes Retro95", Path.Combine(Program.StartMenuFolder, "Uninstall Retro95.lnk"));
            }
            if (desktop)
            {
                Step(w, 82, "Putting a shortcut on the desktop");
                Program.Shortcut(exe, null, "The 1995 desktop for Windows 11", Program.DesktopLink);
            }

            Step(w, 88, "Registering Retro95 in Settings > Apps");
            using (var k = Registry.CurrentUser.CreateSubKey(Program.UninstallKey))
            {
                k.SetValue("DisplayName", "Retro95");
                k.SetValue("DisplayVersion", Program.Version);
                k.SetValue("Publisher", "Retro95");
                k.SetValue("DisplayIcon", exe + ",0");
                k.SetValue("InstallLocation", dir);
                k.SetValue("UninstallString", "\"" + uninstaller + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + uninstaller + "\" /uninstall /quiet");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)Math.Max(1, (new FileInfo(exe).Length + new FileInfo(uninstaller).Length) / 1024), RegistryValueKind.DWord);
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            }

            Step(w, 94, autoStart ? "Starting Retro95 when you sign in" : "Checking sign-in settings");
            using (var k = Registry.CurrentUser.CreateSubKey(Program.RunKey))
            {
                if (autoStart) k.SetValue("Retro95", "\"" + exe + "\"");
            }

            Step(w, 100, "Done.");
        }
    }

    /// <summary>Removes Retro95: closes it, gives back the Windows taskbar, deletes its files, shortcuts and registry entries.</summary>
    internal static class Uninstaller
    {
        public static int Run(bool quiet)
        {
            string dir = Program.InstalledFolder ?? Path.GetDirectoryName(Application.ExecutablePath);
            if (!quiet && MessageBox.Show("Do you want to remove Retro95 from your computer?\n\nYour Retro95 settings are kept, in case you install it again.",
                    "Uninstall Retro95", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return 1;

            Form f = null; ProgressBar bar = null; Label label = null;
            if (!quiet)
            {
                f = new Form
                {
                    Text = "Uninstall Retro95", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                    StartPosition = FormStartPosition.CenterScreen, ClientSize = new Size(Program.P(420), Program.P(110)), Font = new Font("Segoe UI", 9f),
                    AutoScaleMode = AutoScaleMode.None, ControlBox = false
                };
                var ic = Program.AppIcon; if (ic != null) f.Icon = ic;
                label = new Label { Text = "Removing Retro95...", Location = new Point(Program.P(20), Program.P(20)), AutoSize = true };
                bar = new ProgressBar { Location = new Point(Program.P(20), Program.P(50)), Size = new Size(Program.P(380), Program.P(22)), Style = ProgressBarStyle.Continuous };
                f.Controls.Add(label); f.Controls.Add(bar);
                f.Show();
            }
            Action<int, string> step = (p, msg) =>
            {
                if (f == null) return;
                bar.Value = p; label.Text = msg;
                Application.DoEvents();
                Thread.Sleep(200);
                Application.DoEvents();
            };

            try
            {
                step(10, "Closing Retro95 and bringing back the Windows taskbar...");
                Program.StopRetro95(dir);
                step(30, "Removing shortcuts...");
                TryDelete(Program.DesktopLink);
                try { if (Directory.Exists(Program.StartMenuFolder)) Directory.Delete(Program.StartMenuFolder, true); } catch { }
                step(50, "Removing registry entries...");
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(Program.RunKey, true))
                        if (k != null && k.GetValue("Retro95") != null) k.DeleteValue("Retro95", false);
                }
                catch { }
                try { Registry.CurrentUser.DeleteSubKeyTree(Program.UninstallKey, false); } catch { }
                step(75, "Removing files...");
                TryDelete(Path.Combine(dir, "Retro95.exe"));
                TryDelete(Path.Combine(dir, "README.txt"));
                step(100, "Retro95 has been removed.");
                // this program is still running from that folder: a hidden command deletes it a moment after we exit
                string me = Application.ExecutablePath;
                string cmd = "/c ping 127.0.0.1 -n 3 > nul & del /f /q \"" + me + "\" & rd /q \"" + dir + "\"";
                try { Process.Start(new ProcessStartInfo("cmd.exe", cmd) { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden }); } catch { }
            }
            catch (Exception ex)
            {
                if (f != null) f.Close();
                if (!quiet) MessageBox.Show("Retro95 couldn't be removed completely:\n\n" + ex.Message, "Uninstall Retro95", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 2;
            }
            if (f != null)
            {
                f.Close();
                MessageBox.Show("Retro95 has been removed from your computer.", "Uninstall Retro95", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            return 0;
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }
}
