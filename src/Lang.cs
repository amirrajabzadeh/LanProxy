using System;
using System.Collections.Generic;
using System.Globalization;

namespace LanProxy
{
    /// <summary>Texts in Persian, English and German.</summary>
    public static class L
    {
        public static readonly string[] Codes = { "fa", "en", "de" };
        public static string Code = Default();
        public static bool Rtl { get { return Code == "fa"; } }

        private static string Default()
        {
            var system = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return system == "fa" || system == "de" ? system : "en";
        }

        public static string T(string key)
        {
            string[] value;
            return Table.TryGetValue(key, out value) ? value[Math.Max(0, Array.IndexOf(Codes, Code))] : key;
        }

        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            { "home", new[] { "خانه", "Home", "Start" } },
            { "about", new[] { "درباره", "About", "Info" } },
            { "author", new[] { "امیر رجب‌زاده", "Amir Rajabzadeh", "Amir Rajabzadeh" } },
            { "maker", new[] { "سازنده LanProxy", "Creator of LanProxy", "Entwickler von LanProxy" } },
            { "website", new[] { "وب‌سایت", "Website", "Webseite" } },
            { "version", new[] { "نسخه", "Version", "Version" } },
            { "traffic", new[] { "ترافیک زنده", "Live traffic", "Live-Datenverkehr" } },
            { "devices", new[] { "دستگاه‌ها", "Devices", "Geräte" } },
            { "settings", new[] { "تنظیمات", "Settings", "Einstellungen" } },
            { "on", new[] { "متصل و فعال", "Proxy is running", "Proxy ist aktiv" } },
            { "off", new[] { "پروکسی خاموش است", "Proxy is off", "Proxy ist aus" } },
            { "hintOn", new[] { "برای خاموش کردن، دکمه را بزنید", "Press the button to stop", "Zum Stoppen die Taste drücken" } },
            { "hintOff", new[] { "برای روشن کردن، دکمه را بزنید", "Press the button to start", "Zum Starten die Taste drücken" } },
            { "copied", new[] { "کپی شد", "Copied", "Kopiert" } },
            { "devCount", new[] { "دستگاه", "Devices", "Geräte" } },
            { "sent", new[] { "ارسال", "Sent", "Gesendet" } },
            { "received", new[] { "دریافت", "Received", "Empfangen" } },
            { "device", new[] { "دستگاه", "Device", "Gerät" } },
            { "type", new[] { "نوع", "Type", "Typ" } },
            { "target", new[] { "مقصد", "Destination", "Ziel" } },
            { "data", new[] { "حجم", "Data", "Menge" } },
            { "time", new[] { "مدت", "Time", "Dauer" } },
            { "active", new[] { "اتصال‌های فعال", "Active connections", "Aktive Verbindungen" } },
            { "log", new[] { "گزارش", "Log", "Protokoll" } },
            { "port", new[] { "پورت (HTTP، HTTPS و SOCKS5)", "Port (HTTP, HTTPS and SOCKS5)", "Port (HTTP, HTTPS und SOCKS5)" } },
            { "allowed", new[] { "رنج‌های مجاز (خالی = همه)", "Allowed ranges (empty = anyone)", "Erlaubte Bereiche (leer = alle)" } },
            { "user", new[] { "نام کاربری (اختیاری)", "Username (optional)", "Benutzername (optional)" } },
            { "password", new[] { "رمز عبور", "Password", "Passwort" } },
            { "autoStart", new[] { "روشن شدن خودکار پروکسی", "Start proxy automatically", "Proxy automatisch starten" } },
            { "runLogon", new[] { "اجرا با ورود به ویندوز", "Run at Windows sign-in", "Bei Windows-Anmeldung starten" } },
            { "firewall", new[] { "افزودن قانون فایروال", "Add firewall rule", "Firewallregel hinzufügen" } },
            { "locked", new[] { "برای تغییر، اول پروکسی را خاموش کنید.", "Stop the proxy to change these values.", "Zum Ändern zuerst den Proxy stoppen." } },
            { "show", new[] { "نمایش", "Open", "Öffnen" } },
            { "exit", new[] { "خروج", "Exit", "Beenden" } },
            { "tray", new[] { "برنامه کنار ساعت در حال اجراست. برای بستن، «خروج» را بزنید.", "Still running next to the clock. Choose Exit there to close it.", "Läuft weiter im Infobereich. Zum Schließen dort „Beenden“ wählen." } },
            { "running", new[] { "LanProxy در حال اجراست. آیکن آن را کنار ساعت ببینید.", "LanProxy is already running. Look for its icon next to the clock.", "LanProxy läuft bereits. Das Symbol steht im Infobereich." } },
            { "openToAll", new[] { "هشدار: بدون رنج و رمز، هر دستگاهی می‌تواند وصل شود", "Warning: no range and no password, any device can connect", "Warnung: ohne Bereich und Passwort kann sich jedes Gerät verbinden" } },
            { "needPassword", new[] { "برای نام کاربری، رمز هم وارد کنید", "Enter a password for this username", "Für diesen Benutzernamen ein Passwort eingeben" } },
            { "portBusy", new[] { "پورت {0} را برنامه دیگری گرفته است.", "Another program uses port {0}.", "Port {0} wird von einem anderen Programm verwendet." } },
            { "portOwner", new[] { "پورت {0} را این برنامه گرفته است:\n{1}\nآن را ببندید یا پورت دیگری انتخاب کنید.", "Port {0} is used by:\n{1}\nClose it or choose a different port.", "Port {0} wird verwendet von:\n{1}\nBeenden Sie das Programm oder wählen Sie einen anderen Port." } },
            { "portReserved", new[] { "ویندوز پورت {0} را رزرو کرده است. پورت دیگری انتخاب کنید.", "Windows has reserved port {0}. Choose a different one.", "Windows hat Port {0} reserviert. Bitte einen anderen wählen." } },
            { "badRange", new[] { "رنج نامعتبر است: ", "Invalid range: ", "Ungültiger Bereich: " } },
            { "started", new[] { "پروکسی روشن شد", "Proxy started", "Proxy gestartet" } },
            { "stopped", new[] { "پروکسی خاموش شد", "Proxy stopped", "Proxy gestoppt" } },
            { "rejected", new[] { "اتصال رد شد (خارج از رنج مجاز): ", "Rejected (outside allowed ranges): ", "Abgewiesen (außerhalb der erlaubten Bereiche): " } },
            { "noName", new[] { "نام پیدا نشد: ", "Name not found: ", "Name nicht gefunden: " } },
            { "forbidden", new[] { "مقصد مجاز نیست: ", "Destination not allowed: ", "Ziel nicht erlaubt: " } },
            { "timeout", new[] { "مقصد پاسخ نداد", "Destination did not answer", "Ziel antwortet nicht" } },
            { "bigHead", new[] { "سرآیند درخواست خیلی بزرگ است", "Request header is too large", "Anfrage-Header ist zu groß" } },
            { "saveFailed", new[] { "ذخیره تنظیمات ناموفق بود: ", "Could not save settings: ", "Einstellungen konnten nicht gespeichert werden: " } },
            { "fwAdded", new[] { "قانون فایروال اضافه شد", "Firewall rule added", "Firewallregel hinzugefügt" } },
            { "fwFailed", new[] { "افزودن قانون فایروال ناموفق بود", "Could not add the firewall rule", "Firewallregel konnte nicht hinzugefügt werden" } },
            { "checkUpdate", new[] { "بررسی به‌روزرسانی", "Check for updates", "Nach Updates suchen" } },
            { "checking", new[] { "در حال بررسی…", "Checking…", "Wird geprüft…" } },
            { "upToDate", new[] { "برنامه به‌روز است", "You have the latest version", "Die neueste Version ist installiert" } },
            { "available", new[] { "نسخه {0} منتشر شده است", "Version {0} is available", "Version {0} ist verfügbar" } },
            { "updateTo", new[] { "به‌روزرسانی به نسخه {0}", "Update to version {0}", "Auf Version {0} aktualisieren" } },
            { "updateQuestion", new[] { "دانلود و نصب شود؟ برنامه دوباره باز می‌شود.", "Download and install it? LanProxy will restart.", "Herunterladen und installieren? LanProxy startet neu." } },
            { "updateNow", new[] { "به‌روزرسانی", "Update now", "Jetzt aktualisieren" } },
            { "later", new[] { "بعداً", "Later", "Später" } },
            { "downloading", new[] { "در حال دانلود", "Downloading", "Wird heruntergeladen" } },
            { "checkFailed", new[] { "بررسی به‌روزرسانی ناموفق بود", "Could not check for updates", "Update-Prüfung fehlgeschlagen" } },
            { "updateFailed", new[] { "به‌روزرسانی ناموفق بود", "The update failed", "Das Update ist fehlgeschlagen" } },
            { "autoUpdate", new[] { "بررسی خودکار نسخه جدید", "Check for new versions automatically", "Automatisch nach neuen Versionen suchen" } },
            { "fwCancelled", new[] { "افزودن قانون فایروال لغو شد", "Firewall rule cancelled", "Firewallregel abgebrochen" } }
        };
    }
}
