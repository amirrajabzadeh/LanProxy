using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LanProxy
{
    public sealed class Release
    {
        public Version Version;
        public string Installer; // null when the release has no installer that can be verified
        public string Sha256;
    }

    /// <summary>Finds the latest release on GitHub and downloads its installer.</summary>
    public static class Updater
    {
        private const string Api = "https://api.github.com/repos/amirrajabzadeh/LanProxy/releases/latest";
        private const string Downloads = "https://github.com/amirrajabzadeh/LanProxy/releases/download/";
        public const string Page = "https://github.com/amirrajabzadeh/LanProxy/releases/latest";

        private static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var client = new WebClient { Encoding = Encoding.UTF8 };
            client.Headers[HttpRequestHeader.UserAgent] = "LanProxy"; // GitHub requires one
            return client;
        }

        public static async Task<Release> Latest()
        {
            using (var client = Client())
            {
                var json = await client.DownloadStringTaskAsync(new Uri(Api));
                var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                var release = new Release { Version = Version.Parse(((string)data["tag_name"]).TrimStart('v')) };
                foreach (Dictionary<string, object> asset in (IEnumerable)data["assets"])
                {
                    var name = (string)asset["name"];
                    var url = (string)asset["browser_download_url"];
                    object digest;
                    if (!name.StartsWith("LanProxy-Setup-") || !name.EndsWith(".exe")) continue;
                    if (!url.StartsWith(Downloads, StringComparison.Ordinal)) continue;
                    if (!asset.TryGetValue("digest", out digest) || !(digest is string) || !((string)digest).StartsWith("sha256:")) continue;
                    release.Installer = url;
                    release.Sha256 = ((string)digest).Substring(7);
                }
                return release;
            }
        }

        /// <summary>Downloads into a new folder and returns the file only if its checksum matches.</summary>
        public static async Task<string> Download(Release release, Action<int> progress)
        {
            var folder = Path.Combine(Path.GetTempPath(), "LanProxy-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, "LanProxy-Setup.exe");
            using (var client = Client())
            {
                client.DownloadProgressChanged += (s, e) => progress(e.ProgressPercentage);
                await client.DownloadFileTaskAsync(new Uri(release.Installer), file);
            }
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
            {
                var actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                if (!actual.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256");
            }
            return file;
        }
    }
}
