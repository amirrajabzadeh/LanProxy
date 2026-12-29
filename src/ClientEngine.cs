using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LanProxy
{
    public sealed class ClientOptions
    {
        public string Host;
        public int Port;
        public string User = "";
        public string Password = "";
        public string Mode = "selected";                    // selected, all or except
        public List<string> Apps = new List<string>();      // program paths the mode refers to
        public string Direct = "";                          // names and ranges that never use the server
        public bool RemoteNames = true;                     // look names up through the server
        public bool Hotspot;                                // the server hangs on this computer's own hotspot
    }

    /// <summary>
    /// The client side: the open-source engine sing-box creates a virtual network adapter and sends
    /// the chosen programs to a LanProxy server. It is downloaded from its own release page.
    /// </summary>
    public sealed partial class ClientEngine
    {
        public const string Version = "1.14.12";
        private const string Package = "https://github.com/SagerNet/sing-box/releases/download/v1.14.12/sing-box-1.14.12-windows-amd64.zip";
        private const string PackageHash = "9ac21f14aa2b5e7c9f93109959403fcdbce16932af774e134c34f0ee0da89a47";
        private const string ProgramHash = "a6537f3611a5b3859569d4669cc25668d6989d90b2345782e8b94754a7fd168c";

        public static string Folder { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "engine"); } }
        public static string Program { get { return Path.Combine(Folder, "sing-box.exe"); } }

        public static bool IsAdministrator
        {
            get
            {
                using (var identity = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        private static string Hash(string file)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>True only for the exact program this version was tested with.</summary>
        public static bool IsInstalled
        {
            get { return File.Exists(Program) && Hash(Program) == ProgramHash; }
        }

        /// <summary>Downloads the engine, through the server itself: the client may have no other way out.</summary>
        public static async Task Install(IWebProxy proxy, Action<int> progress)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var temp = Path.Combine(Path.GetTempPath(), "LanProxy-engine-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            var package = Path.Combine(temp, "engine.zip");
            try
            {
                using (var client = new WebClient { Proxy = proxy })
                {
                    client.Headers[HttpRequestHeader.UserAgent] = "LanProxy";
                    client.DownloadProgressChanged += (s, e) => progress(e.ProgressPercentage);
                    await client.DownloadFileTaskAsync(new Uri(Package), package);
                }
                if (Hash(package) != PackageHash) throw new InvalidDataException("SHA-256");
                Directory.CreateDirectory(Folder);
                using (var zip = ZipFile.OpenRead(package))
                    foreach (var entry in zip.Entries)
                        if (entry.Name == "sing-box.exe" || entry.Name == "LICENSE")
                            entry.ExtractToFile(Path.Combine(Folder, entry.Name), true);
                if (!IsInstalled) throw new InvalidDataException("SHA-256");
            }
            finally
            {
                try { Directory.Delete(temp, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // ---------- configuration ----------

        private static Dictionary<string, object> J(params object[] pairs)
        {
            var result = new Dictionary<string, object>();
            for (int i = 0; i < pairs.Length; i += 2) result[(string)pairs[i]] = pairs[i + 1];
            return result;
        }

        /// <summary>DNS suffixes of the local networks, for example a company domain: these stay direct.</summary>
        public static List<string> LocalSuffixes()
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up)
                .Select(n => n.GetIPProperties().DnsSuffix)
                .Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
        }

        /// <summary>Whether this computer reaches the internet with IPv6 too, which must then be handled.</summary>
        private static bool HasIpv6()
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Any(n => n.GetIPProperties().GatewayAddresses.Any(g =>
                    g.Address.AddressFamily == AddressFamily.InterNetworkV6 && !g.Address.Equals(IPAddress.IPv6Any)));
        }

        /// <summary>The engine's configuration. Another inbound than the virtual adapter is used for testing.</summary>
        public static string Configuration(ClientOptions o, object inbound, int apiPort, string secret)
        {
            bool adapter = inbound == null;
            if (adapter)
            {
                var addresses = new List<string> { "172.19.0.1/30" };
                if (HasIpv6()) addresses.Add("fdfe:dcba:9876::1/126");
                inbound = J("type", "tun", "address", addresses, "auto_route", true, "stack", "gvisor");
            }

            var names = o.Direct.Split(new[] { ',', ';', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            var ranges = new List<string>();
            foreach (var item in names.ToList())
            {
                IPAddress address;
                if (!IPAddress.TryParse(item.Split('/')[0], out address)) continue;
                Subnet.ParseList(item); // refuses a malformed range
                ranges.Add(item);
                names.Remove(item);
            }
            names = names.Select(n => n.TrimStart('*', '.')).Concat(LocalSuffixes()).Distinct().ToList();

            var proxy = J("type", "socks", "tag", "proxy", "server", o.Host, "server_port", o.Port, "version", "5");
            if (o.User.Length > 0)
            {
                proxy["username"] = o.User;
                proxy["password"] = o.Password;
            }

            var dnsServers = new List<object>
            {
                J("type", "local", "tag", "local"),
                J("type", "tcp", "tag", "remote", "server", "1.1.1.1", "detour", "proxy")
            };
            var dnsRules = new List<object>();
            if (names.Count > 0) dnsRules.Add(J("domain_suffix", names, "server", "local"));
            var dns = J("servers", dnsServers, "rules", dnsRules, "final", o.RemoteNames ? "remote" : "local", "strategy", "ipv4_only");

            var rules = new List<object> { J("action", "sniff"), J("protocol", "dns", "action", "hijack-dns") };
            IPAddress server;
            if (IPAddress.TryParse(o.Host, out server)) rules.Add(J("ip_cidr", new[] { o.Host + "/32" }, "outbound", "direct"));
            rules.Add(J("ip_is_private", true, "outbound", "direct"));
            if (ranges.Count > 0) rules.Add(J("ip_cidr", ranges, "outbound", "direct"));
            if (names.Count > 0) rules.Add(J("domain_suffix", names, "outbound", "direct"));

            var programs = o.Apps.Select(Path.GetFileName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (o.Mode == "selected")
            {
                if (programs.Count > 0)
                {
                    // the server path is IPv4 only: refusing IPv6 makes a program fall back instead of going around
                    rules.Add(J("process_name", programs, "ip_version", 6, "action", "reject"));
                    rules.Add(J("process_name", programs, "outbound", "proxy"));
                }
            }
            else
            {
                if (o.Mode == "except" && programs.Count > 0) rules.Add(J("process_name", programs, "outbound", "direct"));
                rules.Add(J("ip_version", 6, "action", "reject"));
            }

            var route = J("rules", rules, "final", o.Mode == "selected" ? "direct" : "proxy", "default_domain_resolver", "local");
            if (adapter) route["auto_detect_interface"] = true;

            return new JavaScriptSerializer().Serialize(J(
                "log", J("level", "error"),
                "dns", dns,
                "inbounds", new[] { inbound },
                "outbounds", new object[] { proxy, J("type", "direct", "tag", "direct") },
                "route", route,
                "experimental", J("clash_api", J("external_controller", "127.0.0.1:" + apiPort, "secret", secret))));
        }

        // ---------- running ----------

        private Process process;
        private IntPtr job;
        private int apiPort;
        private string secret;
        private readonly Dictionary<string, long[]> seen = new Dictionary<string, long[]>();

        public event Action<string> Log = delegate { };
        /// <summary>Raised when the engine ends although nobody stopped it.</summary>
        public event Action Lost = delegate { };

        public bool Running { get; private set; }
        /// <summary>The second engine is in use; it counts no traffic.</summary>
        public bool Redirecting { get; private set; }
        public long TotalUp { get; private set; }
        public long TotalDown { get; private set; }
        public string LastError { get; private set; }

        public void Start(ClientOptions options, object inbound = null)
        {
            if (Running) return;
            LastError = "";
            Redirecting = options.Hotspot && options.Mode != "all";
            if (Redirecting) { StartRedirector(options); return; }
            if (!IsInstalled) throw new InvalidOperationException("sing-box");
            var free = new TcpListener(IPAddress.Loopback, 0);
            free.Start();
            apiPort = ((IPEndPoint)free.LocalEndpoint).Port;
            free.Stop();
            secret = Guid.NewGuid().ToString("N");
            seen.Clear();

            // The configuration holds the password, so it is handed over directly and never written to disk.
            var configuration = new UTF8Encoding(false).GetBytes(Configuration(options, inbound, apiPort, secret));
            string name;
            var pipe = ConfigurationPipe(out name);
            var started = new Process
            {
                StartInfo = new ProcessStartInfo(Program, "run -c " + name + " --disable-color")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, WorkingDirectory = Folder },
                EnableRaisingEvents = true
            };
            int errors = 0;
            started.ErrorDataReceived += (s, e) =>
            {
                if (e.Data == null || (!e.Data.Contains("ERROR") && !e.Data.Contains("FATAL"))) return;
                LastError = e.Data;
                if (errors++ < 200 || e.Data.Contains("FATAL")) Log(e.Data);
            };
            started.Exited += (s, e) =>
            {
                if (!Running || process != started) return;
                Running = false;
                Lost();
            };
            started.Start();
            KillWithMe(started);
            process = started;
            Running = true;
            started.BeginErrorReadLine();
            Feed(pipe, configuration);
        }

        /// <summary>A pipe the engine reads its configuration from, as if it were a file.</summary>
        public static NamedPipeServerStream ConfigurationPipe(out string path)
        {
            var name = "LanProxy-" + Guid.NewGuid().ToString("N");
            path = @"\\.\pipe\" + name;
            return new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        }

        public static void Feed(NamedPipeServerStream pipe, byte[] configuration)
        {
            using (pipe)
            {
                var waiting = pipe.BeginWaitForConnection(null, null);
                if (!waiting.AsyncWaitHandle.WaitOne(10000)) return; // the engine ended before reading
                pipe.EndWaitForConnection(waiting);
                pipe.Write(configuration, 0, configuration.Length);
                pipe.WaitForPipeDrain();
            }
        }

        public void Stop()
        {
            if (process == null) return;
            Running = false;
            try
            {
                if (!process.HasExited) process.Kill();
                process.WaitForExit(5000);
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            process = null;
        }

        /// <summary>Adds what went through the server since the last call to the totals.</summary>
        public async Task Count()
        {
            if (!Running || Redirecting) return;
            string json;
            using (var client = new WebClient { Proxy = null })
            {
                client.Headers[HttpRequestHeader.Authorization] = "Bearer " + secret;
                try { json = await client.DownloadStringTaskAsync(new Uri("http://127.0.0.1:" + apiPort + "/connections")); }
                catch (WebException) { return; } // not listening yet, or already stopped
            }
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var data = serializer.Deserialize<Dictionary<string, object>>(json);
            object list;
            if (!data.TryGetValue("connections", out list) || !(list is IEnumerable)) return;
            foreach (Dictionary<string, object> item in (IEnumerable)list)
            {
                if (!((IEnumerable)item["chains"]).Cast<object>().Any(c => (string)c == "proxy")) continue;
                var id = (string)item["id"];
                long up = Convert.ToInt64(item["upload"]), down = Convert.ToInt64(item["download"]);
                long[] before;
                if (!seen.TryGetValue(id, out before)) before = new long[2];
                TotalUp += up - before[0];
                TotalDown += down - before[1];
                seen[id] = new[] { up, down };
            }
        }

        /// <summary>Checks that a server answers on this address and accepts the login.</summary>
        public static async Task<string> Probe(string host, int port, string user, string password)
        {
            using (var client = new TcpClient())
            {
                var connecting = client.ConnectAsync(host, port);
                if (await Task.WhenAny(connecting, Task.Delay(5000)) != connecting)
                {
                    client.Close();
                    connecting.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    return "noServer";
                }
                try
                {
                    await connecting;
                    var stream = client.GetStream();
                    using (new System.Threading.Timer(_ => client.Close(), null, 5000, System.Threading.Timeout.Infinite))
                    {
                        byte method = user.Length > 0 ? (byte)2 : (byte)0;
                        await stream.WriteAsync(new byte[] { 5, 1, method }, 0, 3);
                        var reply = new byte[2];
                        if (await stream.ReadAsync(reply, 0, 2) != 2 || reply[0] != 5) return "noServer";
                        if (reply[1] != method) return "badLogin";
                        if (method == 2)
                        {
                            var name = Encoding.UTF8.GetBytes(user);
                            var secretBytes = Encoding.UTF8.GetBytes(password);
                            var login = new List<byte> { 1, (byte)name.Length };
                            login.AddRange(name);
                            login.Add((byte)secretBytes.Length);
                            login.AddRange(secretBytes);
                            await stream.WriteAsync(login.ToArray(), 0, login.Count);
                            if (await stream.ReadAsync(reply, 0, 2) != 2 || reply[1] != 0) return "badLogin";
                        }
                    }
                    return null;
                }
                catch (SocketException) { return "noServer"; }
                catch (IOException) { return "noServer"; }
                catch (ObjectDisposedException) { return "noServer"; }
            }
        }

        // ---------- the engine must not outlive the program ----------

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimits
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimits
        {
            public BasicLimits Basic;
            public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr CreateJobObject(IntPtr attributes, IntPtr name);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(IntPtr job, int kind, ref ExtendedLimits limits, int size);

        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        private void KillWithMe(Process child)
        {
            if (job == IntPtr.Zero)
            {
                job = CreateJobObject(IntPtr.Zero, IntPtr.Zero);
                var limits = new ExtendedLimits();
                limits.Basic.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf(limits));
            }
            AssignProcessToJobObject(job, child.Handle);
        }
    }
}
