using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Net.Sockets;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LanProxy
{
    public sealed class MainForm : Form
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "LanProxy";

        private readonly ProxyServer server = new ProxyServer();
        private readonly Settings settings = Settings.Load();
        private readonly float scale;

        private readonly Canvas header = new Canvas { Dock = DockStyle.Top };
        private readonly Canvas home = new Canvas { Dock = DockStyle.Fill };
        private readonly Panel devices = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back };
        private readonly Panel options = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back, AutoScroll = true };
        private Panel[] pages;
        private int page;

        private readonly NumericUpDown httpPort = new NumericUpDown { Minimum = 1, Maximum = 65535 };
        private readonly NumericUpDown socksPort = new NumericUpDown { Minimum = 1, Maximum = 65535 };
        private readonly TextBox allowed = Ltr(new TextBox());
        private readonly TextBox user = Ltr(new TextBox { MaxLength = 100 });
        private readonly TextBox password = Ltr(new TextBox { MaxLength = 100, UseSystemPasswordChar = true });
        private readonly CheckBox autoStartProxy = new CheckBox { AutoSize = true };
        private readonly CheckBox runAtLogon = new CheckBox { AutoSize = true };
        private readonly FlatButton firewall = new FlatButton();
        private readonly Label lockedHint = new Label { AutoSize = true, ForeColor = Theme.Muted };
        private readonly Dictionary<string, Label> captions = new Dictionary<string, Label>();

        private readonly ListView connections = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None, ForeColor = Theme.Ink
        };
        private readonly TextBox log = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None, BackColor = Theme.Soft, ForeColor = Theme.Muted
        };
        private readonly Label activeTitle = new Label { Dock = DockStyle.Top, ForeColor = Theme.Muted };
        private readonly Label logTitle = new Label { Dock = DockStyle.Bottom, ForeColor = Theme.Muted };

        private readonly NotifyIcon tray = new NotifyIcon { Text = AppName, Visible = true };
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly Timer refresh = new Timer { Interval = 1000 };
        private readonly bool startHidden;
        private bool exiting;

        // Clickable areas, filled while painting.
        private Rectangle powerArea;
        private readonly List<KeyValuePair<Rectangle, string>> copyAreas = new List<KeyValuePair<Rectangle, string>>();
        private readonly Rectangle[] tabAreas = new Rectangle[3];
        private readonly Rectangle[] langAreas = new Rectangle[3];
        private string copied;
        private DateTime copiedAt;

        private readonly Font titleFont = Theme.Font(13, true);
        private readonly Font bigFont = Theme.Font(16, true);
        private readonly Font normalFont = Theme.Font(10);
        private readonly Font smallFont = Theme.Font(9);

        private static TextBox Ltr(TextBox box)
        {
            box.RightToLeft = RightToLeft.No;
            box.BorderStyle = BorderStyle.FixedSingle;
            return box;
        }

        private int S(int value) { return (int)Math.Round(value * scale); }

        public MainForm(bool startHidden)
        {
            this.startHidden = startHidden;
            if (settings.Language.Length > 0) L.Code = settings.Language;
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;

            Text = AppName;
            Font = normalFont;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray.Icon = Icon;
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(600), S(630));
            MinimumSize = new Size(S(560), S(610));
            StartPosition = FormStartPosition.CenterScreen;
            header.Height = S(62);

            httpPort.Value = settings.HttpPort;
            socksPort.Value = settings.SocksPort;
            allowed.Text = settings.Allowed;
            user.Text = settings.User;
            password.Text = settings.Password;
            autoStartProxy.Checked = settings.AutoStartProxy;
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                runAtLogon.Checked = key != null && (key.GetValue(AppName) as string ?? "").IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;

            BuildDevicesPage();
            BuildSettingsPage();
            pages = new Panel[] { home, devices, options };
            Controls.AddRange(pages);
            Controls.Add(header);
            ShowPage(0);

            header.Paint += PaintHeader;
            header.MouseClick += ClickHeader;
            header.MouseMove += (s, e) => header.Cursor = tabAreas.Concat(langAreas).Any(a => a.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
            home.Paint += PaintHome;
            home.MouseClick += ClickHome;
            home.MouseMove += (s, e) => home.Cursor = powerArea.Contains(e.Location) || copyAreas.Any(a => a.Key.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;

            menu.Items.Add("", null, (s, e) => ShowWindow());
            menu.Items.Add("", null, (s, e) => { exiting = true; Close(); });
            menu.Font = smallFont;
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, e) => ShowWindow();

            firewall.Click += (s, e) => AddFirewallRule();
            runAtLogon.CheckedChanged += (s, e) => SetRunAtLogon(runAtLogon.Checked);
            autoStartProxy.CheckedChanged += (s, e) => { settings.AutoStartProxy = autoStartProxy.Checked; SaveSettings(); };
            server.Log += AppendLog;
            refresh.Tick += (s, e) => RefreshView();
            refresh.Start();
            FormClosing += OnClosingWindow;

            ApplyLanguage();
            UpdateState();
        }

        // ---------- pages ----------

        private void BuildDevicesPage()
        {
            devices.Padding = new Padding(S(16), S(8), S(16), S(16));
            connections.Font = smallFont;
            foreach (var width in new[] { 125, 85, 180, 80, 70 }) connections.Columns.Add("", S(width));
            activeTitle.Height = logTitle.Height = S(30);
            log.Font = smallFont;
            var logBox = new Panel { Dock = DockStyle.Bottom, Height = S(170), BackColor = Theme.Soft, Padding = new Padding(S(8)) };
            logBox.Controls.Add(log);
            devices.Controls.Add(connections);
            devices.Controls.Add(activeTitle);
            devices.Controls.Add(logTitle);
            devices.Controls.Add(logBox);
        }

        private void BuildSettingsPage()
        {
            options.Padding = new Padding(S(24), S(12), S(24), S(12));
            var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var keys = new[] { "httpPort", "socksPort", "allowed", "user", "password" };
            var inputs = new Control[] { httpPort, socksPort, allowed, user, password };
            for (int i = 0; i < keys.Length; i++)
            {
                var caption = new Label { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, S(8), 0, 0), Font = smallFont };
                captions[keys[i]] = caption;
                inputs[i].Dock = DockStyle.Top;
                table.Controls.Add(caption);
                table.Controls.Add(inputs[i]);
            }
            autoStartProxy.Margin = new Padding(0, S(16), 0, 0);
            lockedHint.Margin = new Padding(0, S(8), 0, 0);
            lockedHint.Font = smallFont;
            firewall.Margin = new Padding(0, S(14), 0, 0);
            table.Controls.Add(lockedHint);
            table.Controls.Add(autoStartProxy);
            table.Controls.Add(runAtLogon);
            table.Controls.Add(firewall);
            options.Controls.Add(table);
        }

        private void ShowPage(int index)
        {
            page = index;
            for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
            header.BringToFront();
            pages[index].BringToFront(); // the docked page fills what the header leaves
            header.Invalidate();
        }

        private void ApplyLanguage()
        {
            var direction = L.Rtl ? RightToLeft.Yes : RightToLeft.No;
            devices.RightToLeft = options.RightToLeft = menu.RightToLeft = direction;
            connections.RightToLeftLayout = L.Rtl;
            foreach (var pair in captions) pair.Value.Text = L.T(pair.Key);
            var columns = new[] { "device", "type", "target", "data", "time" };
            for (int i = 0; i < columns.Length; i++) connections.Columns[i].Text = L.T(columns[i]);
            autoStartProxy.Text = L.T("autoStart");
            runAtLogon.Text = L.T("runLogon");
            firewall.Text = L.T("firewall");
            lockedHint.Text = L.T("locked");
            logTitle.Text = L.T("log");
            menu.Items[0].Text = L.T("show");
            menu.Items[1].Text = L.T("exit");
            header.Invalidate();
            home.Invalidate();
            RefreshView();
        }

        // ---------- painting ----------

        /// <summary>Places a rectangle given in left-to-right coordinates, mirrored for Persian.</summary>
        private static Rectangle M(int width, Rectangle r)
        {
            return L.Rtl ? new Rectangle(width - r.Right, r.Y, r.Width, r.Height) : r;
        }

        private void PaintHeader(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = header.ClientSize.Width;
            var logo = M(w, new Rectangle(S(16), S(16), S(30), S(30)));
            g.DrawIcon(new Icon(Icon, logo.Size), logo);
            Theme.Text(g, AppName, titleFont, Theme.Ink, M(w, new Rectangle(S(50), S(15), S(110), S(32))),
                L.Rtl ? TextFormatFlags.Right : TextFormatFlags.Left);

            var names = new[] { L.T("home"), L.T("devices"), L.T("settings") };
            int tab = S(86), left = (w - 3 * tab) / 2 + S(8);
            Theme.Fill(g, Theme.Soft, new Rectangle(left - S(3), S(14), 3 * tab + S(6), S(34)), S(17));
            for (int i = 0; i < 3; i++)
            {
                tabAreas[i] = new Rectangle(left + (L.Rtl ? 2 - i : i) * tab, S(17), tab, S(28));
                if (i == page) Theme.Fill(g, Theme.Accent, tabAreas[i], S(14));
                Theme.Text(g, names[i], smallFont, i == page ? Color.White : Theme.Ink, tabAreas[i], rtl: L.Rtl);
            }

            var codes = new[] { "FA", "EN", "DE" };
            for (int i = 0; i < 3; i++)
            {
                langAreas[i] = new Rectangle(L.Rtl ? S(12) + i * S(30) : w - S(102) + i * S(30), S(19), S(28), S(24));
                bool current = L.Codes[i] == L.Code;
                if (current) Theme.Fill(g, Theme.Halo, langAreas[i], S(8));
                Theme.Text(g, codes[i], smallFont, current ? Theme.Accent : Theme.Muted, langAreas[i]);
            }
            using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, 0, header.Height - 1, w, header.Height - 1);
        }

        private void PaintHome(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = home.ClientSize.Width;
            bool on = server.Running;

            int size = S(150);
            powerArea = new Rectangle((w - size) / 2, S(34), size, size);
            using (var halo = new SolidBrush(on ? Theme.Halo : Theme.Line)) g.FillEllipse(halo, powerArea);
            var inner = Rectangle.Inflate(powerArea, -S(14), -S(14));
            using (var fill = new SolidBrush(on ? Theme.Accent : Theme.Idle)) g.FillEllipse(fill, inner);
            using (var pen = new Pen(Color.White, S(7)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                var sign = Rectangle.Inflate(inner, -S(38), -S(38));
                g.DrawArc(pen, sign, -55, 290);
                g.DrawLine(pen, w / 2, sign.Y - S(6), w / 2, sign.Y + sign.Height / 2 - S(4));
            }

            Theme.Text(g, L.T(on ? "on" : "off"), bigFont, Theme.Ink, new Rectangle(0, S(198), w, S(34)), rtl: L.Rtl);
            Theme.Text(g, L.T(on ? "hintOn" : "hintOff"), smallFont, Theme.Muted, new Rectangle(0, S(232), w, S(24)), rtl: L.Rtl);

            copyAreas.Clear();
            var ip = Settings.LanAddresses().Select(a => a.Address.ToString()).FirstOrDefault() ?? "-";
            PaintAddress(g, "HTTP / HTTPS", ip + ":" + (int)httpPort.Value, S(282), w);
            PaintAddress(g, "SOCKS5", ip + ":" + (int)socksPort.Value, S(336), w);

            var sessions = server.Sessions.Where(s => s.Target.Length > 0).ToList();
            var values = new[]
            {
                sessions.Select(s => s.Client).Distinct().Count().ToString(),
                "↑ " + Bytes(server.TotalUp), "↓ " + Bytes(server.TotalDown)
            };
            var names = new[] { L.T("devCount"), L.T("sent"), L.T("received") };
            int column = (w - S(48)) / 3;
            for (int i = 0; i < 3; i++)
            {
                var cell = M(w, new Rectangle(S(24) + i * column, S(410), column, S(40)));
                Theme.Text(g, values[i], bigFont, Theme.Ink, cell);
                cell.Y += S(40);
                cell.Height = S(26);
                Theme.Text(g, names[i], smallFont, Theme.Muted, cell, rtl: L.Rtl);
            }
        }

        private void PaintAddress(Graphics g, string name, string address, int top, int width)
        {
            var card = new Rectangle(S(24), top, width - S(48), S(46));
            Theme.Fill(g, Theme.Soft, card, S(10));
            var label = M(width, new Rectangle(card.X + S(14), top, S(130), card.Height));
            Theme.Text(g, name, normalFont, Theme.Ink, label, L.Rtl ? TextFormatFlags.Right : TextFormatFlags.Left);
            var copy = M(width, new Rectangle(card.Right - S(40), top + S(12), S(22), S(22)));
            var value = M(width, new Rectangle(card.Right - S(330), top, S(278), card.Height));
            bool justCopied = copied == address && (DateTime.Now - copiedAt).TotalSeconds < 2;
            Theme.Text(g, justCopied ? L.T("copied") : address, normalFont, justCopied ? Theme.Accent : Theme.Ink, value,
                L.Rtl ? TextFormatFlags.Left : TextFormatFlags.Right, justCopied && L.Rtl);
            using (var pen = new Pen(Theme.Accent, S(2)))
            {
                g.DrawRectangle(pen, copy.X + S(3), copy.Y + S(3), S(11), S(13));
                g.DrawLines(pen, new[] { new Point(copy.X + S(8), copy.Y), new Point(copy.Right - S(3), copy.Y), new Point(copy.Right - S(3), copy.Y + S(13)) });
            }
            copyAreas.Add(new KeyValuePair<Rectangle, string>(card, address));
        }

        // ---------- input ----------

        private void ClickHeader(object sender, MouseEventArgs e)
        {
            for (int i = 0; i < 3; i++)
            {
                if (tabAreas[i].Contains(e.Location)) { ShowPage(i); return; }
                if (!langAreas[i].Contains(e.Location)) continue;
                L.Code = L.Codes[i];
                settings.Language = L.Code;
                SaveSettings();
                ApplyLanguage();
                UpdateState();
                return;
            }
        }

        private void ClickHome(object sender, MouseEventArgs e)
        {
            if (powerArea.Contains(e.Location))
            {
                if (server.Running) StopProxy(); else StartProxy();
                return;
            }
            foreach (var area in copyAreas.ToList())
            {
                if (!area.Key.Contains(e.Location)) continue;
                try { Clipboard.SetText(area.Value); }
                catch (System.Runtime.InteropServices.ExternalException) { return; } // clipboard held by another program
                copied = area.Value;
                copiedAt = DateTime.Now;
                home.Invalidate();
                return;
            }
        }

        // With --minimized the window stays hidden and only the tray icon appears.
        private bool firstShow = true;
        protected override void SetVisibleCore(bool value)
        {
            if (firstShow)
            {
                firstShow = false;
                if (!IsHandleCreated) CreateHandle();
                if (settings.AutoStartProxy) StartProxy();
                if (startHidden && server.Running) value = false;
            }
            base.SetVisibleCore(value);
        }

        // ---------- actions ----------

        private void StartProxy()
        {
            try
            {
                var proxy = new ProxyOptions
                {
                    HttpPort = (int)httpPort.Value,
                    SocksPort = (int)socksPort.Value,
                    Allowed = Subnet.ParseList(allowed.Text),
                    User = user.Text.Trim(),
                    Password = password.Text
                };
                if (proxy.Allowed.Count == 0) throw new FormatException(L.T("needRange"));
                if (proxy.HttpPort == proxy.SocksPort) throw new FormatException(L.T("samePorts"));
                if (proxy.RequireAuth && proxy.Password.Length == 0) throw new FormatException(L.T("needPassword"));
                server.Start(proxy);

                settings.HttpPort = proxy.HttpPort;
                settings.SocksPort = proxy.SocksPort;
                settings.Allowed = allowed.Text.Trim();
                settings.User = proxy.User;
                settings.Password = proxy.Password;
                SaveSettings();
            }
            catch (SocketException ex)
            {
                Fail(ex.SocketErrorCode == SocketError.AddressAlreadyInUse || ex.SocketErrorCode == SocketError.AccessDenied
                    ? L.T("portBusy") : ex.Message);
            }
            catch (FormatException ex) { Fail(ex.Message); }
            UpdateState();
        }

        private void StopProxy()
        {
            server.Stop();
            UpdateState();
        }

        private void Fail(string message)
        {
            AppendLog(message);
            var flags = L.Rtl ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : 0;
            MessageBox.Show(message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, flags);
        }

        private void UpdateState()
        {
            bool running = server.Running;
            foreach (var control in new Control[] { httpPort, socksPort, allowed, user, password }) control.Enabled = !running;
            lockedHint.Visible = running;
            tray.Text = AppName + " - " + L.T(running ? "on" : "off");
            home.Invalidate();
        }

        private void RefreshView()
        {
            var sessions = server.Sessions.Where(s => s.Target.Length > 0).OrderBy(s => s.Id).ToList();
            activeTitle.Text = L.T("active") + ": " + sessions.Count;
            connections.BeginUpdate();
            while (connections.Items.Count > sessions.Count) connections.Items.RemoveAt(connections.Items.Count - 1);
            for (int i = 0; i < sessions.Count; i++)
            {
                var s = sessions[i];
                var cells = new[] { s.Client, s.Protocol, s.Target, Bytes(s.Up + s.Down), (DateTime.Now - s.Started).ToString(@"hh\:mm\:ss") };
                if (i == connections.Items.Count) connections.Items.Add(new ListViewItem(cells));
                else
                    for (int c = 0; c < cells.Length; c++)
                        if (connections.Items[i].SubItems[c].Text != cells[c]) connections.Items[i].SubItems[c].Text = cells[c];
            }
            connections.EndUpdate();
            if (page == 0 && Visible) home.Invalidate();
        }

        private static string Bytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            if (bytes < 1024L * 1024 * 1024) return (bytes / 1048576.0).ToString("0.0") + " MB";
            return (bytes / 1073741824.0).ToString("0.00") + " GB";
        }

        private void AppendLog(string message)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(AppendLog), message); return; }
            if (log.TextLength > 50000) log.Text = log.Text.Substring(log.TextLength - 25000);
            log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + message + Environment.NewLine);
        }

        private void SaveSettings()
        {
            try { settings.Save(); }
            catch (Exception ex) { AppendLog(L.T("saveFailed") + ex.Message); }
        }

        private void SetRunAtLogon(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (enabled) key.SetValue(AppName, "\"" + Application.ExecutablePath + "\" --minimized");
                    else key.DeleteValue(AppName, false);
                }
                if (enabled) autoStartProxy.Checked = true;
            }
            catch (Exception ex) { Fail(ex.Message); }
        }

        // Windows asks the user for administrator approval before netsh runs.
        private void AddFirewallRule()
        {
            try
            {
                var info = new ProcessStartInfo("netsh.exe",
                    "advfirewall firewall add rule name=\"" + AppName + "\" dir=in action=allow enable=yes remoteip=localsubnet program=\"" +
                    Application.ExecutablePath + "\"")
                { Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
                using (var process = Process.Start(info))
                {
                    process.WaitForExit();
                    AppendLog(L.T(process.ExitCode == 0 ? "fwAdded" : "fwFailed"));
                }
            }
            catch (System.ComponentModel.Win32Exception) { AppendLog(L.T("fwCancelled")); }
        }

        private void ShowWindow()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        // Closing the window keeps a running proxy alive in the tray.
        private void OnClosingWindow(object sender, FormClosingEventArgs e)
        {
            if (!exiting && server.Running && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                tray.ShowBalloonTip(3000, AppName, L.T("tray"), ToolTipIcon.Info);
                return;
            }
            server.Stop();
            tray.Visible = false;
            tray.Dispose();
            Application.ExitThread();
        }
    }
}
