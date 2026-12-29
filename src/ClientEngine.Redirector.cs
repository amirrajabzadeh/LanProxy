using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LanProxy
{
    // The second engine, ProxiFyre: it redirects only the chosen programs and creates no virtual adapter.
    // It is used when the server is connected through this computer's own hotspot, where the adapter
    // of the first engine stops all direct connections. It needs the Windows Packet Filter driver.
    public sealed partial class ClientEngine
    {
        public const string RedirectorVersion = "2.13.1";
        private const string RedirectorPackage = "https://github.com/wiresock/proxifyre/releases/download/v2.13.1/ProxiFyre-v2.13.1-x64.zip";
        private const string RedirectorHash = "b823f6ab687c10054a1f7da087c4650861921c910c4d529cc53d87daf9cdf699";
        private const string DriverPackage = "https://github.com/wiresock/ndisapi/releases/download/v3.6.2/Windows.Packet.Filter.3.6.2.1.x64.msi";
        private const string DriverHash = "9c388c0b7f189f7fa98720bae2caecf7d64f30910838b80b438ecf8956b8502c";

        // Everything the engine loads; it runs as administrator, so nothing else may be in its folder.
        private static readonly Dictionary<string, string> RedirectorFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Newtonsoft.Json.dll", "e1e27af7b07eeedf5ce71a9255f0422816a6fc5849a483c6714e1b472044fa9d" },
            { "NLog.config", "59bab15613e5f02c878c6bd2360f3169d324e888de0dc4645f7c5960012e0da0" },
            { "NLog.dll", "4b1d3cf9f1f3c4a6ead141243069162172e9ef48ba1a9bf4f7ccd618b8194b5c" },
            { "ProxiFyre.Configuration.dll", "88b53536d1e5255d84485591b66ef0eac66ece22992bd844b1f2e21cdf4002e1" },
            { "ProxiFyre.exe", "963ea80dabe67011bf84f8c24fdfd4ab3ab3f5a62d5b2906452b9522e64aa6f5" },
            { "ProxiFyre.exe.config", "feb7b159597d51a915d659a56599aa74d8b2104056b9e77f7fd9e1992600eeb4" },
            { "socksify.dll", "88c25eb4f67fe474e299ba0f35ca7e9cab425a165fcb1f43b12fed5219f2d17b" },
            { "Topshelf.dll", "bd70a5832124e36840452ff46e442efa0a09a4ceba842aea72c79b2d322d7fe8" }
        };

        private static string RedirectorFolder { get { return Path.Combine(Folder, "proxifyre"); } }

        public static bool RedirectorInstalled
        {
            get
            {
                if (!Directory.Exists(RedirectorFolder)) return false;
                var present = Directory.GetFiles(RedirectorFolder);
                // a file that was added, for example a DLL to be picked up by the engine, is refused too
                if (present.Select(Path.GetFileName).Any(n => !RedirectorFiles.ContainsKey(n) &&
                        (n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                         n.EndsWith(".config", StringComparison.OrdinalIgnoreCase)))) return false;
                return RedirectorFiles.All(f => File.Exists(Path.Combine(RedirectorFolder, f.Key)) && Hash(Path.Combine(RedirectorFolder, f.Key)) == f.Value);
            }
        }

        public static bool DriverInstalled
        {
            get
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\ndisrd"))
                    return key != null;
            }
        }

        /// <summary>The engine needs the Visual C++ runtime, which most computers already have.</summary>
        public static bool HasRuntime
        {
            get
            {
                return File.Exists(Path.Combine(Environment.SystemDirectory, "vcruntime140.dll")) &&
                       File.Exists(Path.Combine(Environment.SystemDirectory, "msvcp140.dll"));
            }
        }

        private static async Task Fetch(string address, string hash, string target, IWebProxy proxy, Action<int> progress)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            using (var client = new WebClient { Proxy = proxy })
            {
                client.Headers[HttpRequestHeader.UserAgent] = "LanProxy";
                client.DownloadProgressChanged += (s, e) => progress(e.ProgressPercentage);
                await client.DownloadFileTaskAsync(new Uri(address), target);
            }
            if (Hash(target) != hash) throw new InvalidDataException("SHA-256");
        }

        /// <summary>Downloads the engine and, when missing, installs the driver. True if the driver is new.</summary>
        public static async Task<bool> InstallRedirector(IWebProxy proxy, Action<int> progress)
        {
            var temp = Path.Combine(Path.GetTempPath(), "LanProxy-engine-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                if (!RedirectorInstalled)
                {
                    var package = Path.Combine(temp, "engine.zip");
                    await Fetch(RedirectorPackage, RedirectorHash, package, proxy, progress);
                    Directory.CreateDirectory(RedirectorFolder);
                    using (var zip = ZipFile.OpenRead(package))
                        foreach (var entry in zip.Entries)
                            if (RedirectorFiles.ContainsKey(entry.FullName))
                                entry.ExtractToFile(Path.Combine(RedirectorFolder, entry.Name), true);
                    if (!RedirectorInstalled) throw new InvalidDataException("SHA-256");
                }
                if (DriverInstalled) return false;

                var driver = Path.Combine(temp, "driver.msi");
                await Fetch(DriverPackage, DriverHash, driver, proxy, progress);
                var setup = Process.Start(new ProcessStartInfo("msiexec.exe", "/i \"" + driver + "\" /qb /norestart") { UseShellExecute = false });
                await Task.Run(() => setup.WaitForExit());
                if (setup.ExitCode != 0 && setup.ExitCode != 3010) throw new IOException("msiexec " + setup.ExitCode);
                return true;
            }
            finally
            {
                try { Directory.Delete(temp, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>
        /// Whether a name can be looked up over UDP through the server. The engine sends the lookups of all
        /// programs that way, so it is switched on only when this works.
        /// </summary>
        public static async Task<bool> ProbeNames(string host, int port, string user, string password)
        {
            try
            {
                using (var control = new TcpClient(AddressFamily.InterNetwork))
                using (var udp = new UdpClient(AddressFamily.InterNetwork))
                using (new System.Threading.Timer(_ => { control.Close(); udp.Close(); }, null, 6000, System.Threading.Timeout.Infinite))
                {
                    await control.ConnectAsync(host, port);
                    var stream = control.GetStream();
                    var method = (byte)(user.Length > 0 ? 2 : 0);
                    await stream.WriteAsync(new byte[] { 5, 1, method }, 0, 3);
                    var reply = await ReadBytes(stream, 2);
                    if (reply[1] != method) return false;
                    if (method == 2)
                    {
                        var name = Encoding.UTF8.GetBytes(user);
                        var secret = Encoding.UTF8.GetBytes(password);
                        var login = new byte[] { 1, (byte)name.Length }.Concat(name).Concat(new[] { (byte)secret.Length }).Concat(secret).ToArray();
                        await stream.WriteAsync(login, 0, login.Length);
                        if ((await ReadBytes(stream, 2))[1] != 0) return false;
                    }
                    await stream.WriteAsync(new byte[] { 5, 3, 0, 1, 0, 0, 0, 0, 0, 0 }, 0, 10);
                    var bound = await ReadBytes(stream, 10);
                    if (bound[1] != 0) return false;
                    var relay = (bound[8] << 8) | bound[9];

                    // SOCKS header for 1.1.1.1:53, then a question for the address of example.com
                    var query = new byte[] { 0, 0, 0, 1, 1, 1, 1, 1, 0, 53, 0x4C, 0x50, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0,
                        7, 101, 120, 97, 109, 112, 108, 101, 3, 99, 111, 109, 0, 0, 1, 0, 1 };
                    await udp.SendAsync(query, query.Length, host, relay);
                    var answer = (await udp.ReceiveAsync()).Buffer;
                    return answer.Length > 22 && answer[10] == 0x4C && answer[11] == 0x50;
                }
            }
            catch (Exception) { return false; }
        }

        private static async Task<byte[]> ReadBytes(Stream stream, int count)
        {
            var buffer = new byte[count];
            for (int got = 0; got < count; )
            {
                int read = await stream.ReadAsync(buffer, got, count - got);
                if (read == 0) throw new IOException();
                got += read;
            }
            return buffer;
        }

        // The engine's catch-all rule does not work on a hotspot computer (tested), so "all except" names
        // every folder programs are installed in. Windows' own folder stays direct: it runs the hotspot.
        private static IEnumerable<string> ProgramFolders()
        {
            var system = Path.GetPathRoot(Environment.SystemDirectory);
            var folders = new List<string>
            {
                Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Path.Combine(system, "Users"),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
            };
            folders.AddRange(DriveInfo.GetDrives()
                .Where(d => d.DriveType == DriveType.Fixed && !d.Name.Equals(system, StringComparison.OrdinalIgnoreCase))
                .Select(d => d.Name));
            return folders.Where(f => f.Length > 0).Select(f => f.TrimEnd('\\') + "\\**").Distinct(StringComparer.OrdinalIgnoreCase);
        }

        public static string RedirectorConfiguration(ClientOptions o)
        {
            var chosen = o.Apps.Select(Path.GetFileName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            bool except = o.Mode == "except";
            // the engine itself and this program talk to the server, so they are never redirected
            var excluded = except
                ? chosen.Concat(new[] { "ProxiFyre.exe", Path.GetFileName(Process.GetCurrentProcess().MainModule.FileName) }).ToList()
                : new List<string>();
            var rule = J(
                "id", "server",
                "appNames", except ? ProgramFolders().ToList() : chosen,
                // what a redirected program starts follows it, also tools from the Windows folder
                "includeChildren", except,
                "socks5ProxyEndpoint", o.Host + ":" + o.Port,
                "supportedProtocols", new[] { "TCP", "UDP" },
                // the server path is IPv4 only; the engine blocks other families instead of letting them out directly
                "supportedAddressFamilies", new[] { "IPv4" });
            if (o.User.Length > 0)
            {
                rule["username"] = o.User;
                rule["password"] = o.Password;
            }
            var configuration = J("logLevel", "Error", "bypassLan", true, "proxies", new object[] { rule }, "excludes", excluded);
            // Windows looks names up in one service for all programs, so this applies to every program.
            if (o.RemoteNames) configuration["dns"] = J("mode", "Proxy", "proxyId", "server", "serverOverride", "1.1.1.1");
            return new JavaScriptSerializer().Serialize(configuration);
        }

        private int runs; // a late clean-up of an earlier start must not remove the new configuration

        private void StartRedirector(ClientOptions options)
        {
            int run = ++runs;
            if (!RedirectorInstalled) throw new InvalidOperationException("ProxiFyre");
            // ProxiFyre reads a file next to itself; it holds the password, so it is removed once read.
            var file = Path.Combine(RedirectorFolder, "app-config.json");
            File.WriteAllText(file, RedirectorConfiguration(options), new UTF8Encoding(false));
            var started = new Process
            {
                StartInfo = new ProcessStartInfo(Path.Combine(RedirectorFolder, "ProxiFyre.exe"))
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, WorkingDirectory = RedirectorFolder },
                EnableRaisingEvents = true
            };
            started.OutputDataReceived += (s, e) =>
            {
                if (e.Data == null || (!e.Data.Contains("ERROR") && !e.Data.Contains("FATAL") && !e.Data.Contains("Error"))) return;
                LastError = e.Data;
                Log(e.Data);
            };
            started.Exited += (s, e) =>
            {
                if (run == runs) Delete(file);
                if (!Running || process != started) return;
                Running = false;
                Lost();
            };
            try { started.Start(); }
            catch { Delete(file); throw; }
            KillWithMe(started);
            process = started;
            Running = true;
            started.BeginOutputReadLine();
            Task.Delay(8000).ContinueWith(t => { if (run == runs) Delete(file); });
        }

        private static void Delete(string file)
        {
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
