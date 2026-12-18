// Retro95 - a 1995-style shell for Windows 11: entry point and the shell itself (taskbar, Start menu, desktop).
// Every app (Explorer, Notepad, Paint...) runs as its own copy of Retro95.exe with --app, so one can't take the shell down.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Retro95")]
[assembly: System.Reflection.AssemblyCompany("Stapc-svg")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Stapc-svg")]
[assembly: System.Reflection.AssemblyProduct("Retro95")]
[assembly: System.Reflection.AssemblyDescription("A 1995-style shell for Windows 11")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace Retro95
{
    internal static class Program
    {
        public static string User { get { return Environment.UserName.Replace("\\", "_"); } }

        [STAThread]
        static int Main(string[] args)
        {
            WebRuntime.Register();
            if (Native.IsWindows) { try { Native.SetProcessDPIAware(); } catch { } }
            // no Application.EnableVisualStyles(): without it, Windows draws buttons, lists and scroll bars the classic way
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => { Log(e.Exception); Dialogs.Message(null, "This program has performed an illegal operation... just kidding. Something went wrong:\n\n" + e.Exception.Message, "Retro95", "error"); };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log(e.ExceptionObject as Exception); Shell.RestoreWindowsTaskbar(); };
            Look.Init();
            Prefs.Load();
            Look.LoadScheme();

            if (args.Length >= 1 && args[0] == "--restore") { Shell.RestoreWindowsTaskbar(); return 0; }
            if (args.Length >= 2 && args[0] == "--app") return RunApp(args[1], args.Length > 2 ? string.Join(" ", args, 2, args.Length - 2) : "");
            if (args.Length >= 2 && args[0] == "--preview") return Preview.Run(args[1]);
            if (args.Length == 1 && !args[0].StartsWith("--"))
            {
                // a file or folder given on the command line (e.g. "Open with Retro95")
                string a = args[0].Trim('"');
                if (Directory.Exists(a)) return RunApp("explorer", a);
                string ext = Path.GetExtension(a).ToLowerInvariant();
                if (a.StartsWith("http://") || a.StartsWith("https://")) return RunApp("iexplore", a);
                if (ext == ".url") return RunApp("iexplore", Browser.ReadUrl(a) ?? "");
                if (ext == ".htm" || ext == ".html" || ext == ".mht" || ext == ".mhtml") return RunApp("iexplore", a);
                if (ext == ".bmp" || ext == ".png" || ext == ".gif" || ext == ".jpg") return RunApp("paint", a);
                if (ext == ".rtf") return RunApp("write", a);
                return RunApp("notepad", a);
            }

            bool first;
            using (var mutex = new Mutex(true, "Retro95_Shell_" + User, out first))
            {
                if (!first) return RunApp("explorer", Shell.MyComputer);   // already running: open My Computer
                var shell = new Shell();
                try { Application.Run(shell); }
                finally { shell.Cleanup(); }
            }
            return 0;
        }

        /// <summary>The Retro95 program this process runs ("notepad", "paint"...), or null in the shell itself.</summary>
        public static string AppName;

        static int RunApp(string name, string arg)
        {
            AppName = name;
            Form f = null;
            arg = (arg ?? "").Trim().Trim('"');
            string n = name.ToLowerInvariant();
            if ((n == "explorer" || n == "explore") && Shell.DeveloperMode) { Shell.WindowsExplorer(arg, n == "explore"); return 0; }
            switch (name.ToLowerInvariant())
            {
                case "explorer": f = new Explorer(string.IsNullOrEmpty(arg) ? Shell.MyComputer : arg, false); break;
                case "explore": f = new Explorer(string.IsNullOrEmpty(arg) ? Shell.MyComputer : arg, true); break;
                case "notepad": f = new Notepad(arg); break;
                case "write": case "wordpad": f = new Write(arg); break;
                case "mplayer": f = new MediaPlayer(arg); break;
                case "sndrec": f = new SoundRecorder(arg); break;
                case "paint": f = new Paint(arg); break;
                case "calc": f = new Calculator(); break;
                case "mines": f = new Mines(); break;
                case "run": f = new RunDialog(); break;
                case "find": f = new FindFiles(arg); break;
                case "display": f = new DisplayProperties(); break;
                case "themes": f = new DesktopThemes(); break;
                case "snapshot": f = new SnapshotViewer(arg); break;
                case "closeprogram": f = new CloseProgram(null); break;
                case "datetime": f = new DateTimeProperties(); break;
                case "volume": f = new VolumeControl(); break;
                case "system": f = new SystemProperties(arg); break;
                case "settings": f = Settings95.Make(arg); if (f == null) { Dialogs.Message(null, "Cannot find the settings '" + arg + "'.", "Retro95", "error"); return 1; } break;
                case "taskbar": f = Dialogs.TaskbarProperties(null); break;
                case "iexplore": return Browser.Run(arg);
                case "about": Dialogs.About(null); return 0;
                default: Dialogs.Message(null, "Cannot find the program '" + name + "'.", "Retro95", "error"); return 1;
            }
            Application.Run(f);
            return 0;
        }

        public static void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(Prefs.Folder);
                File.AppendAllText(Path.Combine(Prefs.Folder, "log.txt"), DateTime.Now + "  " + message + Environment.NewLine);
            }
            catch { }
        }

        public static void Log(Exception ex)
        {
            if (ex == null) return;
            try
            {
                Directory.CreateDirectory(Prefs.Folder);
                File.AppendAllText(Path.Combine(Prefs.Folder, "log.txt"), DateTime.Now + "  " + ex + Environment.NewLine + Environment.NewLine);
            }
            catch { }
        }
    }

    internal class Shell : ApplicationContext
    {
        public const string MyComputer = "::computer", ControlPanel = "::control", RecycleBin = "::recycle", Internet = "::internet";

        public Taskbar Bar;
        public Desktop Desk;
        StartMenu start;
        bool startOpen;
        readonly System.Windows.Forms.Timer keepHidden = new System.Windows.Forms.Timer { Interval = 2000 };
        IntPtr hook = IntPtr.Zero;
        Native.LowLevelKeyboardProc hookProc;
        bool winDown, winCombo;
        Thread reloadThread;
        EventWaitHandle reloadSignal;
        volatile bool closing;
        readonly Control invoker;
        CaptionButtons captions;
        Animator animator;
        TrayHost tray;

        public bool StartMenuOpen { get { return startOpen; } }
        /// <summary>The running shell, in the shell's own process (null in the processes of Explorer, Notepad...).</summary>
        public static Shell Current;
        CloseProgram closeProgram;

        /// <summary>The 1995 Close Program box (Ctrl+Shift+Esc), one at a time.</summary>
        public void ShowCloseProgram()
        {
            if (closeProgram != null && !closeProgram.IsDisposed) { closeProgram.Activate(); return; }
            closeProgram = new CloseProgram(ShutDown);
            closeProgram.Show();
            Native.Activate(closeProgram.Handle);
        }
        public TrayHost Tray { get { return tray; } }

        public Shell()
        {
            Current = this;
            invoker = new Control();
            invoker.CreateControl();
            var h = invoker.Handle;

            if (Prefs.Get("ReplaceTaskbar", true)) HideWindowsTaskbar();
            if (Prefs.Get("Desktop", true)) { Desk = new Desktop(this); Desk.Show(); }
            Bar = new Taskbar(this);
            Bar.Show();
            keepHidden.Tick += delegate { if (Prefs.Get("ReplaceTaskbar", true) && !peeking) HideWindowsTaskbar(); };
            keepHidden.Start();
            if (HookWanted) InstallHook();
            UpdateCaptions();

            reloadSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "Retro95_Reload_" + Program.User);
            reloadThread = new Thread(delegate ()
            {
                while (!closing)
                {
                    if (reloadSignal.WaitOne(1000) && !closing)
                        try { invoker.BeginInvoke((MethodInvoker)Reload); } catch { }
                }
            }) { IsBackground = true };
            reloadThread.Start();

            try { Directory.CreateDirectory(Classic.DefaultFolder); } catch { }
            ProgramsCache.Start();   // read the Programs menu ahead of time, so it opens at once
            var diag = new System.Windows.Forms.Timer { Interval = 4000 };
            diag.Tick += delegate { diag.Stop(); diag.Dispose(); LogState(); };
            diag.Start();
            SystemEvents.SessionEnding += delegate { Cleanup(); };
            Sounds.Play("start");
            // Retro95's own programs used to be pinned to the top of the Start menu; now they have a folder of their own
            // (Start > Programs > Retro95), so the pins are taken away once
            if (!Prefs.Get("ShellAppsInFolder", false)) { Prefs.Set("ShellAppsInFolder", true); try { Pins.UnpinShellApps(); } catch (Exception ex) { Program.Log(ex); } }
            // the tour, once for everybody (new users, and people updating from a version without it)
            if (!Prefs.Get("TourShown", false)) { Prefs.Set("TourShown", true); Prefs.Set("Welcomed", true); invoker.BeginInvoke((MethodInvoker)Tour.Open); }
            else if (Prefs.Get("WelcomeAtStart", false)) invoker.BeginInvoke((MethodInvoker)delegate { Dialogs.Welcome(); });
            // the 1995 "Welcome to Windows" box when Retro95 starts (Taskbar Properties > Classic Look)
            if (Prefs.Get("LogonAtStart", false)) invoker.BeginInvoke((MethodInvoker)LogonScreen.Show);
            else if (Native.IsWindows && !Prefs.Get("IconPackAsked", false)) OfferIconPack();
        }

        /// <summary>If an icon pack is waiting in Downloads (and no icons are set up yet), offers to use it, once.</summary>
        void OfferIconPack()
        {
            var t = new Thread(delegate ()
            {
                string pack = null;
                try
                {
                    bool empty = !Directory.Exists(Classic.DefaultFolder) || Directory.GetFiles(Classic.DefaultFolder).Length == 0;
                    if (empty && Prefs.Get("IconFolder", "").Length == 0) pack = Classic.FindPack();
                }
                catch { }
                if (pack == null) return;
                try
                {
                    invoker.BeginInvoke((MethodInvoker)delegate
                    {
                        Prefs.Set("IconPackAsked", true);
                        if (!Dialogs.YesNo(null, "Retro95 found an icon pack in your Downloads folder:\n\n" + Path.GetFileName(pack) + "\n\nDo you want to use its icons in Retro95?", "Icons", "question")) return;
                        try { int n = Classic.ImportPack(pack); Program.Log("Imported " + n + " icons from " + pack); Reload(); }
                        catch (Exception ex) { Dialogs.Message(null, "The icon pack couldn't be read.\n\n" + ex.Message, "Icons", "error"); }
                    });
                }
                catch { }
            }) { IsBackground = true };
            t.Start();
        }

        /// <summary>Another Retro95 window (Display Properties...) changed the settings: show the changes.</summary>
        public void Reload()
        {
            Prefs.Load();
            Icons.Reset();
            var oldFace = Look.Face;
            Look.LoadScheme();
            if (oldFace.ToArgb() != Look.Face.ToArgb()) foreach (Form f in Application.OpenForms) Look.Recolor(f, oldFace);
            if (Prefs.Get("Desktop", true))
            {
                if (Desk == null || Desk.IsDisposed) { Desk = new Desktop(this); Desk.Show(); }
                else Desk.Reload();
            }
            else if (Desk != null && !Desk.IsDisposed) { Desk.Close(); Desk = null; }
            if (Prefs.Get("ReplaceTaskbar", true)) HideWindowsTaskbar(); else ShowWindowsTaskbar();
            if (HookWanted) InstallHook(); else RemoveHook();
            Bar.Reload();
            UpdateCaptions();
            foreach (Form f in Application.OpenForms) f.Invalidate(true);
        }
        /// <summary>Notes in log.txt where the taskbar and desktop are, so a problem on someone's PC can be understood.</summary>
        void LogState()
        {
            try
            {
                var sb = Screen.PrimaryScreen.Bounds;
                var sbText = string.Format("screen {0}, work area {1}, scale {2}, Retro95 {3}, Windows {4}",
                    sb, Screen.PrimaryScreen.WorkingArea, Look.S, Application.ProductVersion, Environment.OSVersion.Version);
                Program.Log(sbText);
                if (Bar != null && Bar.IsHandleCreated)
                    Program.Log(string.Format("taskbar {0}, visible {1}, cloaked {2}", Bar.Bounds, Native.IsWindowVisible(Bar.Handle), Native.IsCloaked(Bar.Handle)));
                if (Desk != null && !Desk.IsDisposed && Desk.IsHandleCreated)
                    Program.Log(string.Format("desktop {0}, visible {1}, cloaked {2}", Desk.Bounds, Native.IsWindowVisible(Desk.Handle), Native.IsCloaked(Desk.Handle)));
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        public static void SignalReload()
        {
            try { using (var e = EventWaitHandle.OpenExisting("Retro95_Reload_" + Program.User)) e.Set(); } catch { }
        }

        public bool IsShellWindow(IntPtr h)
        {
            return (Bar != null && Bar.IsHandleCreated && h == Bar.Handle) || (Desk != null && !Desk.IsDisposed && Desk.IsHandleCreated && h == Desk.Handle);
        }

        public bool IsTaskWindow(IntPtr h) { return Bar != null && !Bar.IsDisposed && Bar.HasTask(h); }
        public Rectangle TaskButtonOnScreen(IntPtr h) { return Bar == null || Bar.IsDisposed ? Rectangle.Empty : Bar.TaskButtonOnScreen(h); }

        // ---- the Start menu ----
        public void ShowStartMenu()
        {
            if (startOpen) { CloseStartMenu(); return; }
            if (start != null) { start.Dispose(); start = null; }
            if (Native.IsWindows) Native.Activate(Bar.Handle);
            start = new StartMenu(this);
            start.Opened += delegate { startOpen = true; Bar.Invalidate(); Sounds.Play("menu"); };
            start.Closed += delegate { startOpen = false; Bar.Invalidate(); };
            Point p; Bar.StartRect(out p);
            start.Show(new Point(p.X, Bar.Top + Look.P(2)), ToolStripDropDownDirection.AboveRight);
            start.Focus();
            if (start.Items.Count > 0) start.Items[0].Select();
        }
        public void CloseStartMenu() { if (start != null) start.Close(); }

        /// <summary>Start > Close Shell: quits Retro95 and gives Windows its own taskbar back.</summary>
        public void CloseShell()
        {
            CloseStartMenu();
            if (Sounds.Enabled("exit")) { Sounds.Play("exit"); Bar.Hide(); Application.DoEvents(); Thread.Sleep(1400); }
            invoker.BeginInvoke((MethodInvoker)delegate { ExitThread(); });
        }

        public void ShowTaskbarProperties() { Dialogs.TaskbarProperties(this); }

        /// <summary>Shows the Windows 11 taskbar for a while (for its tray icons: Wi-Fi, battery, hidden icons),
        /// and brings the Retro95 taskbar back once the mouse has left the bottom of the screen for a few seconds.</summary>
        bool peeking;
        public void PeekWindowsTaskbar()
        {
            if (peeking || !Native.IsWindows) return;
            peeking = true;
            Bar.Hide();
            // an auto-hiding taskbar would only slide in when the mouse touches the bottom edge: switch that off while it shows
            WindowsTaskbarAutoHide(false);
            ShowWindowsTaskbar();
            foreach (var w in Native.WindowsOfClass("Shell_TrayWnd")) Native.SetWindowPos(w, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_SHOWWINDOW);
            int away = 0;
            var t = new System.Windows.Forms.Timer { Interval = 250 };
            t.Tick += delegate
            {
                var sb = Screen.PrimaryScreen.Bounds;
                bool near = Cursor.Position.Y >= sb.Bottom - Look.P(80);
                away = near ? 0 : away + 1;
                if (away < 12) return;
                t.Stop(); t.Dispose();
                peeking = false;
                if (Prefs.Get("ReplaceTaskbar", true)) HideWindowsTaskbar();
                Bar.Show();
                Bar.Reload();
            };
            t.Start();
        }

        /// <summary>Start > Log Off: asks first, gives Windows its own taskbar back, then signs out.</summary>
        public void LogOff()
        {
            if (!Dialogs.YesNo(null, "Are you sure you want to log off?\n\nSave your work first: programs that are still open will be closed.", "Log Off Windows", "key")) return;
            Sounds.Play("exit");
            Cleanup();
            if (Native.IsWindows) Launch("shutdown.exe", "/l");
            ExitThread();
        }

        public void ShutDown()
        {
            int choice = Dialogs.ShutDown();
            switch (choice)
            {
                case 0: case 1:
                    CloseStartMenu();
                    var screen = ShutdownScreen.ShowNow();
                    if (Sounds.Enabled("exit")) { Sounds.Play("exit"); Thread.Sleep(1400); }
                    Cleanup();
                    if (!Native.IsWindows) { screen.Close(); break; }
                    Launch("shutdown.exe", choice == 0 ? "/s /t 0" : "/r /t 0");
                    break;
                case 2: Cleanup(); Launch("shutdown.exe", "/l"); break;
                case 3: ExitThread(); break;
            }
        }

        // ---- the Windows key opens our Start menu ----
        /// <summary>The keyboard hook serves the Windows key, the screenshot keys and Ctrl+Shift+Esc.</summary>
        bool HookWanted
        {
            get
            {
                winKey = Prefs.Get("WinKey", true);
                shotKeys = Prefs.Get("ClassicScreenshot", true);
                sysKeys = SystemApps.On;
                volKeys = Sounds.On;
                volBar = VolumeBar.Wanted;
                altTab = Prefs.Get("ClassicAltTab", true);
                return winKey || shotKeys || sysKeys || volKeys || volBar || altTab;
            }
        }
        bool winKey = true, shotKeys = true, sysKeys = true, volKeys = true, volBar = true, altTab = true;
        bool switching;

        void InstallHook()
        {
            if (hook != IntPtr.Zero || !Native.IsWindows) return;
            hookProc = HookProc;
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, hookProc, Native.GetModuleHandle(null), 0);
        }
        void RemoveHook()
        {
            if (hook == IntPtr.Zero) return;
            Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero;
        }
        int swallowedKey;
        static void Mask()
        {
            // an unassigned key press: Windows then treats the Windows key as part of a shortcut and keeps its own Start menu shut
            Native.keybd_event(0xE8, 0, 0, IntPtr.Zero);
            Native.keybd_event(0xE8, 0, Native.KEYEVENTF_KEYUP, IntPtr.Zero);
        }
        IntPtr HookProc(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(Native.KBDLLHOOKSTRUCT));
                int msg = w.ToInt32();
                bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN, up = msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP;
                bool isWin = k.vkCode == Native.VK_LWIN || k.vkCode == Native.VK_RWIN;
                bool injected = (k.flags & 0x10) != 0;
                bool ctrl = Native.GetAsyncKeyState(0x11) < 0, alt = Native.GetAsyncKeyState(0x12) < 0, shift = Native.GetAsyncKeyState(0x10) < 0;
                bool winHeld = Native.GetAsyncKeyState(0x5B) < 0 || Native.GetAsyncKeyState(0x5C) < 0;
                // the volume keys: Retro95 changes the volume itself and shows its 1995 volume bar (so Windows 11's
                // flyout stays away), then rings the "ding" at the new level when the key is let go
                bool volKey = k.vkCode == 0xAD || k.vkCode == 0xAE || k.vkCode == 0xAF;
                if (volKey && !injected && volBar)
                {
                    if (down) { int which = k.vkCode == 0xAF ? 1 : k.vkCode == 0xAE ? -1 : 0; invoker.BeginInvoke((MethodInvoker)delegate { VolumeBar.Key(which); }); }
                    if (up && k.vkCode != 0xAD) invoker.BeginInvoke((MethodInvoker)Sounds.VolumeDing);
                    return (IntPtr)1;
                }
                if (volKeys && up && (k.vkCode == 0xAE || k.vkCode == 0xAF)) Sounds.VolumeDing();
                // Alt+Tab: the 1995 switcher (Shift+Tab goes back, Esc cancels, letting go of Alt switches)
                if (!injected && altTab)
                {
                    bool altKey = k.vkCode == 0x12 || k.vkCode == 0xA4 || k.vkCode == 0xA5;
                    if (k.vkCode == 0x09 && down && (alt || (k.flags & 0x20) != 0) && !ctrl && !winHeld)
                    {
                        switching = true;
                        bool back = shift;
                        invoker.BeginInvoke((MethodInvoker)delegate { AltTab.Step(this, back); });
                        return (IntPtr)1;
                    }
                    if (switching)
                    {
                        if (k.vkCode == 0x09) return (IntPtr)1;
                        if (k.vkCode == 0x1B && down)
                        {
                            switching = false; swallowedKey = 0x1B;
                            Mask();
                            invoker.BeginInvoke((MethodInvoker)AltTab.Cancel);
                            return (IntPtr)1;
                        }
                        if (down && (k.vkCode == 0x25 || k.vkCode == 0x26 || k.vkCode == 0x27 || k.vkCode == 0x28))
                        {
                            int d = k.vkCode == 0x25 || k.vkCode == 0x26 ? -1 : 1;
                            invoker.BeginInvoke((MethodInvoker)delegate { AltTab.Arrow(d); });
                            return (IntPtr)1;
                        }
                        if (k.vkCode == 0x25 || k.vkCode == 0x26 || k.vkCode == 0x27 || k.vkCode == 0x28) return (IntPtr)1;
                        if (altKey && up)
                        {
                            switching = false;
                            // a dummy key first, so the lone Alt doesn't open the menu of the window you leave
                            Mask();
                            invoker.BeginInvoke((MethodInvoker)AltTab.Commit);
                        }
                    }
                }
                if (!injected && shotKeys)
                {
                    // Print Screen: the whole screen; Alt+Print Screen: the active window
                    if (k.vkCode == 0x2C)
                    {
                        if (down) { var mode = alt ? SnapMode.Window : SnapMode.Full; invoker.BeginInvoke((MethodInvoker)delegate { Snapshot.Take(mode, null); }); }
                        if (winHeld) { winCombo = true; Mask(); }
                        return (IntPtr)1;
                    }
                    // Windows+Shift+S: drag a box
                    if (down && k.vkCode == 'S' && winHeld && shift)
                    {
                        winCombo = true; swallowedKey = 'S';
                        Mask();
                        invoker.BeginInvoke((MethodInvoker)delegate { Snapshot.Take(SnapMode.Region, null); });
                        return (IntPtr)1;
                    }
                }
                // Ctrl+Shift+Esc: the 1995 Close Program box
                if (!injected && sysKeys && down && k.vkCode == 0x1B && ctrl && shift && !alt)
                {
                    swallowedKey = 0x1B;
                    invoker.BeginInvoke((MethodInvoker)ShowCloseProgram);
                    return (IntPtr)1;
                }
                if (!injected && up && k.vkCode == swallowedKey && swallowedKey != 0) { swallowedKey = 0; return (IntPtr)1; }
                if (!injected && winKey)
                {
                    if (isWin && down) { if (!winDown) { winDown = true; winCombo = false; } }
                    else if (isWin && up)
                    {
                        bool alone = winDown && !winCombo;
                        winDown = false;
                        if (alone)
                        {
                            // hold back the real key-up, send the dummy key and then the key-up ourselves
                            Mask();
                            Native.keybd_event((byte)k.vkCode, 0, Native.KEYEVENTF_KEYUP | 1 /* extended key */, IntPtr.Zero);
                            invoker.BeginInvoke((MethodInvoker)ShowStartMenu);
                            return (IntPtr)1;
                        }
                    }
                    else if (winDown && down)
                    {
                        winCombo = true;
                        // Win+E opens Retro95's Explorer, Win+R its Run box; every other Win shortcut stays Windows'
                        if (k.vkCode == 'E' || k.vkCode == 'R')
                        {
                            swallowedKey = k.vkCode;
                            Mask();
                            if (k.vkCode == 'E') invoker.BeginInvoke((MethodInvoker)delegate { OpenExplorer(MyComputer, true); });
                            else invoker.BeginInvoke((MethodInvoker)delegate { RunApp("run", ""); });
                            return (IntPtr)1;
                        }
                    }
                }
                // Ctrl+Alt+Shift+R: the way out that always works, quit Retro95 and give Windows its taskbar back
                if (!injected && down && k.vkCode == 'R' && Native.GetAsyncKeyState(0x11) < 0 && Native.GetAsyncKeyState(0x12) < 0 && Native.GetAsyncKeyState(0x10) < 0)
                {
                    invoker.BeginInvoke((MethodInvoker)delegate { Program.Log("Ctrl+Alt+Shift+R: returning to Windows"); ExitThread(); });
                    return (IntPtr)1;
                }
                // Ctrl+Esc also opens Start, like it always did
                if (!injected && winKey && k.vkCode == 0x1B && down && (Control.ModifierKeys & Keys.Control) != 0 && (Control.ModifierKeys & (Keys.Alt | Keys.Shift)) == 0)
                {
                    invoker.BeginInvoke((MethodInvoker)ShowStartMenu);
                    return (IntPtr)1;
                }
            }
            return Native.CallNextHookEx(hook, code, w, l);
        }

        // ---- hiding and restoring the Windows 11 taskbar ----
        static Native.RECT? savedWorkArea;

        public static void HideWindowsTaskbar()
        {
            if (!Native.IsWindows) return;
            if (savedWorkArea == null)
            {
                var r = new Native.RECT();
                IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(r));
                try { Marshal.StructureToPtr(r, p, false); if (Native.SystemParametersInfo(Native.SPI_GETWORKAREA, 0, p, 0)) savedWorkArea = (Native.RECT)Marshal.PtrToStructure(p, typeof(Native.RECT)); }
                finally { Marshal.FreeHGlobal(p); }
                try { Prefs.Set("SavedWorkArea", savedWorkArea.Value.Left + "," + savedWorkArea.Value.Top + "," + savedWorkArea.Value.Right + "," + savedWorkArea.Value.Bottom); } catch { }
            }
            WindowsTaskbarAutoHide(true);
            foreach (var h in Native.WindowsOfClass("Shell_TrayWnd")) if (Native.IsWindowVisible(h)) Native.ShowWindow(h, Native.SW_HIDE);
            foreach (var h in Native.WindowsOfClass("Shell_SecondaryTrayWnd")) if (Native.IsWindowVisible(h)) Native.ShowWindow(h, Native.SW_HIDE);
        }

        const int ABM_GETSTATE = 4, ABM_SETSTATE = 10, ABS_AUTOHIDE = 1;
        /// <summary>A hidden Windows taskbar still keeps its strip of the screen, and Windows hands it back every time
        /// anything changes, which made maximized windows jump between two sizes. Set to auto-hide, it keeps no space.
        /// Its own setting is saved and put back when Retro95 gives Windows its taskbar back.</summary>
        static void WindowsTaskbarAutoHide(bool on)
        {
            try
            {
                foreach (var h in Native.WindowsOfClass("Shell_TrayWnd"))
                {
                    var abd = new Native.APPBARDATA { cbSize = Marshal.SizeOf(typeof(Native.APPBARDATA)), hWnd = h };
                    int state = Native.SHAppBarMessage(ABM_GETSTATE, ref abd).ToInt32();
                    if (on)
                    {
                        if ((state & ABS_AUTOHIDE) != 0) continue;
                        if (Prefs.Get("WindowsTaskbarState", "") == "") Prefs.Set("WindowsTaskbarState", state.ToString());
                        abd.lParam = new IntPtr(state | ABS_AUTOHIDE);
                        Native.SHAppBarMessage(ABM_SETSTATE, ref abd);
                        Program.Log("Set the Windows taskbar to auto-hide (it was " + state + ")");
                    }
                    else
                    {
                        int saved;
                        if (!int.TryParse(Prefs.Get("WindowsTaskbarState", ""), out saved)) continue;
                        abd.lParam = new IntPtr(saved);
                        Native.SHAppBarMessage(ABM_SETSTATE, ref abd);
                        Prefs.Set("WindowsTaskbarState", "");
                        Program.Log("Put the Windows taskbar's own setting back (" + saved + ")");
                    }
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }
        static void ShowWindowsTaskbar()
        {
            if (!Native.IsWindows) return;
            foreach (var h in Native.WindowsOfClass("Shell_TrayWnd")) Native.ShowWindow(h, Native.SW_SHOWNA);
            foreach (var h in Native.WindowsOfClass("Shell_SecondaryTrayWnd")) Native.ShowWindow(h, Native.SW_SHOWNA);
        }
        /// <summary>Gives Windows back its own taskbar and work area. Safe to call any time, from any copy of Retro95.</summary>
        public static void RestoreWindowsTaskbar()
        {
            if (!Native.IsWindows) return;
            try
            {
                WindowsTaskbarAutoHide(false);
                Animator.WindowsAnimation(true);
                OutlineDrag.Set(false);
                PixelCursors.Apply(false);
                ShowWindowsTaskbar();
                Native.RECT r;
                if (savedWorkArea != null) r = savedWorkArea.Value;
                else
                {
                    var parts = Prefs.Get("SavedWorkArea", "").Split(',');
                    int a, b, c, d;
                    if (parts.Length == 4 && int.TryParse(parts[0], out a) && int.TryParse(parts[1], out b) && int.TryParse(parts[2], out c) && int.TryParse(parts[3], out d))
                        r = new Native.RECT { Left = a, Top = b, Right = c, Bottom = d };
                    else return;
                }
                Native.SystemParametersInfo(Native.SPI_SETWORKAREA, 0, ref r, Native.SPIF_SENDCHANGE);
            }
            catch { }
        }

        bool cleaned;
        string appliedCursors;
        /// <summary>1995 buttons on other apps' windows (Taskbar Properties > Classic Look).</summary>
        void UpdateCaptions()
        {
            bool want = Native.IsWindows && Prefs.Get("ClassicButtons", true);
            try
            {
                if (want && captions == null) captions = new CaptionButtons(this, invoker);
                else if (!want && captions != null) { captions.Dispose(); captions = null; }
            }
            catch (Exception ex) { Program.Log(ex); }
            bool trayOn = Native.IsWindows && Prefs.Get("TrayIcons", true);
            try
            {
                if (trayOn && tray == null)
                {
                    tray = new TrayHost();
                    tray.Changed += delegate { if (Bar != null) Bar.TrayChanged(); };
                    tray.Balloon += (icon, title, text, kind) => Balloon95.Show(Bar, icon, title, text, kind);
                }
                else if (!trayOn && tray != null) { tray.Dispose(); tray = null; if (Bar != null) Bar.TrayChanged(); }
            }
            catch (Exception ex) { Program.Log(ex); }
            OutlineDrag.Set(Native.IsWindows && OutlineDrag.Wanted);
            BrightnessWatch.Set(Native.IsWindows && VolumeBar.BrightnessWanted, invoker);
            string cursorState = PixelCursors.On ? "on " + ColorTranslator.ToHtml(PixelCursors.Fill) : "off";
            if (cursorState != appliedCursors)
            {
                appliedCursors = cursorState;
                PixelCursors.Apply(false);              // Windows' own first, so the saved copy is always theirs
                if (PixelCursors.On) PixelCursors.Apply(true);
            }
            bool anim = Native.IsWindows && Prefs.Get("ClassicAnimation", true);
            try
            {
                if (anim && animator == null) animator = new Animator(this);
                else if (!anim && animator != null) { animator.Dispose(); animator = null; }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        public void Cleanup()
        {
            if (cleaned) return;
            cleaned = true;
            closing = true;
            RemoveHook();
            try { if (captions != null) { captions.Dispose(); captions = null; } } catch { }
            try { if (animator != null) { animator.Dispose(); animator = null; } } catch { }
            try { if (tray != null) { tray.Dispose(); tray = null; } } catch { }
            try { if (Bar != null) Bar.RemoveAppBar(); } catch { }
            RestoreWindowsTaskbar();
        }
        protected override void ExitThreadCore()
        {
            Cleanup();
            try { if (Desk != null) Desk.Close(); if (Bar != null) Bar.Close(); } catch { }
            base.ExitThreadCore();
        }

        // ---- starting things ----

        /// <summary>Opens a file, folder, program or web address the way Windows would.</summary>
        public static bool Launch(string file, string args)
        {
            try
            {
                Sounds.Play("open");
                var psi = new ProcessStartInfo(file) { UseShellExecute = true };
                if (!string.IsNullOrEmpty(args)) psi.Arguments = args;
                try { string dir = Path.GetDirectoryName(file); if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) psi.WorkingDirectory = dir; } catch { }
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                Dialogs.Message(null, "Cannot find the file '" + file + "' (or one of its components). Make sure the path and filename are correct and that all required libraries are available.\n\n" + ex.Message, file, "error");
                return false;
            }
        }

        /// <summary>Starts one of Retro95's own programs in its own process.</summary>
        public static void RunApp(string name, string arg)
        {
            Sounds.Play("open");
            try
            {
                string a = "--app " + name;
                if (!string.IsNullOrEmpty(arg)) a += " \"" + arg + "\"";
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, a) { UseShellExecute = false });
            }
            catch (Exception ex) { Program.Log(ex); }
        }
        public static void OpenExplorer(string path, bool tree)
        {
            if (DeveloperMode) WindowsExplorer(path, tree);
            else RunApp(tree ? "explore" : "explorer", path);
        }

        /// <summary>Developer mode: folders open in the regular Windows 11 File Explorer instead of Retro95's.</summary>
        public static bool DeveloperMode { get { return Native.IsWindows && Prefs.Get("DeveloperMode", false); } }

        public static void WindowsExplorer(string path, bool tree)
        {
            string target = string.IsNullOrEmpty(path) || path == MyComputer ? "shell:MyComputerFolder"
                : path == ControlPanel ? "shell:ControlPanelFolder"
                : path == RecycleBin ? "shell:RecycleBinFolder"
                : "\"" + path.TrimEnd('\\') + (path.EndsWith(":\\") || path.EndsWith(":") ? "\\" : "") + "\"";
            try { Process.Start(new ProcessStartInfo("explorer.exe", target) { UseShellExecute = true }); }
            catch (Exception ex) { Program.Log(ex); }
        }
        public static void OpenControlPanel() { OpenExplorer(ControlPanel, false); }

        /// <summary>Opens a file: Retro95's own Notepad, Write and Paint take the files they know, everything else goes to Windows.</summary>
        public static void OpenFile(string path)
        {
            if (Directory.Exists(path)) { OpenExplorer(path, false); return; }
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (Prefs.Get("OwnApps", true))
            {
                if (ext == ".txt" || ext == ".log" || ext == ".ini" || ext == ".inf" || ext == ".bat" || ext == ".cfg" || ext == ".md") { RunApp("notepad", path); return; }
                if (ext == ".rtf") { RunApp("write", path); return; }
                if (ext == ".bmp") { RunApp("paint", path); return; }
            }
            // web shortcuts and pages open in Retro95's Internet Explorer
            if (Prefs.Get("IEOpensLinks", true))
            {
                if (ext == ".url") { string u = Browser.ReadUrl(path); if (u != null && (u.StartsWith("http:") || u.StartsWith("https:"))) { RunApp("iexplore", u); return; } }
                if (ext == ".htm" || ext == ".html" || ext == ".mht" || ext == ".mhtml") { RunApp("iexplore", path); return; }
            }
            Launch(path, "");
        }
    }

}
