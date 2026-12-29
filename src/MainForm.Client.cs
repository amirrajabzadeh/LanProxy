using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Windows.Forms;

namespace LanProxy
{
    // The client role: connect to a server, choose what goes through it.
    public sealed partial class MainForm
    {
        private static readonly string[] Modes = { "all", "selected", "except" };

        private readonly ClientEngine engine = new ClientEngine();
        private readonly Timer watch = new Timer { Interval = 5000 };
        private readonly Timer reapply = new Timer { Interval = 1500 }; // after the choice of programs changed
        private readonly TextBox serverBox = Input(new TextBox { MaxLength = 100 });
        private readonly TextBox directBox = Input(new TextBox { MaxLength = 1000 });
        private readonly CheckBox remoteNames = new CheckBox { AutoSize = true };
        private readonly FlatButton switchRole = new FlatButton();
        private bool connecting;
        private bool searching;
        private bool namesWork;     // lookups through the server work, needed for the second engine
        private bool onHotspot;     // the server is reached through this computer's hotspot
        private string status;      // why the last attempt failed, or what is happening
        private int misses;
        private Rectangle serverArea;
        private Rectangle searchArea;
        private readonly Rectangle[] modeAreas = new Rectangle[3];

        /// <summary>The proxy runs, or the client is connected.</summary>
        private bool Active { get { return client ? engine.Running : server.Running; } }

        private void SetUpClient()
        {
            serverBox.Text = settings.Server;
            directBox.Text = settings.Direct;
            user.Text = settings.ClientUser;
            password.Text = settings.ClientPassword;
            remoteNames.Checked = settings.RemoteNames;

            serverBox.Leave += (s, e) => { settings.Server = serverBox.Text.Trim(); SaveSettings(); };
            user.Leave += (s, e) => { settings.ClientUser = user.Text.Trim(); SaveSettings(); };
            password.Leave += (s, e) => { settings.ClientPassword = password.Text; SaveSettings(); };
            directBox.Leave += (s, e) =>
            {
                if (settings.Direct == directBox.Text.Trim()) return;
                settings.Direct = directBox.Text.Trim();
                SaveSettings();
                Reapply();
            };
            remoteNames.CheckedChanged += (s, e) => { settings.RemoteNames = remoteNames.Checked; SaveSettings(); Reapply(); };

            engine.Log += AppendLog;
            engine.Lost += () =>
            {
                if (IsDisposed) return;
                BeginInvoke(new Action(() =>
                {
                    status = L.T("engineStopped");
                    UpdateState();
                    tray.ShowBalloonTip(8000, AppName, status, ToolTipIcon.Warning);
                }));
            };
            watch.Tick += (s, e) => WatchServer();
            reapply.Tick += (s, e) => { reapply.Stop(); if (engine.Running) { Restart(); Remind(); } };
        }

        private void Reapply()
        {
            if (!engine.Running) return;
            reapply.Stop();
            reapply.Start();
        }

        // Only new connections take the new way; browsers keep their old ones until they are closed.
        private void Remind()
        {
            var message = L.T("reopenApps");
            AppendLog(message);
            tray.ShowBalloonTip(8000, AppName, message, ToolTipIcon.Info);
        }

        // ---------- connecting ----------

        private bool ReadServer(out string host, out int port)
        {
            var text = serverBox.Text.Trim();
            int colon = text.LastIndexOf(':');
            host = colon < 0 ? text : text.Substring(0, colon);
            port = 8080;
            if (colon >= 0 && (!int.TryParse(text.Substring(colon + 1), out port) || port < 1 || port > 65535)) return false;
            return Uri.CheckHostName(host) == UriHostNameType.IPv4 || Uri.CheckHostName(host) == UriHostNameType.Dns;
        }

        private ClientOptions Options()
        {
            string host;
            int port;
            ReadServer(out host, out port);
            return new ClientOptions
            {
                Host = host, Port = port, User = user.Text.Trim(), Password = password.Text,
                Mode = settings.Mode, Apps = appList.Chosen(), Direct = directBox.Text, RemoteNames = remoteNames.Checked && (!onHotspot || settings.Mode == "all" || namesWork),
                Hotspot = onHotspot
            };
        }

