// Retro95 - the 1995 slider ("trackbar"): a thin sunken groove, a raised grey thumb (pointed toward the tick marks,
// or square when there are ticks on both sides or none), tick marks, and a dotted focus frame. Drawn by Retro95,
// so it looks the same everywhere.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Retro95
{
    internal enum TickSide { None, After, Both }

    internal class Slider95 : Control
    {
        int min, max = 10, value, ticks = 1;
        bool dragging;
        int grab;

        public bool Vertical;
        public bool Reversed;           // vertical sliders in volume controls: the top is the maximum
        public TickSide Ticks = TickSide.After;
        public int SmallChange = 1, LargeChange = 2;
        public bool Wedge;              // the volume pop-up's grey triangle beside the groove
        /// <summary>Marks drawn at these values instead of every TickFrequency (Media Player's scale).</summary>
        public int[] TickMarks;
        /// <summary>A selected stretch of the groove drawn white with arrows above it (Media Player's selection).</summary>
        public int SelStart = -1, SelEnd = -1;

        public event EventHandler ValueChanged;   // while you move it
        public event EventHandler Released;       // when you let go (or after a key)

        public Slider95()
        {
            SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = true;
            BackColor = Look.Face;
        }

        public int Minimum { get { return min; } set { min = value; if (max < min) max = min; Value = this.value; Invalidate(); } }
        public int Maximum { get { return max; } set { max = Math.Max(min, value); Value = this.value; Invalidate(); } }
        public int TickFrequency { get { return ticks; } set { ticks = Math.Max(1, value); Invalidate(); } }
        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(min, Math.Min(max, value));
                if (v == this.value) return;
                this.value = v; Invalidate();
            }
        }
        void SetByUser(int v)
        {
            v = Math.Max(min, Math.Min(max, v));
            if (v == value) return;
            value = v; Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }

        // ---- geometry ----
        int ThumbLong { get { return Look.P(21); } }    // across the groove
        int ThumbShort { get { return Look.P(11); } }   // along the groove
        int Length { get { return Vertical ? Height : Width; } }
        int Across { get { return Vertical ? Width : Height; } }
        int TrackStart { get { return ThumbShort / 2 + Look.P(4); } }
        int TrackEnd { get { return Length - ThumbShort / 2 - Look.P(4); } }
        int GrooveAcross
        {
            get
            {
                // the groove sits where the thumb's middle is; with ticks after it, the thumb is near the top/left
                int lead = Ticks == TickSide.Both ? (Across - ThumbLong) / 2 : Look.P(4);
                if (Wedge) lead = Across - ThumbLong - Look.P(4);
                return lead + ThumbLong / 2;
            }
        }
        int PosOf(int v)
        {
            if (max == min) return TrackStart;
            double k = (v - min) / (double)(max - min);
            if (Vertical && Reversed) k = 1 - k;
            return TrackStart + (int)Math.Round(k * (TrackEnd - TrackStart));
        }
        int ValueAt(int pos)
        {
            double k = (pos - TrackStart) / (double)Math.Max(1, TrackEnd - TrackStart);
            k = Math.Max(0, Math.Min(1, k));
            if (Vertical && Reversed) k = 1 - k;
            return min + (int)Math.Round(k * (max - min));
        }
        Rectangle ThumbRect
        {
            get
            {
                int p = PosOf(value), a = GrooveAcross - ThumbLong / 2;
                return Vertical ? new Rectangle(a, p - ThumbShort / 2, ThumbLong, ThumbShort) : new Rectangle(p - ThumbShort / 2, a, ThumbShort, ThumbLong);
            }
        }

        // ---- drawing ----
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int s = Look.S;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            int ga = GrooveAcross;
            // the groove: 4 pixels, sunken
            var groove = Vertical ? new Rectangle(ga - 2 * s, TrackStart - ThumbShort / 2, 4 * s, TrackEnd - TrackStart + ThumbShort)
                                  : new Rectangle(TrackStart - ThumbShort / 2, ga - 2 * s, TrackEnd - TrackStart + ThumbShort, 4 * s);
            if (SelStart >= 0 && SelEnd > SelStart)
            {
                using (var wb = new SolidBrush(Color.White)) g.FillRectangle(wb, groove);
                int a = PosOf(SelStart), bpos = PosOf(SelEnd);
                using (var nb = new SolidBrush(Look.Navy))
                    if (Vertical) g.FillRectangle(nb, groove.X + s, a, groove.Width - 2 * s, bpos - a);
                    else g.FillRectangle(nb, a, groove.Y + s, bpos - a, groove.Height - 2 * s);
            }
            Look.Sunken(g, groove);
            if (Wedge) DrawWedge(g);
            // tick marks
            if (Ticks != TickSide.None)
            {
                var marks = TickMarks;
                if (marks == null)
                {
                    var l = new System.Collections.Generic.List<int>();
                    for (int v = min; v <= max; v += ticks) l.Add(v);
                    if (l.Count == 0 || l[l.Count - 1] != max) l.Add(max);
                    marks = l.ToArray();
                }
                using (var kb = new SolidBrush(Color.Black))
                    foreach (int v in marks)
                    {
                        int p = PosOf(v);
                        bool end = v == min || v == max;
                        int len = (end ? 4 : 3) * s;
                        int after = ga + ThumbLong / 2 + 2 * s;
                        if (Vertical) g.FillRectangle(kb, after, p, len, s); else g.FillRectangle(kb, p, after, s, len);
                        if (Ticks == TickSide.Both)
                        {
                            int before = ga - ThumbLong / 2 - 2 * s - len;
                            if (Vertical) g.FillRectangle(kb, before, p, len, s); else g.FillRectangle(kb, p, before, s, len);
                        }
                    }
            }
            DrawThumb(g, ThumbRect, Ticks == TickSide.After && !Wedge);
            if (Focused && ShowFocusCues) Look.Focus(g, new Rectangle(0, 0, Width, Height));
        }

        /// <summary>The volume pop-up's sunken triangle: thin at the quiet end, wide at the loud end.</summary>
        void DrawWedge(Graphics g)
        {
            int s = Look.S, x = Look.P(4), w = Look.P(10);
            if (!Vertical) return;
            int top = TrackStart - ThumbShort / 2, bottom = TrackEnd + ThumbShort / 2;
            // wide at the top (loud), a point at the bottom (quiet)
            var pts = new[] { new Point(x + w, top), new Point(x + w, bottom), new Point(x + w - s, bottom), new Point(x, top) };
            using (var b = new SolidBrush(Look.Face)) g.FillPolygon(b, pts);
            using (var dark = new Pen(Look.Shadow, s)) using (var light = new Pen(Color.White, s))
            {
                g.DrawLine(dark, pts[3], pts[2]);            // the slanted side
                g.DrawLine(dark, pts[3], pts[0]);            // the top
                g.DrawLine(light, pts[0], pts[1]);           // the straight side
                g.DrawLine(light, pts[1], pts[2]);
            }
        }

        static void DrawThumb(Graphics g, Rectangle r, bool pointed)
        {
            int s = Look.S;
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
            if (!pointed) { Look.Raised(g, r); return; }
            // a horizontal slider's thumb with a point at the bottom (toward the ticks)
            bool vertical = r.Width > r.Height;
            if (!vertical)
            {
                int tip = r.Width / 2;
                var body = new Rectangle(r.X, r.Y, r.Width, r.Height - tip);
                using (var fb = new SolidBrush(Look.Face))
                    g.FillPolygon(fb, new[] { new Point(r.X, body.Bottom), new Point(r.Right, body.Bottom), new Point(r.X + tip, r.Bottom) });
                using (var w = new SolidBrush(Color.White)) { g.FillRectangle(w, r.X, r.Y, r.Width - s, s); g.FillRectangle(w, r.X, r.Y, s, body.Height); }
                using (var k = new SolidBrush(Color.Black)) g.FillRectangle(k, r.Right - s, r.Y, s, body.Height);
                using (var d = new SolidBrush(Look.Shadow)) g.FillRectangle(d, r.Right - 2 * s, r.Y + s, s, body.Height - s);
                for (int i = 0; i < tip; i += s)
                {
                    using (var w = new SolidBrush(Color.White)) g.FillRectangle(w, r.X + i, body.Bottom + i, s, s);
                    using (var k = new SolidBrush(Color.Black)) g.FillRectangle(k, r.Right - s - i, body.Bottom + i, s, s);
                    using (var d = new SolidBrush(Look.Shadow)) g.FillRectangle(d, r.Right - 2 * s - i, body.Bottom + i, s, s);
                }
            }
            else
            {
                int tip = r.Height / 2;
                var body = new Rectangle(r.X, r.Y, r.Width - tip, r.Height);
                using (var fb = new SolidBrush(Look.Face))
                    g.FillPolygon(fb, new[] { new Point(body.Right, r.Y), new Point(body.Right, r.Bottom), new Point(r.Right, r.Y + tip) });
                using (var w = new SolidBrush(Color.White)) { g.FillRectangle(w, r.X, r.Y, body.Width, s); g.FillRectangle(w, r.X, r.Y, s, r.Height - s); }
                using (var k = new SolidBrush(Color.Black)) g.FillRectangle(k, r.X, r.Bottom - s, body.Width, s);
                using (var d = new SolidBrush(Look.Shadow)) g.FillRectangle(d, r.X + s, r.Bottom - 2 * s, body.Width - s, s);
                for (int i = 0; i < tip; i += s)
                {
                    using (var w = new SolidBrush(Color.White)) g.FillRectangle(w, body.Right + i, r.Y + i, s, s);
                    using (var k = new SolidBrush(Color.Black)) g.FillRectangle(k, body.Right + i, r.Bottom - s - i, s, s);
                }
            }
        }

        // ---- mouse and keys ----
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            var t = ThumbRect;
            int at = Vertical ? e.Y : e.X;
            if (t.Contains(e.Location)) { dragging = true; grab = at - PosOf(value); Capture = true; return; }
            // clicking the groove pages toward the click, like 1995
            int dir = at < PosOf(value) ? -1 : 1;
            if (Vertical && Reversed) dir = -dir;
            SetByUser(value + dir * LargeChange);
            if (Released != null) Released(this, EventArgs.Empty);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;
            SetByUser(ValueAt((Vertical ? e.Y : e.X) - grab));
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging) return;
            dragging = false; Capture = false;
            if (Released != null) Released(this, EventArgs.Empty);
        }
        public bool Dragging { get { return dragging; } }

        protected override bool IsInputKey(Keys k)
        {
            switch (k & Keys.KeyCode) { case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: case Keys.Home: case Keys.End: case Keys.PageUp: case Keys.PageDown: return true; }
            return base.IsInputKey(k);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int up = Vertical && Reversed ? 1 : -1;
            switch (e.KeyCode)
            {
                case Keys.Left: SetByUser(value - SmallChange); break;
                case Keys.Right: SetByUser(value + SmallChange); break;
                case Keys.Up: SetByUser(value + up * SmallChange); break;
                case Keys.Down: SetByUser(value - up * SmallChange); break;
                case Keys.PageUp: SetByUser(value + up * LargeChange); break;
                case Keys.PageDown: SetByUser(value - up * LargeChange); break;
                case Keys.Home: SetByUser(Vertical && Reversed ? max : min); break;
                case Keys.End: SetByUser(Vertical && Reversed ? min : max); break;
                default: return;
            }
            e.Handled = true;
            if (Released != null) Released(this, EventArgs.Empty);
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}
