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
