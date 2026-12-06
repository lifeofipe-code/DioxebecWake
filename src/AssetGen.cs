using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace Dioxebec.Wake
{
    // Build tool that renders Microsoft Store / GitHub images using the app's real drawing code.
    // Compiled twice by make-assets.ps1:
    //   /define:SETUP  with Setup.cs   -> <out>\_setup.png
    //   (no define)    with the app    -> logos, posters and screenshots
    static class AssetGen
    {
        [STAThread]
        static void Main(string[] args)
        {
            string outDir = args[0];
            Directory.CreateDirectory(outDir);
#if SETUP
            using (SetupForm f = new SetupForm())
                Snap(f).Save(Path.Combine(outDir, "_setup.png"), ImageFormat.Png);
#else
            Bitmap full = Widget(0, true, false, 2.2f);
            Bitmap fullSmall = Widget(0, true, false, 1.6f);
            Bitmap collapsed = Widget(1, true, false, 1.6f);
            Bitmap mini = Widget(2, true, false, 1.6f);
            Bitmap blackOn = Widget(0, true, true, 1.6f);
            string setupPath = Path.Combine(outDir, "_setup.png");
            Bitmap setup = File.Exists(setupPath) ? new Bitmap(setupPath) : null;

            string shots = Path.Combine(outDir, "screenshots");
            Directory.CreateDirectory(shots);

            // 1 - hero feature
            Save(Path.Combine(shots, "1-keep-awake.png"), 1920, 1080, delegate(Graphics g, int w, int h)
            {
                Background(g, w, h);
                Header(g);
                Headline(g, "Keep your PC awake.", "One switch stops Windows from sleeping\nor turning off the screen.", 120, 380);
                Card(g, full, new Point(w - full.Width - 100, (h - full.Height) / 2 + 40));
            });

            // 2 - views
            Save(Path.Combine(shots, "2-views.png"), 1920, 1080, delegate(Graphics g, int w, int h)
            {
                Background(g, w, h);
                Header(g);
                Centered(g, "Full, buttons only, or tiny.", 64, Theme.Text, 200, true);
                Centered(g, "Collapse or minimize it, drag it anywhere, resize it from any corner.", 28, Theme.SubText, 290, false);
                int gap = 110, total = fullSmall.Width + collapsed.Width + mini.Width + 2 * gap;
                int x = (w - total) / 2, baseY = 720;
                Bitmap[] items = { fullSmall, collapsed, mini };
                string[] labels = { "Full", "Buttons only", "Minimized" };
                for (int i = 0; i < 3; i++)
                {
                    Card(g, items[i], new Point(x, baseY - items[i].Height));
                    Caption(g, labels[i], new RectangleF(x - 60, baseY + 30, items[i].Width + 120, 50));
                    x += items[i].Width + gap;
                }
            });

            // 3 - black screen
            Save(Path.Combine(shots, "3-black-screen.png"), 1920, 1080, delegate(Graphics g, int w, int h)
            {
                g.Clear(Color.Black);
                Centered(g, "Black screen: the display goes dark, your PC stays on.", 30, Color.FromArgb(120, 120, 140), 90, false);
                Centered(g, "Click anywhere to bring it back.", 30, Color.FromArgb(120, 120, 140), 140, false);
                Card(g, blackOn, new Point(w - blackOn.Width - 24, h - blackOn.Height - 24));
                Pointer(g, new PointF(w * 0.46f, h * 0.52f), 2.2f);
            });

            // 4 - installer
            if (setup != null)
                Save(Path.Combine(shots, "4-install.png"), 1920, 1080, delegate(Graphics g, int w, int h)
                {
                    Background(g, w, h);
                    Header(g);
                    Centered(g, "Quick install. No admin rights needed.", 56, Theme.Text, 150, true);
                    Card(g, setup, new Point((w - setup.Width) / 2, 270));
                });

            // Store logos / art
            string art = Path.Combine(outDir, "store-art");
            Directory.CreateDirectory(art);
            foreach (int sz in new int[] { 300, 1080, 2160 })
                Save(Path.Combine(art, "box-art-" + sz + "x" + sz + ".png"), sz, sz, delegate(Graphics g, int w, int h)
                {
                    Background(g, w, h);
                    Brand.Draw(g, new RectangleF(w * 0.1f, h * 0.1f, w * 0.8f, h * 0.8f), false);
                });
            Save(Path.Combine(art, "poster-art-1440x2160.png"), 1440, 2160, delegate(Graphics g, int w, int h)
            {
                Background(g, w, h);
                Brand.Draw(g, new RectangleF(w * 0.14f, h * 0.16f, w * 0.72f, w * 0.72f * 0.84f), false);
                Centered(g, "Dioxebec Wake", 120, Theme.Green, (int)(h * 0.62f), true);
                Centered(g, "Keep your PC awake.", 64, Theme.SubText, (int)(h * 0.71f), false);
            });
            Save(Path.Combine(art, "hero-art-3840x2160.png"), 3840, 2160, delegate(Graphics g, int w, int h)
            {
                Background(g, w, h);
                Brand.Draw(g, new RectangleF(w * 0.56f, h * 0.18f, w * 0.34f, h * 0.64f), false);
                using (Font f1 = new Font("Segoe UI Semibold", 150, GraphicsUnit.Pixel))
                using (Font f2 = new Font(Theme.FontName, 76, GraphicsUnit.Pixel))
                using (SolidBrush b1 = new SolidBrush(Theme.Green))
                using (SolidBrush b2 = new SolidBrush(Theme.SubText))
                {
                    g.DrawString("Dioxebec Wake", f1, b1, w * 0.08f, h * 0.36f);
                    g.DrawString("Keep your PC awake.", f2, b2, w * 0.08f + 10, h * 0.36f + 200);
                }
            });

            // README banner
            Save(Path.Combine(outDir, "banner.png"), 1600, 520, delegate(Graphics g, int w, int h)
            {
                Background(g, w, h);
                Brand.Draw(g, new RectangleF(70, 60, 400, 400), false);
                using (Font f1 = new Font("Segoe UI Semibold", 84, GraphicsUnit.Pixel))
                using (Font f2 = new Font(Theme.FontName, 40, GraphicsUnit.Pixel))
                using (SolidBrush b1 = new SolidBrush(Theme.Green))
                using (SolidBrush b2 = new SolidBrush(Theme.SubText))
                {
                    g.DrawString("Dioxebec Wake", f1, b1, 520, 160);
                    g.DrawString("Keep your PC awake.", f2, b2, 528, 270);
                }
                Card(g, fullSmall, new Point(w - fullSmall.Width - 60, h - fullSmall.Height - 50));
            });
#endif
        }

        static Bitmap Snap(Form f)
        {
            IntPtr h = f.Handle; // create the window (off screen, never shown)
            Bitmap b = new Bitmap(f.Width, f.Height, PixelFormat.Format32bppArgb);
            f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
            return b;
        }

#if !SETUP
        static Bitmap Widget(int mode, bool awake, bool blackOn, float zoom)
        {
            using (WidgetForm f = new WidgetForm(mode, awake, blackOn, zoom)) return Snap(f);
        }

        delegate void Painter(Graphics g, int w, int h);

        static void Save(string path, int w, int h, Painter paint)
        {
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    paint(g, w, h);
                }
                b.Save(path, ImageFormat.Png);
            }
            Console.WriteLine(path);
        }

        static void Background(Graphics g, int w, int h)
        {
            using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                       Color.FromArgb(34, 31, 52), Color.FromArgb(13, 12, 20), 70f))
                g.FillRectangle(bg, 0, 0, w, h);
            // soft green glow
            using (GraphicsPath p = new GraphicsPath())
            {
                RectangleF r = new RectangleF(w * 0.35f, -h * 0.3f, w * 0.9f, h * 1.1f);
                p.AddEllipse(r);
                using (PathGradientBrush pg = new PathGradientBrush(p))
                {
                    pg.CenterColor = Color.FromArgb(46, 94, 230, 168);
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, 94, 230, 168) };
                    g.FillPath(pg, p);
                }
            }
        }

        static void Header(Graphics g)
        {
            Brand.Draw(g, new RectangleF(60, 44, 84, 72), true);
            using (Font f = new Font("Segoe UI Semibold", 34, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(Theme.Text))
                g.DrawString("Dioxebec Wake", f, b, 156, 58);
        }

        static void Headline(Graphics g, string title, string sub, int x, int y)
        {
            using (Font f1 = new Font("Segoe UI Semibold", 66, GraphicsUnit.Pixel))
            using (Font f2 = new Font(Theme.FontName, 34, GraphicsUnit.Pixel))
            using (SolidBrush b1 = new SolidBrush(Theme.Green))
            using (SolidBrush b2 = new SolidBrush(Theme.SubText))
            {
                g.DrawString(title, f1, b1, x, y);
                g.DrawString(sub, f2, b2, x + 4, y + 104);
            }
        }

        static void Centered(Graphics g, string text, int px, Color c, int y, bool bold)
        {
            using (Font f = new Font(bold ? "Segoe UI Semibold" : Theme.FontName, px, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                g.DrawString(text, f, b, new RectangleF(0, y, g.VisibleClipBounds.Width, px * 2), sf);
            }
        }

        static void Caption(Graphics g, string text, RectangleF r)
        {
            using (Font f = new Font(Theme.FontName, 30, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(Theme.SubText))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                g.DrawString(text, f, b, r, sf);
            }
        }

        // Window image with rounded corners, border and drop shadow.
        static void Card(Graphics g, Bitmap img, Point at)
        {
            float rad = Math.Max(10, Math.Min(img.Width, img.Height) * 0.08f);
            if (rad > 22) rad = 22;
            RectangleF r = new RectangleF(at.X, at.Y, img.Width, img.Height);
            for (int i = 1; i <= 14; i++)
            {
                RectangleF sr = RectangleF.Inflate(r, i * 2, i * 2);
                sr.Offset(0, 10);
                using (GraphicsPath sp = Gfx.RoundRect(sr, rad + i * 2))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(9, 0, 0, 0)))
                    g.FillPath(sb, sp);
            }
            using (GraphicsPath p = Gfx.RoundRect(r, rad))
            {
                g.SetClip(p);
                g.DrawImage(img, at.X, at.Y, img.Width, img.Height);
                g.ResetClip();
                using (Pen pen = new Pen(Theme.Border, 2)) g.DrawPath(pen, p);
            }
        }

        static void Pointer(Graphics g, PointF p, float sc)
        {
            PointF[] pts = {
                new PointF(0, 0), new PointF(0, 17), new PointF(4.5f, 13), new PointF(7.5f, 20),
                new PointF(10, 19), new PointF(7, 12.3f), new PointF(12.5f, 12.3f) };
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(p.X + pts[i].X * sc, p.Y + pts[i].Y * sc);
            g.FillPolygon(Brushes.White, pts);
            using (Pen pen = new Pen(Color.Black, 1.3f * sc / 2)) { pen.LineJoin = LineJoin.Round; g.DrawPolygon(pen, pts); }
        }
#endif
    }
}
