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
