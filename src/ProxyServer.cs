using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LanProxy
{
    /// <summary>A block of client addresses in CIDR form, e.g. 192.168.1.0/24.</summary>
    public sealed class Subnet
    {
        private readonly byte[] network;
        private readonly int prefix;

        private Subnet(byte[] network, int prefix)
        {
            this.network = network;
            this.prefix = prefix;
        }

        public static List<Subnet> ParseList(string text)
        {
            var result = new List<Subnet>();
            foreach (var item in (text ?? "").Split(new[] { ',', ';', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = item.Split('/');
                IPAddress address;
                int bits = 32;
                if (parts.Length > 2 || !IPAddress.TryParse(parts[0], out address) ||
                    address.AddressFamily != AddressFamily.InterNetwork ||
                    (parts.Length == 2 && (!int.TryParse(parts[1], out bits) || bits < 0 || bits > 32)))
                    throw new FormatException(L.T("badRange") + item);
                result.Add(new Subnet(address.GetAddressBytes(), bits));
            }
            return result;
        }

        public bool Contains(IPAddress address)
        {
            if (address.AddressFamily != AddressFamily.InterNetwork) return false;
            var bytes = address.GetAddressBytes();
            for (int i = 0, left = prefix; left > 0; i++, left -= 8)
            {
                int mask = left >= 8 ? 0xFF : (0xFF << (8 - left)) & 0xFF;
                if ((bytes[i] & mask) != (network[i] & mask)) return false;
            }
            return true;
        }
    }

    public sealed class ProxyOptions
    {
        public int Port = 8080; // HTTP, HTTPS and SOCKS5
        public List<Subnet> Allowed = new List<Subnet>();
        public string User = "";
        public string Password = "";
        public bool RequireAuth { get { return User.Length > 0; } }
    }

    public sealed class Session
    {
        public int Id;
        public string Client;
        public string Protocol;
        public string Target = "";
        public DateTime Started = DateTime.Now;
        public long Up;
        public long Down;
        internal readonly List<IDisposable> Resources = new List<IDisposable>();
        private bool closed;

        internal void Own(IDisposable resource)
        {
            lock (Resources)
            {
                if (closed) resource.Dispose();
                else Resources.Add(resource);
            }
        }

        internal void Close()
        {
            lock (Resources)
            {
                closed = true;
                foreach (var resource in Resources)
                    try { resource.Dispose(); } catch (Exception) { }
                Resources.Clear();
            }
        }
    }

    public sealed class ProxyServer
    {
        private const int HandshakeTimeoutMs = 15000;
        private const int ConnectTimeoutMs = 20000;
        private const int MaxSessions = 1000;

        private readonly ConcurrentDictionary<int, Session> sessions = new ConcurrentDictionary<int, Session>();
        private TcpListener listener;
        private UdpClient discovery;
        private ProxyOptions options;
        private int nextId;
        private long totalUp;
        private long totalDown;

        public event Action<string> Log = delegate { };

        public bool Running { get; private set; }
        public long TotalUp { get { return Interlocked.Read(ref totalUp); } }
        public long TotalDown { get { return Interlocked.Read(ref totalDown); } }
        public ICollection<Session> Sessions { get { return sessions.Values; } }

        public void Start(ProxyOptions newOptions)
        {
            if (Running) return;
            options = newOptions;
            var started = new TcpListener(IPAddress.Any, options.Port);
            started.ExclusiveAddressUse = true;
            started.Start();
            listener = started;
            Running = true;
            Accept(started);
            // Clients of the same network can then find this server by themselves.
            try { discovery = Discovery.Respond(options); }
            catch (SocketException ex) { Log("UDP " + Discovery.UdpPort + " : " + ex.Message); }
            Log(L.T("started") + " (HTTP + SOCKS5 " + options.Port + ")");
            if (options.Allowed.Count == 0 && !options.RequireAuth) Log(L.T("openToAll"));
        }

        public void Stop()
        {
            if (!Running) return;
            Running = false;
            listener.Stop();
            if (discovery != null) discovery.Close();
            discovery = null;
            foreach (var session in sessions.Values) session.Close();
            Log(L.T("stopped"));
        }

        private async void Accept(TcpListener server)
        {
            while (Running)
            {
                TcpClient client;
                try { client = await server.AcceptTcpClientAsync(); }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                catch (SocketException) { if (!Running) return; continue; }
                Serve(client);
            }
        }

        private async void Serve(TcpClient client)
        {
            Session session = null;
            try
            {
                var address = ((IPEndPoint)client.Client.RemoteEndPoint).Address;
                // An empty list means that every address may connect.
                if (options.Allowed.Count > 0 && !options.Allowed.Any(s => s.Contains(address)))
                {
                    Log(L.T("rejected") + address);
                    return;
                }
                if (sessions.Count >= MaxSessions) return;

                session = new Session { Id = Interlocked.Increment(ref nextId), Client = address.ToString(), Protocol = "" };
                session.Own(client);
                sessions[session.Id] = session;
                client.NoDelay = true;
                // Both protocols share the port: a SOCKS5 greeting starts with 5, an HTTP request with a letter.
                var first = new byte[1];
                using (new Timer(_ => client.Close(), null, HandshakeTimeoutMs, Timeout.Infinite))
                    if (await client.GetStream().ReadAsync(first, 0, 1) == 0) return;
                if (first[0] == 5)
                {
                    session.Protocol = "SOCKS5";
                    await HandleSocks(session, client);
                }
                else
                {
                    session.Protocol = "HTTP";
                    await HandleHttp(session, client, first[0]);
                }
            }
            catch (Exception ex)
            {
                if (Running && session != null && session.Target.Length > 0)
                    Log(session.Client + " → " + session.Target + " : " + ex.Message);
            }
            finally
            {
                if (session != null)
                {
                    session.Close();
                    Session removed;
                    sessions.TryRemove(session.Id, out removed);
                }
                client.Close();
            }
        }

        // ---------- destinations ----------

        /// <summary>Resolves a host and refuses addresses that point back at this computer.</summary>
        private static async Task<IPAddress> Resolve(string host)
        {
            IPAddress address;
            if (!IPAddress.TryParse(host, out address))
            {
                var found = await Dns.GetHostAddressesAsync(host);
                address = found.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? found.FirstOrDefault();
                if (address == null) throw new IOException(L.T("noName") + host);
            }
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            if (IsForbidden(address)) throw new UnauthorizedAccessException(L.T("forbidden") + host);
            return address;
        }

        private static bool IsForbidden(IPAddress address)
        {
            if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.IPv6Any)) return true;
            if (address.IsIPv6LinkLocal || address.IsIPv6Multicast) return true;
            var bytes = address.GetAddressBytes();
            if (bytes.Length == 4 && (bytes[0] == 0 || bytes[0] >= 224 || (bytes[0] == 169 && bytes[1] == 254))) return true;
            return NetworkInterface.GetAllNetworkInterfaces()
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Any(a => a.Address.Equals(address));
        }

        private static async Task<TcpClient> Connect(Session session, string host, int port)
        {
            var address = await Resolve(host);
            var remote = new TcpClient(address.AddressFamily);
            session.Own(remote);
            var connecting = remote.ConnectAsync(address, port);
            if (await Task.WhenAny(connecting, Task.Delay(ConnectTimeoutMs)) != connecting)
            {
                remote.Close();
                connecting.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                throw new TimeoutException(L.T("timeout"));
            }
            await connecting;
            remote.NoDelay = true;
            return remote;
        }

        // ---------- relaying ----------

        private async Task Copy(Session session, Stream from, Stream to, bool upload, long limit = long.MaxValue)
        {
            var buffer = new byte[32768];
            while (limit > 0)
            {
                int read = await from.ReadAsync(buffer, 0, (int)Math.Min(buffer.Length, limit));
                if (read == 0) return;
                await to.WriteAsync(buffer, 0, read);
                Count(session, read, upload);
                limit -= read;
            }
        }

        private void Count(Session session, int bytes, bool upload)
        {
            if (upload)
            {
                Interlocked.Add(ref session.Up, bytes);
                Interlocked.Add(ref totalUp, bytes);
            }
            else
            {
                Interlocked.Add(ref session.Down, bytes);
                Interlocked.Add(ref totalDown, bytes);
            }
        }

        private async Task Tunnel(Session session, TcpClient client, TcpClient remote)
        {
            var up = Forward(session, client, remote, true);
            var down = Forward(session, remote, client, false);
            await Task.WhenAll(up, down);
        }

        private async Task Forward(Session session, TcpClient from, TcpClient to, bool upload)
        {
            try
            {
                await Copy(session, from.GetStream(), to.GetStream(), upload);
                to.Client.Shutdown(SocketShutdown.Send); // pass the half-close on
            }
            catch (Exception)
            {
                from.Close();
                to.Close();
            }
        }

        private static async Task<byte[]> ReadExact(Stream stream, int count)
        {
            var buffer = new byte[count];
            for (int done = 0; done < count; )
            {
                int read = await stream.ReadAsync(buffer, done, count - done);
                if (read == 0) throw new EndOfStreamException();
                done += read;
            }
            return buffer;
        }

        // ---------- HTTP / HTTPS ----------

        // Reads one byte at a time so that nothing after the header block is consumed.
        private static async Task<string> ReadHead(Stream stream, byte first)
        {
            var head = new MemoryStream();
            head.WriteByte(first);
            var one = new byte[1];
            int matched = first == '\r' ? 1 : 0;
            while (matched < 4)
            {
                if (await stream.ReadAsync(one, 0, 1) == 0) return null;
                head.WriteByte(one[0]);
                if (one[0] == "\r\n\r\n"[matched]) matched++;
                else matched = one[0] == '\r' ? 1 : 0;
                if (head.Length > 32768) throw new IOException(L.T("bigHead"));
            }
            return Encoding.GetEncoding("iso-8859-1").GetString(head.ToArray());
        }

        private static Task Respond(Stream stream, string status, string extraHeader = "")
        {
            var bytes = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\n" + extraHeader + "Content-Length: 0\r\nConnection: close\r\n\r\n");
            return stream.WriteAsync(bytes, 0, bytes.Length);
        }

        private bool Authorized(IEnumerable<string> headers)
        {
            if (!options.RequireAuth) return true;
            var expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(options.User + ":" + options.Password));
            return headers.Any(h => h.StartsWith("Proxy-Authorization:", StringComparison.OrdinalIgnoreCase) &&
                                    h.Substring(h.IndexOf(':') + 1).Trim() == expected);
        }

        private async Task HandleHttp(Session session, TcpClient client, byte first)
        {
            var stream = client.GetStream();
            string head;
            using (new Timer(_ => client.Close(), null, HandshakeTimeoutMs, Timeout.Infinite))
                head = await ReadHead(stream, first);
            if (head == null) return;

            var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            var request = lines[0].Split(' ');
            if (request.Length != 3) { await Respond(stream, "400 Bad Request"); return; }
            var headers = lines.Skip(1).ToList();
            if (!Authorized(headers))
            {
                await Respond(stream, "407 Proxy Authentication Required", "Proxy-Authenticate: Basic realm=\"LanProxy\"\r\n");
                return;
            }

            bool connect = request[0] == "CONNECT";
            Uri uri;
            if (!Uri.TryCreate(connect ? "http://" + request[1] : request[1], UriKind.Absolute, out uri) || uri.Scheme != "http")
            {
                await Respond(stream, "400 Bad Request");
                return;
            }
            var host = uri.Host.Trim('[', ']');
            session.Target = host + ":" + uri.Port;
            session.Protocol = connect ? "HTTPS" : "HTTP";

            TcpClient remote = null;
            string error = null;
            try { remote = await Connect(session, host, uri.Port); }
            catch (UnauthorizedAccessException ex) { error = "403 Forbidden"; Log(session.Client + " : " + ex.Message); }
            catch (Exception ex) { error = "502 Bad Gateway"; Log(session.Client + " → " + session.Target + " : " + ex.Message); }
            if (error != null) { await Respond(stream, error); return; }

            var server = remote.GetStream();
            if (connect)
            {
                var ok = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
                await stream.WriteAsync(ok, 0, ok.Length);
                await Tunnel(session, client, remote);
                return;
            }

            bool upgrade = headers.Any(h => h.StartsWith("Upgrade:", StringComparison.OrdinalIgnoreCase));
            var forwarded = new StringBuilder(request[0] + " " + uri.PathAndQuery + " " + request[2] + "\r\n");
            long bodyLength = 0;
            bool chunked = false;
            foreach (var header in headers)
            {
                var name = header.Split(':')[0].Trim().ToLowerInvariant();
                if (name.StartsWith("proxy-") || (name == "connection" && !upgrade)) continue;
                if (name == "content-length") long.TryParse(header.Substring(header.IndexOf(':') + 1).Trim(), out bodyLength);
                if (name == "transfer-encoding") chunked = true;
                forwarded.Append(header).Append("\r\n");
            }
            // One request per connection keeps every request checked against its own destination.
            if (!upgrade) forwarded.Append("Connection: close\r\n");
            forwarded.Append("\r\n");
            var bytes = Encoding.GetEncoding("iso-8859-1").GetBytes(forwarded.ToString());
            await server.WriteAsync(bytes, 0, bytes.Length);
            Count(session, bytes.Length, true);

            if (upgrade) { await Tunnel(session, client, remote); return; }

            var body = chunked || bodyLength > 0
                ? Copy(session, stream, server, true, chunked ? long.MaxValue : bodyLength)
                : Task.FromResult(0);
            await Copy(session, server, stream, false);
            client.Close();
            try { await body; } catch (Exception) { }
        }

        // ---------- SOCKS5 ----------

        private static async Task SocksReply(Stream stream, byte code, IPEndPoint bound = null)
        {
            bound = bound ?? new IPEndPoint(IPAddress.Any, 0);
            var reply = new List<byte> { 5, code, 0, 1 };
            reply.AddRange(bound.Address.GetAddressBytes());
            reply.Add((byte)(bound.Port >> 8));
            reply.Add((byte)bound.Port);
            await stream.WriteAsync(reply.ToArray(), 0, reply.Count);
        }

        private async Task<bool> SocksLogin(Stream stream)
        {
            var count = await ReadExact(stream, 1);
            var methods = await ReadExact(stream, count[0]);
            byte method = options.RequireAuth ? (byte)2 : (byte)0;
            bool supported = methods.Contains(method);
            await stream.WriteAsync(new byte[] { 5, supported ? method : (byte)0xFF }, 0, 2);
            if (!supported) return false;
            if (!options.RequireAuth) return true;

            var start = await ReadExact(stream, 2);
            var user = Encoding.UTF8.GetString(await ReadExact(stream, start[1]));
            var length = await ReadExact(stream, 1);
            var password = Encoding.UTF8.GetString(await ReadExact(stream, length[0]));
            bool ok = start[0] == 1 && user == options.User && password == options.Password;
            await stream.WriteAsync(new byte[] { 1, ok ? (byte)0 : (byte)1 }, 0, 2);
            return ok;
        }

        private async Task HandleSocks(Session session, TcpClient client)
        {
            var stream = client.GetStream();
            byte command;
            string host;
            int port;
            using (new Timer(_ => client.Close(), null, HandshakeTimeoutMs, Timeout.Infinite))
            {
                if (!await SocksLogin(stream)) return;
                var request = await ReadExact(stream, 4);
                command = request[1];
                if (request[3] == 1) host = new IPAddress(await ReadExact(stream, 4)).ToString();
                else if (request[3] == 4) host = new IPAddress(await ReadExact(stream, 16)).ToString();
                else if (request[3] == 3) host = Encoding.ASCII.GetString(await ReadExact(stream, (await ReadExact(stream, 1))[0]));
                else { await SocksReply(stream, 8); return; }
                var portBytes = await ReadExact(stream, 2);
                port = (portBytes[0] << 8) | portBytes[1];
            }

            if (command == 3) { await UdpAssociate(session, client); return; }
            if (command != 1) { await SocksReply(stream, 7); return; }

            session.Target = host + ":" + port;
            TcpClient remote = null;
            byte error = 0;
            try { remote = await Connect(session, host, port); }
            catch (UnauthorizedAccessException ex) { error = 2; Log(session.Client + " : " + ex.Message); }
            catch (Exception ex) { error = 5; Log(session.Client + " → " + session.Target + " : " + ex.Message); }
            if (error != 0) { await SocksReply(stream, error); return; }

            await SocksReply(stream, 0);
            await Tunnel(session, client, remote);
        }

        // ---------- SOCKS5 UDP ----------

        private async Task UdpAssociate(Session session, TcpClient control)
        {
            var clientAddress = IPAddress.Parse(session.Client);
            var localAddress = ((IPEndPoint)control.Client.LocalEndPoint).Address;
            var inside = new UdpClient(new IPEndPoint(localAddress, 0));
            var outside = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
            session.Own(inside);
            session.Own(outside);
            session.Protocol = "SOCKS5 UDP";
            await SocksReply(control.GetStream(), 0, (IPEndPoint)inside.Client.LocalEndPoint);

            var peers = new ConcurrentDictionary<string, bool>();
            IPEndPoint clientEndPoint = null;

            Func<Task> fromClient = async () =>
            {
                while (true)
                {
                    var packet = await inside.ReceiveAsync();
                    if (!packet.RemoteEndPoint.Address.Equals(clientAddress)) continue;
                    var data = packet.Buffer;
                    if (data.Length < 7 || data[2] != 0) continue; // fragments are not supported
                    clientEndPoint = packet.RemoteEndPoint;
                    try
                    {
                        string host;
                        int offset;
                        if (data[3] == 1 && data.Length >= 10) { host = new IPAddress(data.Skip(4).Take(4).ToArray()).ToString(); offset = 8; }
                        else if (data[3] == 3 && data.Length >= 7 + data[4]) { host = Encoding.ASCII.GetString(data, 5, data[4]); offset = 5 + data[4]; }
                        else continue;
                        int port = (data[offset] << 8) | data[offset + 1];
                        var target = new IPEndPoint(await Resolve(host), port);
                        if (target.AddressFamily != AddressFamily.InterNetwork) continue;
                        var payload = data.Skip(offset + 2).ToArray();
                        peers[target.ToString()] = true;
                        session.Target = host + ":" + port;
                        await outside.SendAsync(payload, payload.Length, target);
                        Count(session, payload.Length, true);
                    }
                    catch (ObjectDisposedException) { return; }
                    catch (Exception ex) { Log(session.Client + " UDP : " + ex.Message); }
                }
            };

            Func<Task> fromRemote = async () =>
            {
                while (true)
                {
                    UdpReceiveResult packet;
                    try { packet = await outside.ReceiveAsync(); }
                    catch (SocketException) { continue; } // an ICMP error from an earlier send
                    if (clientEndPoint == null || !peers.ContainsKey(packet.RemoteEndPoint.ToString())) continue;
                    var wrapped = new List<byte> { 0, 0, 0, 1 };
                    wrapped.AddRange(packet.RemoteEndPoint.Address.GetAddressBytes());
                    wrapped.Add((byte)(packet.RemoteEndPoint.Port >> 8));
                    wrapped.Add((byte)packet.RemoteEndPoint.Port);
                    wrapped.AddRange(packet.Buffer);
                    await inside.SendAsync(wrapped.ToArray(), wrapped.Count, clientEndPoint);
                    Count(session, packet.Buffer.Length, false);
                }
            };

            // The association lives as long as the TCP control connection.
            var tasks = new[] { fromClient(), fromRemote() };
            try
            {
                var one = new byte[1];
                while (await control.GetStream().ReadAsync(one, 0, 1) > 0) { }
            }
            finally
            {
                inside.Close();
                outside.Close();
                foreach (var task in tasks) task.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            }
        }
    }
}
