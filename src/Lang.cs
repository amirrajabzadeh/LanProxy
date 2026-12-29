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
            { "roleQuestion", new[] { "این کامپیوتر چه نقشی دارد؟", "What should this computer do?", "Welche Aufgabe hat dieser Computer?" } },
            { "role_server", new[] { "سرور: اینترنتش را با دیگران به اشتراک بگذارد", "Server: share its connection with others", "Server: die Verbindung mit anderen teilen" } },
            { "role_client", new[] { "کلاینت: از سرور دیگری استفاده کند", "Client: use another server", "Client: einen anderen Server nutzen" } },
            { "beServer", new[] { "تغییر به حالت سرور", "Switch to server mode", "Zum Servermodus wechseln" } },
            { "beClient", new[] { "تغییر به حالت کلاینت", "Switch to client mode", "Zum Clientmodus wechseln" } },
            { "toServer", new[] { "برنامه دوباره باز شود و سرور باشد؟", "Restart LanProxy as a server?", "LanProxy als Server neu starten?" } },
            { "toClient", new[] { "برنامه دوباره باز شود و کلاینت باشد؟", "Restart LanProxy as a client?", "LanProxy als Client neu starten?" } },
            { "apps", new[] { "برنامه‌ها", "Programs", "Programme" } },
            { "cOn", new[] { "متصل", "Connected", "Verbunden" } },
            { "cOff", new[] { "قطع است", "Not connected", "Nicht verbunden" } },
            { "connecting", new[] { "در حال اتصال…", "Connecting…", "Wird verbunden…" } },
            { "viaAll", new[] { "ترافیک همه سیستم از سرور رد می‌شود", "All traffic goes through the server", "Der gesamte Verkehr läuft über den Server" } },
            { "viaSelected", new[] { "برنامه‌های انتخابی از سرور رد می‌شوند", "The chosen programs use the server", "Die gewählten Programme nutzen den Server" } },
            { "viaExcept", new[] { "همه به‌جز برنامه‌های انتخابی", "Everything except the chosen programs", "Alles außer den gewählten Programmen" } },
            { "what", new[] { "چه چیزی از سرور رد شود؟", "What goes through the server?", "Was läuft über den Server?" } },
            { "mode_all", new[] { "همه سیستم", "Everything", "Alles" } },
            { "mode_selected", new[] { "انتخابی‌ها", "Chosen", "Gewählte" } },
            { "mode_except", new[] { "همه به‌جز", "All except", "Alle außer" } },
            { "search", new[] { "جستجوی سرور", "Find server", "Server suchen" } },
            { "searching", new[] { "در حال جستجو…", "Searching…", "Suche läuft…" } },
            { "noneFound", new[] { "سروری پیدا نشد؛ آدرس را دستی وارد کنید", "No server found; enter the address", "Kein Server gefunden; Adresse eingeben" } },
            { "noServerYet", new[] { "سرور تعیین نشده", "No server yet", "Noch kein Server" } },
            { "needsLogin", new[] { "این سرور نام کاربری و رمز می‌خواهد", "This server needs a username and password", "Dieser Server verlangt Benutzername und Passwort" } },
            { "noAddress", new[] { "آدرس سرور را وارد کنید، مثل 192.168.1.10:8080", "Enter the server address, like 192.168.1.10:8080", "Serveradresse eingeben, z. B. 192.168.1.10:8080" } },
            { "itself", new[] { "این آدرس خود همین کامپیوتر است", "That address is this computer itself", "Diese Adresse ist dieser Computer selbst" } },
            { "noServer", new[] { "سرور پاسخ نمی‌دهد", "The server does not answer", "Der Server antwortet nicht" } },
            { "badLogin", new[] { "نام کاربری یا رمز پذیرفته نشد", "Username or password not accepted", "Benutzername oder Passwort abgelehnt" } },
            { "noApps", new[] { "اول برنامه‌هایی را که باید از سرور رد شوند روشن کنید", "First switch on the programs that should use the server", "Zuerst die Programme einschalten, die den Server nutzen sollen" } },
            { "vpnActive", new[] { "یک VPN روشن است ({0}). اتصال ممکن است آن را به‌هم بزند.", "A VPN is active ({0}). Connecting may disturb it.", "Ein VPN ist aktiv ({0}). Die Verbindung kann es stören." } },            { "anyway", new[] { "ادامه می‌دهید؟", "Continue anyway?", "Trotzdem fortfahren?" } },
            { "needAdmin", new[] { "برای اتصال، تأیید Administrator لازم است", "Connecting needs administrator approval", "Zum Verbinden ist eine Administratorbestätigung nötig" } },
            { "getEngine", new[] { "موتور اتصال sing-box {0} (حدود ۳۰ مگابایت، متن‌باز با مجوز GPL) یک بار از گیت‌هاب رسمی‌اش، از طریق سرور، دانلود شود؟", "Download the connection engine sing-box {0} (about 30 MB, open source under the GPL) once from its official GitHub page, through the server?", "Die Verbindungs-Engine sing-box {0} (ca. 30 MB, Open Source unter der GPL) einmalig von der offiziellen GitHub-Seite über den Server herunterladen?" } },
            { "engineStopped", new[] { "موتور اتصال متوقف شد", "The connection engine stopped", "Die Verbindungs-Engine wurde beendet" } },
            { "blocked", new[] { "سرور پاسخ نمی‌دهد؛ ترافیک آن مسدود مانده است", "Server lost; its traffic stays blocked", "Server weg; sein Verkehr bleibt blockiert" } },
            { "serverLost", new[] { "سرور پاسخ نمی‌داد؛ اتصال قطع شد", "Server lost; disconnected", "Server weg; Verbindung getrennt" } },
            { "serverAddress", new[] { "آدرس سرور (IP:پورت)", "Server address (IP:port)", "Serveradresse (IP:Port)" } },
            { "direct", new[] { "همیشه مستقیم (دامنه یا رنج، با ویرگول)", "Always direct (domains or ranges, comma separated)", "Immer direkt (Domains oder Bereiche, mit Komma)" } },
            { "autoConnect", new[] { "اتصال خودکار", "Connect automatically", "Automatisch verbinden" } },
            { "remoteNames", new[] { "پیدا کردن نام سایت‌ها از طریق سرور", "Look up site names through the server", "Namen über den Server auflösen" } },
            { "searchProgram", new[] { "جستجوی برنامه", "Search programs", "Programme suchen" } },
            { "addProgram", new[] { "افزودن فایل exe", "Add an exe file", "Exe-Datei hinzufügen" } },
            { "emptyList", new[] { "برنامه‌ای در فهرست نیست", "No programs in the list", "Keine Programme in der Liste" } },
            { "killSwitch", new[] { "مسدود بماند اگر سرور قطع شد", "Stay blocked if the server is lost", "Blockiert bleiben, wenn der Server fehlt" } },
            { "killHint", new[] { "تا ترافیک مستقیم نرود", "So that nothing goes out directly", "Damit nichts direkt hinausgeht" } },
            { "hotspotMode", new[] { "حالت هات‌اسپات: سرور از هات‌اسپات همین کامپیوتر استفاده می‌کند", "Hotspot mode: the server uses this computer's hotspot", "Hotspot-Modus: Der Server nutzt den Hotspot dieses PCs" } },
            { "getRedirector", new[] { "سرور به هات‌اسپات همین کامپیوتر وصل است. برای این حالت، موتور ProxiFyre {0} و درایور شبکه Windows Packet Filter (متن‌باز، حدود ۳ مگابایت) یک بار از گیت‌هاب رسمی‌شان دانلود و نصب شود؟ هنگام نصب، شبکه و هات‌اسپات چند لحظه قطع می‌شوند.", "The server is on this computer's hotspot. For this mode, download and install the engine ProxiFyre {0} and the Windows Packet Filter network driver (open source, about 3 MB) once from their official GitHub pages? The network and hotspot drop briefly during installation.", "Der Server hängt am Hotspot dieses PCs. Für diesen Modus die Engine ProxiFyre {0} und den Netzwerktreiber Windows Packet Filter (Open Source, ca. 3 MB) einmalig von den offiziellen GitHub-Seiten laden und installieren? Netzwerk und Hotspot fallen dabei kurz aus." } },
            { "restartHotspot", new[] { "درایور نصب شد. هات‌اسپات ویندوز را یک بار خاموش و روشن کنید، صبر کنید سرور وصل شود و دوباره دکمه اتصال را بزنید.", "The driver is installed. Switch the Windows hotspot off and on, wait for the server to reconnect, then press the button again.", "Der Treiber ist installiert. Den Windows-Hotspot aus- und einschalten, auf den Server warten und die Taste erneut drücken." } },
            { "noRuntime", new[] { "برای این حالت، Microsoft Visual C++ Runtime (x64) لازم است", "This mode needs the Microsoft Visual C++ Runtime (x64)", "Für diesen Modus wird die Microsoft Visual C++ Runtime (x64) benötigt" } },
            { "noCounter", new[] { "در حالت هات‌اسپات، حجم ترافیک اندازه‌گیری نمی‌شود", "Traffic is not measured in hotspot mode", "Im Hotspot-Modus wird der Verkehr nicht gemessen" } },
            { "noRemoteNames", new[] { "پیدا کردن نام سایت‌ها از طریق سرور جواب نداد؛ از DNS خود این کامپیوتر استفاده می‌شود", "Name lookups through the server did not work; this computer's own DNS is used", "Namensauflösung über den Server funktioniert nicht; das eigene DNS dieses PCs wird verwendet" } },
            { "viaExceptHotspot", new[] { "همه برنامه‌های نصب‌شده جز انتخابی‌ها؛ برنامه‌های خود ویندوز مستقیم‌اند", "All installed programs except chosen ones; Windows' own stay direct", "Alle installierten außer gewählten; Windows-eigene bleiben direkt" } },
            { "switch_selected", new[] { "کلید روشن: از سرور رد می‌شود", "Switch on: uses the server", "Schalter an: nutzt den Server" } },
            { "switch_except", new[] { "کلید روشن: مستقیم می‌رود. خاموش: از سرور", "Switch on: goes directly. Off: uses the server", "Schalter an: direkt. Aus: über den Server" } },
            { "switch_all", new[] { "در «همه سیستم» این کلیدها اثری ندارند", "In \"Everything\" these switches have no effect", "Bei „Alles“ sind diese Schalter wirkungslos" } },
            { "reopenApps", new[] { "برای اعمال تغییر، مرورگر و برنامه‌های باز را کامل ببندید و دوباره باز کنید", "To apply the change, close your browser and other open programs completely and open them again", "Zum Übernehmen Browser und andere offene Programme vollständig schließen und neu öffnen" } },
            { "fwCancelled", new[] { "افزودن قانون فایروال لغو شد", "Firewall rule cancelled", "Firewallregel abgebrochen" } }
        };
    }
}
