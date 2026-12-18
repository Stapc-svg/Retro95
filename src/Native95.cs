// Retro95 - the Windows calls the shell needs: windows, the taskbar, app bars, icons, the keyboard hook.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace Retro95
{
    internal static class Native
    {
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        public static readonly bool IsWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; public Rectangle ToRect() { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public int uCallbackMessage; public int uEdge; public RECT rc; public IntPtr lParam; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT { public int vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint dwAttributes; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName; }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPLACEMENT { public int length, flags, showCmd; public POINT ptMin, ptMax; public RECT rcNormal; }

        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")] static extern int GetWindowLong32(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")] static extern IntPtr GetWindowLongPtr64(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "GetClassLong")] static extern uint GetClassLong32(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtr")] static extern IntPtr GetClassLongPtr64(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool altTab);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l, int flags, int timeout, out IntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT wp);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(int action, int param, ref RECT r, int winIni);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(int action, int param, IntPtr p, int winIni);
        [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, LowLevelKeyboardProc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, int flags, IntPtr extra);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern bool LockWorkStation();
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr LoadLibrary(string path);
        [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(int msg, ref APPBARDATA data);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO info, int size, uint flags);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, int flags);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, int n);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr h, string app, string idList);

        public const int GWL_STYLE = -16, GWL_EXSTYLE = -20, GCLP_HICON = -14, GCLP_HICONSM = -34;
        public const uint GW_OWNER = 4;
        public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8;
        public const int WS_MINIMIZEBOX = 0x20000, WS_MAXIMIZEBOX = 0x10000, WS_SYSMENU = 0x80000, WS_DISABLED = 0x08000000;
        public const int SW_HIDE = 0, SW_SHOWNORMAL = 1, SW_MAXIMIZE = 3, SW_SHOWNOACTIVATE = 4, SW_SHOW = 5, SW_SHOWNA = 8, SW_MINIMIZE = 6, SW_RESTORE = 9;
        public const int WM_CLOSE = 0x10, WM_GETICON = 0x7F, WM_SYSCOMMAND = 0x112, WM_NCHITTEST = 0x84, WM_NCLBUTTONDBLCLK = 0xA3;
        public const int WM_WINDOWPOSCHANGING = 0x46, WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
        public const int SC_MINIMIZE = 0xF020, SC_MAXIMIZE = 0xF030, SC_RESTORE = 0xF120, SC_CLOSE = 0xF060;
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1), HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
        public const int SPI_SETWORKAREA = 0x2F, SPI_GETWORKAREA = 0x30, SPIF_SENDCHANGE = 2;
        public const int ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3, ABE_BOTTOM = 3, ABN_POSCHANGED = 1;
        public const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
        public const int VK_LWIN = 0x5B, VK_RWIN = 0x5C, KEYEVENTF_KEYUP = 2;
        public const uint SHGFI_ICON = 0x100, SHGFI_LARGEICON = 0, SHGFI_SMALLICON = 1, SHGFI_USEFILEATTRIBUTES = 0x10, SHGFI_TYPENAME = 0x400;
        public const int DWMWA_CLOAKED = 14, DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_DONOTROUND = 1;

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr64(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong32(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        public const uint GW_HWNDPREV = 3;
        public const int GWLP_HWNDPARENT = -8;
        /// <summary>Sets a top-level window's owner (it then always stays above that window).</summary>
        public static void SetOwner(IntPtr h, IntPtr owner)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(h, GWLP_HWNDPARENT, owner);
            else SetWindowLong32(h, GWLP_HWNDPARENT, owner.ToInt32());
        }

        public static int GetWindowLong(IntPtr h, int i)
        {
            return IntPtr.Size == 8 ? (int)GetWindowLongPtr64(h, i).ToInt64() : GetWindowLong32(h, i);
        }
        public static IntPtr GetClassLongPtr(IntPtr h, int i)
        {
            return IntPtr.Size == 8 ? GetClassLongPtr64(h, i) : new IntPtr((int)GetClassLong32(h, i));
        }
        public static string Title(IntPtr h)
        {
            int n = GetWindowTextLength(h);
            if (n <= 0) return "";
            var sb = new StringBuilder(n + 2);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }
        public static string ClassOf(IntPtr h)
        {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, sb.Capacity);
            return sb.ToString();
        }
        public static bool IsCloaked(IntPtr h)
        {
            try { int v; return DwmGetWindowAttribute(h, DWMWA_CLOAKED, out v, 4) == 0 && v != 0; } catch { return false; }
        }
        /// <summary>Square corners on Windows 11, like every window had in 1995.</summary>
        public static void SquareCorners(IntPtr h)
        {
            if (!IsWindows) return;
            try { int v = DWMWCP_DONOTROUND; DwmSetWindowAttribute(h, DWMWA_WINDOW_CORNER_PREFERENCE, ref v, 4); } catch { }
        }
        /// <summary>The classic (pre-XP) look for one control, even on Windows 11.</summary>
        public static void Classic(IntPtr h)
        {
            if (!IsWindows) return;
            try { SetWindowTheme(h, "", ""); } catch { }
        }

        /// <summary>Puts a window in front, even when Windows would rather flash it in the taskbar.</summary>
        public static void Activate(IntPtr h)
        {
            if (!IsWindows) return;
            if (IsIconic(h)) ShowWindowAsync(h, SW_RESTORE);
            if (SetForegroundWindow(h) && GetForegroundWindow() == h) return;
            // share input with the window in front for a moment: then Windows lets us change the foreground
            uint pid;
            uint fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out pid), me = GetCurrentThreadId();
            if (fgThread != 0 && fgThread != me)
            {
                AttachThreadInput(me, fgThread, true);
                BringWindowToTop(h);
                SetForegroundWindow(h);
                AttachThreadInput(me, fgThread, false);
            }
            if (GetForegroundWindow() != h)
            {
                // last resort, the Alt key trick
                keybd_event(0x12, 0, 0, IntPtr.Zero);
                SetForegroundWindow(h);
                keybd_event(0x12, 0, KEYEVENTF_KEYUP, IntPtr.Zero);
                if (GetForegroundWindow() != h) SwitchToThisWindow(h, true);
            }
        }

        /// <summary>The icon a window shows (small or large), or null.</summary>
        public static Icon WindowIcon(IntPtr h, bool large)
        {
            try
            {
                IntPtr ic;
                SendMessageTimeout(h, WM_GETICON, new IntPtr(large ? 1 : 2), IntPtr.Zero, 2, 60, out ic);
                if (ic == IntPtr.Zero && !large) SendMessageTimeout(h, WM_GETICON, IntPtr.Zero, IntPtr.Zero, 2, 60, out ic);
                if (ic == IntPtr.Zero) ic = GetClassLongPtr(h, large ? GCLP_HICON : GCLP_HICONSM);
                if (ic == IntPtr.Zero) ic = GetClassLongPtr(h, large ? GCLP_HICONSM : GCLP_HICON);
                if (ic == IntPtr.Zero) return null;
                return (Icon)Icon.FromHandle(ic).Clone();
            }
            catch { return null; }
        }

        /// <summary>The shell's icon for a file or folder (or, with byType, for any file with that extension).</summary>
        public static Icon ShellIcon(string path, bool large, bool byType)
        {
            if (!IsWindows) return null;
            try
            {
                var info = new SHFILEINFO();
                uint flags = SHGFI_ICON | (large ? SHGFI_LARGEICON : SHGFI_SMALLICON) | (byType ? SHGFI_USEFILEATTRIBUTES : 0);
                SHGetFileInfo(path, byType ? 0x80u : 0u, ref info, Marshal.SizeOf(info), flags);
                if (info.hIcon == IntPtr.Zero) return null;
                var icon = (Icon)Icon.FromHandle(info.hIcon).Clone();
                DestroyIcon(info.hIcon);
                return icon;
            }
            catch { return null; }
        }

        public static string TypeName(string path, bool byType)
        {
            if (!IsWindows) return "";
            try
            {
                var info = new SHFILEINFO();
                SHGetFileInfo(path, byType ? 0x80u : 0u, ref info, Marshal.SizeOf(info), SHGFI_TYPENAME | (byType ? SHGFI_USEFILEATTRIBUTES : 0));
                return info.szTypeName ?? "";
            }
            catch { return ""; }
        }

        /// <summary>The real top-level windows a taskbar should show, in the order Windows has them.</summary>
        public static List<IntPtr> TaskWindows(Func<IntPtr, bool> skip)
        {
            var list = new List<IntPtr>();
            if (!IsWindows) return list;
            EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h)) return true;
                int ex = GetWindowLong(h, GWL_EXSTYLE);
                bool app = (ex & WS_EX_APPWINDOW) != 0;
                if (!app && (ex & WS_EX_TOOLWINDOW) != 0) return true;
                if (!app && GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;
                if ((ex & WS_EX_NOACTIVATE) != 0 && !app) return true;
                if (GetWindowTextLength(h) == 0) return true;
                if (IsCloaked(h)) return true;
                string cls = ClassOf(h);
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return true;
                if (skip != null && skip(h)) return true;
                list.Add(h);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static List<IntPtr> WindowsOfClass(string cls)
        {
            var list = new List<IntPtr>();
            if (!IsWindows) return list;
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero)
                if (Title(h) != TrayHost.Title) list.Add(h);   // not Retro95's own stand-in tray window
            return list;
        }
    }
}
