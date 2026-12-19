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
        public int HttpPort = 8080;
        public int SocksPort = 1080;
        public string Allowed = DetectSubnets();
        public string User = "";
        public string Password = "";
        public bool AutoStartProxy;
        public bool CheckUpdates = true;
        public string Language = "";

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
            if (values.TryGetValue("HttpPort", out value) && int.TryParse(value, out number) && number > 0 && number < 65536) settings.HttpPort = number;
            if (values.TryGetValue("SocksPort", out value) && int.TryParse(value, out number) && number > 0 && number < 65536) settings.SocksPort = number;
            if (values.TryGetValue("Allowed", out value)) settings.Allowed = value;
            if (values.TryGetValue("User", out value)) settings.User = value;
            if (values.TryGetValue("Language", out value) && Array.IndexOf(L.Codes, value) >= 0) settings.Language = value;
            if (values.TryGetValue("AutoStartProxy", out value)) settings.AutoStartProxy = value == "True";
            if (values.TryGetValue("CheckUpdates", out value)) settings.CheckUpdates = value != "False";
            if (values.TryGetValue("Password", out value) && value.Length > 0)
            {
                try
                {
                    var plain = ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.CurrentUser);
                    settings.Password = Encoding.UTF8.GetString(plain);
                }
                // Keep the user name: a lost password must not silently switch authentication off.
                catch (Exception) { settings.Password = Guid.NewGuid().ToString("N"); }
            }
            return settings;
        }

        public void Save()
        {
            var secret = Password.Length == 0 ? "" : Convert.ToBase64String(
                ProtectedData.Protect(Encoding.UTF8.GetBytes(Password), null, DataProtectionScope.CurrentUser));
            File.WriteAllLines(FilePath, new[]
            {
                "HttpPort=" + HttpPort,
                "SocksPort=" + SocksPort,
                "Allowed=" + Allowed,
                "User=" + User,
                "Password=" + secret,
                "AutoStartProxy=" + AutoStartProxy,
                "CheckUpdates=" + CheckUpdates,
                "Language=" + Language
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
