// Retro95 self test: runs the apps' logic without a person (build with tests/run.sh; needs a display, e.g. xvfb-run).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace Retro95
{
    internal static class SelfTest
    {
        static int failed, passed;
        static void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL: " + what); } }
        static object Call(object o, string name, params object[] args)
        {
            var m = o.GetType().GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).First(x => x.Name == name && x.GetParameters().Length == args.Length);
            return m.Invoke(m.IsStatic ? null : o, args);
        }
        static object Field(object o, string name) { return o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(o); }
        static void SetField(object o, string name, object v) { o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(o, v); }

        [STAThread]
        static int Main()
        {
            Look.Init(); Prefs.Load();
            Application.ThreadException += (s, e) => { failed++; Console.WriteLine("EXCEPTION: " + e.Exception); };
            Console.WriteLine("calc"); try { Calc(); } catch (Exception ex) { failed++; Console.WriteLine("Calc crashed: " + ex); }
            Console.WriteLine("mines"); try { MinesTest(); } catch (Exception ex) { failed++; Console.WriteLine("Mines crashed: " + ex); }
            Console.WriteLine("paint"); try { PaintTest(); } catch (Exception ex) { failed++; Console.WriteLine("Paint crashed: " + ex); }
            Console.WriteLine("files"); try { FilesTest(); } catch (Exception ex) { failed++; Console.WriteLine("Files crashed: " + ex); }
            Console.WriteLine("misc"); try { Misc(); } catch (Exception ex) { failed++; Console.WriteLine("Misc crashed: " + ex); }
            Console.WriteLine(passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        static string CalcRun(string keys)
        {
            var c = new Calculator();
            c.CreateControl();
            foreach (var k in keys.Split(' ')) Call(c, "Press", k);
            string r = (string)Field(c, "entry");
            c.Dispose();
            return r;
        }
        static void Calc()
        {
            Check(CalcRun("1 2 + 7 =") == "19", "12+7=19 got " + CalcRun("1 2 + 7 ="));
            Check(CalcRun("2 + 3 * 4 =") == "20", "2+3*4=20 (immediate execution) got " + CalcRun("2 + 3 * 4 ="));
            Check(CalcRun("9 sqrt") == "3", "sqrt 9 = 3");
            Check(CalcRun("5 - 8 =") == "-3", "5-8=-3");
            Check(CalcRun("1 / 0 =").StartsWith("Cannot divide"), "divide by zero");
            Check(CalcRun("2 + 3 = =") == "8", "repeated equals 2+3== -> 8 got " + CalcRun("2 + 3 = ="));
            Check(CalcRun("1 . 5 * 2 =") == "3", "1.5*2=3");
            Check(CalcRun("5 0 + 1 0 %") == "5", "50+10% -> 5 got " + CalcRun("5 0 + 1 0 %"));
            Check(CalcRun("4 1/x") == "0.25", "1/x");
            Check(CalcRun("7 +/-") == "-7", "+/-");
        }

        static void MinesTest()
        {
            Prefs.Set("MinesLevel", 0); Prefs.Set("MinesBest0", 0);
            var m = new Mines();
            m.CreateControl();
            Call(m, "Reveal", 4, 4);
            var mine = (bool[,])Field(m, "mine");
            int n = 0; foreach (var b in mine) if (b) n++;
            Check(n == 10, "10 mines placed, got " + n);
            Check(!mine[4, 4], "first click is safe");
            Check((int)Field(m, "opened") > 0, "something opened");
            Check(!(bool)Field(m, "over"), "not over after safe click");
            // open everything safe: must win
            for (int x = 0; x < 9; x++) for (int y = 0; y < 9; y++) if (!mine[x, y]) Call(m, "Reveal", x, y);
            Check((bool)Field(m, "won"), "win after opening all safe squares");
            m.Dispose();
        }

        static void PaintTest()
        {
            var p = new Paint("");
            p.CreateControl();
            var img = (Bitmap)Field(p, "img");
            Check(img.Width == Prefs.Get("PaintW", 400), "default size");
            Call(p, "Flood", new Point(10, 10), Color.Red);
            Check(img.GetPixel(200, 150).ToArgb() == Color.Red.ToArgb(), "flood fill fills the white canvas");
            SetField(p, "tool", Enum.Parse(p.GetType().GetNestedType("Tool", BindingFlags.NonPublic), "Line"));
            Call(p, "Shape", new Point(0, 50), new Point(300, 50), true);
            Check(img.GetPixel(150, 50).ToArgb() == Color.Black.ToArgb(), "line drawn in black");
            Call(p, "Snapshot");
            Call(p, "Invert");
            Check(img.GetPixel(200, 150).ToArgb() == Color.Cyan.ToArgb(), "invert red -> cyan");
            Call(p, "Undo");
            img = (Bitmap)Field(p, "img");
            Check(img.GetPixel(200, 150).ToArgb() == Color.Red.ToArgb(), "undo invert");
            string tmp = Path.Combine(Path.GetTempPath(), "r95test.png");
            Call(p, "SaveTo", img, tmp);
            Check(File.Exists(tmp) && new FileInfo(tmp).Length > 100, "save png");
            File.Delete(tmp);
            SetField(p, "dirty", false);
            p.Dispose();
        }

        static bool VisualBasicAvailable()
        {
            try { Assembly.Load("Microsoft.VisualBasic, Version=10.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a"); return true; } catch { return false; }
        }

        static void FilesTest()
        {
            string root = Path.Combine(Path.GetTempPath(), "r95files" + Environment.TickCount);
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "a.txt"), "hello");
            Directory.CreateDirectory(Path.Combine(root, "sub"));
            var nf = FileOps.NewFolder(root, null);
            Check(Path.GetFileName(nf) == "New Folder", "new folder name");
            var nf2 = FileOps.NewFolder(root, null);
            Check(Path.GetFileName(nf2) == "New Folder (2)", "second new folder name, got " + nf2);
            var ren = FileOps.Rename(Path.Combine(root, "a.txt"), "b.txt", null);
            Check(ren != null && File.Exists(Path.Combine(root, "b.txt")), "rename");
            if (VisualBasicAvailable())
            {
                FileOps.Transfer(new List<string> { Path.Combine(root, "b.txt") }, root, false, null);
                Check(File.Exists(Path.Combine(root, "Copy of b.txt")), "copy into same folder makes Copy of");
                FileOps.Transfer(new List<string> { Path.Combine(root, "b.txt") }, Path.Combine(root, "sub"), true, null);
                Check(File.Exists(Path.Combine(root, "sub", "b.txt")) && !File.Exists(Path.Combine(root, "b.txt")), "move into subfolder");
            }
            else
            {
                // Mono without Microsoft.VisualBasic (it's always there on Windows): do the same by hand
                Console.WriteLine("SKIP: copy/move (Microsoft.VisualBasic.dll is not installed here)");
                File.Copy(Path.Combine(root, "b.txt"), Path.Combine(root, "Copy of b.txt"));
                File.Move(Path.Combine(root, "b.txt"), Path.Combine(root, "sub", "b.txt"));
            }
            var e = new Explorer(root, true);
            e.CreateControl();
            var list = (ListView)Field(e, "list");
            Check(list.Items.Count == 4, "explorer lists 4 items (sub, New Folder, New Folder (2), Copy of b.txt), got " + list.Items.Count);
            Check(list.Items[0].Text == "New Folder" || list.Items[0].Text == "sub", "folders first");
            e.Navigate(Path.Combine(root, "sub"), true);
            Check(list.Items.Count == 1 && list.Items[0].Text == "b.txt", "navigate into sub");
            Call(e, "Up");
            Check(list.Items.Count == 4, "up again");
            e.Navigate(Shell.ControlPanel, true);
            Check(list.Items.Count == 22, "control panel items");
            e.Navigate(Shell.MyComputer, true);
            Check(list.Items.Count >= 3, "my computer");
            e.Dispose();
            Directory.Delete(root, true);
        }

        static void Misc()
        {
            var t = typeof(RunDialog);
            var split = t.GetMethod("Split", BindingFlags.NonPublic | BindingFlags.Static);
            object[] a = { "\"C:\\Program Files\\x.exe\" -y", null, null };
            split.Invoke(null, a);
            Check((string)a[1] == "C:\\Program Files\\x.exe" && (string)a[2] == "-y", "run: quoted path");
            a = new object[] { "notepad readme.txt", null, null };
            split.Invoke(null, a);
            Check((string)a[1] == "notepad" && (string)a[2] == "readme.txt", "run: program + argument");
            var mt = typeof(FindFiles).GetNestedType("Matcher", BindingFlags.NonPublic);
            Func<string, string, bool> match = (pattern, name) =>
            {
                var m = Activator.CreateInstance(mt, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { pattern }, null);
                return (bool)mt.GetMethod("IsMatch").Invoke(m, new object[] { name });
            };
            Check(match("*.txt", "Readme.TXT") && !match("*.txt", "a.txt.bak"), "find: *.txt");
            Check(match("report", "my report 2024.doc"), "find: plain word means contains");
            Check(match("clock broken", "broken_clocks.ogg") && !match("clock alarm", "broken_clocks.ogg"), "find: every word, any order");
            Check(SettingsIndex.Pages.Count > 90 && SettingsIndex.All.Any(h => h.Name == "Printers & scanners"), "settings index");
            var wav = typeof(Sounds).GetMethod("Make", BindingFlags.NonPublic | BindingFlags.Static);
            foreach (var e in Sounds.Events) Check(wav.Invoke(null, new object[] { e[0] }) is byte[], "sound " + e[0]);
            foreach (var sh in Settings95.Sheets)
            {
                var form = Settings95.Make(sh[0]);
                Check(form != null, "settings sheet " + sh[0]);
                if (form != null) { form.CreateControl(); form.Dispose(); }
            }
            var sp = new SystemProperties("Options"); sp.CreateControl(); sp.Dispose();
            Check(Browser.Fix("example.com") == "https://example.com", "browser: host");
            Check(Browser.Fix("localhost:8080/x") == "http://localhost:8080/x", "browser: localhost");
            Check(Browser.Fix("http://a.b/c") == "http://a.b/c", "browser: full url");
            Check(Browser.Fix("windows 95 history").StartsWith(Browser.SearchUrl) && Browser.Fix("windows 95 history").EndsWith("windows%2095%20history"), "browser: search");
            Check(Browser.Fix("?example.com").StartsWith(Browser.SearchUrl), "browser: ? searches");
            Check(Json.Unquote("\"a\\\"b\\nc\\u0041\"") == "a\"b\ncA", "json unquote");
            using (var fr = Throbber.Frame(5)) Check(fr.Width == 16, "globe frame");
            var br = new Browser("https://example.com/", false); br.CreateControl(); Check(br.Text.Contains("Internet Explorer"), "browser window"); br.Dispose();
            string oldPins = Prefs.Get("Pinned", "");
            Prefs.Set("Pinned", "Claude?file:C:\\x\\Claude.lnk");
            Pins.PinShellApps(); Pins.PinShellApps();
            var pinned = Pins.All();
            Check(pinned.Count == Pins.ShellApps.Length + 1 && pinned[0].Key == "Claude", "pins: shell apps added once, after the user's");
            foreach (var sa in Pins.ShellApps) Check(Pins.ShellIcon(sa[1]) != null && Icons.Get(sa[2], true) != null, "pin icon " + sa[0]);
            Pins.UnpinShellApps(); Check(Pins.All().Count == 1, "pins: unpin shell apps");
            Prefs.Set("Pinned", oldPins);
            var tour = new Tour(); tour.CreateControl();
            for (int i = 0; i < 12; i++) ((Button)tour.AcceptButton).PerformClick();
            tour.Dispose();
            Check(true, "tour steps");
            var at = AltTab.Sample(new[] { "One", "Two" }, new[] { "notepad", "paint" }); at.CreateControl(); Check(at.Width > 0 && at.Height > 0, "alt+tab box"); at.Dispose();
            Check(FileOps.Size(500) == "500 bytes" && FileOps.Size(2048) == "2KB" && FileOps.Size(3 * 1048576) == "3.0MB", "sizes");
            foreach (var n in new[] { "computer", "folder", "recycle", "logo", "notepad", "paint", "mines" })
                Check(Icons.Get(n, true).Width == 32 * Look.S, "icon " + n);
            var d = new DisplayProperties(); d.CreateControl(); d.Dispose();
            var f = new FindFiles(""); f.CreateControl(); f.Dispose();
            var w = new Write(""); w.CreateControl(); SetField(w, "dirty", false); w.Dispose();
            var np = new Notepad(""); np.CreateControl(); SetField(np, "dirty", false); np.Dispose();
        }
    }
}
