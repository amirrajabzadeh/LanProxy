using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LanProxy
{
    // The window has no Windows frame: the header is the title bar.
    public sealed partial class MainForm
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        private Rectangle closeArea;
        private Rectangle minimizeArea;
        private Point pointer = new Point(-1, -1);
        private Rectangle langArea;
        private readonly ContextMenuStrip languages = new ContextMenuStrip();
        private static readonly string[] LanguageNames = { "فارسی", "English", "Deutsch" };

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.Style |= 0x20000;      // WS_MINIMIZEBOX: the taskbar button can still minimize
                p.ClassStyle |= 0x20000; // CS_DROPSHADOW
                return p;
            }
        }

        /// <summary>Rounded corners and a thin border on Windows 11; ignored elsewhere.</summary>
        private void StyleFrame()
        {
            int round = 2;
            DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
            int border = Theme.Line.R | Theme.Line.G << 8 | Theme.Line.B << 16;
            DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
        }

        private Icon LoadIcon()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                return new Icon(stream);
        }

        private void SetUpHeader()
        {
            BuildLanguageMenu();
            header.Paint += PaintHeader;
            header.MouseClick += ClickHeader;
            header.MouseDown += DragWindow;
            header.MouseMove += (s, e) =>
            {
                Hand(header, OverButton(e.Location));
                pointer = e.Location;
                header.Invalidate();
            };
            header.MouseLeave += (s, e) => { pointer = new Point(-1, -1); header.Invalidate(); };
        }

        private bool OverButton(Point point)
        {
            return closeArea.Contains(point) || minimizeArea.Contains(point) || langArea.Contains(point);
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || OverButton(e.Location)) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN on the caption
        }

        private void PaintHeader(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = header.ClientSize.Width;
            Logo.Draw(g, M(w, new Rectangle(S(18), S(13), S(30), S(30))));
            var title = page == 3 ? L.T("about") : page == 2 ? L.T("settings") : page == 1 ? L.T(client ? "apps" : "devices") : AppName;
            Theme.Text(g, title, titleFont, Theme.Ink, M(w, new Rectangle(S(56), S(12), S(200), S(32))), Near, L.Rtl);

            closeArea = M(w, new Rectangle(w - S(44), S(13), S(30), S(30)));
            minimizeArea = M(w, new Rectangle(w - S(78), S(13), S(30), S(30)));
            PaintWindowButton(g, closeArea, true);
            PaintWindowButton(g, minimizeArea, false);

            langArea = M(w, new Rectangle(w - S(194), S(13), S(106), S(30)));
            PaintLanguageButton(g);
        }

        private void PaintWindowButton(Graphics g, Rectangle area, bool close)
        {
            bool over = area.Contains(pointer);
            Theme.Fill(g, over ? close ? Color.FromArgb(232, 72, 72) : Theme.Line : Theme.Surface, area, S(10));
            using (var pen = new Pen(over ? Color.White : Theme.Muted, S(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                int x = area.X + area.Width / 2, y = area.Y + area.Height / 2, r = S(5);
                if (!close) g.DrawLine(pen, x - r, y, x + r, y);
                else
                {
                    g.DrawLine(pen, x - r, y - r, x + r, y + r);
                    g.DrawLine(pen, x + r, y - r, x - r, y + r);
                }
            }
        }

        private void ClickHeader(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (closeArea.Contains(e.Location)) { Close(); return; }
            if (minimizeArea.Contains(e.Location)) { WindowState = FormWindowState.Minimized; return; }
            if (langArea.Contains(e.Location))
                languages.Show(header, new Point(langArea.X + (langArea.Width - languages.Width) / 2, langArea.Bottom + S(6)));
        }

        // ---------- language ----------

        private void PaintLanguageButton(Graphics g)
        {
            bool active = langArea.Contains(pointer) || languages.Visible;
            Theme.Fill(g, Theme.Surface, langArea, S(14));
            using (var pen = new Pen(active ? Theme.Accent : Theme.Line))
            using (var path = Theme.Round(langArea, S(14))) g.DrawPath(pen, path);

            int w = header.ClientSize.Width;
            var inner = M(w, langArea); // lay out left to right, then mirror back
            var globe = M(w, new Rectangle(inner.X + S(10), inner.Y + S(8), S(14), S(14)));
            using (var pen = new Pen(Theme.Accent, Math.Max(1, S(1) * 1.3f)))
            {
                g.DrawEllipse(pen, globe);
                g.DrawEllipse(pen, globe.X + S(4), globe.Y, globe.Width - S(8), globe.Height);
                g.DrawLine(pen, globe.X, globe.Y + globe.Height / 2, globe.Right, globe.Y + globe.Height / 2);
            }
            var name = LanguageNames[Array.IndexOf(L.Codes, L.Code)];
            Theme.Text(g, name, smallFont, Theme.Ink, M(w, new Rectangle(inner.X + S(28), inner.Y, S(58), inner.Height)), rtl: L.Rtl);
            var arrow = M(w, new Rectangle(inner.Right - S(18), inner.Y + S(13), S(8), S(4)));
            using (var pen = new Pen(Theme.Muted, S(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new Point(arrow.X, arrow.Y), new Point(arrow.X + arrow.Width / 2, arrow.Bottom), new Point(arrow.Right, arrow.Y) });
        }

        private void BuildLanguageMenu()
        {
            languages.ShowImageMargin = false;
            languages.BackColor = Theme.Raised;
            languages.Font = smallFont;
            languages.Renderer = new DarkMenuRenderer();
            languages.Padding = new Padding(S(4));
            languages.AutoSize = false;
            languages.Size = new Size(S(150), L.Codes.Length * S(36) + S(10));
            for (int i = 0; i < L.Codes.Length; i++)
            {
                var code = L.Codes[i];
                var item = new ToolStripMenuItem(LanguageNames[i]) { Tag = code, AutoSize = false, Size = new Size(S(140), S(34)) };
                item.Click += (s, e) => ChooseLanguage(code);
                languages.Items.Add(item);
            }
            languages.Opening += (s, e) =>
            {
                foreach (ToolStripMenuItem item in languages.Items) item.Checked = (string)item.Tag == L.Code;
                e.Cancel = false;
            };
            languages.Closed += (s, e) => header.Invalidate();
        }

        private void ChooseLanguage(string code)
        {
            L.Code = code;
            settings.Language = code;
            SaveSettings();
            ApplyLanguage();
            UpdateState();
        }
    }

    /// <summary>The language list: dark, with the current language in yellow.</summary>
    internal sealed class DarkMenuRenderer : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(Theme.Raised);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.Line))
                e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var item = (ToolStripMenuItem)e.Item;
            if (!item.Checked && !item.Selected) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var area = new Rectangle(2, 1, item.Width - 4, item.Height - 2);
            Theme.Fill(e.Graphics, item.Checked ? Theme.Accent : Theme.Line, area, area.Height / 4);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var item = (ToolStripMenuItem)e.Item;
            Theme.Text(e.Graphics, item.Text, item.Font, item.Checked ? Theme.OnAccent : Theme.Ink,
                new Rectangle(0, 0, item.Width, item.Height), rtl: (string)item.Tag == "fa");
        }
    }
}
