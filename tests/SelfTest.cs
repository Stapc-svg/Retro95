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
            Check(list.Items.Count == 23, "control panel items");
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
            foreach (var e in Sounds.Events) Check(wav.Invoke(null, new object[] { e[0], "classic" }) is byte[], "sound " + e[0]);
            foreach (var st in Sounds.Styles)
            {
                var b = wav.Invoke(null, new object[] { "ding", st }) as byte[];
                Check(b != null && b.Length > 1000, "sound style " + st);
            }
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

            // 16-color icons: only VGA colors, and pixels either fully there or fully see-through
            using (var src = new Bitmap(48, 48))
            {
                using (var g = Graphics.FromImage(src))
                using (var lg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 48, 48), Color.FromArgb(200, 30, 90), Color.FromArgb(40, 160, 220), 45f))
                { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.FillEllipse(lg, 2, 2, 44, 44); }
                string oldEra = Prefs.Get("RetroIcons", "");
                Prefs.Set("RetroIcons", true);
                using (var era = Icons.Era(src, 16))
                {
                    Check(era.Width == 16 * Look.S, "era icon size");
                    bool ok = true, some = false;
                    for (int y = 0; y < era.Height; y++) for (int x = 0; x < era.Width; x++)
                    {
                        var c = era.GetPixel(x, y);
                        if (c.A != 0 && c.A != 255) ok = false;
                        if (c.A == 255) { some = true; if (!Icons.InPalette(c)) ok = false; }
                    }
                    Check(ok && some, "era icon: 1995 palette, hard edges");
                }
                Prefs.Set("RetroIcons", oldEra);
            }

            // stacked taskbar buttons: a program's windows share one button named after the program
            Check(TaskGroups.Name("x", new List<string> { "Shot 1 - Screenshot", "Shot 2 - Screenshot" }) == "Screenshot", "stack name: common title end");
            Check(TaskGroups.Name("Retro95:notepad", new List<string> { "a.txt", "b.txt" }) == "Notepad", "stack name: Retro95 program");
            Check(TaskGroups.Name("pid:1", new List<string> { "First", "Second" }) == "First", "stack name: first title");
            using (var bar = new Taskbar(null))
            {
                bool oldGroup = Prefs.Get("GroupButtons", true);
                Prefs.Set("GroupButtons", true);
                bar.FakeTasks("A - One|one", "B - Two|two", "C - Two|two", "D|four");
                Check(bar.ButtonCount == 3, "stack: two windows of one program make one button");
                Prefs.Set("GroupButtons", false);
                bar.FakeTasks("A - One|one", "B - Two|two", "C - Two|two", "D|four");
                Check(bar.ButtonCount == 4, "stack: off gives one button a window");
                Prefs.Set("GroupButtons", oldGroup);
            }

            // the 1995 volume bar, and Windows' own 1995 sounds (only on Windows)
            VolumeBar.Show(0.5f, false);
            VolumeBar.Show(0.2f, true);
            Check(true, "volume bar opens");
            if (!Native.IsWindows) Check(Sounds.WindowsSound("ding") == null, "no Windows sounds off Windows");

            // the 3D mouse picture: the main button is dark, on the correct side
            using (var m = Art.MouseBitmap(40, 70, 8, false))
            {
                bool leftDark = false, rightDark = false;
                for (int y = 8; y < 30; y++) { var pl = m.GetPixel(12, y); var pr = m.GetPixel(27, y); if (pl.R == 0 && pl.G == 0 && pl.B > 0) leftDark = true; if (pr.R == 0 && pr.G == 0 && pr.B > 0) rightDark = true; }
                Check(leftDark && !rightDark, "3D mouse: right-handed shows the left button dark");
            }

            // notifications: kept, counted, cleared, and read back with tabs and new lines intact
            Notices.Clear();
            Notices.Add(null, "Title\twith tab", "Line one\nLine two", 2);
            Notices.Add(null, "", "No title", 1);
            Check(Notices.All.Count == 2 && Notices.Unseen == 2 && Notices.All[0].Title == "Message", "notifications: newest first, untitled gets a title");
            var nf = typeof(Notices).GetField("all", BindingFlags.NonPublic | BindingFlags.Static);
            nf.SetValue(null, null);     // forget, so the next read comes from the file
            Check(Notices.All.Count == 2 && Notices.All[1].Text == "Line one\nLine two" && Notices.All[1].Title == "Title\twith tab" && Notices.All[1].Kind == 2, "notifications: saved and read back");
            Notices.Seen();
            Check(Notices.Unseen == 0, "notifications: opening the list marks them seen");
            Notices.Clear();
            Check(Notices.All.Count == 0, "notifications: Clear All");
            VolumeBar.ShowBrightness(55);
            Check(true, "brightness bar opens");

            // the XP- and 7-style themes switch the whole look, and the standard theme switches it back
            string oldTheme = Prefs.Get("Theme", "standard"), oldScheme2 = Prefs.Get("Scheme", ""), oldSkin = Prefs.Get("Skin", "95"), oldWall = Prefs.Get("Wallpaper", "");
            var keep = new Themes.Parts { Wallpaper = false, Sounds = false, Pointers = false };
            Themes.Apply(Themes.Find("xp"), keep);
            Check(Skin.XP && Look.Face.ToArgb() == Color.FromArgb(236, 233, 216).ToArgb(), "theme: XP style");
            using (var bmp = new Bitmap(60, 20)) using (var g = Graphics.FromImage(bmp)) { Look.FillTitle(g, new Rectangle(0, 0, 60, 20), true); Check(bmp.GetPixel(30, 10).B > 150, "theme: XP-style title bar is blue"); }
            Themes.Apply(Themes.Find("seven"), keep);
            Check(Skin.Seven && Look.TitleText(true).ToArgb() == Color.Black.ToArgb(), "theme: 7 style");
            using (var hill = Themes.Wallpaper(Themes.Find("xp"), 64, 40)) Check(hill != null && hill.GetPixel(32, 38).G > hill.GetPixel(32, 38).B, "theme: XP-style wallpaper has its green hill");
            Themes.Apply(Themes.Find("standard"), keep);
            Check(!Skin.Modern, "theme: back to 1995");
            Prefs.Set("Theme", oldTheme); Prefs.Set("Scheme", oldScheme2); Prefs.Set("Skin", oldSkin); Prefs.Set("Wallpaper", oldWall);
            Look.LoadScheme();

            // pixel pointers: a real .cur file with 5 sizes and the hot spot where it belongs
            foreach (var n in PixelCursors.Names)
            {
                var art = PixelCursors.Make(n);
                byte[] cur = PixelCursors.CurFile(art, Color.White);
                Check(cur.Length > 100 && cur[2] == 2 && cur[4] == 5, "cursor file " + n);
                bool any = false;
                for (int y = 0; y < art.H; y++) for (int x = 0; x < art.W; x++) if (art.Cells[x, y] != '.') any = true;
                Check(any && art.Cells[art.HotX, art.HotY] != '.' || n == "Crosshair" || n == "No", "cursor art " + n);
            }
            Check(BitConverter.ToInt16(PixelCursors.CurFile(PixelCursors.Make("Wait"), Color.White), 6 + 16 * 2 + 4) == 11, "hourglass hot spot at 2x");
            var mouse = Settings95.Make("mouse/Pointers"); mouse.CreateControl(); mouse.Dispose();

            // desktop themes: every wallpaper draws, every scheme reads back
            foreach (var th in Themes.All)
            {
                using (var b = Themes.Wallpaper(th, 160, 100)) Check(th.Paint == null ? b == null : b != null && b.Width >= 150, "theme wallpaper " + th.Id);
                if (th.Colors != null)
                {
                    string oldScheme = Prefs.Get("Scheme", "");
                    Prefs.Set("Scheme", Look.SchemeText(th.Colors[0], th.Colors[1], th.Colors[2], th.Colors[3], th.Colors[4], th.Colors[5], th.Colors[6], th.Colors[7]));
                    Look.LoadScheme();
                    Check(Look.Face.ToArgb() == th.Colors[0].ToArgb() && Look.Navy.ToArgb() == th.Colors[3].ToArgb() && Look.TitleOffText.ToArgb() == th.Colors[7].ToArgb(), "theme colors " + th.Id);
                    Prefs.Set("Scheme", oldScheme); Look.LoadScheme();
                }
            }
            Check(Look.Face.ToArgb() == Color.FromArgb(192, 192, 192).ToArgb(), "standard colors back");
            var dt = new DesktopThemes(); dt.CreateControl(); dt.Dispose();

            // log off and favorites are in the Start menu; the taskbar grows by whole rows
            var sm = new StartMenu(null);
            var texts = sm.Items.Cast<ToolStripItem>().Select(i => i.Text.Replace("&", "")).ToList();
            Check(texts.Any(x => x.StartsWith("Log Off")) && texts.Contains("Favorites"), "start menu: log off and favorites");
            sm.Dispose();
            string oldRows = Prefs.Get("TaskbarRows", "");
            foreach (int rows in new[] { 1, 2, 4, 9 })
            {
                Prefs.Set("TaskbarRows", rows);
                Check(Prefs.Get("TaskbarRows", 0) == rows, "rows saved");
                int want = Look.P(4 + 24 * Math.Min(4, rows));
                var tb = (Taskbar)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Taskbar));
                Check(tb.BarHeight == want, "taskbar height for " + rows + " rows");
            }
            Prefs.Set("TaskbarRows", oldRows);

            // a resizable window's status bar has the size grip; a dialog's doesn't
            var npw = new Notepad(""); npw.CreateControl();
            Check(npw.GripZone.Width > 0, "window has a grip zone");
            npw.Dispose();

            // the 1995 slider keeps its value between its ends
            var sl = new Slider95 { Minimum = 0, Maximum = 10 };
            sl.Value = 25; Check(sl.Value == 10, "slider: top end");
            sl.Value = -3; Check(sl.Value == 0, "slider: bottom end");
            sl.Maximum = 4; sl.Value = 3; sl.Minimum = 5; Check(sl.Value == 5 && sl.Maximum >= 5, "slider: new ends move the value");

            // Sound Recorder's sound and its effects
            var wv = new Wave { Rate = 8000, Samples = new short[8000] };
            for (int i = 0; i < wv.Samples.Length; i++) wv.Samples[i] = (short)(Math.Sin(i * 0.1) * 8000);
            string wavFile = Path.Combine(Path.GetTempPath(), "retro95-selftest.wav");
            File.WriteAllBytes(wavFile, wv.ToWav());
            var back = Wave.Load(wavFile);
            Check(back.Rate == 8000 && back.Samples.Length == 8000 && back.Samples[123] == wv.Samples[123], "wave: save and load");
            File.Delete(wavFile);
            var w2 = new Wave { Rate = 8000, Samples = (short[])wv.Samples.Clone() };
            w2.Volume(1.25); Check(Math.Abs(w2.Samples[16] - wv.Samples[16] * 1.25) <= 1, "wave: louder");
            w2.Faster(); Check(w2.Samples.Length == 4000, "wave: faster halves the length");
            w2.Slower(); Check(w2.Samples.Length == 8000, "wave: slower doubles it");
            w2.Echo(); Check(w2.Samples.Length == 9000, "wave: echo adds an eighth of a second");
            var w3 = new Wave { Rate = 8000, Samples = new short[] { 1, 2, 3, 4 } };
            w3.Reverse(); Check(w3.Samples[0] == 4 && w3.Samples[3] == 1, "wave: reverse");
            w3.Insert(new Wave { Rate = 8000, Samples = new short[] { 9, 9 } }, 1); Check(w3.Samples.Length == 6 && w3.Samples[1] == 9 && w3.Samples[3] == 3, "wave: insert");
            w3.Mix(new Wave { Rate = 4000, Samples = new short[] { 10 } }, 5); Check(w3.Samples.Length == 7 && w3.Samples[5] == 11, "wave: mix (another rate)");
            w3.DeleteBefore(2); Check(w3.Samples.Length == 5 && w3.Samples[0] == 9, "wave: delete before");
            w3.DeleteAfter(2); Check(w3.Samples.Length == 2, "wave: delete after");

            // the new programs and windows open
            var mp = new MediaPlayer(""); mp.CreateControl(); Check(mp.Text == "Media Player", "media player"); mp.Dispose();
            var sr = new SoundRecorder(""); sr.CreateControl(); Check(sr.Text.EndsWith("Sound Recorder"), "sound recorder"); SetField(sr, "dirty", false); sr.Dispose();
            var wp = new Write(""); wp.CreateControl(); Check(wp.Text == "Document - WordPad", "wordpad title"); SetField(wp, "dirty", false); wp.Dispose();
            var ck = new CalcKey("MC", Color.Red); Check(ck.ForeColor == Color.Red && ck.Text == "MC", "calculator key keeps its color"); ck.Dispose();
            var fb = new FileBox(new OpenFile95 { Filter = "Text (*.txt)|*.txt|All Files (*.*)|*.*" }); fb.CreateControl(); Check(fb.Text == "Open", "open dialog"); fb.Dispose();
            var sv = new FileBox(new SaveFile95 { Filter = "Text (*.txt)|*.txt" }); sv.CreateControl(); Check(sv.Text == "Save As", "save dialog"); sv.Dispose();
            var dp = new DisplayProperties(); dp.CreateControl();
            var dpTabs = dp.Controls.OfType<TabControl>().First();
            Check(dpTabs.TabPages.Cast<TabPage>().Select(tp => tp.Text).SequenceEqual(new[] { "Background", "Screen Saver", "Appearance", "Plus!", "Settings" }), "display properties tabs (with Plus!)");
            dp.Dispose();
            var box = LogonScreen.MakeBox(); box.CreateControl();
            Check(box.Text == "Welcome to Windows" && box.Controls["user"] != null && ((TextBox)box.Controls["pass"]).PasswordChar == '*', "log-on box");
            box.Dispose();
            if (!Native.IsWindows) Check(LogonScreen.Check("x", "y") == -1, "log-on check needs Windows");
            using (var clouds = ShutdownScreen.Paint(640, 480)) Check(clouds.Width == 640 && clouds.GetPixel(5, 5).B > clouds.GetPixel(5, 5).R, "shut-down screen: blue sky");
            foreach (var n in new[] { "mplayer", "sndrec", "book", "bookopen", "helppage", "lock", "preview" }) Check(Icons.Get(n, false) != null, "icon " + n);

            // Start > Programs > Retro95 holds every Retro95 program; Lock Computer is in the Start menu
            var sm2 = new StartMenu(null);
            var root = new ToolStripMenuItem("Programs");
            typeof(StartMenu).GetMethod("FillPrograms", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(sm2, new object[] { root });
            var folder = root.DropDownItems.OfType<ToolStripMenuItem>().FirstOrDefault(i => i.Text.Replace("&", "") == "Retro95");
            Check(folder != null && folder.DropDownItems.Count == Pins.ShellApps.Length && root.DropDownItems.IndexOf(folder) == 0, "start menu: Retro95 folder first, with all its programs");
            Check(sm2.Items.Cast<ToolStripItem>().Any(i => i.Text.Replace("&", "").StartsWith("Lock Computer")), "start menu: lock computer");
            sm2.Dispose();
        }
    }
}
