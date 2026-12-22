<p align="center">
  <img src="assets/icon-256.png" alt="IP Switcher icon" width="112">
</p>

<h1 align="center">IP Switcher</h1>

<p align="center"><strong>Simple IPv4 address changing for Windows.</strong></p>

<p align="center">The main goal of IP Switcher is to make changing the IP address of a Windows network card simple: save your addresses as profiles and switch between them in one click from the tray.</p>

<p align="center"><a href="https://th3madking.github.io/ip-switcher/"><strong>Website</strong></a> - screenshots, an interactive profile switcher and the FAQ</p>

<p align="center">
  <a href="https://github.com/Th3MadKing/ip-switcher/releases/latest/download/IPSwitcher-Setup.exe"><img src="https://img.shields.io/badge/Download_IPSwitcher--Setup.exe-v1.0.0-0F6CBD?style=for-the-badge&logo=dotnet&logoColor=white" alt="Download IPSwitcher-Setup.exe v1.0.0"></a>
  <a href="https://github.com/Th3MadKing/ip-switcher/releases/latest"><img src="https://img.shields.io/badge/Release-v1.0.0-2EA44F?style=for-the-badge&logo=github&logoColor=white" alt="Release v1.0.0"></a>
  <img src="https://img.shields.io/badge/License-Apache_2.0-blue?style=for-the-badge&logo=apache&logoColor=white" alt="License: Apache 2.0">
  <img src="https://img.shields.io/badge/License-MIT-yellow?style=for-the-badge" alt="License: MIT">
  <img src="https://img.shields.io/badge/Windows_10%2F11-.NET_4.8-5C2D91?style=for-the-badge" alt="Windows 10/11, .NET Framework 4.8">
</p>

## Features

- Profiles in the tray menu: click the tray icon, click a static IP or DHCP
  profile, done.
- Window with four-box IP entry (no typing dots), subnet mask, gateway and DNS
  (gateway and DNS are optional).
- DHCP profile ("Obtain an IP address automatically").
- Starts with Windows already elevated: no UAC prompt at logon, and none when
  launched from the Start menu or shortcut.
- Light and dark theme (sun/moon button in the title bar).
- One tray icon, one running instance; launching it again brings the window back.
- Profiles are stored per user in `%APPDATA%\IPSwitcher\profiles.json`.

## Screenshots

The profiles, addresses, adapter names and taskbar shown are examples.

| Main window - saved profiles in a dropdown | New profile - example values |
| :---: | :---: |
| ![Main window with an example static profile](assets/screenshots/main-window.png) | ![Creating a new profile with example values](assets/screenshots/new-profile.png) |

| System tray menu - one click switches profile | Dark theme - DHCP profile |
| :---: | :---: |
| ![Tray menu open from the IP Switcher icon in the Windows taskbar](assets/screenshots/tray-menu.png) | ![Dark theme with the DHCP profile selected](assets/screenshots/main-window-dark.png) |

## Install

Run the **Download IPSwitcher-Setup.exe** button above (it downloads only the
installer from the latest release). `IPSwitcher-Setup.exe` is the complete
installer - it embeds the app and sets up everything by itself; no other file
is needed. Approve the administrator prompt once, then click **Install**.

