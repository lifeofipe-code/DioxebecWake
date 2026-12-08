using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Dioxebec.Wake
{
    // Build-time tool: turns assets\logo.png into app.ico (multi-size) and a
    // smaller logo.png that the apps embed for drawing at runtime.
    // usage: IconGen <logo.png> <out.ico> <out-ui-logo.png>
    static class IconGen
    {
        static void Main(string[] args)
        {
            if (args[0] == "msix") { Msix(args[1], args[2]); return; }
            if (args[0] == "tiles")
            {
                // Store display images (usage: IconGen tiles <logo.png> <outdir>): emblem, transparent.
                Directory.CreateDirectory(args[2]);
                using (Bitmap logo = new Bitmap(args[1]))
                {
                    Rectangle emblem = new Rectangle(0, 0, logo.Width, (int)(logo.Height * 0.86));
                    foreach (int sz in new int[] { 300, 150, 71 })
                        Write(args[2], "app-tile-" + sz + "x" + sz, Padded(logo, emblem, sz, 0.06f));
                }
                return;
            }
            using (Bitmap logo = new Bitmap(args[0]))
            {
                // Small sizes: crop off the "DIOXEBEC" wordmark (bottom ~14%) so the
                // emblem stays readable at 16-48 px.
                Rectangle full = new Rectangle(0, 0, logo.Width, logo.Height);
                Rectangle emblem = new Rectangle(0, 0, logo.Width, (int)(logo.Height * 0.86));

                int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
                List<byte[]> pngs = new List<byte[]>();
                foreach (int sz in sizes)
                    pngs.Add(Render(logo, sz <= 48 ? emblem : full, sz, sz));

                using (FileStream fs = File.Create(args[1]))
                using (BinaryWriter w = new BinaryWriter(fs))
                {
                    w.Write((short)0);
                    w.Write((short)1);
                    w.Write((short)sizes.Length);
                    int offset = 6 + 16 * sizes.Length;
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        byte dim = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                        w.Write(dim); w.Write(dim);
                        w.Write((byte)0); w.Write((byte)0);
                        w.Write((short)1); w.Write((short)32);
                        w.Write(pngs[i].Length);
                        w.Write(offset);
                        offset += pngs[i].Length;
                    }
                    foreach (byte[] png in pngs) w.Write(png);
                }

                int uw = 480, uh = (int)Math.Round(480.0 * logo.Height / logo.Width);
                File.WriteAllBytes(args[2], Render(logo, full, uw, uh));
            }
        }

        // MSIX visual assets (usage: IconGen msix <logo.png> <outdir>). Uses the emblem
        // (logo without the wordmark) on a transparent background.
        static void Msix(string logoPath, string outDir)
        {
            Directory.CreateDirectory(outDir);
            int[] scales = { 100, 125, 150, 200, 400 };
            using (Bitmap logo = new Bitmap(logoPath))
            {
                Rectangle emblem = new Rectangle(0, 0, logo.Width, (int)(logo.Height * 0.86));
                foreach (int sc in scales)
                {
                    Write(outDir, "Square44x44Logo.scale-" + sc, Padded(logo, emblem, 44 * sc / 100, 0.04f));
                    Write(outDir, "Square150x150Logo.scale-" + sc, Padded(logo, emblem, 150 * sc / 100, 0.16f));
                    Write(outDir, "StoreLogo.scale-" + sc, Padded(logo, emblem, 50 * sc / 100, 0.04f));
                }
                // taskbar / Start / file-explorer sizes, plated and unplated
                foreach (int t in new int[] { 16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256 })
                {
                    byte[] png = Padded(logo, emblem, t, 0.02f);
                    Write(outDir, "Square44x44Logo.targetsize-" + t, png);
                    Write(outDir, "Square44x44Logo.targetsize-" + t + "_altform-unplated", png);
                    Write(outDir, "Square44x44Logo.targetsize-" + t + "_altform-lightunplated", png);
                }
            }
        }

        static byte[] Padded(Bitmap logo, Rectangle src, int size, float pad)
        {
            using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (MemoryStream inner = new MemoryStream(Render(logo, src, Math.Max(1, (int)(size * (1 - 2 * pad))), Math.Max(1, (int)(size * (1 - 2 * pad))))))
                using (Bitmap ib = new Bitmap(inner))
                {
                    g.Clear(Color.Transparent);
                    g.DrawImage(ib, (size - ib.Width) / 2, (size - ib.Height) / 2, ib.Width, ib.Height);
                }
                using (MemoryStream ms = new MemoryStream()) { bmp.Save(ms, ImageFormat.Png); return ms.ToArray(); }
            }
        }

        static void Write(string dir, string name, byte[] png) { File.WriteAllBytes(Path.Combine(dir, name + ".png"), png); }

        // Draws src (fitted, centred, aspect kept) onto a transparent w x h canvas.
        static byte[] Render(Bitmap logo, Rectangle src, int w, int h)
        {
            using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float scale = Math.Min((float)w / src.Width, (float)h / src.Height);
                    float dw = src.Width * scale, dh = src.Height * scale;
                    RectangleF dst = new RectangleF((w - dw) / 2f, (h - dh) / 2f, dw, dh);
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(logo, Rectangle.Round(dst), src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                    }
                }
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    return ms.ToArray();
                }
            }
        }
    }
}
