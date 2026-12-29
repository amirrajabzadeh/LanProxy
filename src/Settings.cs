using System;
using System.Collections.Generic;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace LanProxy
{
    /// <summary>Settings kept in settings.ini next to the program. The password is encrypted with DPAPI.</summary>
    public sealed class Settings
    {
        public int Port = 8080;
        public string Allowed = DetectSubnets();
        public string User = "";
        public string Password = "";
        public bool AutoStartProxy;
        public bool CheckUpdates = true;
        public string Language = "";

        public string Role = "";        // "server", "client", or not chosen yet
        public string Server = "";      // client: address:port of the server
        public string ClientUser = "";
        public string ClientPassword = "";
        public string Mode = "selected";
        public string Apps = "";        // path|1|path|0 …
        public string Direct = "";
        public bool RemoteNames = true;
        public bool KillSwitch = true;

        private static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"); }
        }

        public static Settings Load()
        {
            var settings = new Settings();
            if (!File.Exists(FilePath)) return settings;
            var values = new Dictionary<string, string>();
            foreach (var line in File.ReadAllLines(FilePath))
            {
                int split = line.IndexOf('=');
                if (split > 0) values[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim();
            }
            string value;
            int number;
            // Up to 1.2.0 there were two ports; the HTTP one carries over.
            if ((values.TryGetValue("Port", out value) || values.TryGetValue("HttpPort", out value)) &&
                int.TryParse(value, out number) && number > 0 && number < 65536) settings.Port = number;
            if (values.TryGetValue("Allowed", out value)) settings.Allowed = value;
            if (values.TryGetValue("User", out value)) settings.User = value;
            if (values.TryGetValue("Language", out value) && Array.IndexOf(L.Codes, value) >= 0) settings.Language = value;
            if (values.TryGetValue("AutoStartProxy", out value)) settings.AutoStartProxy = value == "True";
            if (values.TryGetValue("CheckUpdates", out value)) settings.CheckUpdates = value != "False";
            // Keep the user name: a lost password must not silently switch authentication off.
            if (values.TryGetValue("Password", out value) && value.Length > 0)
                settings.Password = Open(value) ?? Guid.NewGuid().ToString("N");

            if (values.TryGetValue("Role", out value) && (value == "server" || value == "client")) settings.Role = value;
            // Settings written before there was a choice belong to a server.
            else if (values.ContainsKey("Port") || values.ContainsKey("HttpPort")) settings.Role = "server";
            if (values.TryGetValue("Server", out value)) settings.Server = value;
            if (values.TryGetValue("ClientUser", out value)) settings.ClientUser = value;
            if (values.TryGetValue("ClientPassword", out value) && value.Length > 0) settings.ClientPassword = Open(value) ?? "";
            if (values.TryGetValue("Mode", out value) && (value == "all" || value == "except")) settings.Mode = value;
            if (values.TryGetValue("Apps", out value)) settings.Apps = value;
            if (values.TryGetValue("Direct", out value)) settings.Direct = value;
            if (values.TryGetValue("RemoteNames", out value)) settings.RemoteNames = value != "False";
            if (values.TryGetValue("KillSwitch", out value)) settings.KillSwitch = value != "False";
            return settings;
        }

        private static string Open(string stored)
        {
            try
            {
                var plain = ProtectedData.Unprotect(Convert.FromBase64String(stored), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception) { return null; }
        }

        private static string Seal(string plain)
        {
            return plain.Length == 0 ? "" : Convert.ToBase64String(
                ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser));
        }

        public void Save()
        {
            File.WriteAllLines(FilePath, new[]
            {
                "Port=" + Port,
                "Allowed=" + Allowed,
                "User=" + User,
                "Password=" + Seal(Password),
                "AutoStartProxy=" + AutoStartProxy,
                "CheckUpdates=" + CheckUpdates,
                "Language=" + Language,
                "Role=" + Role,
                "Server=" + Server,
                "ClientUser=" + ClientUser,
                "ClientPassword=" + Seal(ClientPassword),
                "Mode=" + Mode,
                "Apps=" + Apps,
                "Direct=" + Direct,
                "RemoteNames=" + RemoteNames,
                "KillSwitch=" + KillSwitch
            });
        }

        /// <summary>IPv4 addresses of the adapters that are up and have a gateway.</summary>
        public static List<UnicastIPAddressInformation> LanAddresses()
        {
            var result = new List<UnicastIPAddressInformation>();
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                var properties = adapter.GetIPProperties();
                if (properties.GatewayAddresses.Count == 0) continue;
                foreach (var address in properties.UnicastAddresses)
                    if (address.Address.AddressFamily == AddressFamily.InterNetwork) result.Add(address);
            }
            return result;
        }

        private static string DetectSubnets()
        {
            var result = new List<string>();
            foreach (var address in LanAddresses())
            {
                var ip = address.Address.GetAddressBytes();
                var mask = address.IPv4Mask.GetAddressBytes();
                int bits = 0;
                for (int i = 0; i < 4; i++)
                {
                    ip[i] &= mask[i];
                    for (int m = mask[i]; m != 0; m = (m << 1) & 0xFF) bits++;
                }
                if (bits >= 8) result.Add(string.Join(".", ip) + "/" + bits);
            }
            return string.Join(", ", result);
        }
    }
}
