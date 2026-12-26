# LanProxy

**English** · [فارسی](README.fa.md) · [Deutsch](README.de.md)

A small Windows app that turns your PC into an HTTP/HTTPS and SOCKS5 proxy for the devices on your local network.

![LanProxy](docs/home-en.png)

## Features

- HTTP, HTTPS (CONNECT) and SOCKS5 (TCP and UDP) on one shared port
- One button to start and stop
- Optional limit to chosen address ranges (empty allows any address), optional username and password
- Names the program that occupies the port when it is busy
- Live list of connected devices, destinations, traffic and a log
- Lives in the notification area and can start when you sign in
- Interface in Persian, English and German
- Checks GitHub for a new version and updates itself after you agree

## Installation

1. Download `LanProxy-Setup-1.3.0.exe` from [Releases](https://github.com/amirrajabzadeh/LanProxy/releases/latest).
2. Run it. No administrator rights are needed.

Requires Windows 10 or 11. The installer is not code-signed, so Windows SmartScreen may warn you; choose **More info → Run anyway** if you trust the download.

## Usage

1. Open LanProxy and press the round button.
2. On the other device, set the HTTP or SOCKS5 proxy to the address and port shown (default `8080`).
3. If devices cannot connect, use **Settings → Add firewall rule**. If a VPN runs on the PC, allow LAN traffic in it.

## Build from source

Run `build.cmd`. It uses the C# compiler included with Windows and writes the app and the installer to `dist\`.

## Limits

- Devices cannot reach the proxy PC itself through the proxy.
- The proxy username and password are not encrypted on the local network. Use it only on networks you trust.
- SOCKS5 BIND and UDP fragmentation are not supported.
- With no allowed range and no password, every device that can reach the PC can use the proxy.
- Do not forward the proxy port from your router to the internet.

## License

[MIT](LICENSE)

## Credits

[Vazirmatn](https://github.com/rastikerdar/vazirmatn) font by Saber Rastikerdar, [SIL Open Font License](assets/fonts/OFL.txt).
