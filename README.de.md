# LanProxy

[English](README.md) · [فارسی](README.fa.md) · **Deutsch**

Eine kleine Windows-App, die den eigenen PC zum HTTP/HTTPS- und SOCKS5-Proxy für die Geräte im lokalen Netzwerk macht.

![LanProxy](docs/home-de.png)

## Funktionen

- HTTP, HTTPS (CONNECT) und SOCKS5 (TCP und UDP) auf einem gemeinsamen Port
- Optionale Beschränkung auf Adressbereiche (leer = alle); nennt das Programm, das den Port belegt
- Starten und Stoppen mit einer Taste
- Zugriff nur aus erlaubten Adressbereichen, optional mit Benutzername und Passwort
- Live-Ansicht der verbundenen Geräte, Ziele, Datenmengen und Protokoll
- Läuft im Infobereich und kann bei der Anmeldung starten
- Oberfläche auf Persisch, Englisch und Deutsch
- Prüft auf GitHub auf neue Versionen und aktualisiert sich nach Zustimmung selbst

## Clientmodus (2.0)

<img src="docs/client-de.png" alt="Startseite des Clients" width="390"> <img src="docs/apps-de.png" alt="Programmliste" width="390">

Installieren Sie LanProxy auf einem zweiten Windows-PC und wählen Sie **Client**. Er findet den Server im selben Netz (oder `IP:Port` eingeben) und leitet **alles**, **nur die gewählten Programme** oder **alles außer ihnen** darüber.

- Zum Verbinden ist eine Administratorbestätigung nötig, weil ein virtueller Netzwerkadapter angelegt wird.
- Bei der ersten Verbindung wird die Open-Source-Engine [sing-box](https://github.com/SagerNet/sing-box) (GPL-3.0, ca. 30 MB) aus dem offiziellen Release über Ihren Server geladen und mit einer festen Prüfsumme geprüft.
- Lokale Adressen und die Firmendomain bleiben direkt. Namen werden standardmäßig über den Server aufgelöst.
- Nicht zusammen mit einem anderen VPN auf dem Client verwenden. Hängt der Server am Windows-Hotspot des Clients, nutzen **gewählte Programme** und **alle außer** [ProxiFyre](https://github.com/wiresock/proxifyre) (AGPL-3.0) mit dem Treiber Windows Packet Filter (danach den Hotspot neu starten), **alles** funktioniert, aber lokale Ressourcen sind nicht erreichbar. „Alle außer“ umfasst dann die installierten Programme (und was sie starten); Windows-eigene bleiben direkt. Der Treiber bleibt nach der Deinstallation; unter „Installierte Apps“ entfernen.
- `ping` läuft nicht über den Server.

## Installation

1. `LanProxy-Setup-1.3.0.exe` unter [Releases](https://github.com/amirrajabzadeh/LanProxy/releases/latest) herunterladen.
2. Ausführen. Administratorrechte sind nicht nötig.

Benötigt Windows 10 oder 11. Das Installationsprogramm ist nicht signiert, deshalb kann Windows SmartScreen warnen. Wenn Sie dem Download vertrauen: **Weitere Informationen → Trotzdem ausführen**.

## Verwendung

1. LanProxy öffnen und die runde Taste drücken.
2. Auf dem anderen Gerät die angezeigte Adresse und den Port als HTTP- oder SOCKS5-Proxy eintragen (Standard: `8080`). Ohne Bereich und Passwort kann jedes Gerät, das den PC erreicht, den Proxy nutzen.
3. Falls keine Verbindung zustande kommt: **Einstellungen → Firewallregel hinzufügen**. Läuft auf dem PC ein VPN, dort den LAN-Zugriff erlauben.

## Selbst bauen

`build.cmd` ausführen. Es nutzt den in Windows enthaltenen C#-Compiler und legt App und Installationsprogramm in `dist\` ab.

## Einschränkungen

- Der Proxy-PC selbst ist über den Proxy nicht erreichbar.
- Benutzername und Passwort werden im lokalen Netz unverschlüsselt übertragen. Nur in vertrauenswürdigen Netzen verwenden.
- SOCKS5 BIND und UDP-Fragmentierung werden nicht unterstützt.
- Den Proxy-Port nicht am Router ins Internet weiterleiten.

## Lizenz

[MIT](LICENSE)

## Schrift

[Vazirmatn](https://github.com/rastikerdar/vazirmatn) von Saber Rastikerdar, [SIL Open Font License](assets/fonts/OFL.txt).
