// Retro95 - Mines: the classic find-the-mines puzzle, with LED counters, the face button and best times.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Retro95
{
    internal class Mines : Window95
    {
        int cols = 9, rows = 9, mines = 10, level = 0;
        bool[,] mine, open, exploded; int[,] mark;   // mark: 0 none, 1 flag, 2 question
        bool started, over, won;
        int flags, seconds, opened;
        readonly Timer clock = new Timer { Interval = 1000 };
        readonly Field field;
        readonly Header header;
        readonly Random rnd = new Random();
        bool marks = Prefs.Get("MinesMarks", true);
        int cell { get { return Look.P(16); } }

        public Mines()
        {
            Text = "Mines";
            IconName = "mines";
            HasMaximize = false; Resizable = false;
            level = Prefs.Get("MinesLevel", 0);
            if (level == 3) { cols = Prefs.Get("MinesCols", 9); rows = Prefs.Get("MinesRows", 9); mines = Prefs.Get("MinesCount", 10); }
            else SetLevel(level, false);
            var menu = MakeMenu(this);
            var game = AddMenu(menu, "&Game");
            game.DropDownOpening += delegate
            {
                game.DropDownItems.Clear();
                game.DropDownItems.Add(Item("&New", Keys.F2, delegate { NewGame(); }));
                game.DropDownItems.Add(new ToolStripSeparator());
                string[] names = { "&Beginner", "&Intermediate", "&Expert", "&Custom..." };
                for (int i = 0; i < 4; i++) { int k = i; game.DropDownItems.Add(new ToolStripMenuItem(names[i], null, delegate { if (k == 3) Custom(); else SetLevel(k, true); }) { Checked = level == i }); }
                game.DropDownItems.Add(new ToolStripSeparator());
                game.DropDownItems.Add(new ToolStripMenuItem("&Marks (?)", null, delegate { marks = !marks; Prefs.Set("MinesMarks", marks); }) { Checked = marks });
                game.DropDownItems.Add(new ToolStripSeparator());
                game.DropDownItems.Add(Item("Best &Times...", Keys.None, delegate { BestTimes(); }));
                game.DropDownItems.Add(new ToolStripSeparator());
                game.DropDownItems.Add(Item("E&xit", Keys.None, delegate { Close(); }));
            };
            game.DropDownItems.Add(Item("&New", Keys.F2, delegate { NewGame(); }));
            AddMenu(menu, "&Help",
                Item("&How to Play", Keys.F1, delegate { Dialogs.Message(this, "Find all the mines without opening one.\n\nClick a square to open it. A number tells you how many mines touch that square. Right-click a square to flag it as a mine (right-click again for a question mark).\n\nWhen a number has all its mines flagged, click it with both buttons (or the middle button) to open the squares around it.\n\nYour first click is always safe.", "Mines", "info"); }),
                new ToolStripSeparator(),
                Item("&About Mines", Keys.None, delegate { Dialogs.About(this); }));
            header = new Header(this) { Dock = DockStyle.Top };
            field = new Field(this) { Dock = DockStyle.Fill };
            Controls.Add(field);
            Controls.Add(header);
            Controls.Add(menu);
            clock.Tick += delegate { if (seconds < 999) { seconds++; header.Invalidate(); } };
            NewGame();
        }

        void SetLevel(int k, bool restart)
        {
            level = k;
            if (k == 0) { cols = 9; rows = 9; mines = 10; }
            else if (k == 1) { cols = 16; rows = 16; mines = 40; }
            else if (k == 2) { cols = 30; rows = 16; mines = 99; }
            Prefs.Set("MinesLevel", k);
            if (restart) NewGame();
        }
        void Custom()
        {
            var h = Dialogs.Input(this, "Custom Field", "Height, width, mines (for example 20, 30, 120):", rows + ", " + cols + ", " + mines);
            if (h == null) return;
            var p = h.Split(',');
            int r, c, m;
            if (p.Length == 3 && int.TryParse(p[0].Trim(), out r) && int.TryParse(p[1].Trim(), out c) && int.TryParse(p[2].Trim(), out m))
            {
                rows = Math.Max(8, Math.Min(24, r)); cols = Math.Max(8, Math.Min(30, c)); mines = Math.Max(1, Math.Min((rows - 1) * (cols - 1), m));
                level = 3;
                Prefs.Set("MinesLevel", 3); Prefs.Set("MinesRows", rows); Prefs.Set("MinesCols", cols); Prefs.Set("MinesCount", mines);
                NewGame();
            }
        }

        void NewGame()
        {
            mine = new bool[cols, rows]; open = new bool[cols, rows]; exploded = new bool[cols, rows]; mark = new int[cols, rows];
            started = over = won = false; flags = 0; seconds = 0; opened = 0;
            clock.Stop();
            int edge = Look.P(12);
            int w = cols * cell + edge * 2, h = rows * cell + edge + Look.P(9);
            field.Size = new Size(w, h);
            header.Height = Look.P(52);
            var ms = MainMenuStrip;
            ClientSize = new Size(w + Padding.Horizontal, h + header.Height + (ms != null ? ms.Height : Look.P(20)) + Padding.Vertical);
            header.Face = 0;
            field.Invalidate(); header.Invalidate();
        }

        void PlaceMines(int sx, int sy)
        {
            int placed = 0;
            while (placed < mines)
            {
                int x = rnd.Next(cols), y = rnd.Next(rows);
                if (mine[x, y] || (Math.Abs(x - sx) <= 1 && Math.Abs(y - sy) <= 1 && cols * rows - 9 >= mines)) continue;
                if (x == sx && y == sy) continue;
                mine[x, y] = true; placed++;
            }
        }

        int Count(int x, int y)
        {
            int n = 0;
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                {
                    int a = x + dx, b = y + dy;
                    if ((dx != 0 || dy != 0) && a >= 0 && b >= 0 && a < cols && b < rows && mine[a, b]) n++;
                }
            return n;
        }
        int FlagsAround(int x, int y)
        {
            int n = 0;
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                {
                    int a = x + dx, b = y + dy;
                    if (a >= 0 && b >= 0 && a < cols && b < rows && mark[a, b] == 1) n++;
                }
            return n;
        }

        void Reveal(int x, int y)
        {
            if (over || open[x, y] || mark[x, y] == 1) return;
            if (!started) { started = true; PlaceMines(x, y); seconds = 1; clock.Start(); }
            if (mine[x, y]) { exploded[x, y] = true; Lose(); return; }
            var stack = new Stack<Point>(); stack.Push(new Point(x, y));
            while (stack.Count > 0)
            {
                var p = stack.Pop();
                if (open[p.X, p.Y] || mark[p.X, p.Y] == 1) continue;
                open[p.X, p.Y] = true; opened++;
                if (Count(p.X, p.Y) == 0)
                    for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                        {
                            int a = p.X + dx, b = p.Y + dy;
                            if (a >= 0 && b >= 0 && a < cols && b < rows && !open[a, b] && !mine[a, b]) stack.Push(new Point(a, b));
                        }
            }
            if (opened == cols * rows - mines) Win();
        }

        void Chord(int x, int y)
        {
            if (!open[x, y] || over) return;
            int n = Count(x, y);
            if (n == 0 || FlagsAround(x, y) != n) return;
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                {
                    int a = x + dx, b = y + dy;
                    if (a >= 0 && b >= 0 && a < cols && b < rows && !open[a, b] && mark[a, b] != 1) Reveal(a, b);
                }
        }

        void Lose() { over = true; clock.Stop(); header.Face = 2; field.Invalidate(); header.Invalidate(); }
        void Win()
        {
            over = true; won = true; clock.Stop(); header.Face = 3;
            for (int x = 0; x < cols; x++) for (int y = 0; y < rows; y++) if (mine[x, y]) mark[x, y] = 1;
            flags = mines;
            field.Invalidate(); header.Invalidate();
            if (level < 3)
            {
                int best = Prefs.Get("MinesBest" + level, 999);
                if (seconds < best)
                {
                    string[] names = { "beginner", "intermediate", "expert" };
                    var who = Dialogs.Input(this, "Mines", "You have the fastest time for " + names[level] + " level. Please type your name:", Prefs.Get("MinesName" + level, Environment.UserName));
                    Prefs.Set("MinesBest" + level, seconds);
                    Prefs.Set("MinesName" + level, string.IsNullOrEmpty(who) ? "Anonymous" : who);
                    BestTimes();
                }
            }
        }

        void BestTimes()
        {
            string[] names = { "Beginner:", "Intermediate:", "Expert:" };
            var s = "";
            for (int i = 0; i < 3; i++) s += names[i].PadRight(16) + Prefs.Get("MinesBest" + i, 999) + " seconds   " + Prefs.Get("MinesName" + i, "Anonymous") + "\n";
            Dialogs.Message(this, s, "Fastest Mine Sweepers", null);
        }

        protected override void OnFormClosed(FormClosedEventArgs e) { clock.Stop(); base.OnFormClosed(e); }

        // ---- the counter-and-face strip ----
        class Header : Control
        {
            readonly Mines g;
            public int Face;           // 0 smile, 1 surprised, 2 dead, 3 cool
            bool facePressed;
            public Header(Mines game) { g = game; DoubleBuffered = true; BackColor = Look.Face; }
            Rectangle FaceRect { get { int s = Look.P(26); return new Rectangle((Width - s) / 2, (Height - s) / 2 + Look.P(3), s, s); } }
            protected override void OnPaint(PaintEventArgs e)
            {
                var gr = e.Graphics; int k = Look.S;
                var outer = new Rectangle(0, 0, Width, Height);
                Look.Ring(gr, outer, Look.White, Look.Shadow); outer.Inflate(-k, -k); Look.Ring(gr, outer, Look.White, Look.Shadow); outer.Inflate(-k, -k); Look.Ring(gr, outer, Look.White, Look.Shadow);
                var box = new Rectangle(Look.P(9), Look.P(9), Width - Look.P(18), Height - Look.P(12));
                Look.Ring(gr, box, Look.Shadow, Look.White); box.Inflate(-k, -k); Look.Ring(gr, box, Look.Shadow, Look.White);
                Led(gr, Look.P(16), (Height - Look.P(23)) / 2 + Look.P(3), g.mines - g.flags);
                Led(gr, Width - Look.P(16) - Look.P(41), (Height - Look.P(23)) / 2 + Look.P(3), g.seconds);
                var fr = FaceRect;
                using (var b = new SolidBrush(Look.Face)) gr.FillRectangle(b, fr);
                if (facePressed) { Look.Ring(gr, fr, Look.Shadow, Look.Shadow); }
                else { Look.Ring(gr, fr, Look.Shadow, Look.Shadow); var r2 = Rectangle.Inflate(fr, -k, -k); Look.Ring(gr, r2, Look.White, Look.Shadow); }
                DrawFace(gr, fr, facePressed ? 0 : Face, facePressed ? k : 0);
            }
            void Led(Graphics gr, int x, int y, int v)
            {
                int k = Look.S;
                var r = new Rectangle(x, y, Look.P(41), Look.P(25));
                using (var b = new SolidBrush(Color.Black)) gr.FillRectangle(b, r);
                Look.Ring(gr, r, Look.Shadow, Look.White);
                string s = v < 0 ? "-" + Math.Min(99, -v).ToString("00") : Math.Min(999, v).ToString("000");
                for (int i = 0; i < 3; i++) Digit(gr, x + k + i * Look.P(13), y + k + k, s[i]);
            }
            static readonly string[] seg = { "1110111", "0010010", "1011101", "1011011", "0111010", "1101011", "1101111", "1010010", "1111111", "1111011" };
            static void Digit(Graphics gr, int x, int y, char c)
            {
                int k = Look.S;
                string on = c == '-' ? "0001000" : seg[c - '0'];
                // segments: 0 top, 1 top-left, 2 top-right, 3 middle, 4 bottom-left, 5 bottom-right, 6 bottom
                var rects = new[] {
                    new Rectangle(x + 2 * k, y, 7 * k, 2 * k), new Rectangle(x, y + 2 * k, 2 * k, 8 * k), new Rectangle(x + 9 * k, y + 2 * k, 2 * k, 8 * k),
                    new Rectangle(x + 2 * k, y + 10 * k, 7 * k, 2 * k), new Rectangle(x, y + 12 * k, 2 * k, 8 * k), new Rectangle(x + 9 * k, y + 12 * k, 2 * k, 8 * k),
                    new Rectangle(x + 2 * k, y + 20 * k, 7 * k, 2 * k) };
                for (int i = 0; i < 7; i++)
                    using (var b = new SolidBrush(on[i] == '1' ? Color.Red : Color.FromArgb(56, 0, 0))) gr.FillRectangle(b, rects[i]);
            }
            static void DrawFace(Graphics gr, Rectangle r, int face, int off)
            {
                int k = Look.S;
                var c = new Rectangle(r.X + 4 * k + off, r.Y + 4 * k + off, r.Width - 8 * k, r.Height - 8 * k);
                gr.SmoothingMode = SmoothingMode.None;
                using (var b = new SolidBrush(Color.Yellow)) gr.FillEllipse(b, c);
                using (var p = new Pen(Color.Black, k)) gr.DrawEllipse(p, c);
                int cx = c.X + c.Width / 2, cy = c.Y + c.Height / 2;
                using (var bk = new SolidBrush(Color.Black))
                using (var p = new Pen(Color.Black, k))
                {
                    switch (face)
                    {
                        case 0:
                            gr.FillRectangle(bk, cx - 4 * k, cy - 3 * k, 2 * k, 2 * k); gr.FillRectangle(bk, cx + 2 * k, cy - 3 * k, 2 * k, 2 * k);
                            gr.DrawArc(p, cx - 5 * k, cy - 4 * k, 10 * k, 9 * k, 30, 120); break;
                        case 1:
                            gr.FillRectangle(bk, cx - 4 * k, cy - 4 * k, 2 * k, 3 * k); gr.FillRectangle(bk, cx + 2 * k, cy - 4 * k, 2 * k, 3 * k);
                            gr.DrawEllipse(p, cx - 2 * k, cy + k, 4 * k, 4 * k); break;
                        case 2:
                            for (int i = -1; i <= 1; i++) { gr.FillRectangle(bk, cx - 4 * k + i * k, cy - 3 * k + i * k, k, k); gr.FillRectangle(bk, cx - 4 * k - i * k, cy - 3 * k + i * k, k, k); gr.FillRectangle(bk, cx + 3 * k + i * k, cy - 3 * k + i * k, k, k); gr.FillRectangle(bk, cx + 3 * k - i * k, cy - 3 * k + i * k, k, k); }
                            gr.DrawArc(p, cx - 5 * k, cy + 2 * k, 10 * k, 8 * k, 210, 120); break;
                        case 3:
                            gr.FillRectangle(bk, cx - 6 * k, cy - 4 * k, 12 * k, k);
                            gr.FillRectangle(bk, cx - 5 * k, cy - 4 * k, 4 * k, 3 * k); gr.FillRectangle(bk, cx + k, cy - 4 * k, 4 * k, 3 * k);
                            gr.DrawArc(p, cx - 5 * k, cy - 4 * k, 10 * k, 9 * k, 30, 120); break;
                    }
                }
            }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (FaceRect.Contains(e.Location) && e.Button == MouseButtons.Left) { facePressed = true; Capture = true; Invalidate(); } }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (!facePressed) return;
                facePressed = false; Capture = false; Invalidate();
                if (FaceRect.Contains(e.Location)) g.NewGame();
            }
        }

        // ---- the mine field ----
        class Field : Control
        {
            readonly Mines g;
            Point? press; bool both;
            static readonly Color[] numberColors = { Color.Empty, Color.Blue, Color.FromArgb(0, 128, 0), Color.Red, Color.FromArgb(0, 0, 128), Color.FromArgb(128, 0, 0), Color.FromArgb(0, 128, 128), Color.Black, Color.FromArgb(128, 128, 128) };
            readonly Font numFont = Look.MakeFont("Microsoft Sans Serif", 12, FontStyle.Bold);

            public Field(Mines game) { g = game; DoubleBuffered = true; BackColor = Look.Face; }
            int Edge { get { return Look.P(12); } }
            int GridX { get { return Edge - Look.P(3) + Look.P(3); } }
            int GridY { get { return Look.P(3); } }

            protected override void OnPaint(PaintEventArgs e)
            {
                var gr = e.Graphics; int k = Look.S, c = g.cell;
                var outer = new Rectangle(0, 0, Width, Height);
                Look.Ring(gr, outer, Look.White, Look.Shadow); outer.Inflate(-k, -k); Look.Ring(gr, outer, Look.White, Look.Shadow); outer.Inflate(-k, -k); Look.Ring(gr, outer, Look.White, Look.Shadow);
                var box = new Rectangle(GridX - 3 * k, GridY + Look.P(6) - 3 * k, g.cols * c + 6 * k, g.rows * c + 6 * k);
                Look.Ring(gr, box, Look.Shadow, Look.White); box.Inflate(-k, -k); Look.Ring(gr, box, Look.Shadow, Look.White); box.Inflate(-k, -k); Look.Ring(gr, box, Look.Shadow, Look.White);
                for (int x = 0; x < g.cols; x++)
                    for (int y = 0; y < g.rows; y++)
                        DrawCell(gr, x, y);
            }
            Rectangle CellRect(int x, int y) { int c = g.cell; return new Rectangle(GridX + x * c, GridY + Look.P(6) + y * c, c, c); }

            bool Pressed(int x, int y)
            {
                if (press == null || g.over) return false;
                var p = press.Value;
                if (both) return Math.Abs(p.X - x) <= 1 && Math.Abs(p.Y - y) <= 1 && !g.open[x, y] && g.mark[x, y] != 1;
                return p.X == x && p.Y == y && !g.open[x, y] && g.mark[x, y] != 1;
            }

            void DrawCell(Graphics gr, int x, int y)
            {
                int k = Look.S;
                var r = CellRect(x, y);
                bool isOpen = g.open[x, y] || (g.over && g.mine[x, y] && g.mark[x, y] != 1) || (g.over && g.mark[x, y] == 1 && !g.mine[x, y]);
                if (isOpen || Pressed(x, y))
                {
                    using (var b = new SolidBrush(g.exploded[x, y] ? Color.Red : Look.Face)) gr.FillRectangle(b, r);
                    using (var b = new SolidBrush(Look.Shadow)) { gr.FillRectangle(b, r.X, r.Y, r.Width, k); gr.FillRectangle(b, r.X, r.Y, k, r.Height); }
                    if (!isOpen) return;
                    if (g.mine[x, y]) { DrawMine(gr, r); return; }
                    if (g.mark[x, y] == 1) { DrawMine(gr, r); using (var p = new Pen(Color.Red, 2 * k)) { gr.DrawLine(p, r.X + 3 * k, r.Y + 3 * k, r.Right - 3 * k, r.Bottom - 3 * k); gr.DrawLine(p, r.Right - 3 * k, r.Y + 3 * k, r.X + 3 * k, r.Bottom - 3 * k); } return; }
                    int n = g.Count(x, y);
                    if (n > 0) TextRenderer.DrawText(gr, n.ToString(), numFont, new Rectangle(r.X + k, r.Y + k, r.Width, r.Height), numberColors[n], TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    return;
                }
                using (var b = new SolidBrush(Look.Face)) gr.FillRectangle(b, r);
                Look.Ring(gr, r, Look.White, Look.Shadow);
                Look.Ring(gr, Rectangle.Inflate(r, -k, -k), Look.White, Look.Shadow);
                if (g.mark[x, y] == 1) DrawFlag(gr, r);
                else if (g.mark[x, y] == 2) TextRenderer.DrawText(gr, "?", numFont, r, Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            static void DrawMine(Graphics gr, Rectangle r)
            {
                int k = Look.S, cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                using (var b = new SolidBrush(Color.Black))
                {
                    gr.FillRectangle(b, cx - 3 * k, cy - 4 * k, 7 * k, 9 * k); gr.FillRectangle(b, cx - 4 * k, cy - 3 * k, 9 * k, 7 * k);
                    gr.FillRectangle(b, cx, cy - 6 * k, k, 13 * k); gr.FillRectangle(b, cx - 6 * k, cy, 13 * k, k);
                    gr.FillRectangle(b, cx - 4 * k, cy - 4 * k, k, k); gr.FillRectangle(b, cx + 4 * k, cy - 4 * k, k, k); gr.FillRectangle(b, cx - 4 * k, cy + 4 * k, k, k); gr.FillRectangle(b, cx + 4 * k, cy + 4 * k, k, k);
                }
                using (var w = new SolidBrush(Color.White)) gr.FillRectangle(w, cx - 2 * k, cy - 2 * k, 2 * k, 2 * k);
            }
            static void DrawFlag(Graphics gr, Rectangle r)
            {
                int k = Look.S, cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                using (var red = new SolidBrush(Color.Red)) gr.FillPolygon(red, new[] { new Point(cx + k, cy - 5 * k), new Point(cx + k, cy + k), new Point(cx - 4 * k, cy - 2 * k) });
                using (var bk = new SolidBrush(Color.Black))
                {
                    gr.FillRectangle(bk, cx, cy - k, k, 4 * k);
                    gr.FillRectangle(bk, cx - 2 * k, cy + 3 * k, 5 * k, k); gr.FillRectangle(bk, cx - 4 * k, cy + 4 * k, 9 * k, 2 * k);
                }
            }

            Point? At(Point p)
            {
                int c = g.cell;
                int x = (p.X - GridX), y = (p.Y - GridY - Look.P(6));
                if (x < 0 || y < 0) return null;
                x /= c; y /= c;
                if (x >= g.cols || y >= g.rows) return null;
                return new Point(x, y);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (g.over) return;
                var p = At(e.Location);
                if (p == null) return;
                var mb = Control.MouseButtons;
                if (e.Button == MouseButtons.Right && (mb & MouseButtons.Left) == 0)
                {
                    int x = p.Value.X, y = p.Value.Y;
                    if (g.open[x, y]) return;
                    int m = g.mark[x, y];
                    if (m == 0) { g.mark[x, y] = 1; g.flags++; }
                    else if (m == 1) { g.mark[x, y] = g.marks ? 2 : 0; g.flags--; }
                    else g.mark[x, y] = 0;
                    Invalidate(); g.header.Invalidate();
                    return;
                }
                both = (mb & (MouseButtons.Left | MouseButtons.Right)) == (MouseButtons.Left | MouseButtons.Right) || e.Button == MouseButtons.Middle;
                press = p; Capture = true;
                g.header.Face = 1; g.header.Invalidate();
                Invalidate();
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (press == null) return;
                var p = At(e.Location);
                if (p != press) { press = p ?? new Point(-9, -9); Invalidate(); }
            }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (press == null) return;
                var p = At(e.Location);
                bool chord = both;
                press = null; both = false; Capture = false;
                if (!g.over) g.header.Face = 0;
                if (p != null && !g.over)
                {
                    if (chord) g.Chord(p.Value.X, p.Value.Y);
                    else if (g.open[p.Value.X, p.Value.Y]) g.Chord(p.Value.X, p.Value.Y);
                    else g.Reveal(p.Value.X, p.Value.Y);
                }
                Invalidate(); g.header.Invalidate();
            }
        }
    }
}
