using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("LanProxy")]
[assembly: AssemblyProduct("LanProxy")]
[assembly: AssemblyDescription("HTTP and SOCKS5 proxy for the local network")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace LanProxy
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool first;
            // One instance per install folder.
            var name = "LanProxy-" + AppDomain.CurrentDomain.BaseDirectory.ToLowerInvariant().GetHashCode();
            using (new Mutex(true, name, out first))
            {
                if (!first)
                {
                    var saved = Settings.Load().Language;
                    if (saved.Length > 0) L.Code = saved;
                    MessageBox.Show(L.T("running"), "LanProxy");
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var form = new MainForm(args.Contains("--minimized"), args.Contains("--start"));
                var context = new ApplicationContext();
                form.Visible = true;
                Application.Run(context);
            }
        }
    }
}
