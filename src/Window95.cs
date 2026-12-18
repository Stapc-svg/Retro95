// Retro95 - a window with the 1995 frame: raised grey border, navy title bar, the three little caption buttons.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Retro95
{
    internal class Window95 : Form
    {
        public bool Resizable = true, HasMinimize = true, HasMaximize = true, HasHelp = false;
        string iconName = "app";
        /// <summary>The program this window stacks with on the taskbar, when it isn't the process's own
        /// (a window the shell opens itself, like Screenshot).</summary>
        protected string Group;
        bool active;
        int down = -1;      // caption button held down: 0 minimize, 1 maximize, 2 close, 3 help
        bool downInside;
        static int cascade;

        public int F { get { return Look.P(4); } }          // frame thickness
        public int T { get { return Look.P(18); } }         // title bar height

        public Window95()
        {
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Look.Face;
            Font = Look.UI;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            Padding = new Padding(F, F + T + Look.S, F, F);
            MinimumSize = new Size(Look.P(120), Look.P(60));
            var wa = Screen.PrimaryScreen.WorkingArea;
            int step = Look.P(22);
            int k = cascade++ % 8;
            Location = new Point(wa.X + Look.P(30) + k * step, wa.Y + Look.P(20) + k * step);
            SetStyle(ControlStyles.ResizeRedraw, true);
            Text95.Hook(this);
        }

        public string IconName
        {
            get { return iconName; }
            set { iconName = value; var ic = Icons.AsIcon(value); if (ic != null) Icon = ic; Invalidate(); }
        }

        /// <summary>Makes a fixed-size dialog: no minimize or maximize, not in the taskbar.</summary>
        public void MakeDialog()
        {
            Resizable = false; HasMinimize = false; HasMaximize = false;
            ShowInTaskbar = false; MinimizeBox = false; MaximizeBox = false;
        }

        /// <summary>Sizes the window so its inside (below the title bar) is this big.</summary>
        public void SetInnerSize(int w, int h)
        {
            ClientSize = new Size(w + Padding.Horizontal, h + Padding.Vertical);
        }
        public Rectangle Inner { get { return new Rectangle(Padding.Left, Padding.Top, ClientSize.Width - Padding.Horizontal, ClientSize.Height - Padding.Vertical); } }

        public void CenterOn(Form owner)
        {
            Rectangle area = owner != null && owner.Visible ? owner.Bounds : Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);
            var wa = Screen.FromPoint(Location).WorkingArea;
            if (Right > wa.Right) Left = wa.Right - Width;
            if (Bottom > wa.Bottom) Top = wa.Bottom - Height;
            if (Left < wa.Left) Left = wa.Left;
            if (Top < wa.Top) Top = wa.Top;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style |= Native.WS_SYSMENU | (HasMinimize ? Native.WS_MINIMIZEBOX : 0) | (HasMaximize ? Native.WS_MAXIMIZEBOX : 0);
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.SquareCorners(Handle);
            UpdateMaxBounds();
            // which Retro95 program this window belongs to, so the taskbar can stack its windows together
            TaskGroups.Mark(Handle, Group ?? Program.AppName ?? GetType().Name);
        }
        protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); if (WindowState == FormWindowState.Normal) UpdateMaxBounds(); }

        /// <summary>Where "maximized" puts the window: the work area (above the taskbar), frame just off the edges.</summary>
        void UpdateMaxBounds()
        {
            try
            {
                var scr = Screen.FromControl(this);
                var wa = scr.WorkingArea;
                wa.Inflate(F - Look.S, F - Look.S);
                MaximizedBounds = new Rectangle(wa.X - scr.Bounds.X, wa.Y - scr.Bounds.Y, wa.Width, wa.Height);
            }
            catch { }
        }

        protected override void OnActivated(EventArgs e) { active = true; Invalidate(new Rectangle(0, 0, Width, F + T)); base.OnActivated(e); }
        protected override void OnDeactivate(EventArgs e) { active = false; Invalidate(new Rectangle(0, 0, Width, F + T)); base.OnDeactivate(e); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(new Rectangle(0, 0, Width, F + T)); }

        Rectangle TitleRect { get { int o = Look.P(3); return new Rectangle(o, o, Width - 2 * o, T); } }

        Rectangle ButtonRect(int which)
        {
            var t = TitleRect;
            int bw = Look.P(16), bh = Look.P(14), y = t.Y + (t.Height - bh) / 2;
            int x = t.Right - Look.P(2) - bw;        // close
            if (which == 2) return new Rectangle(x, y, bw, bh);
            x -= Look.P(2);
            if (which == 3) return HasHelp ? new Rectangle(x - bw, y, bw, bh) : Rectangle.Empty;
            if (!HasMaximize && !HasMinimize) return Rectangle.Empty;
            x -= bw;
            if (which == 1) return HasMaximize ? new Rectangle(x, y, bw, bh) : Rectangle.Empty;
            if (HasMaximize) x -= bw;
            if (which == 0) return HasMinimize ? new Rectangle(x, y, bw, bh) : Rectangle.Empty;
            return Rectangle.Empty;
        }

        int ButtonAt(Point p)
        {
            for (int i = 0; i < 4; i++) { var r = ButtonRect(i); if (!r.IsEmpty && r.Contains(p)) return i; }
            return -1;
        }
        Rectangle IconRect { get { var t = TitleRect; int s = Look.P(16); return new Rectangle(t.X + Look.P(2), t.Y + (t.Height - s) / 2, s, s); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width, Height);
            Look.Frame(g, r);
            var t = TitleRect;
            bool on = active || ContainsFocus;
            Look.FillTitle(g, t, on);
            int tx = t.X + Look.P(3);
            if (Icon != null)
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(Icons.Get(iconName, false), IconRect);
                tx = IconRect.Right + Look.P(3);
            }
            int right = t.Right;
            for (int i = 0; i < 4; i++) { var br = ButtonRect(i); if (!br.IsEmpty) right = Math.Min(right, br.X); }
            Look.Text(g, Text, Look.Bold, Look.TitleText(on), new Rectangle(tx, t.Y, right - tx - Look.S, t.Height),
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            for (int i = 0; i < 4; i++) DrawCaptionButton(g, i);
        }

        void DrawCaptionButton(Graphics g, int which)
        {
            var r = ButtonRect(which);
            if (r.IsEmpty) return;
            PaintCaptionButton(g, r, which, down == which && downInside, WindowState == FormWindowState.Maximized, true);
        }

        /// <summary>One 1995 caption button: 0 minimize, 1 maximize/restore, 2 close, 3 help.</summary>
        public static void PaintCaptionButton(Graphics g, Rectangle r, int which, bool pressed, bool maximized, bool enabled)
        {
            PaintCaptionButton(g, r, which, pressed, maximized, enabled, Look.S);
        }

        /// <summary>The same, drawn at a given pixel scale (the buttons on other apps follow the size of their title bar).</summary>
        public static void PaintCaptionButton(Graphics g, Rectangle r, int which, bool pressed, bool maximized, bool enabled, int s)
        {
            if (!enabled) pressed = false;
            if (Skin.Modern)
            {
                // the later looks: a rounded glossy button (close in red) with a light glyph
                Skin.CaptionButton(g, r, which, pressed, enabled, s);
                Glyph(g, r, which, pressed, maximized, Skin.Glyph(which), 0, s);
                return;
            }
            using (var b = new SolidBrush(Look.Face)) g.FillRectangle(b, r);
            if (pressed) Look.Pressed(g, r, s); else Look.Raised(g, r, s);
            if (enabled) Glyph(g, r, which, pressed, maximized, Color.Black, 0, s);
            else { Glyph(g, r, which, false, maximized, Color.White, s, s); Glyph(g, r, which, false, maximized, Look.Shadow, 0, s); }
        }

        static void Glyph(Graphics g, Rectangle r, int which, bool pressed, bool maximized, Color color, int shift, int s)
        {
            int o = (pressed ? s : 0) + shift;
            int cx = r.X + r.Width / 2 - s + o, cy = r.Y + r.Height / 2 - s + o;
            using (var k = new SolidBrush(color))
            {
                switch (which)
                {
                    case 0: g.FillRectangle(k, cx - 3 * s, cy + 3 * s, 6 * s, 2 * s); break;
                    case 1:
                        if (maximized)
                        {
                            g.FillRectangle(k, cx - 2 * s, cy - 4 * s, 6 * s, s); g.FillRectangle(k, cx - 2 * s, cy - 4 * s, s, 2 * s);
                            g.FillRectangle(k, cx + 3 * s, cy - 4 * s, s, 5 * s); g.FillRectangle(k, cx + 2 * s, cy, s, s);
                            g.FillRectangle(k, cx - 4 * s, cy - 2 * s, 6 * s, 2 * s);
                            g.FillRectangle(k, cx - 4 * s, cy - 2 * s, s, 6 * s); g.FillRectangle(k, cx + s, cy - 2 * s, s, 6 * s);
                            g.FillRectangle(k, cx - 4 * s, cy + 3 * s, 6 * s, s);
                        }
                        else
                        {
                            g.FillRectangle(k, cx - 4 * s, cy - 4 * s, 9 * s, 2 * s);
                            g.FillRectangle(k, cx - 4 * s, cy - 4 * s, s, 9 * s); g.FillRectangle(k, cx + 4 * s, cy - 4 * s, s, 9 * s);
                            g.FillRectangle(k, cx - 4 * s, cy + 4 * s, 9 * s, s);
                        }
                        break;
                    case 2:
                        for (int i = 0; i < 6; i++)
                        {
                            g.FillRectangle(k, cx - 3 * s + i * s, cy - 3 * s + i * s, 2 * s, s);
                            g.FillRectangle(k, cx + 2 * s - i * s, cy - 3 * s + i * s, 2 * s, s);
                        }
                        break;
                    case 3:
                        using (var f = Look.MakeFont("Microsoft Sans Serif", 11, FontStyle.Bold))
                            Look.Text(g, "?", f, color, new Rectangle(r.X + o, r.Y + o, r.Width, r.Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                        break;
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int b = ButtonAt(e.Location);
            if (e.Button == MouseButtons.Left && b >= 0) { down = b; downInside = true; Capture = true; Invalidate(ButtonRect(b)); return; }
            if (Icon != null && IconRect.Contains(e.Location))
            {
                if (e.Clicks >= 2) { Close(); return; }
                ShowSystemMenu(PointToScreen(new Point(TitleRect.X, TitleRect.Bottom)));
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (down >= 0) { bool inside = ButtonRect(down).Contains(e.Location); if (inside != downInside) { downInside = inside; Invalidate(ButtonRect(down)); } }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (down < 0) return;
            int b = down; bool hit = ButtonRect(b).Contains(e.Location);
            down = -1; Capture = false; Invalidate();
            if (!hit) return;
            if (b == 0) WindowState = FormWindowState.Minimized;
            else if (b == 1) ToggleMaximize();
            else if (b == 2) Close();
            else if (b == 3) OnHelpButtonClicked(new System.ComponentModel.CancelEventArgs());
        }

        public void ToggleMaximize()
        {
            if (!HasMaximize) return;
            if (WindowState == FormWindowState.Maximized) { Sounds.Play("restore"); WindowState = FormWindowState.Normal; }
            else
            {
                Sounds.Play("maximize");
                UpdateMaxBounds();
                WindowState = FormWindowState.Maximized;
            }
            Invalidate();
        }

        public void ShowSystemMenu(Point screen)
        {
            var m = new ContextMenuStrip { Renderer = Look.Renderer, Font = Look.UI, ShowImageMargin = true };
            bool max = WindowState == FormWindowState.Maximized, min = WindowState == FormWindowState.Minimized;
            var restore = new ToolStripMenuItem("&Restore", null, delegate { WindowState = FormWindowState.Normal; }) { Enabled = max || min };
            var minimize = new ToolStripMenuItem("Mi&nimize", null, delegate { WindowState = FormWindowState.Minimized; }) { Enabled = HasMinimize && !min };
            var maximize = new ToolStripMenuItem("Ma&ximize", null, delegate { if (!max) ToggleMaximize(); }) { Enabled = HasMaximize && !max };
            // Move and Size work like 1995: pick one, then use the arrow keys or the mouse, and press Enter (or click) to finish
            var move = new ToolStripMenuItem("&Move", null, delegate { BeginInvoke((MethodInvoker)delegate { SysCommand(SC_MOVE); }); }) { Enabled = !max && !min };
            var size = new ToolStripMenuItem("&Size", null, delegate { BeginInvoke((MethodInvoker)delegate { SysCommand(SC_SIZE); }); }) { Enabled = Resizable && !max && !min };
            var close = new ToolStripMenuItem("&Close", null, delegate { Close(); }) { ShortcutKeyDisplayString = "Alt+F4", Font = Look.Bold };
            m.Items.AddRange(new ToolStripItem[] { restore, move, size, minimize, maximize, new ToolStripSeparator(), close });
            m.Closed += delegate { BeginInvoke((MethodInvoker)delegate { m.Dispose(); }); };
            m.Show(screen);
        }

        const int SC_SIZE = 0xF000, SC_MOVE = 0xF010, WM_SYSCOMMAND = 0x112;
        void SysCommand(int cmd)
        {
            if (!Native.IsWindows) return;
            Activate();
            Native.SendMessage(Handle, WM_SYSCOMMAND, (IntPtr)cmd, IntPtr.Zero);
        }

        /// <summary>The size grip in the bottom-right corner (status bars draw it; it drags the window bigger or smaller).</summary>
        public Rectangle GripZone { get { int z = Look.P(16); return new Rectangle(Width - F - z, Height - F - z, z + F, z + F); } }

        const int HTCLIENT = 1, HTCAPTION = 2, HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_NCHITTEST)
            {
                base.WndProc(ref m);
                long lp = m.LParam.ToInt64();
                var p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                int g = F;
                if (Resizable && WindowState == FormWindowState.Normal)
                {
                    int c = Look.P(12);
                    bool l = p.X < g, r = p.X >= Width - g, t = p.Y < g, b = p.Y >= Height - g;
                    bool lc = p.X < c, rc = p.X >= Width - c, tc = p.Y < c, bc = p.Y >= Height - c;
                    if ((t && lc) || (l && tc)) { m.Result = (IntPtr)HTTOPLEFT; return; }
                    if ((t && rc) || (r && tc)) { m.Result = (IntPtr)HTTOPRIGHT; return; }
                    if ((b && lc) || (l && bc)) { m.Result = (IntPtr)HTBOTTOMLEFT; return; }
                    if ((b && rc) || (r && bc)) { m.Result = (IntPtr)HTBOTTOMRIGHT; return; }
                    if (l) { m.Result = (IntPtr)HTLEFT; return; }
                    if (r) { m.Result = (IntPtr)HTRIGHT; return; }
                    if (t) { m.Result = (IntPtr)HTTOP; return; }
                    if (b) { m.Result = (IntPtr)HTBOTTOM; return; }
                    if (GripZone.Contains(p)) { m.Result = (IntPtr)HTBOTTOMRIGHT; return; }
                }
                var tr = TitleRect;
                if (tr.Contains(p) && ButtonAt(p) < 0 && !(Icon != null && IconRect.Contains(p)))
                {
                    m.Result = (IntPtr)(WindowState == FormWindowState.Maximized ? HTCAPTION : HTCAPTION);
                    return;
                }
                m.Result = (IntPtr)HTCLIENT;
                return;
            }
            if (m.Msg == Native.WM_NCLBUTTONDBLCLK && m.WParam.ToInt32() == HTCAPTION) { ToggleMaximize(); return; }
            if (m.Msg == 0xA4 /* WM_NCRBUTTONDOWN */ && m.WParam.ToInt32() == HTCAPTION) return;
            if (m.Msg == 0xA5 /* WM_NCRBUTTONUP */ && m.WParam.ToInt32() == HTCAPTION) { ShowSystemMenu(Cursor.Position); return; }
            if (m.Msg == 0xA1 /* WM_NCLBUTTONDOWN */ && m.WParam.ToInt32() == HTCAPTION && WindowState == FormWindowState.Maximized) { Activate(); return; }
            if (m.Msg == 0x313 /* WM_POPUPSYSTEMMENU from the taskbar */) { ShowSystemMenu(Cursor.Position); return; }
            base.WndProc(ref m);
        }

        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Alt && e.KeyCode == Keys.Space) { e.Handled = true; ShowSystemMenu(PointToScreen(new Point(TitleRect.X, TitleRect.Bottom))); }
        }

        // ---- helpers for building windows ----

        public static MenuStrip MakeMenu(Form f)
        {
            var ms = new MenuStrip { Renderer = Look.Renderer, Font = Look.UI, Dock = DockStyle.Top, Padding = new Padding(0), BackColor = Look.Face, GripStyle = ToolStripGripStyle.Hidden };
            f.MainMenuStrip = ms;
            return ms;
        }
        public static ToolStripMenuItem Item(string text, Keys keys, EventHandler click)
        {
            var it = new ToolStripMenuItem(text, null, click);
            if (keys != Keys.None) { it.ShortcutKeys = keys; }
            return it;
        }
        public static ToolStripMenuItem AddMenu(MenuStrip ms, string text, params ToolStripItem[] items)
        {
            var it = new ToolStripMenuItem(text);
            it.DropDown.Renderer = Look.Renderer;
            ((ToolStripDropDownMenu)it.DropDown).ShowImageMargin = true;
            it.DropDownItems.AddRange(items);
            ms.Items.Add(it);
            return it;
        }
        public static ToolStrip MakeToolbar()
        {
            var ts = new ToolStrip { Renderer = Look.Renderer, Font = Look.UI, GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top, ImageScalingSize = new Size(Look.P(16), Look.P(16)), Padding = new Padding(Look.P(2), Look.P(2), 0, Look.P(2)), AutoSize = true, CanOverflow = false };
            return ts;
        }
        public static ToolStripButton ToolButton(string icon, string tip, EventHandler click)
        {
            return new ToolStripButton(null, Icons.Get(icon, false), click) { ToolTipText = tip, DisplayStyle = ToolStripItemDisplayStyle.Image, AutoSize = false, Size = new Size(Look.P(23), Look.P(22)), ImageScaling = ToolStripItemImageScaling.None };
        }
        public static StatusStrip MakeStatus()
        {
            return new StatusStrip95 { Renderer = Look.Renderer, Font = Look.UI, SizingGrip = false, BackColor = Look.Face, Padding = new Padding(Look.P(2), Look.P(2), Look.P(2), 0) };
        }
        public static ToolStripStatusLabel Pane(string text, bool spring)
        {
            return new ToolStripStatusLabel(text) { Spring = spring, TextAlign = ContentAlignment.MiddleLeft, BorderSides = ToolStripStatusLabelBorderSides.All, BorderStyle = Border3DStyle.SunkenOuter, Margin = new Padding(0, 0, Look.P(2), 0) };
        }
    }

    /// <summary>A status bar with the 1995 size grip when its window can be resized. The grip hands the mouse to the window,
    /// which then sizes from its bottom-right corner.</summary>
    internal class StatusStrip95 : StatusStrip
    {
        Window95 Owner95 { get { return FindForm() as Window95; } }
        void UpdateGrip()
        {
            var w = Owner95;
            bool want = w != null && w.Resizable && w.WindowState != FormWindowState.Maximized;
            if (SizingGrip != want) SizingGrip = want;
        }
        protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); UpdateGrip(); }
        protected override void OnLayout(LayoutEventArgs e) { UpdateGrip(); base.OnLayout(e); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); if (SizingGrip) Renderer95.Grip(e.Graphics, Size); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_NCHITTEST && SizingGrip)
            {
                long lp = m.LParam.ToInt64();
                var p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                int z = Look.P(16);
                if (p.X >= Width - z && p.Y >= Height - z) { m.Result = (IntPtr)(-1); return; }   // HTTRANSPARENT: let the window answer
            }
            base.WndProc(ref m);
        }
    }

    /// <summary>A panel with a sunken 1995 edge (for lists, canvases and text fields).</summary>
    internal class SunkenPanel : Panel
    {
        public SunkenPanel() { Padding = new Padding(Look.P(2)); DoubleBuffered = true; BackColor = Look.Face; }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); Look.Sunken(e.Graphics, new Rectangle(0, 0, Width, Height)); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
    }

    /// <summary>A push button drawn the 1995 way (bold black ring when it's the default).</summary>
    internal class Button95 : Button
    {
        public Button95(string text) { Text = text; Font = Look.UI; FlatStyle = FlatStyle.Standard; UseVisualStyleBackColor = false; BackColor = Look.Face; Size = new Size(Look.P(75), Look.P(23)); }
        public Button95(string text, EventHandler click) : this(text) { Click += click; }
    }
}
