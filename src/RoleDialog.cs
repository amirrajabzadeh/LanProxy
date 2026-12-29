using System;
using System.Drawing;
using System.Windows.Forms;

namespace LanProxy
{
    /// <summary>Asked once, on a new installation: does this computer share its connection or use another one?</summary>
    internal sealed class RoleDialog : Form
    {
        public string Role = "server";

        public RoleDialog()
        {
            float scale;
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;
            Func<int, int> s = v => (int)Math.Round(v * scale);

            Text = "LanProxy";
            Font = Theme.Font(10);
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(s(420), s(250));
            var direction = L.Rtl ? RightToLeft.Yes : RightToLeft.No;

            var question = new Label
            {
                Text = L.T("roleQuestion"), Font = Theme.Font(12, true), TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(s(20), s(20), s(380), s(44)), RightToLeft = direction
            };
            Controls.Add(question);
            var roles = new[] { "server", "client" };
            for (int i = 0; i < 2; i++)
            {
                var role = roles[i];
                var button = new FlatButton
                {
                    Text = L.T("role_" + role), AutoSize = false, Bounds = new Rectangle(s(30), s(80 + i * 66), s(360), s(56)),
                    RightToLeft = direction
                };
                if (role == "client") { button.BackColor = Theme.Raised; button.ForeColor = Theme.Ink; }
                button.Click += (o, e) => { Role = role; DialogResult = DialogResult.OK; };
                Controls.Add(button);
            }
            var close = new Label { Text = "✕", ForeColor = Theme.Muted, AutoSize = true, Location = new Point(s(392), s(6)), Cursor = Cursors.Hand };
            close.Click += (o, e) => DialogResult = DialogResult.Cancel;
            Controls.Add(close);
            close.BringToFront();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Accent)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }
}
