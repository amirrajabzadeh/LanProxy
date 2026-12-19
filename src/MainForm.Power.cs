using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LanProxy
{
    // The animated on/off button on the home page.
    public sealed partial class MainForm
    {
        private readonly Timer animation = new Timer { Interval = 30 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private double lastFrame;
        private float power;  // 0 = off, 1 = on
        private float press;  // 1 right after a click, fades to 0
        private float hover;
        private float spin;
        private const float Burst = 3.5f; // seconds of movement after switching on
        private double onSince;
        private bool wasRunning;
        private bool hovering;

        private void SetUpAnimation()
        {
            animation.Tick += (s, e) => Animate();
            home.MouseLeave += (s, e) => { hovering = false; animation.Start(); };
            VisibleChanged += (s, e) => animation.Start();
            Resize += (s, e) => animation.Start(); // also after restoring from the taskbar
        }

        private static float Approach(float value, float target, float step)
        {
            return value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);
        }

        private void Animate()
        {
            double now = clock.Elapsed.TotalSeconds;
            float passed = (float)Math.Min(0.05, now - lastFrame);
            lastFrame = now;
            bool running = server.Running;
            if (running && !wasRunning) onSince = now;
            wasRunning = running;
            bool shown = Visible && WindowState != FormWindowState.Minimized && page == 0;

            float target = running ? 1 : 0;
            power = shown ? Approach(power, target, passed / 0.6f) : target;
            press = Approach(press, 0, passed / 0.25f);
            hover = Approach(hover, hovering ? 1 : 0, passed / 0.18f);
            bool busy = running && now - onSince < Burst;
            if (busy) spin = (spin + passed * 220) % 360;

            if (shown) home.Invalidate(new Rectangle(0, 0, home.ClientSize.Width, S(184)));
            // After a few seconds the button stands still, so the timer can rest.
            if (!shown || (!busy && power == target && press == 0 && hover == (hovering ? 1 : 0))) animation.Stop();
        }

        private static Color Mix(Color from, Color to, float amount)
        {
            return Color.FromArgb((int)(from.R + (to.R - from.R) * amount), (int)(from.G + (to.G - from.G) * amount),
                (int)(from.B + (to.B - from.B) * amount));
        }

        private void PaintPower(Graphics g, int width)
        {
            float on = power * power * (3 - 2 * power); // ease in and out
            float since = server.Running && wasRunning ? (float)(clock.Elapsed.TotalSeconds - onSince) : Burst;
            // 1 while connecting, fading to 0 shortly before the button comes to rest
            float activity = server.Running ? Math.Max(0, Math.Min(1, (Burst - since) / 0.8f)) : 0;
            float progress = Math.Max(0, Math.Min(1, since / Burst));
            var color = Mix(Theme.Danger, Theme.Accent, on);
            var dim = Mix(Theme.DangerDim, Theme.AccentDim, on);
            int size = S(170);
            var outer = new Rectangle((width - size) / 2, S(8), size, size);
            var ring = Rectangle.Inflate(outer, -S(14), -S(14));

            // outer dashes turn while connecting
            var state = g.Save();
            g.TranslateTransform(width / 2f, outer.Y + outer.Height / 2f);
            g.RotateTransform(-spin / 3);
            using (var pen = new Pen(dim, S(1)) { DashPattern = new[] { 2f, 7f } })
                g.DrawEllipse(pen, -size / 2f, -size / 2f, size, size);
            g.Restore(state);

            // pulses that travel outwards
            for (int i = 0; i < 2 && activity > 0; i++)
            {
                float wave = (since / 1.4f + i * 0.5f) % 1;
                using (var pen = new Pen(Color.FromArgb((int)((1 - wave) * 110 * activity * on), Theme.Accent), S(2)))
                    g.DrawEllipse(pen, RectangleF.Inflate(ring, S(14) * wave, S(14) * wave));
            }

            // a turning arc that grows into a closed, resting ring
            if (activity > 0)
            {
                using (var pen = new Pen(dim, S(8))) g.DrawEllipse(pen, ring);
                float sweep = 70 + 290 * progress * progress * progress;
                using (var pen = new Pen(color, S(8)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, ring, -90 + spin, sweep);
            }
            else
                using (var pen = new Pen(color, S(8))) g.DrawEllipse(pen, ring);

            powerArea = Rectangle.Inflate(ring, -S(20), -S(20));
            float shift = S(5) * (float)Math.Sin(press * Math.PI) - S(2) * hover;
            var button = RectangleF.Inflate(powerArea, -shift, -shift);
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(button);
                using (var fill = new PathGradientBrush(path))
                {
                    fill.CenterColor = Mix(Mix(Theme.Surface, Theme.Raised, hover), color, 0.2f);
                    fill.SurroundColors = new[] { Mix(Theme.Surface, color, 0.04f + 0.04f * hover) };
                    g.FillPath(fill, path);
                }
            }
            var tone = Mix(color, Theme.Ink, 0.25f * hover);
            using (var pen = new Pen(tone, S(2))) g.DrawEllipse(pen, button);
            using (var pen = new Pen(tone, S(6)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                var sign = RectangleF.Inflate(button, -S(32), -S(32));
                g.DrawArc(pen, sign, -55, 290);
                float middle = width / 2f;
                g.DrawLine(pen, middle, sign.Y - S(5), middle, sign.Y + sign.Height / 2 - S(3));
            }
        }
    }
}
