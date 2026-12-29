using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("LanProxy")]
[assembly: AssemblyProduct("LanProxy")]
[assembly: AssemblyDescription("HTTP and SOCKS5 proxy server and client for the local network")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

namespace LanProxy
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var settings = Settings.Load();
            if (settings.Language.Length > 0) L.Code = settings.Language;

            // One instance per install folder. --wait: the previous instance is just closing to start this one.
            var name = "LanProxy-" + AppDomain.CurrentDomain.BaseDirectory.ToLowerInvariant().GetHashCode();
            Mutex mutex;
            bool mine;
            try
            {
                mutex = new Mutex(false, name);
                try { mine = mutex.WaitOne(args.Contains("--wait") ? 15000 : 0); }
                catch (AbandonedMutexException) { mine = true; }
            }
            // held by an instance that runs as administrator
            catch (UnauthorizedAccessException) { mutex = null; mine = false; }
            if (!mine)
            {
                MessageBox.Show(L.T("running"), "LanProxy");
                return;
            }
            using (mutex)
            {
                if (settings.Role.Length == 0)
                {
                    using (var dialog = new RoleDialog())
                    {
                        if (dialog.ShowDialog() != DialogResult.OK) return;
                        settings.Role = dialog.Role;
                    }
                    try { settings.Save(); }
                    catch (Exception ex) { MessageBox.Show(L.T("saveFailed") + ex.Message, "LanProxy"); return; }
                }
                var form = new MainForm(args.Contains("--minimized"), args.Contains("--start") || args.Contains("--connect"));
                var context = new ApplicationContext();
                form.Visible = true;
                Application.Run(context);
            }
        }
    }
}
