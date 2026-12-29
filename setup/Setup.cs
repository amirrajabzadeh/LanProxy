// Per-user installer and uninstaller for LanProxy. Needs no administrator rights.
//   LanProxy-Setup.exe [/silent] [/dir="C:\path"]
//   LanProxy-Setup.exe /update /dir="C:\path" [/start]   (used by the program to update itself)
//   uninstall.exe /uninstall [/silent]
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("LanProxy Setup")]
[assembly: AssemblyProduct("LanProxy")]
[assembly: AssemblyDescription("Installer for LanProxy")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

namespace LanProxySetup
{
    internal static class Setup
    {
        private const string Name = "LanProxy";
        private const string Version = "2.0.0";
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Name;
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        private static int language;
        private static readonly string[] Codes = { "fa", "en", "de" };

        private static string T(string fa, string en, string de) { return new[] { fa, en, de }[language]; }

        [STAThread]
        private static int Main(string[] args)
        {
            var system = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            language = Math.Max(0, Array.IndexOf(Codes, system == "fa" || system == "de" ? system : "en"));
            bool silent = args.Contains("/silent");
            var given = args.FirstOrDefault(a => a.StartsWith("/dir=", StringComparison.OrdinalIgnoreCase));
            Application.EnableVisualStyles();
            try
            {
                if (args.Contains("/uninstall")) return Uninstall(silent);
                var folder = given != null ? given.Substring(5).Trim('"')
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Name);
                if (args.Contains("/update")) return Update(folder, args.Contains("/start"));
                if (silent) { Install(folder, true); return 0; }
                Application.Run(Wizard(folder));
                return 0;
            }
            catch (Exception ex)
            {
                if (!silent) MessageBox.Show(ex.Message, Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        // Replaces the running program: waits until it has exited, installs, and starts it again.
        private static int Update(string folder, bool startProxy)
        {
            var program = Path.Combine(folder, "LanProxy.exe");
            int result = 0;
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    Install(folder, File.Exists(DesktopLink));
                    break;
                }
                catch (Exception ex)
                {
                    bool locked = ex is IOException || ex is UnauthorizedAccessException;
                    if (locked && attempt < 60) { System.Threading.Thread.Sleep(500); continue; }
                    MessageBox.Show(ex.Message, Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    result = 1;
                    break;
                }
            }
            if (File.Exists(program)) Process.Start(program, startProxy ? "--start" : "");
            return result;
        }

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int change, uint flags, IntPtr first, IntPtr second);

        private static Form Wizard(string folder)
        {
            var form = new Form
            {
                Text = Name + " " + Version, ClientSize = new Size(460, 250), FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen, BackColor = Color.White,
                Font = new Font("Segoe UI", 10), Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath),
                AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi
            };
            var languages = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(20, 20, 420, 28) };
            languages.Items.AddRange(new object[] { "فارسی", "English", "Deutsch" });
            var info = new Label { Bounds = new Rectangle(20, 62, 420, 50) };
            var path = new TextBox { Bounds = new Rectangle(20, 114, 420, 26), ReadOnly = true, Text = folder, RightToLeft = RightToLeft.No };
            var desktop = new CheckBox { Bounds = new Rectangle(20, 150, 420, 26), Checked = true };
            var install = new Button
            {
                Bounds = new Rectangle(150, 194, 160, 38), FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(255, 214, 10), ForeColor = Color.FromArgb(20, 18, 10)
            };
            install.FlatAppearance.BorderSize = 0;
            languages.SelectedIndexChanged += (s, e) =>
            {
                language = languages.SelectedIndex;
                form.RightToLeft = language == 0 ? RightToLeft.Yes : RightToLeft.No;
                info.Text = T("برنامه در پوشه زیر برای کاربر فعلی نصب می‌شود.",
                              "The program is installed for your account in this folder.",
                              "Das Programm wird für Ihr Konto in diesem Ordner installiert.");
                desktop.Text = T("ساخت میان‌بر روی دسکتاپ", "Create a desktop shortcut", "Desktop-Verknüpfung erstellen");
                install.Text = T("نصب", "Install", "Installieren");
            };
            install.Click += (s, e) =>
            {
                try
                {
                    Install(folder, desktop.Checked);
                    var launch = MessageBox.Show(
                        T("نصب تمام شد. برنامه اجرا شود؟", "Installation finished. Start LanProxy now?", "Installation abgeschlossen. LanProxy jetzt starten?"),
                        Name, MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (launch == DialogResult.Yes) Process.Start(Path.Combine(folder, "LanProxy.exe"));
                    form.Close();
                }
                catch (IOException)
                {
                    MessageBox.Show(T("اول LanProxy را ببندید و دوباره تلاش کنید.", "Close LanProxy first, then try again.",
                                      "Bitte zuerst LanProxy beenden und erneut versuchen."), Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, Name); }
            };
            form.Controls.AddRange(new Control[] { languages, info, path, desktop, install });
            languages.SelectedIndex = language;
            return form;
        }

        private static string StartMenuLink
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk"); }
        }

        private static string DesktopLink
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Name + ".lnk"); }
        }

        private static void Install(string folder, bool desktopShortcut)
        {
            Directory.CreateDirectory(folder);
            var program = Path.Combine(folder, "LanProxy.exe");
            Extract("LanProxy.exe", program);
            Extract("OFL.txt", Path.Combine(folder, "Vazirmatn-OFL.txt"));
            var uninstaller = Path.Combine(folder, "uninstall.exe");
            File.Copy(Application.ExecutablePath, uninstaller, true);

            // A new installation starts in the language chosen here.
            var settings = Path.Combine(folder, "settings.ini");
            if (!File.Exists(settings)) File.WriteAllText(settings, "Language=" + Codes[language] + Environment.NewLine);

            Shortcut(StartMenuLink, program);
            if (desktopShortcut) Shortcut(DesktopLink, program);

            using (var key = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", Name);
                key.SetValue("DisplayVersion", Version);
                key.SetValue("Publisher", "Amir Rajabzadeh");
                key.SetValue("DisplayIcon", program);
                key.SetValue("InstallLocation", folder);
                key.SetValue("UninstallString", "\"" + uninstaller + "\" /uninstall");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            // Without this Windows may keep showing the icon of the previous version.
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        private static void Extract(string resource, string target)
        {
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (var file = File.Create(target))
                source.CopyTo(file);
        }

        private static void Shortcut(string link, string target)
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            var shell = Activator.CreateInstance(type);
            var shortcut = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
            var kind = shortcut.GetType();
            kind.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { target });
            kind.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(target) });
            kind.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }

        private static int Uninstall(bool silent)
        {
            var folder = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            var program = Path.Combine(folder, "LanProxy.exe");
            if (!silent && MessageBox.Show(T("LanProxy حذف شود؟", "Remove LanProxy?", "LanProxy entfernen?"), Name,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 0;

            // Fails while the program is running, before anything else is removed.
            try { File.Delete(program); }
            catch (UnauthorizedAccessException)
            {
                if (!silent) MessageBox.Show(T("اول LanProxy را ببندید.", "Close LanProxy first.", "Bitte zuerst LanProxy beenden."), Name);
                return 1;
            }
            foreach (var file in new[] { "settings.ini", "Vazirmatn-OFL.txt" }) File.Delete(Path.Combine(folder, file));
            // the client's engine, downloaded after installation
            var engine = Path.Combine(folder, "engine");
            if (Directory.Exists(engine)) Directory.Delete(engine, true);
            File.Delete(StartMenuLink);
            File.Delete(DesktopLink);
            using (var run = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                var value = run == null ? null : run.GetValue(Name) as string;
                if (value != null && value.IndexOf(program, StringComparison.OrdinalIgnoreCase) >= 0) run.DeleteValue(Name);
            }
            Registry.CurrentUser.DeleteSubKey(UninstallKey, false);

            // The running uninstaller cannot delete itself; a hidden command does it after it exits.
            // rmdir without /s removes the folder only when nothing else is in it.
            Process.Start(new ProcessStartInfo("cmd.exe",
                "/c ping -n 3 127.0.0.1 >nul & del \"" + Application.ExecutablePath + "\" & rmdir \"" + folder + "\"")
            { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
            return 0;
        }
    }
}
