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
    public sealed partial class MainForm : Form
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "LanProxy";
        private const string Website = "https://amirrajabzadeh.ir";
        private const string Repository = "https://github.com/amirrajabzadeh/LanProxy";

        private readonly ProxyServer server = new ProxyServer();
        private readonly Settings settings = Settings.Load();
        private readonly bool client; // connects to a server instead of being one
        private AppList appList;
        private readonly float scale;

        private readonly Canvas header = new Canvas { Dock = DockStyle.Top };
        private readonly Canvas dock = new Canvas { Dock = DockStyle.Bottom };
        private readonly Canvas home = new Canvas { Dock = DockStyle.Fill };
        private readonly Panel devices = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back };
        private readonly Panel options = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back, AutoScroll = true };
        private readonly Canvas about = new Canvas { Dock = DockStyle.Fill };
        private Panel[] pages;
        private int page;

        private readonly NumericUpDown port = new NumericUpDown { Minimum = 1, Maximum = 65535 };
        private readonly TextBox allowed = Input(new TextBox());
        private readonly TextBox user = Input(new TextBox { MaxLength = 100 });
        private readonly TextBox password = Input(new TextBox { MaxLength = 100, UseSystemPasswordChar = true });
        private readonly CheckBox autoStartProxy = new CheckBox { AutoSize = true };
        private readonly CheckBox runAtLogon = new CheckBox { AutoSize = true };
        private readonly CheckBox checkUpdates = new CheckBox { AutoSize = true };
        private readonly FlatButton firewall = new FlatButton();
        private readonly Label lockedHint = new Label { AutoSize = true, ForeColor = Theme.Muted };
        private readonly Dictionary<string, Label> captions = new Dictionary<string, Label>();

        private readonly ListView connections = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None,
            BackColor = Theme.Back, ForeColor = Theme.Ink, HeaderStyle = ColumnHeaderStyle.None
        };
        private readonly TextBox log = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Muted
        };
        private readonly Canvas columnNames = new Canvas { Dock = DockStyle.Top };
        private readonly Label activeTitle = new Label { Dock = DockStyle.Top, ForeColor = Theme.Muted };
        private readonly Label logTitle = new Label { Dock = DockStyle.Bottom, ForeColor = Theme.Muted };

        private readonly NotifyIcon tray = new NotifyIcon { Text = AppName, Visible = true };
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly Timer refresh = new Timer { Interval = 1000 };
        private readonly bool startHidden;
        private readonly bool startProxy; // after an update: the proxy was running
        private bool exiting;
        private int ticks;

        // Bytes per second over the last minute, for the chart.
        private readonly long[] downHistory = new long[60];
        private readonly long[] upHistory = new long[60];
        private long lastDown;
        private long lastUp;

        // Clickable areas.
        private Rectangle powerArea;
        private readonly List<KeyValuePair<Rectangle, string>> copyAreas = new List<KeyValuePair<Rectangle, string>>();
        private readonly List<KeyValuePair<Rectangle, string>> linkAreas = new List<KeyValuePair<Rectangle, string>>();
        private readonly Rectangle[] dockAreas = new Rectangle[4];
        private string copied;
        private DateTime copiedAt;

        private readonly Font titleFont = Theme.Font(13, true);
        private readonly Font bigFont = Theme.Font(15, true);
        private readonly Font normalFont = Theme.Font(10);
        private readonly Font smallFont = Theme.Font(9);
        private readonly Font tinyFont = Theme.Font(8);

        private static TextBox Input(TextBox box)
        {
            box.RightToLeft = RightToLeft.No;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Theme.Surface;
            box.ForeColor = Theme.Ink;
            return box;
        }

        private int S(int value) { return (int)Math.Round(value * scale); }

        public MainForm(bool startHidden, bool startProxy = false)
        {
            this.startProxy = startProxy;
            this.startHidden = startHidden;
            client = settings.Role == "client";
            if (settings.Language.Length > 0) L.Code = settings.Language;
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;

            Text = AppName;
            Font = normalFont;
            Icon = LoadIcon();
            tray.Icon = new Icon(Icon, SystemInformation.SmallIconSize);
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;
            AutoScaleMode = AutoScaleMode.None;
            // No Windows frame and one fixed size: the layout is drawn for it.
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            ClientSize = new Size(S(520), S(660));
            StartPosition = FormStartPosition.CenterScreen;
            header.Height = S(56);
            dock.Height = S(80);

            port.Value = settings.Port;
            foreach (var number in new[] { port })
            {
                number.BackColor = Theme.Surface;
                number.ForeColor = Theme.Ink;
                number.BorderStyle = BorderStyle.FixedSingle;
                number.Controls[0].Visible = false; // the spin buttons cannot be darkened
            }
            allowed.Text = settings.Allowed;
            user.Text = settings.User;
            password.Text = settings.Password;
            autoStartProxy.Checked = settings.AutoStartProxy;
            checkUpdates.Checked = settings.CheckUpdates;
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                runAtLogon.Checked = key != null && (key.GetValue(AppName) as string ?? "").IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;

            BuildDevicesPage();
            if (client)
            {
                appList = new AppList(settings, S, normalFont, smallFont) { Dock = DockStyle.Fill };
                appList.Changed += () => { SaveSettings(); Reapply(); };
                SetUpClient();
            }
            BuildSettingsPage();
            pages = new Panel[] { home, client ? (Panel)appList : devices, options, about };
            Controls.AddRange(pages);
            Controls.Add(header);
            Controls.Add(dock);
            ShowPage(0);

            SetUpHeader();
            SetUpAnimation();
            SetUpUpdates();
            dock.Paint += PaintDock;
            dock.MouseClick += ClickDock;
            dock.MouseMove += (s, e) => Hand(dock, dockAreas.Any(a => a.Contains(e.Location)));
            if (client) { home.Paint += PaintClientHome; home.MouseClick += ClickClientHome; }
            else { home.Paint += PaintHome; home.MouseClick += ClickHome; }
            home.MouseMove += (s, e) =>
            {
                bool over = powerArea.Contains(e.Location);
                if (over != hovering) { hovering = over; animation.Start(); }
                Hand(home, over || (client ? OverClientHome(e.Location) : copyAreas.Any(a => a.Key.Contains(e.Location))));
            };
            about.Paint += PaintAbout;
            about.MouseClick += ClickAbout;
            about.MouseMove += (s, e) => Hand(about, updateArea.Contains(e.Location) || linkAreas.Any(a => a.Key.Contains(e.Location)));

            menu.Items.Add("", null, (s, e) => ShowWindow());
            menu.Items.Add("", null, (s, e) => { exiting = true; Close(); });
            menu.Font = smallFont;
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, e) => ShowWindow();

            firewall.Click += (s, e) => AddFirewallRule();
            runAtLogon.CheckedChanged += (s, e) => SetRunAtLogon(runAtLogon.Checked);
            autoStartProxy.CheckedChanged += (s, e) => { settings.AutoStartProxy = autoStartProxy.Checked; SaveSettings(); };
            checkUpdates.CheckedChanged += (s, e) => { settings.CheckUpdates = checkUpdates.Checked; SaveSettings(); };
            server.Log += AppendLog;
            switchRole.Click += (s, e) => SwitchRole();
            refresh.Tick += (s, e) => RefreshView();
            refresh.Start();
            FormClosing += OnClosingWindow;
            HandleCreated += (s, e) => StyleFrame();

            ApplyLanguage();
            UpdateState();
        }

        private static void Hand(Control control, bool over)
        {
            control.Cursor = over ? Cursors.Hand : Cursors.Default;
        }

        // ---------- pages ----------

        private void BuildDevicesPage()
        {
            devices.Padding = new Padding(S(16), S(8), S(16), S(4));
            connections.Font = smallFont;
            foreach (var width in new[] { 115, 80, 150, 70, 68 }) connections.Columns.Add("", S(width));
            columnNames.Height = S(30);
            columnNames.Paint += (s, e) =>
            {
                int left = 0;
                foreach (ColumnHeader column in connections.Columns)
                {
                    var cell = M(columnNames.ClientSize.Width, new Rectangle(left, 0, column.Width, columnNames.Height));
                    Theme.Text(e.Graphics, column.Text, smallFont, Theme.Muted, cell, Near, L.Rtl);
                    left += column.Width;
                }
            };
            Theme.Dark(connections);
            activeTitle.Height = logTitle.Height = S(30);
            log.Font = smallFont;
            Theme.Dark(log);
            var logBox = new Panel { Dock = DockStyle.Bottom, Height = S(160), BackColor = Theme.Surface, Padding = new Padding(S(8)) };
            logBox.Controls.Add(log);
            devices.Controls.Add(connections);
            devices.Controls.Add(columnNames);
            devices.Controls.Add(activeTitle);
            devices.Controls.Add(logTitle);
            devices.Controls.Add(logBox);
        }

        private void BuildSettingsPage()
        {
            options.Padding = new Padding(S(24), S(4), S(24), S(4));
            Theme.Dark(options);
            var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var keys = client ? new[] { "serverAddress", "user", "password", "direct" } : new[] { "port", "allowed", "user", "password" };
            var inputs = client ? new Control[] { serverBox, user, password, directBox } : new Control[] { port, allowed, user, password };
            for (int i = 0; i < keys.Length; i++)
            {
                var caption = new Label { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, S(6), 0, 0), Font = smallFont };
                captions[keys[i]] = caption;
                inputs[i].Dock = DockStyle.Top;
                table.Controls.Add(caption);
                table.Controls.Add(inputs[i]);
            }
            autoStartProxy.Margin = new Padding(0, S(12), 0, 0);
            lockedHint.Margin = new Padding(0, S(6), 0, 0);
            lockedHint.Font = smallFont;
            firewall.Margin = new Padding(0, S(10), 0, 0);
            switchRole.Margin = new Padding(0, S(10), 0, 0);
            switchRole.BackColor = Theme.Line;
            switchRole.ForeColor = Theme.Ink;
            if (!client) table.Controls.Add(lockedHint);
            table.Controls.Add(autoStartProxy);
            if (client) table.Controls.Add(remoteNames);
            table.Controls.Add(runAtLogon);
            table.Controls.Add(checkUpdates);
            if (!client) table.Controls.Add(firewall);
            table.Controls.Add(switchRole);
            if (client)
            {
                logTitle.Dock = DockStyle.Top;
                logTitle.Margin = new Padding(0, S(8), 0, 0);
                log.Font = smallFont;
                var box = new Panel { Dock = DockStyle.Top, Height = S(120), BackColor = Theme.Surface, Padding = new Padding(S(8)) };
                box.Controls.Add(log);
                table.Controls.Add(logTitle);
                table.Controls.Add(box);
            }
            options.Controls.Add(table);
        }

        private void ShowPage(int index)
        {
            page = index;
            for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
            header.BringToFront();
            dock.BringToFront();
            pages[index].BringToFront(); // the docked page fills what header and dock leave
            if (client && index == 1) appList.Reload();
            animation.Start();
            header.Invalidate();
            dock.Invalidate();
        }

        private void ApplyLanguage()
        {
            var direction = L.Rtl ? RightToLeft.Yes : RightToLeft.No;
            devices.RightToLeft = options.RightToLeft = menu.RightToLeft = direction;
            connections.RightToLeftLayout = L.Rtl;
            foreach (var pair in captions) pair.Value.Text = L.T(pair.Key);
            var columns = new[] { "device", "type", "target", "data", "time" };
            for (int i = 0; i < columns.Length; i++) connections.Columns[i].Text = L.T(columns[i]);
            autoStartProxy.Text = L.T(client ? "autoConnect" : "autoStart");
            remoteNames.Text = L.T("remoteNames");
            switchRole.Text = L.T(client ? "beServer" : "beClient");
            if (client) appList.Label(L.T("searchProgram"));
            runAtLogon.Text = L.T("runLogon");
            checkUpdates.Text = L.T("autoUpdate");
            firewall.Text = L.T("firewall");
            lockedHint.Text = L.T("locked");
            logTitle.Text = L.T("log");
            menu.Items[0].Text = L.T("show");
            menu.Items[1].Text = L.T("exit");
            columnNames.Invalidate();
            header.Invalidate();
            dock.Invalidate();
            home.Invalidate();
            about.Invalidate();
            RefreshView();
        }

        // ---------- painting ----------

        /// <summary>Places a rectangle given in left-to-right coordinates, mirrored for Persian.</summary>
        private static Rectangle M(int width, Rectangle r)
        {
            return L.Rtl ? new Rectangle(width - r.Right, r.Y, r.Width, r.Height) : r;
        }

        private static TextFormatFlags Near { get { return L.Rtl ? TextFormatFlags.Right : TextFormatFlags.Left; } }
        private static TextFormatFlags Far { get { return L.Rtl ? TextFormatFlags.Left : TextFormatFlags.Right; } }

        private void PaintDock(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = dock.ClientSize.Width;
            var bar = new Rectangle(S(20), S(8), w - S(40), S(62));
            Theme.Fill(g, Theme.Raised, bar, S(26));
            using (var pen = new Pen(Theme.Line))
            using (var path = Theme.Round(bar, S(26))) g.DrawPath(pen, path);

            var names = new[] { "home", client ? "apps" : "devices", "settings", "about" };
            int item = (bar.Width - S(12)) / 4;
            for (int i = 0; i < 4; i++)
            {
                dockAreas[i] = new Rectangle(bar.X + S(6) + (L.Rtl ? 3 - i : i) * item, bar.Y + S(5), item, bar.Height - S(10));
                var color = i == page ? Theme.OnAccent : Theme.Muted;
                if (i == page) Theme.Fill(g, Theme.Accent, dockAreas[i], S(18));
                DrawSymbol(g, client && i == 1 ? 4 : i, dockAreas[i].X + item / 2, dockAreas[i].Y + S(17), color);
                Theme.Text(g, L.T(names[i]), tinyFont, color, new Rectangle(dockAreas[i].X, dockAreas[i].Y + S(28), item, S(22)), rtl: L.Rtl);
            }
        }

        /// <summary>Draws the dock symbols: house, two screens, sliders and a person.</summary>
        private void DrawSymbol(Graphics g, int kind, int x, int y, Color color)
        {
            using (var pen = new Pen(color, S(2)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (kind == 0)
                {
                    g.DrawLines(pen, new[] { new Point(x - S(9), y), new Point(x, y - S(8)), new Point(x + S(9), y) });
                    g.DrawLines(pen, new[] { new Point(x - S(6), y - S(1)), new Point(x - S(6), y + S(8)), new Point(x + S(6), y + S(8)), new Point(x + S(6), y - S(1)) });
                }
                else if (kind == 1)
                {
                    g.DrawRectangle(pen, x - S(10), y - S(7), S(13), S(11));
                    g.DrawLine(pen, x - S(7), y + S(8), x, y + S(8));
                    g.DrawRectangle(pen, x + S(5), y - S(3), S(6), S(11));
                }
                else if (kind == 2)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        g.DrawLine(pen, x - S(9), y + i * S(6), x + S(9), y + i * S(6));
                        g.DrawEllipse(pen, x + (i == 0 ? S(2) : -S(5)), y + i * S(6) - S(2), S(4), S(4));
                    }
                }
                else if (kind == 4)
                {
                    for (int i = 0; i < 4; i++)
                        g.DrawRectangle(pen, x - S(8) + (i % 2) * S(10), y - S(8) + (i / 2) * S(10), S(6), S(6));
                }
                else
                {
                    g.DrawEllipse(pen, x - S(4), y - S(8), S(8), S(8));
                    g.DrawArc(pen, x - S(8), y + S(2), S(16), S(14), 180, 180);
                }
            }
        }

        private void PaintHome(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = home.ClientSize.Width;
            bool on = server.Running;

            PaintPower(g, w);
            if (e.ClipRectangle.Bottom <= S(184)) return; // an animation frame: only the button moves

            Theme.Text(g, L.T(on ? "on" : "off"), bigFont, on ? Theme.Ink : Theme.Danger, new Rectangle(0, S(184), w, S(32)), rtl: L.Rtl);
            Theme.Text(g, L.T(on ? "hintOn" : "hintOff"), smallFont, Theme.Muted, new Rectangle(0, S(216), w, S(22)), rtl: L.Rtl);

            copyAreas.Clear();
            var ip = Settings.LanAddresses().Select(a => a.Address.ToString()).FirstOrDefault() ?? "-";
            PaintAddress(g, "HTTP · SOCKS5", ip + ":" + (int)port.Value, S(248), w);
            PaintTraffic(g, new Rectangle(S(24), S(302), w - S(48), S(216)), w);
        }

        private void PaintAddress(Graphics g, string name, string address, int top, int width)
        {
            var card = new Rectangle(S(24), top, width - S(48), S(44));
            Theme.Card(g, card, S(12));
            Theme.Text(g, name, normalFont, Theme.Muted, M(width, new Rectangle(card.X + S(14), top, S(165), card.Height)), Near);
            var copy = M(width, new Rectangle(card.Right - S(36), top + S(11), S(22), S(22)));
            var value = M(width, new Rectangle(card.Right - S(300), top, S(256), card.Height));
            bool justCopied = copied == address && (DateTime.Now - copiedAt).TotalSeconds < 2;
            Theme.Text(g, justCopied ? L.T("copied") : address, normalFont, justCopied ? Theme.Accent : Theme.Ink, value, Far,
                justCopied && L.Rtl);
            using (var pen = new Pen(Theme.Accent, S(2)))
            {
                g.DrawRectangle(pen, copy.X + S(3), copy.Y + S(5), S(11), S(13));
                g.DrawLines(pen, new[] { new Point(copy.X + S(8), copy.Y + S(1)), new Point(copy.Right - S(3), copy.Y + S(1)), new Point(copy.Right - S(3), copy.Y + S(14)) });
            }
            copyAreas.Add(new KeyValuePair<Rectangle, string>(card, address));
        }

        private void PaintTraffic(Graphics g, Rectangle card, int width)
        {
            Theme.Card(g, card, S(12));
            int count = server.Sessions.Where(s => s.Target.Length > 0).Select(s => s.Client).Distinct().Count();
            Theme.Text(g, L.T("traffic"), smallFont, Theme.Muted,
                M(width, new Rectangle(card.X + S(14), card.Y + S(8), S(150), S(24))), Near, L.Rtl);
            Theme.Text(g, "↓ " + Bytes(server.TotalDown), normalFont, Theme.Accent,
                M(width, new Rectangle(card.Right - S(236), card.Y + S(8), S(110), S(24))), Far);
            Theme.Text(g, "↑ " + Bytes(server.TotalUp), normalFont, Theme.Ink,
                M(width, new Rectangle(card.Right - S(124), card.Y + S(8), S(110), S(24))), Far);

            PaintLines(g, new Rectangle(card.X + S(14), card.Y + S(40), card.Width - S(28), card.Height - S(80)));

            Theme.Text(g, L.T("devCount") + ": " + count, smallFont, Theme.Muted,
                M(width, new Rectangle(card.X + S(14), card.Bottom - S(32), S(200), S(24))), Near, L.Rtl);
        }

        private void PaintLines(Graphics g, Rectangle plot)
        {
            long top = Math.Max(1024, Math.Max(downHistory.Max(), upHistory.Max()));
            Func<long[], PointF[]> line = history => history.Select((v, i) =>
                new PointF(plot.X + i * plot.Width / 59f, plot.Bottom - (float)v / top * (plot.Height - S(4)))).ToArray();
            var down = line(downHistory);
            var area = new List<PointF> { new PointF(plot.X, plot.Bottom) };
            area.AddRange(down);
            area.Add(new PointF(plot.Right, plot.Bottom));
            using (var brush = new SolidBrush(Color.FromArgb(40, Theme.Accent))) g.FillPolygon(brush, area.ToArray());
            using (var pen = new Pen(Theme.Muted, S(1)) { LineJoin = LineJoin.Round }) g.DrawLines(pen, line(upHistory));
            using (var pen = new Pen(Theme.Accent, S(2)) { LineJoin = LineJoin.Round }) g.DrawLines(pen, down);
        }

        private void PaintAbout(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = about.ClientSize.Width;

            var avatar = new Rectangle((w - S(176)) / 2, S(14), S(176), S(176));
            PaintPhoto(g, avatar);

            Theme.Text(g, L.T("author"), bigFont, Theme.Ink, new Rectangle(0, S(204), w, S(34)), rtl: L.Rtl);
            Theme.Text(g, L.T("maker"), smallFont, Theme.Muted, new Rectangle(0, S(238), w, S(24)), rtl: L.Rtl);

            linkAreas.Clear();
            PaintLink(g, L.T("website"), "amirrajabzadeh.ir", Website, S(278), w);
            PaintLink(g, "GitHub", "amirrajabzadeh/LanProxy", Repository, S(330), w);

            PaintUpdate(g, S(382), w);

            Theme.Text(g, L.T("version") + " " + Installed, smallFont, Theme.Muted,
                new Rectangle(0, S(440), w, S(24)), rtl: L.Rtl);
            Theme.Text(g, "MIT License  ©  2026", smallFont, Theme.Muted, new Rectangle(0, S(466), w, S(24)));
        }

        private Bitmap photo;

        // Scaled once and painted through a brush, which gives the circle a smooth edge.
        private void PaintPhoto(Graphics g, Rectangle circle)
        {
            if (photo == null)
                using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("photo.jpg"))
                using (var source = Image.FromStream(stream))
                {
                    photo = new Bitmap(circle.Width, circle.Height);
                    using (var target = Graphics.FromImage(photo))
                    {
                        target.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        target.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        target.DrawImage(source, 0, 0, circle.Width, circle.Height);
                    }
                }
            using (var brush = new TextureBrush(photo, WrapMode.TileFlipXY))
            {
                brush.TranslateTransform(circle.X, circle.Y);
                g.FillEllipse(brush, circle);
            }
            using (var pen = new Pen(Theme.Accent, S(3))) g.DrawEllipse(pen, circle);
        }

        private void PaintLink(Graphics g, string name, string shown, string url, int top, int width)
        {
            var card = new Rectangle(S(24), top, width - S(48), S(44));
            Theme.Card(g, card, S(12));
            Theme.Text(g, name, normalFont, Theme.Muted, M(width, new Rectangle(card.X + S(14), top, S(110), card.Height)), Near, L.Rtl);
            Theme.Text(g, shown, normalFont, Theme.Accent, M(width, new Rectangle(card.Right - S(300), top, S(286), card.Height)), Far);
            linkAreas.Add(new KeyValuePair<Rectangle, string>(card, url));
        }

        // ---------- input ----------

        private void ClickDock(object sender, MouseEventArgs e)
        {
            for (int i = 0; i < 4; i++)
                if (dockAreas[i].Contains(e.Location)) { ShowPage(i); return; }
        }

        private void ClickHome(object sender, MouseEventArgs e)
        {
            if (powerArea.Contains(e.Location))
            {
                press = 1;
                if (server.Running) StopProxy(); else StartProxy();
                animation.Start();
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

        private void ClickAbout(object sender, MouseEventArgs e)
        {
            if (ClickUpdate(e.Location)) return;
            foreach (var area in linkAreas.ToList())
            {
                if (!area.Key.Contains(e.Location)) continue;
                try { Process.Start(area.Value); }
                catch (System.ComponentModel.Win32Exception ex) { AppendLog(ex.Message); }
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
                if (client)
                {
                    bool unattended = startHidden;
                    if (settings.AutoStartProxy || startProxy) BeginInvoke(new Action(() => Connect(unattended)));
                    if (startHidden) value = false;
                }
                else
                {
                    if (settings.AutoStartProxy || startProxy) StartProxy();
                    if (startHidden && server.Running) value = false;
                }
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
                    Port = (int)port.Value,
                    Allowed = Subnet.ParseList(allowed.Text),
                    User = user.Text.Trim(),
                    Password = password.Text
                };
                if (proxy.RequireAuth && proxy.Password.Length == 0) throw new FormatException(L.T("needPassword"));
                server.Start(proxy);

                settings.Port = proxy.Port;
                settings.Allowed = allowed.Text.Trim();
                settings.User = proxy.User;
                settings.Password = proxy.Password;
                SaveSettings();
            }
            catch (SocketException ex)
            {
                Fail(PortError(ex));
            }
            catch (FormatException ex) { Fail(ex.Message); }
            UpdateState();
        }

        /// <summary>Says which program holds the port, when Windows can tell.</summary>
        private string PortError(SocketException ex)
        {
            if (ex.SocketErrorCode != SocketError.AddressAlreadyInUse && ex.SocketErrorCode != SocketError.AccessDenied)
                return ex.Message;
            int number = (int)port.Value;
            var owner = PortOwner.Find(number);
            if (owner != null) return string.Format(L.T("portOwner"), number, owner);
            // refused although nothing listens: Windows keeps some ranges for itself
            return string.Format(L.T(ex.SocketErrorCode == SocketError.AccessDenied ? "portReserved" : "portBusy"), number);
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
            bool running = Active;
            var locked = client ? new Control[] { serverBox, user, password } : new Control[] { port, allowed, user, password };
            foreach (var control in locked) control.Enabled = !running;
            lockedHint.Visible = running && !client;
            tray.Text = AppName + " - " + L.T(client ? running ? "cOn" : "cOff" : running ? "on" : "off");
            home.Invalidate();
            animation.Start();
        }

        private void RefreshView()
        {
            if (client)
            {
                CountClient();
                if (++ticks % 3 == 1) DetectHotspot();
            }
            long down = client ? engine.TotalDown : server.TotalDown, up = client ? engine.TotalUp : server.TotalUp;
            Array.Copy(downHistory, 1, downHistory, 0, downHistory.Length - 1);
            Array.Copy(upHistory, 1, upHistory, 0, upHistory.Length - 1);
            downHistory[downHistory.Length - 1] = down - lastDown;
            upHistory[upHistory.Length - 1] = up - lastUp;
            lastDown = down;
            lastUp = up;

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
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " KB";
            if (bytes < 1024L * 1024 * 1024) return (bytes / 1048576.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
            return (bytes / 1073741824.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " GB";
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (client && page == 1) appList.Wheel(e.Delta);
        }

        private async void CountClient()
        {
            try { await engine.Count(); }
            catch (Exception ex) { AppendLog(ex.Message); }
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
                // With no allowed ranges every address may connect, so the firewall must not narrow it.
                var remote = allowed.Text.Trim().Length == 0 ? "any" : "localsubnet";
                var info = new ProcessStartInfo("netsh.exe",
                    "advfirewall firewall add rule name=\"" + AppName + "\" dir=in action=allow enable=yes remoteip=" + remote + " program=\"" +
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
            if (!exiting && Active && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                tray.ShowBalloonTip(3000, AppName, L.T("tray"), ToolTipIcon.Info);
                return;
            }
            server.Stop();
            engine.Stop();
            tray.Visible = false;
            tray.Dispose();
            Application.ExitThread();
        }
    }
}
