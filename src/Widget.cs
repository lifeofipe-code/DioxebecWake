using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Dioxebec.Wake
{
    // The floating widget. Full mode: header (logo, title, minimise, close) + two toggle rows.
    // Mini mode: a small logo bubble. Drag anywhere to move; drag a corner (or Ctrl+wheel) to resize.
    class WidgetForm : Form
    {
        // layout in logical pixels at zoom 1.0
        const int W = 262, HEAD = 28, ROW = 44, H = HEAD + 2 * ROW, BUB = 48, GRIP = 12;
        // collapsed: grip strip + two icon/switch rows
        const int CW = 106, CGRIP = 14, CROW = 40, CH = CGRIP + 2 * CROW;
        const float ZMin = 0.7f, ZMax = 2.0f;

        enum Drag { None, Pending, Move, Resize }
        enum Mode { Full = 0, Collapsed = 1, Mini = 2 }

        readonly float s; // DPI scale
        float z;          // user zoom
        float k;          // s * z
        Font textFont, headFont;

        readonly System.Windows.Forms.Timer animTimer, blackTimer;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly ToolStripMenuItem miShow, miMini, miCollapse, miStartup;
        readonly Icon trayIcon;

        Mode mode = Mode.Full, lastMode = Mode.Full; // lastMode: what Restore returns to
        bool mini { get { return mode == Mode.Mini; } }
        bool keepAwake, black, dwmRounded;
        float knob0, knob1;
        string hover = "";

        Drag drag;
        int corner;            // 0 TL, 1 TR, 2 BL, 3 BR
        Point downCursor, downLocation, anchor;

        BlackForm[] blackForms;
        int blackStartTick;
        bool blackArmed;

        public WidgetForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Theme.Bg;
            Text = "Dioxebec Wake";

            using (Graphics g = CreateGraphics()) s = g.DpiX / 96f;
            z = Math.Max(ZMin, Math.Min(ZMax, Settings.GetInt("Zoom", 100) / 100f));
            k = s * z;
            int m = Settings.GetInt("Mode", Settings.GetInt("Mini", 0) == 1 ? 2 : 0);
            mode = m == 1 ? Mode.Collapsed : m == 2 ? Mode.Mini : Mode.Full;
            lastMode = Settings.GetInt("LastMode", 0) == 1 ? Mode.Collapsed : Mode.Full;
            RebuildFonts();
            ClientSize = CurrentSize();

            keepAwake = Settings.GetInt("KeepAwake", 0) == 1;
            knob0 = keepAwake ? 1 : 0;

            int x = Settings.GetInt("X", int.MinValue), y = Settings.GetInt("Y", int.MinValue);
            Location = (x == int.MinValue || y == int.MinValue) ? DefaultPosition() : ClampPoint(new Point(x, y));

            animTimer = new System.Windows.Forms.Timer();
            animTimer.Interval = 15;
            animTimer.Tick += delegate { AnimTick(); };

            blackTimer = new System.Windows.Forms.Timer();
            blackTimer.Interval = 100;
            blackTimer.Tick += delegate { BlackTick(); };

            menu = new ContextMenuStrip();
            miShow = new ToolStripMenuItem("Hide widget", null, delegate { if (Visible) Hide(); else ShowWidget(); });
            miMini = new ToolStripMenuItem("Minimize", null, delegate { ShowWidget(); SetMode(mini ? lastMode : Mode.Mini); });
            miCollapse = new ToolStripMenuItem("Collapse", null, delegate
            {
                ShowWidget();
                SetMode(mode == Mode.Collapsed ? Mode.Full : Mode.Collapsed);
            });
            ToolStripMenuItem miReset = new ToolStripMenuItem("Reset size and position", null, delegate
            {
                ShowWidget();
                z = 1f; k = s; mode = Mode.Full; lastMode = Mode.Full;
                Settings.SetInt("Zoom", 100); Settings.SetInt("Mode", 0); Settings.SetInt("LastMode", 0);
                RebuildFonts();
                Size sz = CurrentSize();
                ClientSize = sz;
                Location = DefaultPosition();
                UpdateRegion();
                SavePosition();
                Invalidate();
            });
            // Store (MSIX) version: startup is a Windows setting (StartupTask in the manifest),
            // so open Settings > Apps > Startup instead of writing the Run key.
            bool packaged = Native.IsPackaged;
            miStartup = new ToolStripMenuItem(packaged ? "Start with Windows..." : "Start with Windows", null, delegate
            {
                if (packaged)
                {
                    try { System.Diagnostics.Process.Start("ms-settings:startupapps"); } catch { }
                    return;
                }
                Settings.StartWithWindows = !Settings.StartWithWindows;
            });
            ToolStripMenuItem miExit = new ToolStripMenuItem("Exit", null, delegate { Close(); });
            menu.Items.AddRange(new ToolStripItem[] { miShow, miCollapse, miMini, miReset, miStartup, new ToolStripSeparator(), miExit });
            menu.Opening += delegate
            {
                miShow.Text = Visible ? "Hide widget" : "Show widget";
                miMini.Text = mini ? "Restore" : "Minimize";
                miCollapse.Text = mode == Mode.Collapsed ? "Expand" : "Collapse (buttons only)";
                miStartup.Checked = !packaged && Settings.StartWithWindows;
            };

            trayIcon = Brand.MakeIcon(Math.Max(SystemInformation.SmallIconSize.Width, 16));
            tray = new NotifyIcon();
            tray.Icon = trayIcon;
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object o, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { ShowWidget(); if (mini) SetMode(lastMode); }
            };
            tray.Visible = true;

            ApplyPower();
            Brightness.Restore(); // in case a previous run exited while dimmed
            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        }

        // Preview-only: used by the build's asset generator (AssetGen) to render Store
        // screenshots. No tray icon, no settings, no power changes.
        internal WidgetForm(int previewMode, bool awake, bool blackOn, float zoom)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            BackColor = Theme.Bg;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-20000, -20000);
            using (Graphics g = CreateGraphics()) s = g.DpiX / 96f;
            z = zoom; k = s * z;
            mode = (Mode)previewMode;
            keepAwake = awake; black = blackOn;
            knob0 = awake ? 1 : 0; knob1 = blackOn ? 1 : 0;
            RebuildFonts();
            ClientSize = CurrentSize();
        }

        int R(float v) { return (int)Math.Round(v * k); }
        RectangleF RF(float x, float y, float w, float h) { return new RectangleF(x * k, y * k, w * k, h * k); }

        int BaseW { get { return mode == Mode.Mini ? BUB : mode == Mode.Collapsed ? CW : W; } }
        int BaseH { get { return mode == Mode.Mini ? BUB : mode == Mode.Collapsed ? CH : H; } }
        Size CurrentSize() { return new Size(R(BaseW), R(BaseH)); }

        void RebuildFonts()
        {
            if (textFont != null) textFont.Dispose();
            if (headFont != null) headFont.Dispose();
            textFont = new Font(Theme.FontName, 10.5f * z);
            headFont = new Font(Theme.FontName, 8.5f * z);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80 /*TOOLWINDOW*/ | 0x08000000 /*NOACTIVATE*/;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            dwmRounded = Dwm.Style(Handle, Theme.Border);
            UpdateRegion();
        }

        void UpdateRegion()
        {
            if (dwmRounded || !IsHandleCreated) return;
            using (GraphicsPath p = Gfx.RoundRect(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 12 * k))
                Region = new Region(p);
        }

        // ---------- position & size

        Point DefaultPosition()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea; // above the taskbar
            return new Point(wa.Right - Width - (int)(12 * s), wa.Bottom - Height - (int)(12 * s));
        }

        Rectangle ClampRect(Rectangle r)
        {
            Rectangle b = Screen.FromPoint(new Point(r.X + r.Width / 2, r.Y + r.Height / 2)).Bounds;
            int x = Math.Max(b.Left, Math.Min(r.X, b.Right - r.Width));
            int y = Math.Max(b.Top, Math.Min(r.Y, b.Bottom - r.Height));
            return new Rectangle(x, y, r.Width, r.Height);
        }

        Point ClampPoint(Point p) { return ClampRect(new Rectangle(p, Size)).Location; }

        void SavePosition()
        {
            Settings.SetInt("X", Location.X);
            Settings.SetInt("Y", Location.Y);
        }

        // Change size keeping the bottom-right corner where it is.
        void ApplySizeKeepCorner()
        {
            Rectangle old = Bounds;
            Size sz = CurrentSize();
            Bounds = ClampRect(new Rectangle(old.Right - sz.Width, old.Bottom - sz.Height, sz.Width, sz.Height));
            UpdateRegion();
            SavePosition();
            Invalidate();
        }

        void SetMode(Mode value)
        {
            if (mode == value) return;
            if (value == Mode.Mini) lastMode = mode; // remember what to restore to
            else lastMode = value;
            mode = value;
            hover = "";
            Settings.SetInt("Mode", (int)mode);
            Settings.SetInt("LastMode", (int)lastMode);
            ApplySizeKeepCorner();
        }

        void SetZoom(float value)
        {
            value = Math.Max(ZMin, Math.Min(ZMax, value));
            if (Math.Abs(value - z) < 0.001f) return;
            z = value; k = s * z;
            RebuildFonts();
            Settings.SetInt("Zoom", (int)Math.Round(z * 100));
            ApplySizeKeepCorner();
        }

        void OnDisplayChanged(object sender, EventArgs e)
        {
            if (IsHandleCreated) BeginInvoke(new MethodInvoker(delegate { Location = ClampPoint(Location); }));
        }

        public void ShowWidget()
        {
            if (!Visible) Show();
            Location = ClampPoint(Location);
            BringWidgetToTop();
        }

        void BringWidgetToTop()
        {
            if (Visible && IsHandleCreated)
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        // ---------- power

        void ApplyPower()
        {
            uint f = Native.ES_CONTINUOUS;
            if (keepAwake || black) f |= Native.ES_SYSTEM_REQUIRED | Native.ES_DISPLAY_REQUIRED;
            Native.SetThreadExecutionState(f);
            string state = black ? "black screen on" : keepAwake ? "keeping PC awake" : "idle";
            tray.Text = "Dioxebec Wake - " + state;
            Invalidate();
        }

        void ToggleKeepAwake()
        {
            keepAwake = !keepAwake;
            Settings.SetInt("KeepAwake", keepAwake ? 1 : 0);
            ApplyPower();
            StartAnim();
        }

        // ---------- black screen: ends only on a mouse click on the black area

        void EnterBlack()
        {
            if (black) return;
            black = true;
            ApplyPower();
            Brightness.Dim();
            StartAnim();

            Screen[] screens = Screen.AllScreens;
            blackForms = new BlackForm[screens.Length];
            BlackForm primary = null;
            for (int i = 0; i < screens.Length; i++)
            {
                BlackForm bf = new BlackForm(screens[i].Bounds, screens[i].Primary);
                bf.Clicked += delegate { BeginInvoke(new MethodInvoker(ExitBlack)); };
                blackForms[i] = bf;
                bf.Show();
                if (screens[i].Primary) primary = bf;
            }
            if (primary != null)
            {
                primary.Activate();
                Native.SetForegroundWindow(primary.Handle);
            }
            BringWidgetToTop();

            blackStartTick = Environment.TickCount;
            blackArmed = false;
            blackTimer.Start();
        }

        void BlackTick()
        {
            if (!black) return;
            if (!blackArmed && Environment.TickCount - blackStartTick >= 400)
            {
                // short delay so a double-click on the toggle doesn't instantly undo it
                blackArmed = true;
                foreach (BlackForm bf in blackForms) bf.Armed = true;
            }
            BringWidgetToTop();
        }

        void ExitBlack()
        {
            if (!black) return;
            black = false;
            blackTimer.Stop();
            if (blackForms != null)
            {
                BlackForm[] forms = blackForms;
                blackForms = null;
                foreach (BlackForm bf in forms) bf.Armed = false;
                foreach (BlackForm bf in forms) { bf.AllowClose = true; bf.Close(); bf.Dispose(); }
            }
            ApplyPower();
            Brightness.Restore();
            StartAnim();
        }

        // ---------- animation

        void StartAnim() { animTimer.Start(); }

        static float Approach(float v, float target)
        {
            const float step = 0.16f;
            if (v < target) return Math.Min(target, v + step);
            if (v > target) return Math.Max(target, v - step);
            return v;
        }

        void AnimTick()
        {
            float t0 = keepAwake ? 1 : 0, t1 = black ? 1 : 0;
            knob0 = Approach(knob0, t0);
            knob1 = Approach(knob1, t1);
            Invalidate();
            if (knob0 == t0 && knob1 == t1) animTimer.Stop();
        }

        // ---------- hit testing

        RectangleF CollapseRect { get { return RF(W - 94, 4, 26, 20); } }
        RectangleF MinRect { get { return RF(W - 66, 4, 26, 20); } }
        RectangleF CloseRect { get { return RF(W - 38, 4, 26, 20); } }

        int CornerAt(Point p)
        {
            if (mini) return -1;
            int g = Math.Max(8, R(GRIP));
            bool left = p.X < g, right = p.X >= Width - g, top = p.Y < g, bottom = p.Y >= Height - g;
            if (top && left) return 0;
            if (top && right) return 1;
            if (bottom && left) return 2;
            if (bottom && right) return 3;
            return -1;
        }

        string HitAt(Point p)
        {
            if (mini) return "bubble";
            if (mode == Mode.Collapsed)
            {
                if (p.Y < R(CGRIP)) return "grip";
                return p.Y < R(CGRIP + CROW) ? "row0" : "row1";
            }
            if (CollapseRect.Contains(p)) return "collapse";
            if (MinRect.Contains(p)) return "min";
            if (CloseRect.Contains(p)) return "close";
            if (p.Y < R(HEAD)) return "head";
            if (p.Y < R(HEAD + ROW)) return "row0";
            return "row1";
        }

        // ---------- mouse

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            downCursor = Cursor.Position;
            downLocation = Location;
            corner = CornerAt(e.Location);
            if (corner >= 0)
            {
                drag = Drag.Resize;
                Rectangle b = Bounds;
                anchor = corner == 0 ? new Point(b.Right, b.Bottom)
                       : corner == 1 ? new Point(b.Left, b.Bottom)
                       : corner == 2 ? new Point(b.Right, b.Top)
                       : new Point(b.Left, b.Top);
            }
            else drag = Drag.Pending;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point c = Cursor.Position;

            if (drag == Drag.Pending && (Math.Abs(c.X - downCursor.X) > 4 * s || Math.Abs(c.Y - downCursor.Y) > 4 * s))
                drag = Drag.Move;

            if (drag == Drag.Move)
            {
                Location = ClampPoint(new Point(downLocation.X + c.X - downCursor.X, downLocation.Y + c.Y - downCursor.Y));
                return;
            }
            if (drag == Drag.Resize)
            {
                ResizeTo(c);
                return;
            }

            int cr = CornerAt(e.Location);
            Cursor = cr == 0 || cr == 3 ? Cursors.SizeNWSE : cr == 1 || cr == 2 ? Cursors.SizeNESW : Cursors.Default;
            string h = cr >= 0 ? "" : HitAt(e.Location);
            if (h != hover) { hover = h; Invalidate(); }
        }

        void ResizeTo(Point c)
        {
            float dx = (corner == 0 || corner == 2) ? anchor.X - c.X : c.X - anchor.X;
            float dy = (corner == 0 || corner == 1) ? anchor.Y - c.Y : c.Y - anchor.Y;
            float nz = Math.Max(dx / (BaseW * s), dy / (BaseH * s));
            nz = Math.Max(ZMin, Math.Min(ZMax, nz));
            if (Math.Abs(nz - z) < 0.005f) return;
            z = nz; k = s * z;
            RebuildFonts();
            int w = R(BaseW), h = R(BaseH);
            int x = (corner == 0 || corner == 2) ? anchor.X - w : anchor.X;
            int y = (corner == 0 || corner == 1) ? anchor.Y - h : anchor.Y;
            Bounds = new Rectangle(x, y, w, h);
            UpdateRegion();
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) { menu.Show(Cursor.Position); return; }
            if (e.Button != MouseButtons.Left) return;

            Drag d = drag;
            drag = Drag.None;
            if (d == Drag.Move) { SavePosition(); return; }
            if (d == Drag.Resize)
            {
                Location = ClampPoint(Location);
                Settings.SetInt("Zoom", (int)Math.Round(z * 100));
                SavePosition();
                return;
            }
            if (d != Drag.Pending) return;

            switch (HitAt(e.Location))
            {
                case "bubble": SetMode(lastMode); break;
                case "min": SetMode(Mode.Mini); break;
                case "collapse": SetMode(Mode.Collapsed); break;
                case "grip": SetMode(Mode.Full); break;
                case "close": Close(); break;
                case "row0": ToggleKeepAwake(); break;
                case "row1": if (black) ExitBlack(); else EnterBlack(); break;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!mini && (ModifierKeys & Keys.Control) != 0)
                SetZoom(z + (e.Delta > 0 ? 0.1f : -0.1f));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (drag == Drag.None) Cursor = Cursors.Default;
            if (hover != "") { hover = ""; Invalidate(); }
        }

        // ---------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float w = ClientSize.Width, h = ClientSize.Height;

            if (mode == Mode.Mini) PaintBubble(g, w, h);
            else if (mode == Mode.Collapsed) PaintCollapsed(g, w, h);
            else PaintFull(g, w, h);

            if (!dwmRounded)
                using (GraphicsPath path = Gfx.RoundRect(new RectangleF(0.5f, 0.5f, w - 1.5f, h - 1.5f), 12 * k))
                using (Pen pen = new Pen(Theme.Border, 1))
                    g.DrawPath(pen, path);
        }

        void PaintBubble(Graphics g, float w, float h)
        {
            if (hover == "bubble")
                using (SolidBrush b = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
                    g.FillRectangle(b, 0, 0, w, h);
            Brand.Draw(g, RF(6, 5, BUB - 12, BUB - 12), true);

            // status dot: green while keeping awake / black screen
            float d = 12 * k;
            RectangleF dot = new RectangleF(w - d - 4 * k, h - d - 4 * k, d, d);
            using (SolidBrush ring = new SolidBrush(Theme.Bg))
                g.FillEllipse(ring, RectangleF.Inflate(dot, 2 * k, 2 * k));
            using (SolidBrush fill = new SolidBrush((keepAwake || black) ? Theme.Green : Color.FromArgb(110, 110, 126)))
                g.FillEllipse(fill, dot);
        }

        void PaintFull(Graphics g, float w, float h)
        {
            float lw = Math.Max(1f, s);

            // header
            Brand.Draw(g, RF(10, 5, 20, 18), true);
            DrawText(g, "Dioxebec Wake", headFont, Theme.SubText, RF(36, 0, 128, HEAD));
            DrawHeaderButton(g, CollapseRect, hover == "collapse", 0);
            DrawHeaderButton(g, MinRect, hover == "min", 1);
            DrawHeaderButton(g, CloseRect, hover == "close", 2);
            using (Pen pen = new Pen(Theme.Line, lw))
            {
                g.DrawLine(pen, 0, HEAD * k, w, HEAD * k);
                g.DrawLine(pen, 14 * k, (HEAD + ROW) * k, w - 14 * k, (HEAD + ROW) * k);
            }

            DrawRow(g, 0, HEAD * k, ROW * k, "Keep PC awake", 16 * k, 16 * k, knob0);
            DrawRow(g, 1, (HEAD + ROW) * k, ROW * k, "Black screen", 16 * k, 16 * k, knob1);
        }

        // Buttons only: a grip strip (click to expand, drag to move) and two icon + switch rows.
        void PaintCollapsed(Graphics g, float w, float h)
        {
            float gh = CGRIP * k;
            bool hot = hover == "grip";
            if (hot)
                using (SolidBrush b = new SolidBrush(Color.FromArgb(18, 255, 255, 255)))
                    g.FillRectangle(b, 0, 0, w, gh);
            using (SolidBrush b = new SolidBrush(hot ? Theme.Green : Theme.SubText))
            {
                float r = 1.6f * k, cy = gh / 2f + 1 * k;
                for (int i = -1; i <= 1; i++)
                    g.FillEllipse(b, w / 2f + i * 6 * k - r, cy - r, 2 * r, 2 * r);
            }
            using (Pen pen = new Pen(Theme.Line, Math.Max(1f, s)))
                g.DrawLine(pen, 10 * k, (CGRIP + CROW) * k, w - 10 * k, (CGRIP + CROW) * k);

            DrawRow(g, 0, gh, CROW * k, null, 12 * k, 12 * k, knob0);
            DrawRow(g, 1, (CGRIP + CROW) * k, CROW * k, null, 12 * k, 12 * k, knob1);
        }

        // kind: 0 collapse, 1 minimise, 2 close
        void DrawHeaderButton(Graphics g, RectangleF r, bool hot, int kind)
        {
            if (hot)
                using (GraphicsPath p = Gfx.RoundRect(r, 5 * k))
                using (SolidBrush b = new SolidBrush(kind == 2 ? Color.FromArgb(196, 43, 28) : Color.FromArgb(28, 255, 255, 255)))
                    g.FillPath(b, p);
            using (Pen pen = new Pen(hot ? Color.White : Theme.SubText, Math.Max(1f, 1.3f * k)))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, a = 4.5f * k;
                if (kind == 2)
                {
                    g.DrawLine(pen, cx - a, cy - a, cx + a, cy + a);
                    g.DrawLine(pen, cx - a, cy + a, cx + a, cy - a);
                }
                else if (kind == 1) g.DrawLine(pen, cx - a, cy, cx + a, cy);
                else
                {
                    // two chevrons pointing inward: > <
                    float c = 3f * k;
                    g.DrawLines(pen, new PointF[] { new PointF(cx - a - 1 * k, cy - c), new PointF(cx - 1.5f * k, cy), new PointF(cx - a - 1 * k, cy + c) });
                    g.DrawLines(pen, new PointF[] { new PointF(cx + a + 1 * k, cy - c), new PointF(cx + 1.5f * k, cy), new PointF(cx + a + 1 * k, cy + c) });
                }
            }
        }

        void DrawRow(Graphics g, int row, float top, float rowH, string label, float iconX, float toggleMargin, float t)
        {
            float w = ClientSize.Width, cy = top + rowH / 2f;

            if (hover == (row == 0 ? "row0" : "row1"))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(14, 255, 255, 255)))
                using (GraphicsPath p = Gfx.RoundRect(new RectangleF(5 * k, top + 4 * k, w - 10 * k, rowH - 8 * k), 8 * k))
                    g.FillPath(b, p);

            using (Pen pen = new Pen(Color.FromArgb(200, 200, 216), 1.6f * k))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float x = iconX;
                if (row == 0)
                {
                    using (GraphicsPath p = Gfx.RoundRect(new RectangleF(x + 3 * k, cy - 8 * k, 18 * k, 12 * k), 2 * k))
                        g.DrawPath(pen, p);
                    g.DrawLine(pen, x, cy + 6.5f * k, x + 24 * k, cy + 6.5f * k);
                }
                else
                {
                    using (GraphicsPath p = Gfx.RoundRect(new RectangleF(x + 1 * k, cy - 9 * k, 22 * k, 14 * k), 2 * k))
                        g.DrawPath(pen, p);
                    g.DrawLine(pen, x + 12 * k, cy + 5 * k, x + 12 * k, cy + 9 * k);
                    g.DrawLine(pen, x + 7 * k, cy + 9 * k, x + 17 * k, cy + 9 * k);
                }
            }

            if (label != null)
                DrawText(g, label, textFont, Theme.Text, new RectangleF(52 * k, top, w - 120 * k, rowH));
            DrawToggle(g, new RectangleF(w - toggleMargin - 46 * k, cy - 13 * k, 46 * k, 26 * k), t);
        }

        void DrawToggle(Graphics g, RectangleF r, float t)
        {
            Color track = Gfx.Lerp(Color.FromArgb(70, 70, 84), Theme.Green, t);
            using (GraphicsPath p = Gfx.RoundRect(r, r.Height / 2f))
            using (SolidBrush b = new SolidBrush(track))
                g.FillPath(b, p);

            float d = r.Height - 6 * k;
            float kx = r.X + 3 * k + t * (r.Width - 6 * k - d);
            float ky = r.Y + 3 * k;
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(50, 0, 0, 0)))
                g.FillEllipse(sh, kx, ky + 1 * k, d, d);
            using (SolidBrush kb = new SolidBrush(Gfx.Lerp(Color.FromArgb(225, 225, 232), Color.White, t)))
                g.FillEllipse(kb, kx, ky, d, d);
        }

        static void DrawText(Graphics g, string text, Font f, Color c, RectangleF r)
        {
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat sf = new StringFormat())
            {
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, f, b, r, sf);
            }
        }

        // ---------- shutdown

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            ExitBlack();
            Brightness.RestoreNow(); // synchronously, before the process ends
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            Native.SetThreadExecutionState(Native.ES_CONTINUOUS); // let Windows sleep normally again
            tray.Visible = false;
            tray.Dispose();
            trayIcon.Dispose();
            base.OnFormClosed(e);
        }
    }

    // A borderless black window covering one monitor. The widget stays above it and the
    // mouse cursor stays visible. Moving the mouse or typing does nothing; only a mouse
    // click on the black area ends it.
    class BlackForm : Form
    {
        public bool Armed, AllowClose;
        public event EventHandler Clicked;
        readonly bool activate;

        public BlackForm(Rectangle bounds, bool activate)
        {
            this.activate = activate;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.Black;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            Text = "Dioxebec Wake";
        }

        protected override bool ShowWithoutActivation { get { return !activate; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // TOOLWINDOW: no Alt+Tab entry
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case 0x0201: // WM_LBUTTONDOWN
                case 0x0204: // WM_RBUTTONDOWN
                case 0x0207: // WM_MBUTTONDOWN
                case 0x020B: // WM_XBUTTONDOWN
                    if (Armed && Clicked != null) Clicked(this, EventArgs.Empty);
                    break;
            }
            base.WndProc(ref m);
        }

        // Alt+F4 must not close it; only a click does.
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowClose && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            base.OnFormClosing(e);
        }
    }
}
