using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Dioxebec.Wake
{
    static class Theme
    {
        public static readonly Color Green = Color.FromArgb(94, 230, 168);
        public static readonly Color GreenHover = Color.FromArgb(128, 242, 190);
        public static readonly Color Bg = Color.FromArgb(28, 27, 38);
        public static readonly Color Border = Color.FromArgb(66, 63, 90);
        public static readonly Color Text = Color.FromArgb(236, 236, 244);
        public static readonly Color SubText = Color.FromArgb(168, 168, 192);
        public static readonly Color Line = Color.FromArgb(52, 50, 70);
        public const string FontName = "Segoe UI";
    }

    static class Gfx
    {
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2;
            if (d > r.Height) d = r.Height;
            if (d > r.Width) d = r.Width;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // Power symbol centred on c; size is the overall height.
        public static void Power(Graphics g, PointF c, float size, float stroke, Color col)
        {
            using (Pen pen = new Pen(col, stroke))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float r = size * 0.40f;
                float cy = c.Y + size * 0.06f;
                g.DrawArc(pen, c.X - r, cy - r, 2 * r, 2 * r, -55, 290);
                g.DrawLine(pen, c.X, c.Y - size * 0.48f, c.X, c.Y + size * 0.02f);
            }
        }

        public static Color Lerp(Color a, Color b, float t)
        {
            if (t < 0) t = 0; if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }

    // The dioXebec logo, embedded in each exe as the "logo.png" resource.
    static class Brand
    {
        static Bitmap logo;

        public static Bitmap Logo
        {
            get
            {
                if (logo == null)
                {
                    Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png");
                    if (st != null)
                        using (st)
                        using (Image img = Image.FromStream(st))
                            logo = new Bitmap(img);
                }
                return logo;
            }
        }

        // Draws the logo fitted into dst. emblemOnly crops off the wordmark (for tiny sizes).
        public static void Draw(Graphics g, RectangleF dst, bool emblemOnly)
        {
            Bitmap b = Logo;
            if (b == null) return;
            RectangleF src = new RectangleF(0, 0, b.Width, emblemOnly ? b.Height * 0.86f : b.Height);
            float scale = Math.Min(dst.Width / src.Width, dst.Height / src.Height);
            float w = src.Width * scale, h = src.Height * scale;
            RectangleF r = new RectangleF(dst.X + (dst.Width - w) / 2f, dst.Y + (dst.Height - h) / 2f, w, h);
            InterpolationMode old = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(b, r, src, GraphicsUnit.Pixel);
            g.InterpolationMode = old;
        }

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr h);

        public static Icon MakeIcon(int size)
        {
            using (Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    Draw(g, new RectangleF(0, 0, size, size), true);
                }
                IntPtr h = bmp.GetHicon();
                Icon ic = (Icon)Icon.FromHandle(h).Clone();
                DestroyIcon(h);
                return ic;
            }
        }
    }

    static class Dwm
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        // Rounded corners + border colour on Windows 11. Returns false on older Windows.
        public static bool Style(IntPtr hwnd, Color border)
        {
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
                int pref = 2; // DWMWCP_ROUND
                bool ok = DwmSetWindowAttribute(hwnd, 33, ref pref, 4) == 0;
                int c = border.R | (border.G << 8) | (border.B << 16);
                DwmSetWindowAttribute(hwnd, 34, ref c, 4);
                return ok;
            }
            catch { return false; }
        }

        // Windows 11: round all corners (true) or none (false, the window uses its own region).
        public static void Round(IntPtr hwnd, bool round)
        {
            try { int pref = round ? 2 : 1; DwmSetWindowAttribute(hwnd, 33, ref pref, 4); }
            catch { }
        }
    }
}
