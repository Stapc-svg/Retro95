// Retro95 - the engine behind Internet Explorer: Microsoft Edge WebView2, which is part of every Windows 11.
// The WebView2 SDK files (two .NET DLLs and WebView2Loader.dll) are packed inside Retro95.exe and copied to
// %LOCALAPPDATA%\Retro95\WebView2 the first time the browser opens, so Retro95 stays a single file.
//
// Only this file uses WebView2 types. They are loaded when the browser first needs them, after
// WebRuntime.Register() has told .NET where to find the DLLs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Retro95
{
    /// <summary>Finds and unpacks the WebView2 SDK files. Holds no WebView2 types itself.</summary>
    internal static class WebRuntime
    {
        public const string SdkVersion = "1.0.4402.50";
        public const string DownloadPage = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";
        static bool registered;
        static string folder;

        public static string UserData
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Retro95", "Browser"); }
        }

        /// <summary>Call first thing in Main: lets .NET load the WebView2 DLLs from inside Retro95.exe.</summary>
        public static void Register()
        {
            if (registered) return;
            registered = true;
            AppDomain.CurrentDomain.AssemblyResolve += delegate (object s, ResolveEventArgs e)
            {
                string name = new AssemblyName(e.Name).Name;
                if (name != "Microsoft.Web.WebView2.Core" && name != "Microsoft.Web.WebView2.WinForms") return null;
                string dir = Unpack();
                if (dir == null) return null;
                try { return Assembly.LoadFrom(Path.Combine(dir, name + ".dll")); } catch { return null; }
            };
        }

        static string Arch
        {
            get
            {
                string a = (Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "").ToUpperInvariant();
                if (a == "ARM64") return "arm64";
                return IntPtr.Size == 8 ? "x64" : "x86";
            }
        }

        /// <summary>Copies the SDK files out of Retro95.exe (once) and returns their folder, or null.</summary>
        public static string Unpack()
        {
            if (folder != null) return folder;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Retro95", "WebView2", SdkVersion, Arch);
                Directory.CreateDirectory(dir);
                var asm = typeof(WebRuntime).Assembly;
                foreach (var pair in new[] {
                    new[] { "WebView2.Core.dll", "Microsoft.Web.WebView2.Core.dll" },
                    new[] { "WebView2.WinForms.dll", "Microsoft.Web.WebView2.WinForms.dll" },
                    new[] { "WebView2Loader." + Arch + ".dll", "WebView2Loader.dll" } })
                {
                    using (var res = asm.GetManifestResourceStream(pair[0]))
                    {
                        if (res == null) return null;
                        string target = Path.Combine(dir, pair[1]);
                        if (File.Exists(target) && new FileInfo(target).Length == res.Length) continue;
                        string tmp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        using (var f = File.Create(tmp)) res.CopyTo(f);
                        try { if (File.Exists(target)) File.Delete(target); File.Move(tmp, target); }
                        catch { try { File.Delete(tmp); } catch { } }   // another Retro95 window has it open: it's the same file
                    }
                }
                if (Native.IsWindows) Native.LoadLibrary(Path.Combine(dir, "WebView2Loader.dll"));
                folder = dir;
                return dir;
            }
            catch (Exception ex) { Program.Log(ex); return null; }
        }

        /// <summary>The installed WebView2 Runtime's version, or null when there is none (or this isn't Windows).</summary>
        public static string Installed()
        {
            if (!Native.IsWindows || Unpack() == null) return null;
            try { return Engine.Version(); } catch (Exception ex) { Program.Log(ex); return null; }
        }

        // kept apart so WebView2 types are only touched after the checks above
        static class Engine
        {
            public static string Version()
            {
                CoreWebView2Environment.SetLoaderDllFolderPath(folder);
                return CoreWebView2Environment.GetAvailableBrowserVersionString(null);
            }
        }

        public static IWebEngine Make(string url) { return new WebView2Engine(url); }
    }

    /// <summary>A browser page backed by WebView2.</summary>
    internal class WebView2Engine : IWebEngine
    {
        static Task<CoreWebView2Environment> environment;
        readonly WebView2 view;
        CoreWebView2 core;
        string startUrl;
        Action<CoreWebView2> whenReady;
        bool loading, fullScreen;
        int progress;
        string status = "";
        string error;

        public event EventHandler Changed;
        public event EventHandler FullScreenChanged;
        public Func<IWebEngine> OpenWindow { get; set; }
        public Action CloseWindow { get; set; }
        public bool PopupsInNewWindow { get; set; }

        public WebView2Engine(string url)
        {
            startUrl = url;
            PopupsInNewWindow = true;
            view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.White };
            view.HandleCreated += delegate { Init(); };
        }

        async void Init()
        {
            if (core != null) return;
            try
            {
                if (environment == null) environment = CoreWebView2Environment.CreateAsync(null, WebRuntime.UserData, null);
                var env = await environment;
                await view.EnsureCoreWebView2Async(env);
            }
            catch (Exception ex)
            {
                Program.Log(ex);
                error = ex.Message;
                status = "Internet Explorer couldn't start: " + ex.Message;
                Raise();
                return;
            }
            core = view.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;            // the status bar is ours
            core.Settings.AreDevToolsEnabled = Prefs.Get("IEDevTools", true);
            core.NavigationStarting += delegate (object s, CoreWebView2NavigationStartingEventArgs e)
            {
                loading = true; progress = 10; status = "Opening page " + e.Uri + "...";
                Raise();
            };
            core.ContentLoading += delegate { progress = 45; Raise(); };
            core.DOMContentLoaded += delegate { progress = 80; Raise(); };
            core.NavigationCompleted += delegate (object s, CoreWebView2NavigationCompletedEventArgs e)
            {
                loading = false; progress = 0;
                status = e.IsSuccess || e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled ? "Done" : "Couldn't open the page (" + e.WebErrorStatus + ")";
                Raise();
            };
            core.SourceChanged += delegate { Raise(); };
            core.DocumentTitleChanged += delegate { Raise(); };
            core.HistoryChanged += delegate { Raise(); };
            core.StatusBarTextChanged += delegate
            {
                string t = core.StatusBarText;
                status = string.IsNullOrEmpty(t) ? (loading ? status : "Done") : t;
                Raise();
            };
            core.ContainsFullScreenElementChanged += delegate
            {
                fullScreen = core.ContainsFullScreenElement;
                if (FullScreenChanged != null) FullScreenChanged(this, EventArgs.Empty);
            };
            core.WindowCloseRequested += delegate { if (CloseWindow != null) CloseWindow(); };
            core.NewWindowRequested += delegate (object s, CoreWebView2NewWindowRequestedEventArgs e)
            {
                if (!PopupsInNewWindow || OpenWindow == null) { e.Handled = true; core.Navigate(e.Uri); return; }
                var child = OpenWindow() as WebView2Engine;
                if (child == null) return;
                // the page keeps its link to the new window (sign-in pop-ups need that)
                var deferral = e.GetDeferral();
                child.WhenReady(delegate (CoreWebView2 c)
                {
                    try { e.NewWindow = c; e.Handled = true; } catch (Exception ex) { Program.Log(ex); c.Navigate(e.Uri); }
                    deferral.Complete();
                });
            };
            var ready = whenReady; whenReady = null;
            if (ready != null) ready(core);
            else if (!string.IsNullOrEmpty(startUrl)) core.Navigate(startUrl);
            Raise();
        }

        void WhenReady(Action<CoreWebView2> a)
        {
            startUrl = null;
            if (core != null) a(core); else whenReady = a;
        }

        void Raise() { if (Changed != null) Changed(this, EventArgs.Empty); }

        public Control View { get { return view; } }
        public string Url { get { return core != null ? core.Source : startUrl ?? ""; } }
        public string Title { get { return core != null ? core.DocumentTitle : ""; } }
        public bool CanBack { get { return core != null && core.CanGoBack; } }
        public bool CanForward { get { return core != null && core.CanGoForward; } }
        public bool Loading { get { return loading; } }
        public int Progress { get { return progress; } }
        public string StatusText { get { return status; } }
        public bool FullScreen { get { return fullScreen; } }
        public string Error { get { return error; } }
        public double Zoom { get { return view.ZoomFactor; } set { view.ZoomFactor = value; } }
        public string Version { get { try { return environment != null && environment.IsCompleted ? environment.Result.BrowserVersionString : ""; } catch { return ""; } } }

        public void Navigate(string url)
        {
            if (core == null) { startUrl = url; return; }
            try { core.Navigate(url); }
            catch (ArgumentException) { status = "The address isn't valid: " + url; Raise(); }
        }
        public void Back() { if (CanBack) core.GoBack(); }
        public void Forward() { if (CanForward) core.GoForward(); }
        public void Stop() { if (core != null) core.Stop(); loading = false; progress = 0; Raise(); }
        public void Reload() { if (core != null) core.Reload(); }
        public void Print() { if (core != null) try { core.ShowPrintUI(CoreWebView2PrintDialogKind.System); } catch (Exception ex) { Program.Log(ex); } }
        public async void SaveAs() { if (core != null) try { await core.ShowSaveAsUIAsync(); } catch (Exception ex) { Program.Log(ex); } }
        public void DevTools() { if (core != null && core.Settings.AreDevToolsEnabled) core.OpenDevToolsWindow(); }
        public void Command(string keys) { view.Focus(); SendKeys.Send(keys); }

        public async void GetSource(Action<string> done)
        {
            if (core == null) return;
            try { done(Json.Unquote(await core.ExecuteScriptAsync("document.documentElement.outerHTML"))); }
            catch (Exception ex) { Program.Log(ex); }
        }

        public async void Clear(string what, Action done)
        {
            if (core == null) { if (done != null) done(); return; }
            CoreWebView2BrowsingDataKinds kinds =
                what == "history" ? CoreWebView2BrowsingDataKinds.BrowsingHistory | CoreWebView2BrowsingDataKinds.DownloadHistory :
                what == "cookies" ? CoreWebView2BrowsingDataKinds.Cookies | CoreWebView2BrowsingDataKinds.AllDomStorage :
                CoreWebView2BrowsingDataKinds.DiskCache | CoreWebView2BrowsingDataKinds.CacheStorage;
            try { await core.Profile.ClearBrowsingDataAsync(kinds); } catch (Exception ex) { Program.Log(ex); }
            if (done != null) done();
        }

        public void Dispose() { try { view.Dispose(); } catch { } }
    }

    /// <summary>Reads the JSON string that ExecuteScriptAsync returns.</summary>
    internal static class Json
    {
        public static string Unquote(string s)
        {
            if (string.IsNullOrEmpty(s) || s == "null") return "";
            if (s[0] != '"') return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 1; i < s.Length - 1; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length - 1) { sb.Append(c); continue; }
                char n = s[++i];
                switch (n)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 < s.Length) { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                        break;
                    default: sb.Append(n); break;
                }
            }
            return sb.ToString();
        }
    }
}
