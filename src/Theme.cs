using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LanProxy
{
    /// <summary>Colors, the embedded Vazirmatn font and drawing helpers.</summary>
    public static class Theme
    {
        public static readonly Color Back = Color.White;
        public static readonly Color Ink = ColorTranslator.FromHtml("#1d1b2e");
        public static readonly Color Muted = ColorTranslator.FromHtml("#706c8a");
        public static readonly Color Accent = ColorTranslator.FromHtml("#6c4cf1");
        public static readonly Color Halo = ColorTranslator.FromHtml("#e4defd");
        public static readonly Color Soft = ColorTranslator.FromHtml("#f7f6fd");
        public static readonly Color Line = ColorTranslator.FromHtml("#eeecf8");
        public static readonly Color Idle = ColorTranslator.FromHtml("#b9b5cc");

        private static readonly PrivateFontCollection Fonts = new PrivateFontCollection();

        [DllImport("gdi32.dll")]
        private static extern IntPtr AddFontMemResourceEx(IntPtr data, uint size, IntPtr reserved, out uint count);

        static Theme()
        {
            foreach (var name in new[] { "Vazirmatn-Regular.ttf", "Vazirmatn-Bold.ttf" })
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                {
                    var bytes = new byte[stream.Length];
                    new BinaryReader(stream).Read(bytes, 0, bytes.Length);
                    // Registered twice: GDI+ finds the family, GDI draws it. The memory must stay allocated.
                    var memory = Marshal.AllocCoTaskMem(bytes.Length);
                    Marshal.Copy(bytes, 0, memory, bytes.Length);
                    Fonts.AddMemoryFont(memory, bytes.Length);
                    uint count;
                    AddFontMemResourceEx(memory, (uint)bytes.Length, IntPtr.Zero, out count);
                }
            }
        }

        public static Font Font(float size, bool bold = false)
        {
            return new Font(Fonts.Families[0], size, bold ? FontStyle.Bold : FontStyle.Regular);
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Fill(Graphics g, Color color, Rectangle r, int radius)
        {
            using (var brush = new SolidBrush(color))
            using (var path = Round(r, radius))
                g.FillPath(brush, path);
        }

        public static void Text(Graphics g, string text, Font font, Color color, Rectangle r,
            TextFormatFlags align = TextFormatFlags.HorizontalCenter, bool rtl = false)
        {
            var flags = align | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (rtl) flags |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(g, text, font, r, color, flags);
        }
    }

    public sealed class Canvas : Panel
    {
        public Canvas()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Back;
        }
    }

    public sealed class FlatButton : Button
    {
        public FlatButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Theme.Halo;
            ForeColor = Theme.Accent;
            Cursor = Cursors.Hand;
            AutoSize = true;
            Padding = new Padding(14, 4, 14, 4);
            UseCompatibleTextRendering = false;
        }
    }
}