        /// <summary>Whether the address is in the network of this computer's own Windows hotspot.</summary>
        private static bool IsOnOwnHotspot(IPAddress serverAddress)
        {
            return serverAddress != null && NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.Description.Contains("Wi-Fi Direct"))
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Where(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && a.IPv4Mask != null)
                .Any(a => SameNetwork(a.Address, serverAddress, a.IPv4Mask));
        }

        private void DetectHotspot()
        {
            string host;
            int port;
            IPAddress address;
            bool now = ReadServer(out host, out port) && IPAddress.TryParse(host, out address) && IsOnOwnHotspot(address);
            if (now == onHotspot) return;
            onHotspot = now;
            home.Invalidate();
        }

        /// <summary>Things that would make the connection fail or disturb another one.</summary>
        private static string Obstacles()
        {
            var result = new List<string>();
            var adapters = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up).ToList();
            var vpn = adapters.FirstOrDefault(n => System.Text.RegularExpressions.Regex.IsMatch(
                n.Name + " " + n.Description, "VPN|TAP-|Wintun|WireGuard|Windscribe", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            if (vpn != null) result.Add(string.Format(L.T("vpnActive"), vpn.Name));
            return string.Join("\n\n", result);
        }

        private static bool SameNetwork(IPAddress one, IPAddress other, IPAddress mask)
        {
            byte[] a = one.GetAddressBytes(), b = other.GetAddressBytes(), m = mask.GetAddressBytes();
            if (b.Length != 4) return false;
            for (int i = 0; i < 4; i++)
                if ((a[i] & m[i]) != (b[i] & m[i])) return false;
            return true;
        }

        private bool Confirm(string message)
        {
            var flags = L.Rtl ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : 0;
            return MessageBox.Show(message, AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2, flags) == DialogResult.Yes;
        }

        private void Disconnect()
        {
            reapply.Stop();
            watch.Stop();
            engine.Stop();
            status = null;
            UpdateState();
        }

        /// <param name="unattended">Started at sign-in: nothing may be asked.</param>
        private async void Connect(bool unattended)
        {
            if (connecting || engine.Running) return;
            connecting = true;
            status = null;
            home.Invalidate();
            try
            {
                if (serverBox.Text.Trim().Length == 0) await Search();
                string host;
                int port;
                if (!ReadServer(out host, out port)) { Refuse(L.T("noAddress"), unattended); return; }

                var addresses = await Dns.GetHostAddressesAsync(host);
                var address = addresses.FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
                bool itself = address != null && (IPAddress.IsLoopback(address) || NetworkInterface.GetAllNetworkInterfaces()
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses).Any(a => a.Address.Equals(address)));
                if (itself) { Refuse(L.T("itself"), unattended); return; }

                var problem = await ClientEngine.Probe(host, port, user.Text.Trim(), password.Text);
                if (problem != null) { Refuse(L.T(problem), unattended); return; }

                settings.Server = serverBox.Text.Trim();
                settings.ClientUser = user.Text.Trim();
                settings.ClientPassword = password.Text;
                settings.Direct = directBox.Text.Trim();
                SaveSettings();

                onHotspot = IsOnOwnHotspot(address);
                if (settings.Mode == "selected" && appList.Chosen().Count == 0)
                {
                    Refuse(L.T("noApps"), unattended);
                    if (!unattended) ShowPage(1);
                    return;
                }

                // A virtual network adapter needs administrator rights: the program starts again with them.
                if (!ClientEngine.IsAdministrator) { Elevate(unattended); return; }

                var obstacles = Obstacles();
                if (obstacles.Length > 0 && (unattended || !Confirm(obstacles + "\n\n" + L.T("anyway"))))
                {
                    status = obstacles.Split('\n')[0];
                    return;
                }

                var proxy = new WebProxy("http://" + host + ":" + port);
                if (user.Text.Trim().Length > 0) proxy.Credentials = new NetworkCredential(user.Text.Trim(), password.Text);
                Action<int> progress = percent => { status = L.T("downloading") + "  " + percent + "%"; home.Invalidate(); };

                if (onHotspot && settings.Mode != "all")
                {
                    if (!ClientEngine.HasRuntime) { Refuse(L.T("noRuntime"), unattended); return; }
                    if (!ClientEngine.RedirectorInstalled || !ClientEngine.DriverInstalled)
                    {
                        if (unattended || !Confirm(string.Format(L.T("getRedirector"), ClientEngine.RedirectorVersion))) return;
                        bool newDriver = await ClientEngine.InstallRedirector(proxy, progress);
                        status = null;
                        if (newDriver)
                        {
                            // the hotspot stops forwarding after the driver is installed, until it is restarted
                            status = L.T("restartHotspot");
                            Fail(status);
                            return;
                        }
                    }
                    namesWork = await ClientEngine.ProbeNames(host, port, user.Text.Trim(), password.Text);
                    if (!namesWork && remoteNames.Checked) AppendLog(L.T("noRemoteNames"));
                }
                else if (!ClientEngine.IsInstalled)
                {
                    if (unattended || !Confirm(string.Format(L.T("getEngine"), ClientEngine.Version))) return;
                    await ClientEngine.Install(proxy, progress);
                    status = null;
                }

                Start();
            }
            catch (Exception ex) { Refuse(ex.Message, unattended); }
            finally
            {
                connecting = false;
                if (!exiting) UpdateState(); // exiting: handed over to the administrator instance
            }
        }

