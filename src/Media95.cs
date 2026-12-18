// Retro95 - Media Player and Sound Recorder, the 1995 way. Both use Windows' MCI ("Media Control Interface"),
// which still plays sound and video files and records from the microphone in Windows 11.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Retro95
{
    /// <summary>Sends MCI command strings ("open", "play", "status ... position"...).</summary>
    internal static class Mci
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int mciSendStringW(string cmd, StringBuilder ret, int len, IntPtr callback);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern bool mciGetErrorStringW(int err, StringBuilder text, int len);
        public static string LastError = "";

        public static string Send(string cmd)
        {
            if (!Native.IsWindows) { LastError = "Media needs Windows."; return null; }
            var sb = new StringBuilder(256);
            int r;
            try { r = mciSendStringW(cmd, sb, sb.Capacity, IntPtr.Zero); }
            catch (Exception ex) { LastError = ex.Message; return null; }
            if (r != 0)
            {
                var e = new StringBuilder(256);
                try { mciGetErrorStringW(r, e, e.Capacity); } catch { }
                LastError = e.ToString();
                return null;
            }
            return sb.ToString();
        }
        public static long Number(string cmd) { long v; var s = Send(cmd); return s != null && long.TryParse(s.Trim(), out v) ? v : -1; }
    }

    /// <summary>A Media Player or Sound Recorder button: raised grey with a black picture.</summary>
    internal class MediaButton : Control
    {
        public string Glyph;
        bool down, inside;
        public MediaButton(string glyph, string tip)
        {
            Glyph = glyph;
            Size = new Size(Look.P(25), Look.P(23));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.Selectable, false);
            if (tip != null) new ToolTip().SetToolTip(this, tip);
        }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width, Height);
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
            bool p = down && inside;
            if (p) Look.Pressed(g, r, Look.S); else Look.Raised(g, r);
            int o = p ? Look.S : 0;
            if (Enabled) Draw(g, Glyph, Width / 2 + o, Height / 2 + o, Color.Black);
            else { Draw(g, Glyph, Width / 2 + Look.S, Height / 2 + Look.S, Color.White); Draw(g, Glyph, Width / 2, Height / 2, Look.Shadow); }
        }
        /// <summary>Draws one of the pictures, centered on (cx, cy).</summary>
        public static void Draw(Graphics g, string glyph, int cx, int cy, Color c)
        {
            int s = Look.S;
            using (var b = new SolidBrush(glyph == "record" && c == Color.Black ? Color.Red : c))
            {
                Action<int, int, int, bool> tri = (x, w, h, right) =>
                {
                    // a solid triangle w wide, h tall, its left edge at x, pointing right (or left)
                    for (int i = 0; i < w; i++)
                    {
                        int hh = h - 2 * i * h / (2 * w) * 2 / 2; hh = Math.Max(1, h - i * h / w);
                        int col = right ? x + i : x + w - 1 - i;
                        g.FillRectangle(b, col * s + cx, cy - hh * s / 2, s, hh * s);
                    }
                };
                switch (glyph)
                {
                    case "play": tri(-3, 7, 13, true); break;
                    case "pause": g.FillRectangle(b, cx - 4 * s, cy - 5 * s, 3 * s, 10 * s); g.FillRectangle(b, cx + s, cy - 5 * s, 3 * s, 10 * s); break;
                    case "stop": g.FillRectangle(b, cx - 4 * s, cy - 4 * s, 9 * s, 9 * s); break;
                    case "eject": tri(-5, 0, 0, true); for (int i = 0; i < 5; i++) g.FillRectangle(b, cx - i * s, cy - 5 * s + i * s, (2 * i + 1) * s, s); g.FillRectangle(b, cx - 4 * s, cy + 2 * s, 9 * s, 2 * s); break;
                    case "rew": tri(-6, 6, 11, false); tri(0, 6, 11, false); break;
                    case "ffwd": tri(-6, 6, 11, true); tri(0, 6, 11, true); break;
                    case "prev": g.FillRectangle(b, cx - 7 * s, cy - 5 * s, 2 * s, 11 * s); tri(-5, 6, 11, false); tri(1, 6, 11, false); break;
                    case "next": tri(-7, 6, 11, true); tri(-1, 6, 11, true); g.FillRectangle(b, cx + 5 * s, cy - 5 * s, 2 * s, 11 * s); break;
                    case "markin": g.FillRectangle(b, cx - 4 * s, cy - 5 * s, 2 * s, 11 * s); tri(-1, 5, 9, true); g.FillRectangle(b, cx - 4 * s, cy + 5 * s, 9 * s, s); break;
                    case "markout": g.FillRectangle(b, cx + 3 * s, cy - 5 * s, 2 * s, 11 * s); tri(-3, 5, 9, false); g.FillRectangle(b, cx - 4 * s, cy + 5 * s, 9 * s, s); break;
                    case "record":
                        using (var p = new GraphicsPath()) { p.AddEllipse(cx - 5 * s, cy - 5 * s, 10 * s, 10 * s); g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(b, p); g.SmoothingMode = SmoothingMode.None; }
                        break;
                    case "left": tri(-2, 3, 5, false); break;
                    case "right": tri(-1, 3, 5, true); break;
                }
            }
        }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { down = inside = true; Capture = true; Invalidate(); } }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (!down) return; bool i = ClientRectangle.Contains(e.Location); if (i != inside) { inside = i; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { bool fire = down && inside; down = false; Capture = false; Invalidate(); base.OnMouseUp(e); if (fire) OnClick(EventArgs.Empty); }
        protected override void OnClick(EventArgs e) { if (!ClientRectangle.Contains(PointToClient(Cursor.Position))) return; base.OnClick(e); }
    }

    // ================= Media Player =================
    internal class MediaPlayer : Window95
    {
        const string Alias = "retro95media";
        readonly Slider95 track;
        readonly Panel video;
        readonly Label scale;
        readonly MediaButton play, stop, eject;
        readonly Timer timer = new Timer { Interval = 200 };
        readonly ToolStripMenuItem repeat, timeScale, trackScale;
        string file;
        bool open, isVideo;
        long length;
        Size videoSize;
        int baseInner;

        public MediaPlayer(string path)
        {
            Text = "Media Player";
            IconName = "mplayer";
            HasMaximize = false;
            ShowInTaskbar = true;
            var menu = MakeMenu(this);
            AddMenu(menu, "&File",
                Item("&Open...", Keys.Control | Keys.O, delegate { Open(""); }),
                Item("&Close", Keys.None, delegate { CloseMedia(); }),
                new ToolStripSeparator(),
                Item("E&xit", Keys.None, delegate { Close(); }));
            repeat = Item("Auto &Repeat", Keys.None, delegate { repeat.Checked = !repeat.Checked; Prefs.Set("MediaRepeat", repeat.Checked); });
            repeat.Checked = Prefs.Get("MediaRepeat", false);
            AddMenu(menu, "&Edit",
                Item("&Copy Object", Keys.Control | Keys.C, delegate { if (file != null) { var sc = new System.Collections.Specialized.StringCollection(); sc.Add(file); Clipboard.SetFileDropList(sc); } }),
                new ToolStripSeparator(),
                repeat,
                Item("&Selection...", Keys.None, delegate { Selection(); }));
            AddMenu(menu, "&Device",
                Item("&1 Video for Windows...", Keys.None, delegate { Open("video"); }),
                Item("&2 Sound...", Keys.None, delegate { Open("sound"); }),
                Item("&3 MIDI Sequencer...", Keys.None, delegate { Open("midi"); }),
                new ToolStripSeparator(),
                Item("&Properties", Keys.None, delegate { Properties(); }),
                Item("&Volume Control", Keys.None, delegate { Shell.RunApp("volume", ""); }));
            timeScale = Item("&Time", Keys.None, delegate { SetScale(false); });
            trackScale = Item("T&racks", Keys.None, delegate { SetScale(true); });
            timeScale.Checked = true;
            AddMenu(menu, "&Scale", timeScale, trackScale);
            AddMenu(menu, "&Help",
                Item("&Help Topics", Keys.None, delegate { Dialogs.HelpTopics(this); }),
                new ToolStripSeparator(),
                Item("&About Media Player", Keys.None, delegate { Dialogs.About(this); }));
            Controls.Add(menu);

            int W = Look.P(400);
            var inner = Inner;
            int top = inner.Y + menu.Height;
            video = new Panel { BackColor = Color.Black, Location = new Point(inner.X + Look.P(6), top + Look.P(6)), Size = new Size(W - Look.P(12), 0), Visible = false };
            Controls.Add(video);
            var strip = new Panel { Location = new Point(inner.X, top), Size = new Size(W, Look.P(70)), BackColor = Look.Face };
            Controls.Add(strip);
            track = new Slider95 { Location = new Point(Look.P(2), Look.P(4)), Size = new Size(W - Look.P(58), Look.P(30)), Minimum = 0, Maximum = 100, TickFrequency = 10, LargeChange = 10 };
            track.Released += delegate { Seek(track.Value); };
            strip.Controls.Add(track);
            var nudgeL = new MediaButton("left", "Scroll back") { Location = new Point(track.Right + Look.P(6), Look.P(8)), Size = new Size(Look.P(16), Look.P(16)) };
            var nudgeR = new MediaButton("right", "Scroll forward") { Location = new Point(nudgeL.Right, Look.P(8)), Size = new Size(Look.P(16), Look.P(16)) };
            nudgeL.Click += delegate { Seek(Math.Max(0, track.Value - 1)); };
            nudgeR.Click += delegate { Seek(Math.Min(track.Maximum, track.Value + 1)); };
            strip.Controls.Add(nudgeL); strip.Controls.Add(nudgeR);
            scale = new Label { Font = Look.UI, Location = new Point(Look.P(4), Look.P(30)), Size = new Size(track.Width, Look.P(12)), Text = "" };
            scale.Paint += delegate (object s, PaintEventArgs e) { PaintScale(e.Graphics); };
            scale.Text = "";
            int bx = Look.P(4), by = Look.P(44);
            Func<string, string, EventHandler, MediaButton> btn = (g, tip, click) =>
            {
                var b = new MediaButton(g, tip) { Location = new Point(bx, by) };
                b.Click += click; strip.Controls.Add(b); bx += b.Width; return b;
            };
            play = btn("play", "Play", delegate { PlayPause(); });
            stop = btn("stop", "Stop", delegate { Stop(); });
            eject = btn("eject", "Eject", delegate { CloseMedia(); });
            bx += Look.P(8);
            btn("prev", "Previous Mark", delegate { Seek(track.SelStart > 0 && track.Value > track.SelStart ? track.SelStart : 0); });
            btn("rew", "Rewind", delegate { Seek(Math.Max(0, track.Value - Math.Max(1, track.Maximum / 20))); });
            btn("ffwd", "Fast Forward", delegate { Seek(Math.Min(track.Maximum, track.Value + Math.Max(1, track.Maximum / 20))); });
            btn("next", "Next Mark", delegate { Seek(track.SelEnd > track.Value ? track.SelEnd : track.Maximum); });
            bx += Look.P(8);
            btn("markin", "Start Selection", delegate { track.SelStart = track.Value; if (track.SelEnd <= track.SelStart) track.SelEnd = track.Maximum; track.Invalidate(); });
            btn("markout", "End Selection", delegate { track.SelEnd = track.Value; if (track.SelStart < 0 || track.SelStart >= track.SelEnd) track.SelStart = 0; track.Invalidate(); });
            strip.Controls.Add(scale);
            baseInner = strip.Height + menu.Height;
            SetInnerSize(W, baseInner);
            Resizable = false;
            timer.Tick += delegate { Tick(); };
            FormClosed += delegate { timer.Dispose(); Mci.Send("close " + Alias); };
            Enable();
            if (!string.IsNullOrEmpty(path)) Shown += delegate { Load2(path); };
        }

        void Enable()
        {
            play.Enabled = stop.Enabled = eject.Enabled = open;
            track.Enabled = open;
        }

        void Open(string kind)
        {
            string filter = kind == "video" ? "Video for Windows (*.avi;*.wmv;*.mp4;*.mpg)|*.avi;*.wmv;*.mp4;*.mpg;*.mpeg"
                : kind == "sound" ? "Sound (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma"
                : kind == "midi" ? "MIDI Sequencer (*.mid;*.rmi)|*.mid;*.midi;*.rmi"
                : "All multimedia files|*.wav;*.mp3;*.wma;*.mid;*.midi;*.rmi;*.avi;*.wmv;*.mp4;*.mpg;*.mpeg;*.m4a|Video for Windows (*.avi;*.wmv;*.mp4)|*.avi;*.wmv;*.mp4;*.mpg|Sound (*.wav;*.mp3)|*.wav;*.mp3;*.wma;*.m4a|MIDI Sequencer (*.mid;*.rmi)|*.mid;*.midi;*.rmi|All Files (*.*)|*.*";
            using (var d = new OpenFile95 { Title = "Open", Filter = filter })
                if (d.ShowDialog(this) == DialogResult.OK) Load2(d.FileName);
        }

        public void Load2(string path)
        {
            CloseMedia();
            string ext = Path.GetExtension(path).ToLowerInvariant();
            string type = ext == ".mid" || ext == ".midi" || ext == ".rmi" ? "sequencer" : ext == ".wav" ? "waveaudio" : "mpegvideo";
            isVideo = ext == ".avi" || ext == ".wmv" || ext == ".mp4" || ext == ".mpg" || ext == ".mpeg" || ext == ".mov";
            string cmd = "open \"" + path + "\" type " + type + " alias " + Alias + (isVideo ? " style child parent " + video.Handle.ToInt64() : "");
            if (Mci.Send(cmd) == null)
            {
                Dialogs.Message(this, "Media Player can't play this file.\n\n" + Mci.LastError, "Media Player", "error");
                return;
            }
            Mci.Send("set " + Alias + " time format milliseconds");
            file = path; open = true;
            length = Math.Max(0, Mci.Number("status " + Alias + " length"));
            Text = Path.GetFileName(path) + " - Media Player";
            SetupScale();
            // a video plays inside the window, above the controls
            videoSize = Size.Empty;
            if (isVideo)
            {
                var src = Mci.Send("where " + Alias + " source");
                if (src != null)
                {
                    var p = src.Split(' ');
                    int w, h;
                    if (p.Length == 4 && int.TryParse(p[2], out w) && int.TryParse(p[3], out h) && w > 0 && h > 0)
                    {
                        int maxW = Look.P(640);
                        if (w > maxW) { h = h * maxW / w; w = maxW; }
                        videoSize = new Size(Math.Max(w, Look.P(388)), h);
                    }
                }
                if (videoSize.IsEmpty) videoSize = new Size(Look.P(388), Look.P(240));
                ShowVideo(true);
            }
            Enable();
            PlayPause();
        }

        void ShowVideo(bool on)
        {
            var strip = track.Parent;
            int menuH = MainMenuStrip.Height;
            if (on)
            {
                video.Size = videoSize;
                video.Visible = true;
                int W = Math.Max(Look.P(400), videoSize.Width + Look.P(12));
                SetInnerSize(W, menuH + videoSize.Height + Look.P(12) + strip.Height);
                strip.Top = video.Bottom + Look.P(6);
                Mci.Send("put " + Alias + " window at 0 0 " + videoSize.Width + " " + videoSize.Height);
            }
            else
            {
                video.Visible = false;
                strip.Top = Inner.Y + menuH;
                SetInnerSize(Look.P(400), baseInner);
            }
        }

        void SetupScale()
        {
            track.Maximum = (int)Math.Max(1, length / 100);     // tenths of a second
            track.Value = 0;
            track.SelStart = track.SelEnd = -1;
            int sec = (int)(length / 1000);
            int step = sec <= 10 ? 1 : sec <= 60 ? 5 : sec <= 300 ? 30 : sec <= 1200 ? 60 : 300;
            var marks = new List<int>();
            for (int t = 0; t <= sec; t += step) marks.Add(t * 10);
            track.TickMarks = marks.ToArray();
            track.LargeChange = Math.Max(1, track.Maximum / 10);
            scale.Invalidate();
            track.Invalidate();
        }

        void PaintScale(Graphics g)
        {
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, scale.ClientRectangle);
            if (!open || track.TickMarks == null) return;
            int count = track.TickMarks.Length;
            int every = Math.Max(1, count / 6);
            for (int i = 0; i < count; i += every)
            {
                int v = track.TickMarks[i];
                double k = v / (double)Math.Max(1, track.Maximum);
                int x = Look.P(4) + Look.P(9) + (int)(k * (track.Width - Look.P(26)));
                int sec = v / 10;
                string t = trackScale.Checked ? (i + 1).ToString() : (sec >= 60 ? (sec / 60) + ":" + (sec % 60).ToString("00") : sec.ToString());
                var sz = Text95.Measure(t, Look.UI);
                Look.Text(g, t, Look.UI, Color.Black, new Rectangle(x - sz.Width / 2 - Look.P(2), 0, sz.Width + Look.P(4), scale.Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
            }
        }

        void SetScale(bool tracks) { timeScale.Checked = !tracks; trackScale.Checked = tracks; scale.Invalidate(); }

        void PlayPause()
        {
            if (!open) return;
            string mode = Mci.Send("status " + Alias + " mode") ?? "";
            if (mode == "playing") { Mci.Send("pause " + Alias); play.Glyph = "play"; play.Invalidate(); return; }
            long from = track.Value * 100L;
            if (from >= length - 50) from = track.SelStart > 0 ? track.SelStart * 100L : 0;
            string to = track.SelEnd > 0 && track.SelEnd * 100L > from ? " to " + track.SelEnd * 100L : "";
            Mci.Send("play " + Alias + " from " + from + to);
            play.Glyph = "pause"; play.Invalidate();
            timer.Start();
        }

        void Stop()
        {
            if (!open) return;
            Mci.Send("stop " + Alias);
            Seek(track.SelStart > 0 ? track.SelStart : 0);
            play.Glyph = "play"; play.Invalidate();
        }

        void Seek(int tenths)
        {
            if (!open) return;
            track.Value = tenths;
            bool playing = (Mci.Send("status " + Alias + " mode") ?? "") == "playing";
            Mci.Send("seek " + Alias + " to " + (tenths * 100L));
            if (playing) Mci.Send("play " + Alias + (track.SelEnd > tenths ? " to " + track.SelEnd * 100L : ""));
        }

        void Tick()
        {
            if (!open) { timer.Stop(); return; }
            if (!track.Dragging)
            {
                long pos = Mci.Number("status " + Alias + " position");
                if (pos >= 0) track.Value = (int)(pos / 100);
            }
            string mode = Mci.Send("status " + Alias + " mode") ?? "";
            if (mode == "stopped" && play.Glyph == "pause")
            {
                if (repeat.Checked) { track.Value = track.SelStart > 0 ? track.SelStart : 0; play.Glyph = "play"; PlayPause(); return; }
                play.Glyph = "play"; play.Invalidate();
                timer.Stop();
            }
        }

        void CloseMedia()
        {
            timer.Stop();
            if (open) Mci.Send("close " + Alias);
            open = false; file = null; length = 0;
            Text = "Media Player";
            play.Glyph = "play"; play.Invalidate();
            track.Value = 0; track.TickMarks = null; track.SelStart = track.SelEnd = -1; track.Invalidate();
            scale.Invalidate();
            if (video.Visible) ShowVideo(false);
            Enable();
        }

        void Selection()
        {
            if (!open) return;
            string a = Dialogs.Input(this, "Selection", "Select from (seconds):", track.SelStart > 0 ? (track.SelStart / 10.0).ToString("0.0") : "0");
            if (a == null) return;
            string b = Dialogs.Input(this, "Selection", "Select to (seconds):", (track.SelEnd > 0 ? track.SelEnd / 10.0 : length / 1000.0).ToString("0.0"));
            if (b == null) return;
            double x, y;
            if (double.TryParse(a, out x) && double.TryParse(b, out y) && y > x)
            {
                track.SelStart = Math.Max(0, (int)(x * 10)); track.SelEnd = Math.Min(track.Maximum, (int)(y * 10)); track.Invalidate();
            }
        }

        void Properties()
        {
            if (!open) { Dialogs.Message(this, "No media is open.", "Media Player", "info"); return; }
            var fi = new FileInfo(file);
            Dialogs.Message(this, fi.Name + "\n\nLength: " + TimeSpan.FromMilliseconds(length).ToString(@"m\:ss\.f") + "\nSize: " + FileOps.Size(fi.Length) + "\nType: " + (isVideo ? "Video" : "Sound"), "Properties", "info");
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space) { PlayPause(); e.Handled = true; }
        }
    }

    // ================= Sound Recorder =================
    /// <summary>A sound as mono 16-bit samples, with the effects Sound Recorder offers.</summary>
    internal class Wave
    {
        public int Rate = 22050;
        public short[] Samples = new short[0];

        public double Seconds { get { return Samples.Length / (double)Rate; } }

        public static Wave Load(string path)
        {
            using (var br = new BinaryReader(File.OpenRead(path)))
            {
                if (new string(br.ReadChars(4)) != "RIFF") throw new InvalidDataException("This is not a .wav sound file.");
                br.ReadInt32();
                if (new string(br.ReadChars(4)) != "WAVE") throw new InvalidDataException("This is not a .wav sound file.");
                int channels = 1, rate = 22050, bits = 16, format = 1;
                byte[] data = null;
                while (br.BaseStream.Position + 8 <= br.BaseStream.Length)
                {
                    string id = new string(br.ReadChars(4)); int len = br.ReadInt32();
                    if (id == "fmt ")
                    {
                        format = br.ReadInt16(); channels = br.ReadInt16(); rate = br.ReadInt32(); br.ReadInt32(); br.ReadInt16(); bits = br.ReadInt16();
                        if (len > 16) br.ReadBytes(len - 16);
                    }
                    else if (id == "data") { data = br.ReadBytes(len); break; }
                    else br.ReadBytes(len + (len & 1));
                }
                if (data == null) throw new InvalidDataException("The sound file has no sound in it.");
                if (format != 1 && format != -2 /* extensible */) throw new InvalidDataException("Sound Recorder can only open uncompressed (PCM) .wav files.");
                if (bits != 8 && bits != 16) throw new InvalidDataException("Sound Recorder can open 8-bit and 16-bit sounds.");
                int bytesPer = bits / 8 * channels;
                int n = data.Length / Math.Max(1, bytesPer);
                var w = new Wave { Rate = rate, Samples = new short[n] };
                for (int i = 0; i < n; i++)
                {
                    int sum = 0;
                    for (int c = 0; c < channels; c++)
                    {
                        int at = i * bytesPer + c * (bits / 8);
                        sum += bits == 8 ? (data[at] - 128) << 8 : BitConverter.ToInt16(data, at);
                    }
                    w.Samples[i] = (short)(sum / channels);
                }
                return w;
            }
        }

        public byte[] ToWav()
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                int n = Samples.Length;
                bw.Write(Encoding.ASCII.GetBytes("RIFF")); bw.Write(36 + n * 2); bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt ")); bw.Write(16); bw.Write((short)1); bw.Write((short)1); bw.Write(Rate); bw.Write(Rate * 2); bw.Write((short)2); bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data")); bw.Write(n * 2);
                foreach (var v in Samples) bw.Write(v);
                bw.Flush();
                return ms.ToArray();
            }
        }

        static short Clip(double v) { return (short)Math.Max(-32768, Math.Min(32767, v)); }
        public void Volume(double k) { for (int i = 0; i < Samples.Length; i++) Samples[i] = Clip(Samples[i] * k); }
        public void Faster() { var o = new short[Samples.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = (short)((Samples[2 * i] + Samples[2 * i + 1]) / 2); Samples = o; }
        public void Slower()
        {
            var o = new short[Samples.Length * 2];
            for (int i = 0; i < Samples.Length; i++) { o[2 * i] = Samples[i]; o[2 * i + 1] = (short)((Samples[i] + (i + 1 < Samples.Length ? Samples[i + 1] : Samples[i])) / 2); }
            Samples = o;
        }
        public void Echo()
        {
            int d = Rate / 8;
            var o = new short[Samples.Length + d];
            for (int i = 0; i < o.Length; i++)
            {
                double v = (i < Samples.Length ? Samples[i] : 0) + (i >= d ? Samples[i - d] * 0.45 : 0);
                o[i] = Clip(v);
            }
            Samples = o;
        }
        public void Reverse() { Array.Reverse(Samples); }
        public void DeleteBefore(int at) { at = Math.Max(0, Math.Min(Samples.Length, at)); var o = new short[Samples.Length - at]; Array.Copy(Samples, at, o, 0, o.Length); Samples = o; }
        public void DeleteAfter(int at) { at = Math.Max(0, Math.Min(Samples.Length, at)); Array.Resize(ref Samples, at); }
        /// <summary>The other sound at this sound's rate.</summary>
        public short[] Resampled(Wave other)
        {
            if (other.Rate == Rate) return other.Samples;
            int n = (int)((long)other.Samples.Length * Rate / other.Rate);
            var o = new short[n];
            for (int i = 0; i < n; i++) o[i] = other.Samples[Math.Min(other.Samples.Length - 1, (int)((long)i * other.Rate / Rate))];
            return o;
        }
        public void Insert(Wave other, int at)
        {
            var add = Resampled(other); at = Math.Max(0, Math.Min(Samples.Length, at));
            var o = new short[Samples.Length + add.Length];
            Array.Copy(Samples, 0, o, 0, at); Array.Copy(add, 0, o, at, add.Length); Array.Copy(Samples, at, o, at + add.Length, Samples.Length - at);
            Samples = o;
        }
        public void Mix(Wave other, int at)
        {
            var add = Resampled(other); at = Math.Max(0, Math.Min(Samples.Length, at));
            if (at + add.Length > Samples.Length) Array.Resize(ref Samples, at + add.Length);
            for (int i = 0; i < add.Length; i++) Samples[at + i] = Clip(Samples[at + i] + add[i]);
        }
        /// <summary>Writes the recording over this sound from a point on (and makes it longer if needed).</summary>
        public void Overwrite(Wave other, int at)
        {
            var add = Resampled(other); at = Math.Max(0, Math.Min(Samples.Length, at));
            if (at + add.Length > Samples.Length) Array.Resize(ref Samples, at + add.Length);
            Array.Copy(add, 0, Samples, at, add.Length);
        }
    }

    internal class SoundRecorder : Window95
    {
        const string Play = "retro95snd", Rec = "retro95rec";
        Wave wave = new Wave();
        string file;
        bool dirty, playing, recording;
        int pos;                       // the current place, in samples
        readonly Label posLabel, lenLabel;
        readonly WaveDisplay display;
        readonly Slider95 track;
        readonly MediaButton bRew, bFwd, bPlay, bStop, bRec;
        readonly Timer timer = new Timer { Interval = 50 };
        string tempFile;
        long playFrom;

        public SoundRecorder(string path)
        {
            Text = "Sound - Sound Recorder";
            IconName = "sndrec";
            HasMaximize = false; Resizable = false;
            ShowInTaskbar = true;
            var menu = MakeMenu(this);
            AddMenu(menu, "&File",
                Item("&New", Keys.None, delegate { if (AskSave()) { wave = new Wave(); file = null; dirty = false; pos = 0; Changed(); } }),
                Item("&Open...", Keys.None, delegate { if (!AskSave()) return; using (var d = new OpenFile95 { Filter = "Sounds (*.wav)|*.wav|All Files (*.*)|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) Load2(d.FileName); }),
                Item("&Save", Keys.Control | Keys.S, delegate { Save2(false); }),
                Item("Save &As...", Keys.None, delegate { Save2(true); }),
                Item("&Revert...", Keys.None, delegate { if (file != null && Dialogs.YesNo(this, "Do you want to discard your changes?", "Sound Recorder", "question")) Load2(file); }),
                new ToolStripSeparator(),
                Item("Proper&ties", Keys.None, delegate { Dialogs.Message(this, (file == null ? "Sound" : Path.GetFileName(file)) + "\n\nLength: " + wave.Seconds.ToString("0.00") + " sec.\nFormat: PCM, " + wave.Rate + " Hz, 16 Bit, Mono", "Properties", "info"); }),
                new ToolStripSeparator(),
                Item("E&xit", Keys.None, delegate { Close(); }));
            AddMenu(menu, "&Edit",
                Item("&Copy", Keys.Control | Keys.C, delegate { Copy(); }),
                Item("Paste &Insert", Keys.Control | Keys.V, delegate { Paste(false); }),
                Item("Paste Mi&x", Keys.None, delegate { Paste(true); }),
                new ToolStripSeparator(),
                Item("&Insert File...", Keys.None, delegate { WithFile(w => wave.Insert(w, pos)); }),
                Item("&Mix with File...", Keys.None, delegate { WithFile(w => wave.Mix(w, pos)); }),
                new ToolStripSeparator(),
                Item("Delete &Before Current Position", Keys.None, delegate { if (Dialogs.YesNo(this, "Delete everything before the current position?", "Sound Recorder", "question")) { Stop(); wave.DeleteBefore(pos); pos = 0; Changed(); } }),
                Item("Delete &After Current Position", Keys.None, delegate { if (Dialogs.YesNo(this, "Delete everything after the current position?", "Sound Recorder", "question")) { Stop(); wave.DeleteAfter(pos); Changed(); } }),
                new ToolStripSeparator(),
                Item("A&udio Properties", Keys.None, delegate { Settings95.Open("sounds", ""); }));
            AddMenu(menu, "Effect&s",
                Item("&Increase Volume (by 25%)", Keys.None, delegate { Effect(w => w.Volume(1.25)); }),
                Item("&Decrease Volume", Keys.None, delegate { Effect(w => w.Volume(0.8)); }),
                Item("Increase &Speed (by 100%)", Keys.None, delegate { Effect(w => w.Faster()); }),
                Item("D&ecrease Speed", Keys.None, delegate { Effect(w => w.Slower()); }),
                Item("&Add Echo", Keys.None, delegate { Effect(w => w.Echo()); }),
                Item("&Reverse", Keys.None, delegate { Effect(w => w.Reverse()); }));
            AddMenu(menu, "&Help",
                Item("&Help Topics", Keys.None, delegate { Dialogs.HelpTopics(this); }),
                new ToolStripSeparator(),
                Item("&About Sound Recorder", Keys.None, delegate { Dialogs.About(this); }));
            Controls.Add(menu);

            int W = Look.P(280);
            SetInnerSize(W, menu.Height + Look.P(118));
            var r = Inner;
            int y = r.Y + menu.Height + Look.P(8), x = r.X + Look.P(8);
            Controls.Add(new Label { Text = "Position:", Font = Look.UI, Location = new Point(x, y), Size = new Size(Look.P(64), Look.P(14)), TextAlign = ContentAlignment.MiddleCenter });
            posLabel = new Label { Font = Look.UI, Location = new Point(x, y + Look.P(16)), Size = new Size(Look.P(64), Look.P(16)), TextAlign = ContentAlignment.MiddleCenter, BorderStyle = BorderStyle.Fixed3D };
            Controls.Add(posLabel);
            display = new WaveDisplay { Location = new Point(x + Look.P(72), y - Look.P(2)), Size = new Size(Look.P(118), Look.P(40)) };
            Controls.Add(display);
            Controls.Add(new Label { Text = "Length:", Font = Look.UI, Location = new Point(r.Right - Look.P(72), y), Size = new Size(Look.P(64), Look.P(14)), TextAlign = ContentAlignment.MiddleCenter });
            lenLabel = new Label { Font = Look.UI, Location = new Point(r.Right - Look.P(72), y + Look.P(16)), Size = new Size(Look.P(64), Look.P(16)), TextAlign = ContentAlignment.MiddleCenter, BorderStyle = BorderStyle.Fixed3D };
            Controls.Add(lenLabel);
            y += Look.P(44);
            track = new Slider95 { Location = new Point(x - Look.P(4), y), Size = new Size(r.Width - Look.P(8), Look.P(26)), Ticks = TickSide.None, Minimum = 0, Maximum = 1000 };
            track.ValueChanged += delegate { if (wave.Samples.Length > 0) { pos = (int)((long)track.Value * wave.Samples.Length / 1000); ShowPos(); } };
            track.Released += delegate { if (playing) { Stop(); StartPlay(); } };
            Controls.Add(track);
            y += Look.P(30);
            int bw = Look.P(48), gap = Look.P(4), bx = x + (r.Width - Look.P(16) - 5 * bw - 4 * gap) / 2;
            Func<string, string, EventHandler, MediaButton> btn = (g, tip, click) =>
            {
                var b = new MediaButton(g, tip) { Location = new Point(bx, y), Size = new Size(bw, Look.P(26)) };
                b.Click += click; Controls.Add(b); bx += bw + gap; return b;
            };
            bRew = btn("rew", "Seek to Start", delegate { Stop(); pos = 0; ShowPos(); });
            bFwd = btn("ffwd", "Seek to End", delegate { Stop(); pos = wave.Samples.Length; ShowPos(); });
            bPlay = btn("play", "Play", delegate { if (pos >= wave.Samples.Length) pos = 0; StartPlay(); });
            bStop = btn("stop", "Stop", delegate { Stop(); });
            bRec = btn("record", "Record", delegate { StartRecord(); });
            timer.Tick += delegate { Tick(); };
            FormClosing += (s, e) => { if (!AskSave()) e.Cancel = true; };
            FormClosed += delegate { Stop(); timer.Dispose(); try { if (tempFile != null) File.Delete(tempFile); } catch { } };
            Changed();
            if (!string.IsNullOrEmpty(path)) Load2(path);
        }

        void Changed()
        {
            pos = Math.Min(pos, wave.Samples.Length);
            lenLabel.Text = wave.Seconds.ToString("0.00") + " sec.";
            Text = (file == null ? "Sound" : Path.GetFileNameWithoutExtension(file)) + " - Sound Recorder";
            ShowPos();
            UpdateButtons();
        }
        void ShowPos()
        {
            posLabel.Text = (pos / (double)wave.Rate).ToString("0.00") + " sec.";
            if (!track.Dragging) track.Value = wave.Samples.Length == 0 ? 0 : (int)((long)pos * 1000 / wave.Samples.Length);
            display.Show(wave, pos, recording);
        }
        void UpdateButtons()
        {
            bool has = wave.Samples.Length > 0;
            bRew.Enabled = has && !recording; bFwd.Enabled = has && !recording;
            bPlay.Enabled = has && !playing && !recording; bStop.Enabled = playing || recording; bRec.Enabled = !playing && !recording;
            track.Enabled = has && !recording;
        }

        void Load2(string path)
        {
            try { wave = Wave.Load(path); file = path; dirty = false; pos = 0; Changed(); }
            catch (Exception ex) { Dialogs.Message(this, "Cannot open " + Path.GetFileName(path) + ".\n\n" + ex.Message, "Sound Recorder", "error"); }
        }
        bool Save2(bool ask)
        {
            string target = file;
            if (ask || target == null)
                using (var d = new SaveFile95 { Filter = "Sounds (*.wav)|*.wav", FileName = file == null ? "Sound.wav" : Path.GetFileName(file) })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    target = d.FileName;
                }
            try { File.WriteAllBytes(target, wave.ToWav()); file = target; dirty = false; Changed(); return true; }
            catch (Exception ex) { Dialogs.Message(this, ex.Message, "Sound Recorder", "error"); return false; }
        }
        bool AskSave()
        {
            if (!dirty) return true;
            var r = Dialogs.YesNoCancel(this, "Do you want to save the changes to " + (file == null ? "Sound" : Path.GetFileName(file)) + "?", "Sound Recorder");
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) return Save2(false);
            return true;
        }

        void Effect(Action<Wave> fx)
        {
            if (wave.Samples.Length == 0) return;
            Stop();
            double at = pos / (double)Math.Max(1, wave.Samples.Length);
            fx(wave);
            pos = (int)(at * wave.Samples.Length);
            dirty = true; Changed();
        }
        void WithFile(Action<Wave> act)
        {
            using (var d = new OpenFile95 { Filter = "Sounds (*.wav)|*.wav" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { Stop(); act(Wave.Load(d.FileName)); dirty = true; Changed(); }
                catch (Exception ex) { Dialogs.Message(this, ex.Message, "Sound Recorder", "error"); }
            }
        }
        void Copy()
        {
            try { using (var ms = new MemoryStream(wave.ToWav())) Clipboard.SetAudio(ms); } catch { }
        }
        void Paste(bool mix)
        {
            try
            {
                if (!Clipboard.ContainsAudio()) return;
                string tmp = Path.Combine(Path.GetTempPath(), "retro95-paste.wav");
                using (var s = Clipboard.GetAudioStream()) using (var f = File.Create(tmp)) s.CopyTo(f);
                var w = Wave.Load(tmp);
                Stop();
                if (mix) wave.Mix(w, pos); else wave.Insert(w, pos);
                dirty = true; Changed();
            }
            catch (Exception ex) { Dialogs.Message(this, ex.Message, "Sound Recorder", "error"); }
        }

        // ---- playing ----
        void StartPlay()
        {
            if (wave.Samples.Length == 0) return;
            if (tempFile == null) tempFile = Path.Combine(Path.GetTempPath(), "retro95-sndrec-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".wav");
            try { Mci.Send("close " + Play); File.WriteAllBytes(tempFile, wave.ToWav()); } catch (Exception ex) { Program.Log(ex); return; }
            if (Mci.Send("open \"" + tempFile + "\" type waveaudio alias " + Play) == null) { Dialogs.Message(this, "Cannot play the sound.\n\n" + Mci.LastError, "Sound Recorder", "error"); return; }
            Mci.Send("set " + Play + " time format samples");
            playFrom = pos;
            Mci.Send("play " + Play + " from " + pos);
            playing = true;
            UpdateButtons();
            timer.Start();
        }

        // ---- recording ----
        void StartRecord()
        {
            if (Mci.Send("open new type waveaudio alias " + Rec) == null)
            {
                Dialogs.Message(this, "Sound Recorder cannot record. Check that a microphone is connected and that apps may use it (Settings > Privacy > Microphone).\n\n" + Mci.LastError, "Sound Recorder", "error");
                return;
            }
            Mci.Send("set " + Rec + " bitspersample 16 channels 1 samplespersec " + wave.Rate + " bytespersec " + (wave.Rate * 2) + " alignment 2");
            Mci.Send("set " + Rec + " time format ms");
            if (Mci.Send("record " + Rec) == null) { Mci.Send("close " + Rec); Dialogs.Message(this, "Cannot record.\n\n" + Mci.LastError, "Sound Recorder", "error"); return; }
            recording = true;
            UpdateButtons();
            timer.Start();
        }

        void Stop()
        {
            if (recording)
            {
                recording = false;
                Mci.Send("stop " + Rec);
                string tmp = Path.Combine(Path.GetTempPath(), "retro95-rec-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".wav");
                Mci.Send("save " + Rec + " \"" + tmp + "\"");
                Mci.Send("close " + Rec);
                try
                {
                    var w = Wave.Load(tmp);
                    wave.Overwrite(w, pos);
                    pos += (int)((long)w.Samples.Length * wave.Rate / Math.Max(1, w.Rate));
                    dirty = true;
                }
                catch (Exception ex) { Program.Log(ex); }
                try { File.Delete(tmp); } catch { }
                Changed();
            }
            if (playing)
            {
                playing = false;
                Mci.Send("stop " + Play);
                Mci.Send("close " + Play);
            }
            timer.Stop();
            UpdateButtons();
            ShowPos();
        }

        void Tick()
        {
            if (playing)
            {
                long p = Mci.Number("status " + Play + " position");
                string mode = Mci.Send("status " + Play + " mode") ?? "";
                if (p >= 0) pos = (int)Math.Min(wave.Samples.Length, p);
                if (mode != "playing") { pos = wave.Samples.Length; Stop(); return; }
                ShowPos();
            }
            else if (recording)
            {
                long ms = Mci.Number("status " + Rec + " position");
                double sec = Math.Max(0, ms) / 1000.0;
                posLabel.Text = (pos / (double)wave.Rate + sec).ToString("0.00") + " sec.";
                lenLabel.Text = Math.Max(wave.Seconds, pos / (double)wave.Rate + sec).ToString("0.00") + " sec.";
                long level = Mci.Number("status " + Rec + " level");
                display.Live(level < 0 ? 0 : level);
            }
        }
    }

    /// <summary>Sound Recorder's black screen with the green line: the sound around the current place.</summary>
    internal class WaveDisplay : Control
    {
        Wave wave; int at; bool live; double liveLevel; readonly Random rnd = new Random();
        public WaveDisplay() { DoubleBuffered = true; BackColor = Color.Black; }
        public void Show(Wave w, int pos, bool recording) { wave = w; at = pos; live = recording; Invalidate(); }
        public void Live(long level) { live = true; liveLevel = Math.Min(1, level / 128.0); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; int s = Look.S;
            var inside = new Rectangle(2 * s, 2 * s, Width - 4 * s, Height - 4 * s);
            using (var b = new SolidBrush(Color.Black)) g.FillRectangle(b, ClientRectangle);
            Look.Sunken(g, ClientRectangle);
            int mid = inside.Y + inside.Height / 2;
            var pts = new List<Point>();
            for (int x = 0; x < inside.Width; x += s)
            {
                double v = 0;
                if (live) v = (rnd.NextDouble() * 2 - 1) * liveLevel;
                else if (wave != null && wave.Samples.Length > 0)
                {
                    // a twentieth of a second of sound, centered on the current place
                    int span = Math.Max(1, wave.Rate / 20);
                    int i = at - span / 2 + (int)((long)x * span / Math.Max(1, inside.Width));
                    if (i >= 0 && i < wave.Samples.Length) v = wave.Samples[i] / 32768.0;
                }
                pts.Add(new Point(inside.X + x, mid - (int)(v * (inside.Height / 2 - s))));
            }
            if (pts.Count > 1) using (var p = new Pen(Color.Lime, s)) g.DrawLines(p, pts.ToArray());
        }
    }
}
