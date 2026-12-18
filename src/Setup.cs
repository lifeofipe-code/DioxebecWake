using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Dioxebec Wake Setup")]
[assembly: AssemblyProduct("Dioxebec Wake")]
[assembly: AssemblyCompany("dioXebec")]
[assembly: AssemblyCopyright("dioXebec")]
[assembly: AssemblyVersion("1.3.1.0")]
[assembly: AssemblyFileVersion("1.3.1.0")]

namespace Dioxebec.Wake
{
    static class SetupProgram
    {
        [STAThread]
        // DioxebecWakeSetup.exe            -> wizard
        // DioxebecWakeSetup.exe /S         -> silent install (also /quiet, /silent); exit code 0 = success
        // add /autostart to also start with Windows
        static int Main(string[] args)
        {
            bool silent = false, autoStart = false;
            foreach (string a in args)
            {
                string x = a.TrimStart('/', '-').ToLowerInvariant();
                if (x == "s" || x == "q" || x == "quiet" || x == "silent" || x == "verysilent") silent = true;
                if (x == "autostart") autoStart = true;
            }
            if (silent)
            {
                try { Installer.Install(autoStart || Installer.AutoStartEnabled); return 0; }
                catch { return 1; }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
            return 0;
        }
    }

    // Per-user install: no admin rights needed.
    static class Installer
    {
        public const string AppName = "Dioxebec Wake";
        public const string ExeName = "DioxebecWake.exe";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DioxebecWake";
        const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName); }
        }

        public static string ExePath { get { return Path.Combine(Dir, ExeName); } }

        // True if a previous install was set to start with Windows (kept on silent upgrades).
        public static bool AutoStartEnabled
        {
            get
            {
                try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunPath)) return k != null && k.GetValue(AppName) != null; }
                catch { return false; }
            }
        }

        public static void Install(bool autoStart)
        {
            // Close a running copy so its exe can be replaced.
            foreach (Process p in Process.GetProcessesByName("DioxebecWake"))
            {
                try { p.Kill(); p.WaitForExit(5000); }
                catch { }
                finally { p.Dispose(); }
            }

            Directory.CreateDirectory(Dir);
            string tmp = ExePath + ".new";
            using (Stream src = Assembly.GetExecutingAssembly().GetManifestResourceStream(ExeName))
            {
                if (src == null) throw new InvalidOperationException("The installer is damaged (app payload missing).");
                using (FileStream dst = File.Create(tmp)) src.CopyTo(dst);
            }
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(ExePath)) File.Delete(ExePath);
                    File.Move(tmp, ExePath);
                    break;
                }
                catch (IOException)
                {
                    if (attempt >= 15) throw;
                    Thread.Sleep(200);
                }
            }

            CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"), ExePath);

            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunPath))
            {
                if (autoStart) k.SetValue(AppName, "\"" + ExePath + "\"");
                else k.DeleteValue(AppName, false);
            }

            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", AppName);
                k.SetValue("DisplayIcon", ExePath + ",0");
                k.SetValue("DisplayVersion", "1.3.1");
                k.SetValue("Publisher", "dioXebec");
                k.SetValue("InstallLocation", Dir);
                k.SetValue("UninstallString", "\"" + ExePath + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + ExePath + "\" /uninstall /S");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)(new FileInfo(ExePath).Length / 1024) + 1, RegistryValueKind.DWord);
            }
        }

        static void CreateShortcut(string lnkPath, string target)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            try
            {
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { Path.GetDirectoryName(target) });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "Keep your PC awake." });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { target + ",0" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                Marshal.FinalReleaseComObject(lnk);
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        public static void Launch()
        {
            ProcessStartInfo psi = new ProcessStartInfo(ExePath);
            psi.WorkingDirectory = Dir;
            psi.UseShellExecute = true;
            Process.Start(psi);
        }
    }

    class SetupForm : Form
    {
        const int W = 600, H = 420, TB = 44, FOOT = 84;
        enum Stage { Ready, Working, Done, Failed }

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        readonly float s;
        readonly Font fTitle, fHead, fSub, fBody, fBrand, fBtn, fBtnBold;
        Stage stage = Stage.Ready;
        bool autoStart;
        bool dwmRounded;
        string error = "";
        string hover = "";
        RectangleF rMin, rClose, rCheck, rLeft, rRight;

        public SetupForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            BackColor = Theme.Bg;
            Text = "Dioxebec Wake Setup";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            using (Graphics g = CreateGraphics()) s = g.DpiX / 96f;
            ClientSize = new Size(S(W), S(H));

            fTitle = new Font(Theme.FontName, 10.5f);
            fHead = new Font("Segoe UI Semibold", 22f);
            fSub = new Font(Theme.FontName, 12.5f);
            fBody = new Font(Theme.FontName, 11.5f);
            fBrand = new Font(Theme.FontName, 13f);
            fBtn = new Font(Theme.FontName, 11.5f);
            fBtnBold = new Font("Segoe UI Semibold", 11.5f);

            rMin = R(W - 92, 0, 46, TB);
            rClose = R(W - 46, 0, 46, TB);
            float by = H - FOOT + (FOOT - 46) / 2f;
            rRight = R(W - 24 - 140, by, 140, 46);
            rLeft = R(W - 24 - 140 - 12 - 130, by, 130, 46);
        }

        int S(float v) { return (int)Math.Round(v * s); }
        RectangleF R(float x, float y, float w, float h) { return new RectangleF(x * s, y * s, w * s, h * s); }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x00020000 /*MINIMIZEBOX*/ | 0x00080000 /*SYSMENU*/; // taskbar click minimises
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            dwmRounded = Dwm.Style(Handle, Theme.Border);
        }

        // ---------- actions

        void PrimaryAction()
        {
            if (stage == Stage.Ready || stage == Stage.Failed) StartInstall();
            else if (stage == Stage.Done)
            {
                try { Installer.Launch(); } catch (Exception ex) { MessageBox.Show(ex.Message, Text); }
                Close();
            }
        }

        void StartInstall()
        {
            stage = Stage.Working;
            Invalidate();
            bool start = autoStart;
            Thread t = new Thread(() =>
            {
                try
                {
                    Installer.Install(start);
                    Thread.Sleep(400); // let the progress state be seen
                    BeginInvoke(new MethodInvoker(delegate { stage = Stage.Done; Invalidate(); }));
                }
                catch (Exception ex)
                {
                    BeginInvoke(new MethodInvoker(delegate { error = ex.Message; stage = Stage.Failed; Invalidate(); }));
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter) { PrimaryAction(); return true; }
            if (keyData == Keys.Escape) { if (stage != Stage.Working) Close(); return true; }
            if (keyData == Keys.Space && stage == Stage.Ready) { autoStart = !autoStart; Invalidate(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (stage == Stage.Working) e.Cancel = true;
            base.OnFormClosing(e);
        }

        // ---------- mouse

        string HitTest(Point p)
        {
            if (rClose.Contains(p)) return "close";
            if (rMin.Contains(p)) return "min";
            if (stage == Stage.Working) return "";
            if (rRight.Contains(p)) return "right";
            if (rLeft.Contains(p)) return "left";
            if (stage == Stage.Ready && rCheck.Contains(p)) return "check";
            return "";
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string h = HitTest(e.Location);
            if (h != hover)
            {
                hover = h;
                Cursor = (h == "right" || h == "left" || h == "check") ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != "") { hover = ""; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && HitTest(e.Location) == "")
            {
                // drag the window from any empty area
                ReleaseCapture();
                SendMessage(Handle, 0xA1 /*WM_NCLBUTTONDOWN*/, new IntPtr(2) /*HTCAPTION*/, IntPtr.Zero);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            switch (HitTest(e.Location))
            {
                case "min": WindowState = FormWindowState.Minimized; break;
                case "close":
                case "left": if (stage != Stage.Working) Close(); break;
                case "check": autoStart = !autoStart; Invalidate(); break;
                case "right": PrimaryAction(); break;
            }
        }

        // ---------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float w = ClientSize.Width, h = ClientSize.Height;

            using (LinearGradientBrush bg = new LinearGradientBrush(new RectangleF(0, 0, w, h),
                       Color.FromArgb(36, 33, 54), Color.FromArgb(24, 23, 34), 90f))
                g.FillRectangle(bg, 0, 0, w, h);

            // title bar
            using (SolidBrush b = new SolidBrush(Color.FromArgb(120, 20, 19, 30)))
                g.FillRectangle(b, 0, 0, w, TB * s);
            using (Pen p = new Pen(Theme.Line, Math.Max(1f, s)))
                g.DrawLine(p, 0, TB * s, w, TB * s);
            Brand.Draw(g, R(12, 8, 30, 28), true);
            DrawText(g, "Dioxebec Wake Setup", fTitle, Theme.Text, R(50, 0, 300, TB), StringAlignment.Near);

            if (hover == "min")
                using (SolidBrush b = new SolidBrush(Color.FromArgb(22, 255, 255, 255))) g.FillRectangle(b, rMin);
            if (hover == "close")
                using (SolidBrush b = new SolidBrush(Color.FromArgb(196, 43, 28))) g.FillRectangle(b, rClose);
            using (Pen p = new Pen(Theme.Text, Math.Max(1f, s)))
            {
                PointF c = new PointF(rMin.X + rMin.Width / 2, rMin.Y + rMin.Height / 2);
                g.DrawLine(p, c.X - 5 * s, c.Y, c.X + 5 * s, c.Y);
                c = new PointF(rClose.X + rClose.Width / 2, rClose.Y + rClose.Height / 2);
                g.DrawLine(p, c.X - 5 * s, c.Y - 5 * s, c.X + 5 * s, c.Y + 5 * s);
                g.DrawLine(p, c.X - 5 * s, c.Y + 5 * s, c.X + 5 * s, c.Y - 5 * s);
            }

            // logo
            Brand.Draw(g, R(W / 2f - 60, TB + 18, 120, 100), false);

            // headline
            string a, bText; Color ca, cb;
            switch (stage)
            {
                case Stage.Done: a = "Dioxebec Wake"; ca = Theme.Green; bText = " is ready"; cb = Theme.Text; break;
                case Stage.Failed: a = "Setup failed"; ca = Theme.Text; bText = ""; cb = Theme.Text; break;
                default: a = "Install "; ca = Theme.Text; bText = "Dioxebec Wake"; cb = Theme.Green; break;
            }
            StringFormat tf = (StringFormat)StringFormat.GenericTypographic.Clone();
            tf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            SizeF sa = g.MeasureString(a, fHead, PointF.Empty, tf);
            SizeF sb = bText.Length > 0 ? g.MeasureString(bText, fHead, PointF.Empty, tf) : SizeF.Empty;
            float hx = (w - sa.Width - sb.Width) / 2f, hy = (TB + 132) * s;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (SolidBrush b1 = new SolidBrush(ca)) g.DrawString(a, fHead, b1, hx, hy, tf);
            if (bText.Length > 0)
                using (SolidBrush b2 = new SolidBrush(cb)) g.DrawString(bText, fHead, b2, hx + sa.Width, hy, tf);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // subtitle
            string sub;
            switch (stage)
            {
                case Stage.Working: sub = "Installing…"; break;
                case Stage.Done: sub = "The widget sits above the clock in the bottom-right corner."; break;
                case Stage.Failed: sub = error; break;
                default: sub = "Keep your PC awake."; break;
            }
            DrawText(g, sub, fSub, Theme.SubText, R(40, TB + 180, W - 80, 30), StringAlignment.Center);

            // checkbox
            if (stage == Stage.Ready || stage == Stage.Working)
            {
                string label = "Start Dioxebec Wake with Windows";
                SizeF ls = g.MeasureString(label, fBody);
                float box = 22 * s, gap = 12 * s, total = box + gap + ls.Width;
                float cx = (w - total) / 2f, cy = (TB + 236) * s;
                rCheck = new RectangleF(cx - 6 * s, cy - 6 * s, total + 12 * s, box + 12 * s);
                RectangleF br = new RectangleF(cx, cy, box, box);
                using (GraphicsPath bp = Gfx.RoundRect(br, 5 * s))
                {
                    if (autoStart)
                    {
                        using (SolidBrush fb = new SolidBrush(Theme.Green)) g.FillPath(fb, bp);
                        using (Pen ck = new Pen(Color.FromArgb(20, 30, 26), 2.2f * s))
                        {
                            ck.StartCap = LineCap.Round; ck.EndCap = LineCap.Round; ck.LineJoin = LineJoin.Round;
                            g.DrawLines(ck, new PointF[] {
                                new PointF(br.X + 5.5f * s, br.Y + 11.5f * s),
                                new PointF(br.X + 9.5f * s, br.Y + 15.5f * s),
                                new PointF(br.X + 16.5f * s, br.Y + 7f * s) });
                        }
                    }
                    else
                    {
                        Color bc = hover == "check" ? Theme.Green : Color.FromArgb(150, 150, 172);
                        using (Pen bpn = new Pen(bc, 1.6f * s)) g.DrawPath(bpn, bp);
                    }
                }
                DrawText(g, label, fBody, Theme.Text, new RectangleF(cx + box + gap, cy - 4 * s, ls.Width + 4 * s, box + 8 * s), StringAlignment.Near);
            }

            // footer
            float fy = (H - FOOT) * s;
            using (SolidBrush fb = new SolidBrush(Color.FromArgb(110, 16, 15, 24))) g.FillRectangle(fb, 0, fy, w, h - fy);
            using (Pen p = new Pen(Theme.Line, Math.Max(1f, s))) g.DrawLine(p, 0, fy, w, fy);
            DrawText(g, "dioXebec", fBrand, Theme.SubText, R(26, H - FOOT, 200, FOOT), StringAlignment.Near);

            string left, right;
            switch (stage)
            {
                case Stage.Working: left = "Cancel"; right = "Installing…"; break;
                case Stage.Done: left = "Close"; right = "Launch"; break;
                case Stage.Failed: left = "Close"; right = "Retry"; break;
                default: left = "Cancel"; right = "Install"; break;
            }
            bool busy = stage == Stage.Working;

            using (GraphicsPath lp = Gfx.RoundRect(rLeft, 8 * s))
            {
                Color fill = hover == "left" ? Color.FromArgb(52, 50, 68) : Color.FromArgb(40, 39, 54);
                using (SolidBrush lb = new SolidBrush(fill)) g.FillPath(lb, lp);
                using (Pen lpn = new Pen(Color.FromArgb(72, 70, 92), Math.Max(1f, s))) g.DrawPath(lpn, lp);
                DrawText(g, left, fBtn, busy ? Theme.SubText : Theme.Text, rLeft, StringAlignment.Center);
            }
            using (GraphicsPath rp = Gfx.RoundRect(rRight, 8 * s))
            {
                Color fill = busy ? Color.FromArgb(70, 150, 116) : hover == "right" ? Theme.GreenHover : Theme.Green;
                using (SolidBrush rb = new SolidBrush(fill)) g.FillPath(rb, rp);
                DrawText(g, right, fBtnBold, Color.FromArgb(14, 22, 18), rRight, StringAlignment.Center);
            }

            if (!dwmRounded)
                using (Pen p = new Pen(Theme.Border, 1)) g.DrawRectangle(p, 0, 0, w - 1, h - 1);
        }

        static void DrawText(Graphics g, string text, Font f, Color c, RectangleF r, StringAlignment align)
        {
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = align;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, f, b, r, sf);
            }
        }
    }
}
