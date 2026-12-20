# IP Switcher

A small Windows tray utility for switching a network card between saved IPv4
configurations - for example a static IP on a machine network and DHCP on a
home network.

[![Download Setup.exe](https://img.shields.io/badge/Download_Setup.exe-v1.0.0-0F6CBD?style=for-the-badge&logo=windows11&logoColor=white)](https://github.com/Th3MadKing/ip-switcher/releases/latest/download/Setup.exe)

## Features

- Profiles in the tray menu: click the tray icon, click a profile, done.
- Window with four-box IP entry (no typing dots), subnet mask, gateway and DNS
  (gateway and DNS are optional).
- DHCP profile ("Obtain an IP address automatically").
- Starts with Windows already elevated: no UAC prompt at logon, and none when
  launched from the Start menu or shortcut.
- Light and dark theme (sun/moon button in the title bar).
- One tray icon, one running instance; launching it again brings the window back.
- Profiles are stored per user in `%APPDATA%\IPSwitcher\profiles.json`.

## Install

Run the **Download Setup.exe** button above (it downloads only the installer
from the latest release). `Setup.exe` is the complete installer - it embeds
the app and sets up everything by itself; no other file is needed. Approve the
administrator prompt once, then click **Install**.

A zip (`IPSwitcher-1.0.0.zip`: Setup.exe + README.txt) and the release notes
are on the [releases page](../../releases/latest). Do not use GitHub's "Source
code" archives: they contain only the source, not the installer.

The installer copies the app to `C:\Program Files\IP Switcher`, adds a Start
menu shortcut, registers an uninstall entry in Windows Settings and creates a
scheduled task named `IP Switcher` that starts the app at logon with
administrator rights. The task also runs on battery.

### Windows SmartScreen and antivirus

`Setup.exe` is not code-signed, so Windows will warn on first download:

- **SmartScreen**: "Windows protected your PC" - click **More info**, then
  **Run anyway**. Alternatively right-click the downloaded file, open
  Properties and tick **Unblock** before running it.
- **UAC** shows "Unknown publisher".
- Some antivirus engines flag unsigned .NET installers that create an elevated
  startup task as a generic false positive (for example
  `Trojan:Win32/Wacatac.B!ml`). The app only changes IPv4 settings through
  `netsh` and stores its profiles in `%APPDATA%\IPSwitcher`. Each release
  lists the SHA-256 of its files so you can verify the download, or you can
  build it yourself (see below).

## Usage

- **Tray icon**: click it to list the profiles. One click applies a profile to
  the selected network card. "Manage / new profile..." opens the window;
  "Exit" closes the app.
- **Window**:
  - **Network card** - the card the app configures (remembered between runs).
  - **Profile** - pick a saved profile or "+ New profile...".
  - **IP address / Subnet mask** - four boxes each, digits only. The mask
    fills in `255.255.255.0` when you leave a complete IP address and the mask
    is empty.
  - **Gateway / DNS** - optional; leave empty for none.
  - **Obtain an IP address automatically** - makes the profile DHCP (fields
    grey out).
  - **Save** stores the profile; **Apply** writes the values to Windows;
    **Delete profile** removes it after confirmation.
- Closing the window hides it to the tray; the app keeps running.

## Uninstall

Windows Settings > Apps > Installed apps > **IP Switcher** > Uninstall, or run:

```
"C:\Program Files\IP Switcher\Setup.exe" /uninstall
```

Your profiles in `%APPDATA%\IPSwitcher` are kept; delete that folder to remove
them too.

## Build from source

Requirements: Windows 10/11 (the .NET Framework 4.8 and its C# compiler ship
with Windows) and Windows PowerShell.

```
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-setup.ps1
```

Outputs:

- `bin\IpSwitcher_build.exe` - the application
- `dist\Setup.exe` - the installer with the application embedded

`powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` builds the
application alone (`bin\IPSwitcher.exe`). `make-icon.ps1` regenerates
`app.ico`; the build scripts call it automatically when the icon is missing.
No SDK or installer framework is needed.

## Project layout

| File | Purpose |
| --- | --- |
| `Program.cs` | Entry point, single instance, elevation, profile storage, `netsh` calls, `/selftest` |
| `AppUi.cs` | WPF window, tray icon and menu, theme |
| `Ui.xaml` | Window layout and styles (embedded as a resource) |
| `Setup.cs` | Installer / uninstaller window (WinForms) |
| `app.manifest`, `setup.manifest` | DPI awareness; the installer requires administrator |
| `build.ps1`, `build-setup.ps1`, `make-icon.ps1` | Build scripts |

## License

MIT - see [LICENSE](LICENSE).
