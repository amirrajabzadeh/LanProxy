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
    /// <summary>Dark colors with a yellow accent, the embedded Vazirmatn font and drawing helpers.</summary>
    public static class Theme
    {
        public static readonly Color Back = Hex("#0b0c10");
        public static readonly Color Surface = Hex("#14161c");
        public static readonly Color Raised = Hex("#191b22");
        public static readonly Color Line = Hex("#262932");
        public static readonly Color Ink = Hex("#f2f2ee");
        public static readonly Color Muted = Hex("#8b8f9c");
        public static readonly Color Accent = Hex("#ffd60a");
        public static readonly Color AccentDim = Hex("#3a3416");
        public static readonly Color OnAccent = Hex("#14120a");
        public static readonly Color Danger = Hex("#ff4d5e");
        public static readonly Color DangerDim = Hex("#3a181e");

        private static readonly PrivateFontCollection Fonts = new PrivateFontCollection();

        [DllImport("gdi32.dll")]
        private static extern IntPtr AddFontMemResourceEx(IntPtr data, uint size, IntPtr reserved, out uint count);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr window, string app, string idList);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        private static Color Hex(string value) { return ColorTranslator.FromHtml(value); }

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

        /// <summary>Dark title bar; ignored by Windows versions that do not support it.</summary>
        public static void DarkTitle(Form form)
        {
            int on = 1;
            DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int));
        }

        /// <summary>Dark scroll bars and input frames for a native control.</summary>
        public static void Dark(Control control)
        {
            control.HandleCreated += (s, e) => SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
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

        public static void Card(Graphics g, Rectangle r, int radius)
        {
            Fill(g, Surface, r, radius);
            using (var pen = new Pen(Line))
            using (var path = Round(r, radius))
                g.DrawPath(pen, path);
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
            BackColor = Theme.Accent;
            ForeColor = Theme.OnAccent;
            Cursor = Cursors.Hand;
            AutoSize = true;
            Padding = new Padding(14, 4, 14, 4);
            UseCompatibleTextRendering = false;
        }
    }
}