A zip (`IPSwitcher-1.0.0.zip`: IPSwitcher-Setup.exe + README.txt) and the
release notes are on the [releases page](https://github.com/Th3MadKing/ip-switcher/releases/latest).
Do not use GitHub's "Source code" archives: they contain only the source, not
the installer.

The installer copies the app to `C:\Program Files\IP Switcher`, adds a Start
menu shortcut, registers an uninstall entry in Windows Settings and creates a
scheduled task named `IP Switcher` that starts the app at logon with
administrator rights. The task also runs on battery.

### Windows SmartScreen and code signing

Release builds are code-signed: the certificate is provided by
[SignPath Foundation](https://signpath.org), so Windows shows **SignPath
Foundation** as the publisher. `v1.0.0` was published before signing was set
up, so it is still unsigned; the next release is signed.

- **SmartScreen**: a new signing identity can still show "Windows protected
  your PC" until it builds reputation. If it does, click **More info**, then
  **Run anyway**, or right-click the downloaded file, open Properties and tick
  **Unblock** before running it.
- **UAC**: the prompt remains because the installer needs administrator
  rights, but it shows **SignPath Foundation** as the verified publisher.
- Some antivirus engines flag .NET installers that create an elevated startup
  task as a generic false positive (for example
  `Trojan:Win32/Wacatac.B!ml`). The app only changes IPv4 settings through
  `netsh` and stores its profiles in `%APPDATA%\IPSwitcher`. Each release
  lists the SHA-256 of its files so you can verify the download, or you can
  build it yourself (see below).

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io),
certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [Th3MadKing](https://github.com/Th3MadKing)
- Approvers: [Th3MadKing](https://github.com/Th3MadKing)

Every release is built by the [release workflow](.github/workflows/release.yml)
on GitHub-hosted runners; each signing request is approved manually.

Privacy: this program does not transfer any information to other networked
systems. It only changes local IPv4 settings and stores profiles in
`%APPDATA%\IPSwitcher` on the same computer.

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
"C:\Program Files\IP Switcher\IPSwitcher-Setup.exe" /uninstall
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
- `dist\IPSwitcher-Setup.exe` - the installer with the application embedded

`powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` builds the
application alone (`bin\IPSwitcher.exe`). `make-icon.ps1` regenerates
`app.ico`; the build scripts call it automatically when the icon is missing.
No SDK or installer framework is needed.

Release builds are produced by `.github/workflows/release.yml`, which signs
both executables through SignPath. Local builds are unsigned. The workflow
reads the organization ID and the project, policy and artifact-configuration
slugs from repository variables (`SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`,
`SIGNPATH_SIGNING_POLICY_SLUG`, `SIGNPATH_ARTIFACT_CONFIGURATION_SLUG`) and
the API token from the `SIGNPATH_API_TOKEN` secret; the artifact
configuration is `.signpath/artifact-configuration.xml`.

## Project layout

| File | Purpose |
| --- | --- |
| `Program.cs` | Entry point, single instance, elevation, profile storage, `netsh` calls, `/selftest` |
| `AppUi.cs` | WPF window, tray icon and menu, theme |
| `Ui.xaml` | Window layout and styles (embedded as a resource) |
| `Setup.cs` | Installer / uninstaller window (WinForms) |
| `AssemblyInfo.cs` | Product name and version metadata (enforced by SignPath) |
| `app.manifest`, `setup.manifest` | DPI awareness; the installer requires administrator |
| `build.ps1`, `build-setup.ps1`, `make-icon.ps1` | Build scripts |
| `.github/workflows/release.yml` | CI build, SignPath signing, release publishing |
| `.signpath/artifact-configuration.xml` | SignPath artifact configuration |
| `INSTALL.txt` | Readme included in the release zip |
| `assets/` | App icon PNGs (16-256 px) for the README, rendered by `make-icon.ps1` |
| `assets/screenshots/` | README screenshots (example data) |
| `docs/` | GitHub Pages website: [th3madking.github.io/ip-switcher](https://th3madking.github.io/ip-switcher/) |

## FAQ

**How do I change the IPv4 address of my network card in Windows?**
Save the address as a profile (IP address, subnet mask, optional gateway and
DNS), and optionally a DHCP profile for automatic addressing. Then click the
IP Switcher tray icon and pick the profile: the selected network card is
updated in one click, without opening Network Connections or adapter
properties each time.

**Which Windows versions are supported?**
Windows 10 and Windows 11. IP Switcher uses the .NET Framework 4.8 that ships
with Windows, so there is no runtime or SDK to install.

**Does IP Switcher ask for administrator rights every time?**
No. The installer needs administrator rights once. It registers a scheduled
task named `IP Switcher` that starts the app elevated at logon, including on
battery, so there is no UAC prompt at sign-in or when you open the app.

**Can a profile have no gateway or DNS?**
Yes. A static profile needs only an IP address and a subnet mask; an empty
gateway or DNS field means none. Tick **Obtain an IP address automatically**
to make a DHCP profile.

**Where are my profiles stored?**
In `%APPDATA%\IPSwitcher\profiles.json` for the current user. The app sends
nothing over the network, and profiles are kept when you uninstall.

**Is IP Switcher free?**
Yes. The installer and the source code are free and dual-licensed under MIT
and Apache-2.0. There is no account, no telemetry and no paid edition.

**Is the installer code-signed?**
Free code signing is provided by SignPath.io with a certificate from SignPath
Foundation; see [Windows SmartScreen and code signing](#windows-smartscreen-and-code-signing).
`v1.0.0` was published before signing was set up and is unsigned; the next
release is signed.

## License

Dual-licensed, at your option, under either of:

- [Apache License, Version 2.0](LICENSE-APACHE)
- [MIT license](LICENSE-MIT)