        private void Start()
        {
            engine.Start(Options());
            misses = 0;
            watch.Start();
            // a configuration or adapter problem ends the engine within the first seconds
            var check = new Timer { Interval = 2500 };
            check.Tick += (s, e) =>
            {
                check.Dispose();
                if (engine.Running) return;
                Fail(L.T("engineStopped") + "\n" + engine.LastError);
            };
            check.Start();
        }

        private void Restart()
        {
            engine.Stop();
            try { Start(); }
            catch (Exception ex) { status = ex.Message; AppendLog(ex.Message); }
            UpdateState();
        }

        private void Refuse(string message, bool quiet)
        {
            status = message;
            AppendLog(message);
            if (quiet) tray.ShowBalloonTip(8000, AppName, message, ToolTipIcon.Warning);
            else Fail(message);
        }

        private void Elevate(bool hidden)
        {
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--connect --wait" + (hidden ? " --minimized" : "")) { Verb = "runas", UseShellExecute = true });
                exiting = true;
                Close();
            }
            catch (System.ComponentModel.Win32Exception) { status = L.T("needAdmin"); }
        }

        private async void WatchServer()
        {
            string host;
            int port;
            if (!engine.Running || !ReadServer(out host, out port)) return;
            var problem = await ClientEngine.Probe(host, port, user.Text.Trim(), password.Text);
            if (!engine.Running) return;
            if (problem == null)
            {
                if (misses >= 3) { status = null; home.Invalidate(); }
                misses = 0;
                return;
            }
            if (++misses != 3) return;
            // With the switch on the adapter stays, so nothing that belongs to the server leaks out directly.
            var message = L.T(settings.KillSwitch ? "blocked" : "serverLost");
            if (!settings.KillSwitch) Disconnect();
            status = message;
            AppendLog(message);
            tray.ShowBalloonTip(8000, AppName, message, ToolTipIcon.Warning);
            home.Invalidate();
        }

        private async System.Threading.Tasks.Task Search()
        {
            if (searching) return;
            searching = true;
            status = L.T("searching");
            home.Invalidate();
            var found = await Discovery.Find();
            searching = false;
            status = found.Count == 0 ? L.T("noneFound") : null;
            if (found.Count > 0)
            {
                var first = found[0];
                serverBox.Text = first.Host + ":" + first.Port;
                settings.Server = serverBox.Text;
                SaveSettings();
                AppendLog(string.Join(", ", found.Select(f => f.Name + " " + f.Host + ":" + f.Port)));
                if (first.NeedsLogin && user.Text.Length == 0) status = L.T("needsLogin");
            }
            home.Invalidate();
        }

        // ---------- home page ----------

        private void PaintClientHome(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = home.ClientSize.Width;
            bool on = engine.Running;

            PaintPower(g, w);
            if (e.ClipRectangle.Bottom <= S(184)) return;

            var title = connecting ? L.T("connecting") : L.T(on ? "cOn" : "cOff");
            Theme.Text(g, title, bigFont, on ? Theme.Ink : Theme.Danger, new Rectangle(0, S(184), w, S(32)), rtl: L.Rtl);
            var hint = status ?? L.T(!on ? onHotspot ? "hotspotMode" : "hintOff" : settings.Mode == "all" ? "viaAll" : settings.Mode == "except" ? onHotspot ? "viaExceptHotspot" : "viaExcept" : "viaSelected");
            Theme.Text(g, hint, smallFont, status == null ? Theme.Muted : Theme.Accent, new Rectangle(S(12), S(216), w - S(24), S(22)), rtl: L.Rtl);

            // server
            serverArea = new Rectangle(S(24), S(248), w - S(48), S(44));
            Theme.Card(g, serverArea, S(12));
            searchArea = M(w, new Rectangle(serverArea.Right - S(130), serverArea.Y, S(130), serverArea.Height));
            var shown = serverBox.Text.Trim().Length > 0 ? serverBox.Text.Trim() : L.T("noServerYet");
            Theme.Text(g, shown, normalFont, Theme.Ink, M(w, new Rectangle(serverArea.X + S(14), serverArea.Y, S(300), serverArea.Height)), Near);
            Theme.Text(g, L.T(searching ? "searching" : "search"), normalFont, Theme.Accent, searchArea, rtl: L.Rtl);

            // what goes through the server
            var card = new Rectangle(S(24), S(300), w - S(48), S(72));
            Theme.Card(g, card, S(12));
            Theme.Text(g, L.T("what"), smallFont, Theme.Muted, new Rectangle(card.X + S(14), card.Y + S(5), card.Width - S(28), S(22)), Near, L.Rtl);
            int item = (card.Width - S(16)) / 3;
            for (int i = 0; i < 3; i++)
            {
                modeAreas[i] = new Rectangle(card.X + S(8) + (L.Rtl ? 2 - i : i) * item, card.Y + S(31), item - S(4), S(32));
                bool chosen = settings.Mode == Modes[i];
                Theme.Fill(g, chosen ? Theme.Accent : Theme.Raised, modeAreas[i], S(10));
                Theme.Text(g, L.T("mode_" + Modes[i]), smallFont, chosen ? Theme.OnAccent : Theme.Ink, modeAreas[i], rtl: L.Rtl);
            }

            // traffic through the server
            var chart = new Rectangle(S(24), S(380), w - S(48), S(138));
            Theme.Card(g, chart, S(12));
            Theme.Text(g, L.T("traffic"), smallFont, Theme.Muted, M(w, new Rectangle(chart.X + S(14), chart.Y + S(6), S(150), S(24))), Near, L.Rtl);
            Theme.Text(g, "↓ " + Bytes(engine.TotalDown), normalFont, Theme.Accent, M(w, new Rectangle(chart.Right - S(236), chart.Y + S(6), S(110), S(24))), Far);
            Theme.Text(g, "↑ " + Bytes(engine.TotalUp), normalFont, Theme.Ink, M(w, new Rectangle(chart.Right - S(124), chart.Y + S(6), S(110), S(24))), Far);
            var plot = new Rectangle(chart.X + S(14), chart.Y + S(36), chart.Width - S(28), chart.Height - S(48));
            if (engine.Running && engine.Redirecting) Theme.Text(g, L.T("noCounter"), smallFont, Theme.Muted, plot, rtl: L.Rtl);
            else PaintLines(g, plot);
        }

        private void ClickClientHome(object sender, MouseEventArgs e)
        {
            if (powerArea.Contains(e.Location))
            {
                press = 1;
                if (engine.Running) Disconnect(); else Connect(false);
                animation.Start();
                return;
            }
            if (searchArea.Contains(e.Location)) { var ignored = Search(); return; }
            if (serverArea.Contains(e.Location)) { ShowPage(2); serverBox.Focus(); return; }
            for (int i = 0; i < 3; i++)
            {
                if (!modeAreas[i].Contains(e.Location) || settings.Mode == Modes[i]) continue;
                settings.Mode = Modes[i];
                SaveSettings();
                status = null;
                // on a hotspot the other mode needs the other engine, which may still have to be installed
                if (engine.Running && onHotspot) { Disconnect(); Connect(false); Remind(); }
                else Reapply();
                home.Invalidate();
                appList.Invalidate();
                return;
            }
        }

        private bool OverClientHome(Point point)
        {
            return searchArea.Contains(point) || serverArea.Contains(point) || modeAreas.Any(a => a.Contains(point));
        }

        // ---------- role ----------

        private void SwitchRole()
        {
            if (!Confirm(L.T(client ? "toServer" : "toClient"))) return;
            settings.Role = client ? "server" : "client";
            settings.AutoStartProxy = false;
            SaveSettings();
            Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--wait") { UseShellExecute = false });
            exiting = true;
            Close();
        }
    }
}
