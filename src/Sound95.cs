// Retro95 - sound effects: the start-up tune, the "ding" when the volume changes, error and question sounds,
// and swishes for minimize and maximize. All of them are made right here from sine waves (no recordings are
// shipped). Your own .wav files in %APPDATA%\Retro95\Sounds (ding.wav, start.wav...) play instead, if present.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Retro95
{
    internal static class Sounds
    {
        /// <summary>The sound events, in the order the Sounds settings list them: key, name, on unless switched off.</summary>
        public static readonly string[][] Events =
        {
            new[] { "start", "Start Retro95", "1" },
            new[] { "exit", "Close Retro95", "1" },
            new[] { "ding", "Default sound and volume change", "1" },
            new[] { "chord", "Error and exclamation", "1" },
            new[] { "asterisk", "Information (asterisk)", "1" },
            new[] { "question", "Question", "1" },
            new[] { "recycle", "Empty Recycle Bin", "1" },
            new[] { "minimize", "Minimize", "0" },
            new[] { "maximize", "Maximize", "0" },
            new[] { "restore", "Restore", "0" },
            new[] { "open", "Open program", "0" },
            new[] { "close", "Close program", "0" },
            new[] { "menu", "Menu popup", "0" },
        };

        public static string Folder { get { return Path.Combine(Prefs.Folder, "Sounds"); } }

        /// <summary>All of Retro95's sounds on or off (Sounds in the Control Panel).</summary>
        public static bool On { get { return Prefs.Get("SoundEffects", true); } }

        public static bool Enabled(string ev)
        {
            if (!On) return false;
            if (ev == "start" && !Prefs.Get("Sound", true)) return false;
            foreach (var e in Events) if (e[0] == ev) return Prefs.Get("Snd_" + ev, e[2] == "1");
            return true;
        }

        static readonly Dictionary<string, byte[]> made = new Dictionary<string, byte[]>();
        static readonly object gate = new object();
        static DateTime lastDing = DateTime.MinValue;

        /// <summary>Plays an event's sound (if it is switched on), without waiting.</summary>
        public static void Play(string ev)
        {
            if (!Enabled(ev)) return;
            Preview(ev);
        }

        /// <summary>The "ding" after the volume changed, at the new volume (at most a few times a second).</summary>
        public static void VolumeDing()
        {
            if ((DateTime.Now - lastDing).TotalMilliseconds < 250) return;
            lastDing = DateTime.Now;
            Play("ding");
        }

        /// <summary>Plays the sound even when the event is switched off (the Preview button).</summary>
        public static void Preview(string ev) { Preview(ev, null); }
        /// <summary>The same in another Desktop Theme's sound style (Desktop Themes > Preview Sound).</summary>
        public static void Preview(string ev, string style)
        {
            var t = new Thread(delegate ()
            {
                try
                {
                    byte[] wav = null;
                    string own = Path.Combine(Folder, ev + ".wav");
                    if (File.Exists(own)) wav = File.ReadAllBytes(own);
                    string win = (style ?? Style) == "classic" ? WindowsSound(ev) : null;
                    if (wav == null && win != null) try { wav = File.ReadAllBytes(win); } catch { }
                    if (wav == null) wav = Make(ev, style ?? Style);
                    if (wav == null) return;
                    using (var ms = new MemoryStream(wav))
                    using (var p = new System.Media.SoundPlayer(ms)) p.PlaySync();
                }
                catch { }
            }) { IsBackground = true };
            t.Start();
        }

        const int Rate = 22050;

        /// <summary>The 1995 sounds that Windows 11 still has in C:\Windows\Media (ding.wav, chord.wav, chimes.wav,
        /// tada.wav, recycle.wav), used by the Standard sound style. Off: Retro95's own made-up sounds.</summary>
        public static bool UseWindowsSounds { get { return Prefs.Get("WindowsSounds", true); } }
        static readonly string[][] windowsFiles =
        {
            new[] { "ding", "ding.wav" }, new[] { "chord", "chord.wav" }, new[] { "asterisk", "chimes.wav" },
            new[] { "question", "chimes.wav" }, new[] { "recycle", "recycle.wav" }, new[] { "exit", "tada.wav" },
        };
        public static string WindowsSound(string ev)
        {
            if (!UseWindowsSounds || !Native.IsWindows) return null;
            foreach (var f in windowsFiles)
                if (f[0] == ev)
                {
                    string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", f[1]);
                    return File.Exists(p) ? p : null;
                }
            return null;
        }

        static byte[] Make(string ev, string style)
        {
            lock (gate)
            {
                byte[] b;
                if (made.TryGetValue(style + ":" + ev, out b)) return b;
                SetStyle(style);
                double[] s = Synth(ev);
                if (s != null && echo > 0) s = Echo(s, echo, echoGain);
                b = s == null ? null : Wav(s);
                made[style + ":" + ev] = b;
                return b;
            }
        }

        /// <summary>The Desktop Theme's sound style: classic, space, sea, desert, forest, arcade or rain.</summary>
        public static string Style { get { return Prefs.Get("SoundStyle", "classic"); } }
        public static readonly string[] Styles = { "classic", "space", "sea", "desert", "forest", "arcade", "rain" };

        // how the current style changes every note
        static double pitch = 1, echo, echoGain, wobble;
        static bool square;
        static void SetStyle(string style)
        {
            pitch = 1; echo = 0; echoGain = 0; wobble = 0; square = false;
            switch (style)
            {
                case "space": pitch = 0.75; echo = 0.28; echoGain = 0.5; wobble = 5; break;       // low, wavering, with a long echo
                case "sea": pitch = 0.89; echo = 0.11; echoGain = 0.45; wobble = 9; break;        // bubbly
                case "desert": pitch = 0.84; echo = 0.18; echoGain = 0.25; break;
                case "forest": pitch = 1.26; echo = 0.07; echoGain = 0.3; break;                   // higher, like birds
                case "arcade": square = true; pitch = 1.0; break;                                  // video game beeps
                case "rain": pitch = 0.94; echo = 0.22; echoGain = 0.35; break;
            }
        }
        static double W(double x) { return square ? (Math.Sin(x) >= 0 ? 0.5 : -0.5) : Math.Sin(x); }
        static double F(double freq, double t) { return freq * pitch * (1 + (wobble > 0 ? 0.012 * Math.Sin(2 * Math.PI * wobble * t) : 0)); }
        static double[] Echo(double[] s, double delay, double gain)
        {
            int d = (int)(delay * Rate);
            var o = new double[s.Length + d * 3];
            for (int i = 0; i < s.Length; i++)
            {
                o[i] += s[i];
                o[i + d] += s[i] * gain;
                o[i + 2 * d] += s[i] * gain * gain;
                o[i + 3 * d] += s[i] * gain * gain * gain;
            }
            return o;
        }

        /// <summary>A bell-like note: a sine with a few overtones, a quick attack and a decay.</summary>
        static void Bell(double[] s, double start, double freq, double decay, double gain)
        {
            int s0 = (int)(start * Rate);
            for (int i = Math.Max(0, s0); i < s.Length; i++)
            {
                double t = (i - s0) / (double)Rate;
                double env = Math.Min(1, t * 300) * Math.Exp(-t * decay);
                if (env < 0.0005 && t > 0.05) break;
                double f = F(freq, t);
                s[i] += gain * env * (W(2 * Math.PI * f * t) + (square ? 0 : 0.3 * Math.Sin(2 * Math.PI * f * 2.01 * t) * Math.Exp(-t * decay)
                    + 0.12 * Math.Sin(2 * Math.PI * f * 3.98 * t) * Math.Exp(-t * decay * 2)));
            }
        }

        /// <summary>A soft note with a slow attack (for the start-up tune).</summary>
        static void Pad(double[] s, double start, double freq, double length, double gain)
        {
            int s0 = (int)(start * Rate);
            for (int i = Math.Max(0, s0); i < s.Length; i++)
            {
                double t = (i - s0) / (double)Rate;
                double env = Math.Min(1, t * 6) * (t < length ? 1 : Math.Exp(-(t - length) * 3));
                if (t > length + 2) break;
                double f = F(freq, t);
                s[i] += gain * env * (W(2 * Math.PI * f * t) + 0.25 * W(2 * Math.PI * f * 1.004 * t) + 0.15 * Math.Sin(4 * Math.PI * f * t));
            }
        }

        /// <summary>A short swish from one pitch to another.</summary>
        static void Sweep(double[] s, double start, double f1, double f2, double length, double gain)
        {
            int s0 = (int)(start * Rate), n = (int)(length * Rate);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < s.Length; i++)
            {
                double x = i / (double)n;
                double f = F(f1 * Math.Pow(f2 / f1, x), i / (double)Rate);
                phase += 2 * Math.PI * f / Rate;
                double env = Math.Sin(Math.PI * x);
                s[s0 + i] += gain * env * (W(phase) + 0.2 * Math.Sin(2 * phase));
            }
        }

        static double[] Synth(string ev)
        {
            double[] s;
            switch (ev)
            {
                case "start":
                    s = new double[(int)(Rate * 3.6)];
                    double[] notes = { 261.63, 392.00, 523.25, 659.25, 783.99 };   // C G C E G, rising
                    double[] at = { 0.0, 0.18, 0.36, 0.54, 0.80 };
                    for (int k = 0; k < notes.Length; k++) Bell(s, at[k], notes[k], k == notes.Length - 1 ? 1.0 : 1.8, 0.5);
                    Pad(s, 0.8, 130.81, 1.6, 0.25); Pad(s, 0.8, 196.0, 1.6, 0.18);
                    return s;
                case "exit":
                    s = new double[(int)(Rate * 2.2)];
                    Bell(s, 0.0, 783.99, 2.0, 0.5); Bell(s, 0.16, 659.25, 2.0, 0.5); Bell(s, 0.32, 523.25, 2.0, 0.5); Bell(s, 0.52, 392.0, 1.4, 0.55);
                    Pad(s, 0.5, 130.81, 0.8, 0.2);
                    return s;
                case "ding":
                    s = new double[(int)(Rate * 0.7)];
                    Bell(s, 0, 1318.5, 7, 0.75);
                    return s;
                case "chord":
                    s = new double[(int)(Rate * 0.9)];
                    Bell(s, 0, 523.25, 5, 0.4); Bell(s, 0, 622.25, 5, 0.4); Bell(s, 0, 783.99, 5, 0.4);
                    return s;
                case "asterisk":
                    s = new double[(int)(Rate * 0.9)];
                    Bell(s, 0, 880, 6, 0.55); Bell(s, 0.1, 1174.66, 5, 0.5);
                    return s;
                case "question":
                    s = new double[(int)(Rate * 0.9)];
                    Bell(s, 0, 659.25, 6, 0.55); Bell(s, 0.12, 880, 5, 0.5);
                    return s;
                case "recycle":
                    s = new double[(int)(Rate * 0.6)];
                    var rnd = new Random(95);
                    for (int i = 0; i < s.Length; i++)
                    {
                        double t = i / (double)Rate;
                        // paper crumple: bursts of noise
                        double burst = Math.Max(0, Math.Sin(t * 70) * Math.Sin(t * 23 + 1));
                        s[i] = (rnd.NextDouble() * 2 - 1) * burst * Math.Exp(-t * 3.5) * 0.7;
                    }
                    return s;
                case "minimize":
                    s = new double[(int)(Rate * 0.6)];
                    Bell(s, 0, 783.99, 9, 0.4); Bell(s, 0.07, 523.25, 8, 0.4);
                    return s;
                case "maximize":
                    s = new double[(int)(Rate * 0.6)];
                    Bell(s, 0, 523.25, 9, 0.4); Bell(s, 0.07, 783.99, 8, 0.4);
                    return s;
                case "restore":
                    s = new double[(int)(Rate * 0.5)];
                    Bell(s, 0, 659.25, 9, 0.45);
                    return s;
                case "open":
                    s = new double[(int)(Rate * 0.3)];
                    Bell(s, 0, 987.77, 14, 0.4); Bell(s, 0.06, 1318.5, 14, 0.35);
                    return s;
                case "close":
                    s = new double[(int)(Rate * 0.3)];
                    Bell(s, 0, 1318.5, 14, 0.35); Bell(s, 0.06, 987.77, 14, 0.4);
                    return s;
                case "menu":
                    s = new double[(int)(Rate * 0.08)];
                    Bell(s, 0, 2093, 60, 0.3);
                    return s;
            }
            return null;
        }

        static byte[] Wav(double[] samples)
        {
            int n = samples.Length;
            // keep the loudest point just under full scale
            double peak = 0.0001;
            foreach (var v in samples) peak = Math.Max(peak, Math.Abs(v));
            double k = Math.Min(26000.0, 26000.0 / peak);
            var ms = new MemoryStream();
            var bw = new BinaryWriter(ms);
            bw.Write(new[] { 'R', 'I', 'F', 'F' }); bw.Write(36 + n * 2); bw.Write(new[] { 'W', 'A', 'V', 'E' });
            bw.Write(new[] { 'f', 'm', 't', ' ' }); bw.Write(16); bw.Write((short)1); bw.Write((short)1); bw.Write(Rate); bw.Write(Rate * 2); bw.Write((short)2); bw.Write((short)16);
            bw.Write(new[] { 'd', 'a', 't', 'a' }); bw.Write(n * 2);
            for (int i = 0; i < n; i++)
            {
                // a few milliseconds of fade at the end so nothing clicks
                double fade = Math.Min(1.0, (n - i) / (Rate * 0.01));
                bw.Write((short)Math.Max(-32000, Math.Min(32000, samples[i] * k * fade)));
            }
            bw.Flush();
            return ms.ToArray();
        }
    }

    /// <summary>The little 1995 volume pop-up above the speaker icon: one slider and Mute. Letting go of the
    /// slider plays the "ding" at the new volume, so you hear how loud it is.</summary>
    internal class VolumePopup : Form
    {
        static VolumePopup open;
        readonly Slider95 bar;
        readonly CheckBox mute;
        bool loading;

        public static void Toggle(Taskbar tb, System.Drawing.Rectangle iconOnScreen)
        {
            if (open != null && !open.IsDisposed) { open.Close(); open = null; return; }
            open = new VolumePopup();
            var sb = Screen.FromPoint(iconOnScreen.Location).Bounds;
            int x = Math.Min(sb.Right - open.Width - Look.P(2), iconOnScreen.X + iconOnScreen.Width / 2 - open.Width / 2);
            int y = (tb != null && tb.Visible ? tb.Top : Screen.PrimaryScreen.WorkingArea.Bottom) - open.Height - Look.P(2);
            open.Location = new System.Drawing.Point(x, y);
            open.FormClosed += delegate { open = null; };
            open.Show();
            open.Activate();
            open.bar.Focus();
        }
        public static void CloseIt() { if (open != null && !open.IsDisposed) open.Close(); open = null; }

        VolumePopup()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Look.Face;
            Font = Look.UI;
            DoubleBuffered = true;
            // the 1995 pop-up: "Volume", a triangle and a slider, and Mute
            Size = new System.Drawing.Size(Look.P(74), Look.P(140));
            Controls.Add(new Label { Text = "Volume", Font = Look.UI, Location = new System.Drawing.Point(Look.P(8), Look.P(8)), AutoSize = true });
            bar = new Slider95 { Vertical = true, Reversed = true, Wedge = true, Ticks = TickSide.None, Minimum = 0, Maximum = 100, SmallChange = 2, LargeChange = 10,
                Location = new System.Drawing.Point(Look.P(8), Look.P(26)), Size = new System.Drawing.Size(Look.P(56), Look.P(86)) };
            mute = new CheckBox { Text = "&Mute", Font = Look.UI, FlatStyle = FlatStyle.System, Location = new System.Drawing.Point(Look.P(8), Look.P(116)), AutoSize = true };
            float v; bool m;
            loading = true;
            if (Audio.Get(out v, out m)) { bar.Value = Math.Max(0, Math.Min(100, (int)Math.Round(v * 100))); mute.Checked = m; }
            else { bar.Enabled = false; mute.Enabled = false; }
            loading = false;
            bar.ValueChanged += delegate { if (!loading) Audio.SetVolume(bar.Value / 100f); };
            bar.Released += delegate { Sounds.VolumeDing(); };
            mute.CheckedChanged += delegate { if (!loading) { Audio.SetMute(mute.Checked); if (!mute.Checked) Sounds.VolumeDing(); } };
            Controls.Add(bar); Controls.Add(mute);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            Deactivate += delegate { BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) Close(); }); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Look.Raised(e.Graphics, ClientRectangle);
        }
    }
}
