using System.Drawing;
using System.Drawing.Drawing2D;

namespace LanProxy
{
    /// <summary>
    /// The logo as vector shapes, sharp at every size. Same geometry as assets/logo.svg (256 x 256).
    /// Used by the window and by tools/MakeIcon.cs, so it depends on nothing else.
    /// </summary>
    public static class Logo
    {
        private static readonly Color Yellow = Color.FromArgb(255, 214, 10);
        private static readonly Color Dark = Color.FromArgb(20, 22, 28);

        private static readonly PointF[] Bolt =
        {
            new PointF(148, 40), new PointF(72, 142), new PointF(120, 142),
            new PointF(105, 217), new PointF(184, 107), new PointF(135, 107)
        };

        public static void Draw(Graphics g, RectangleF bounds)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(bounds.X, bounds.Y);
            g.ScaleTransform(bounds.Width / 256f, bounds.Height / 256f);
            using (var brush = new SolidBrush(Dark)) g.FillEllipse(brush, 4, 4, 248, 248);
            using (var pen = new Pen(Yellow, 18)) g.DrawEllipse(pen, 15, 15, 226, 226);
            using (var brush = new SolidBrush(Yellow)) g.FillPolygon(brush, Bolt);
            g.Restore(state);
        }
    }
}
