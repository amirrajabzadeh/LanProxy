using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LanProxy
{
    // Checking for a new version, asking, and handing over to its installer.
    public sealed partial class MainForm
    {
        private enum UpdateStep { Idle, Checking, Current, Available, Downloading, Failed }

        private readonly Timer updates = new Timer { Interval = 5000 };
        private UpdateStep update;
        private Release latest;
        private int downloaded;
        private Version announced; // the version the user was already asked about
        private Rectangle updateArea;

        private static Version Installed
        {
            get
            {
                var v = new Version(Application.ProductVersion);
                return new Version(v.Major, v.Minor, v.Build);
            }
        }

        private void SetUpUpdates()
        {
            updates.Tick += (s, e) =>
            {
                updates.Interval = 6 * 60 * 60 * 1000;
                if (settings.CheckUpdates) CheckForUpdate(false);
            };
            updates.Start();
            tray.BalloonTipClicked += (s, e) =>
            {
                if (update != UpdateStep.Available) return;
                ShowWindow();
                AskToUpdate();
            };
        }

        private async void CheckForUpdate(bool asked)
        {
            if (update == UpdateStep.Checking || update == UpdateStep.Downloading) return;
            SetUpdate(UpdateStep.Checking);
            try
            {
                latest = await Updater.Latest();
            }
            catch (Exception ex)
            {
                AppendLog(L.T("checkFailed") + ": " + ex.Message);
                // A check nobody asked for stays quiet, for example without internet access.
                SetUpdate(asked ? UpdateStep.Failed : UpdateStep.Idle);
                return;
            }
            if (latest.Version <= Installed)
            {
                SetUpdate(UpdateStep.Current);
                return;
            }
            SetUpdate(UpdateStep.Available);
            if (!asked && latest.Version.Equals(announced)) return;
            announced = latest.Version;
            if (Visible && WindowState != FormWindowState.Minimized) AskToUpdate();
            else tray.ShowBalloonTip(8000, AppName, string.Format(L.T("available"), latest.Version), ToolTipIcon.Info);
        }

        private bool asking;

        private void AskToUpdate()
        {
            if (asking || update != UpdateStep.Available) return;
            asking = true;
            using (var dialog = new UpdateDialog(string.Format(L.T("available"), latest.Version), S, normalFont))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK) InstallUpdate();
            }
            asking = false;
        }

        private async void InstallUpdate()
        {
            var folder = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            // Only an installed copy can replace itself; a portable one gets the download page.
            if (latest.Installer == null || !File.Exists(Path.Combine(folder, "uninstall.exe")))
            {
                Open(Updater.Page);
                return;
            }
            downloaded = 0;
            SetUpdate(UpdateStep.Downloading);
            try
            {
                var installer = await Updater.Download(latest, percent => { downloaded = percent; about.Invalidate(); });
                var arguments = "/update /dir=\"" + folder + "\"" + (server.Running ? " /start" : "");
                Process.Start(new ProcessStartInfo(installer, arguments) { UseShellExecute = false });
            }
            catch (Exception ex)
            {
                SetUpdate(UpdateStep.Available);
                Fail(L.T("updateFailed") + ": " + ex.Message);
                return;
            }
            exiting = true; // the installer waits for this process to end
            Close();
        }

        private void SetUpdate(UpdateStep step)
        {
            update = step;
            about.Invalidate();
        }

        private void Open(string address)
        {
            try { Process.Start(address); }
            catch (System.ComponentModel.Win32Exception ex) { AppendLog(ex.Message); }
        }

        private void PaintUpdate(Graphics g, int top, int width)
        {
            updateArea = new Rectangle(S(24), top, width - S(48), S(44));
            bool ready = update == UpdateStep.Available;
            if (ready) Theme.Fill(g, Theme.Accent, updateArea, S(12));
            else Theme.Card(g, updateArea, S(12));
            var text = update == UpdateStep.Checking ? L.T("checking")
                : update == UpdateStep.Current ? L.T("upToDate")
                : ready ? string.Format(L.T("updateTo"), latest.Version)
                : update == UpdateStep.Downloading ? L.T("downloading") + "  " + downloaded + "%"
                : update == UpdateStep.Failed ? L.T("checkFailed")
                : L.T("checkUpdate");
            var color = ready ? Theme.OnAccent : update == UpdateStep.Failed ? Theme.Danger : Theme.Ink;
            Theme.Text(g, text, normalFont, color, updateArea, rtl: L.Rtl);
        }

        private bool ClickUpdate(Point point)
        {
            if (!updateArea.Contains(point)) return false;
            if (update == UpdateStep.Available) AskToUpdate();
            else CheckForUpdate(true);
            return true;
        }
    }

    /// <summary>A small dark question: update now or later.</summary>
    internal sealed class UpdateDialog : Form
    {
        public UpdateDialog(string message, Func<int, int> s, Font font)
        {
            Text = "LanProxy";
            Font = font;
            BackColor = Theme.Raised;
            ForeColor = Theme.Ink;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(s(380), s(170));

            var label = new Label
            {
                Text = message + "\n" + L.T("updateQuestion"), TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(s(16), s(14), s(348), s(86)), RightToLeft = L.Rtl ? RightToLeft.Yes : RightToLeft.No
            };
            var now = new FlatButton { Text = L.T("updateNow"), AutoSize = false, DialogResult = DialogResult.OK };
            var later = new FlatButton { Text = L.T("later"), AutoSize = false, DialogResult = DialogResult.Cancel, BackColor = Theme.Line, ForeColor = Theme.Ink };
            now.Bounds = new Rectangle(s(L.Rtl ? 40 : 196), s(112), s(144), s(40));
            later.Bounds = new Rectangle(s(L.Rtl ? 196 : 40), s(112), s(144), s(40));
            Controls.AddRange(new Control[] { label, now, later });
            AcceptButton = now;
            CancelButton = later;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Accent)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }
}
