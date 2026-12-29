using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace LanProxy
{
    public sealed class FoundServer
    {
        public string Host;
        public int Port;
        public bool NeedsLogin;
        public string Name;
    }

    /// <summary>Lets a client find servers in the same network with one broadcast question.</summary>
    public static class Discovery
    {
        public const int UdpPort = 47810;
        private const string Question = "LanProxy?1";
        private const string Answer = "LanProxy1";

        /// <summary>Answers until the returned socket is closed. Only allowed addresses get an answer.</summary>
        public static UdpClient Respond(ProxyOptions options)
        {
            var socket = new UdpClient(new IPEndPoint(IPAddress.Any, UdpPort));
            Listen(socket, options);
            return socket;
        }

        private static async void Listen(UdpClient socket, ProxyOptions options)
        {
            var reply = Encoding.UTF8.GetBytes(Answer + "|" + options.Port + "|" + (options.RequireAuth ? 1 : 0) + "|" + Environment.MachineName);
            while (true)
            {
                try
                {
                    var packet = await socket.ReceiveAsync();
                    var from = packet.RemoteEndPoint.Address;
                    if (options.Allowed.Count > 0 && !options.Allowed.Any(s => s.Contains(from))) continue;
                    if (Encoding.UTF8.GetString(packet.Buffer) != Question) continue;
                    await socket.SendAsync(reply, reply.Length, packet.RemoteEndPoint);
                }
                catch (ObjectDisposedException) { return; }
                catch (SocketException) { if (socket.Client == null) return; }
                catch (NullReferenceException) { return; } // closed while waiting
            }
        }

        public static async Task<List<FoundServer>> Find()
        {
            var found = new List<FoundServer>();
            var sockets = new List<UdpClient>();
            var question = Encoding.UTF8.GetBytes(Question);
            // one broadcast from every network address, so that each adapter is asked
            var own = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
            foreach (var address in own)
            {
                try
                {
                    var socket = new UdpClient(new IPEndPoint(address.Address, 0)) { EnableBroadcast = true };
                    sockets.Add(socket);
                    socket.Send(question, question.Length, new IPEndPoint(IPAddress.Broadcast, UdpPort));
                }
                catch (SocketException) { }
            }

            var end = DateTime.Now.AddMilliseconds(2000);
            var waiting = sockets.Select(s => s.ReceiveAsync()).ToList();
            while (waiting.Count > 0)
            {
                var left = end - DateTime.Now;
                if (left <= TimeSpan.Zero) break;
                var delay = Task.Delay(left);
                var first = await Task.WhenAny(waiting.Cast<Task>().Concat(new[] { delay }));
                if (first == delay) break;
                int index = waiting.FindIndex(t => t == first);
                var done = waiting[index];
                waiting.RemoveAt(index);
                if (done.IsFaulted) { var ignored = done.Exception; continue; }
                var parts = Encoding.UTF8.GetString(done.Result.Buffer).Split('|');
                int port;
                if (parts.Length != 4 || parts[0] != Answer || !int.TryParse(parts[1], out port) || port < 1 || port > 65535) continue;
                var host = done.Result.RemoteEndPoint.Address.ToString();
                if (!found.Any(f => f.Host == host))
                    found.Add(new FoundServer { Host = host, Port = port, NeedsLogin = parts[2] == "1", Name = parts[3] });
            }
            foreach (var socket in sockets) socket.Close();
            foreach (var task in waiting) task.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            return found;
        }
    }
}
