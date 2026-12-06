<h1 align="center">MOSAIC</h1>

<p align="center">
    <img src="Assets/BlackSharp.HardwareMonitor.png" width="192" height="192" alt="MOSAIC logo"/>
</p>

[![Windows](https://img.shields.io/badge/Windows-x64-0078D4?logo=windows)](#supported-platforms)
[![Linux](https://img.shields.io/badge/Linux-x64-FCC624?logo=linux&logoColor=black)](#supported-platforms)
[![.NET](https://img.shields.io/badge/10-912BD4?logo=dotnet&logoColor=white&labelColor=555555)](#requirements)
[![Latest release](https://img.shields.io/github/v/release/Blacktempel/BlackSharp.HardwareMonitor?display_name=tag&label=Release&color=007EC6&logo=github&logoColor=white)](https://github.com/Blacktempel/BlackSharp.HardwareMonitor/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Blacktempel/BlackSharp.HardwareMonitor/total?label=Downloads&color=AD1800&logo=github&logoColor=white)](https://github.com/Blacktempel/BlackSharp.HardwareMonitor/releases)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-EA4AAA?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/Blacktempel)
[![PayPal](https://img.shields.io/badge/PayPal-Donate-003087?logo=paypal&logoColor=white)](https://paypal.me/Blacktempel)
[![License](https://img.shields.io/badge/License-MPL--2.0-FF7518)](LICENSE)

**Hardware discovery, live monitoring and diagnostics for Windows and Linux.**

MOSAIC brings hardware information, live sensor readings and supported controls
into one desktop application. Inspect your own computer or connect to remote
systems, with separate tabs for each monitoring session.

The client and service can run on different operating systems: **monitor Linux
systems from Windows, or Windows systems from Linux**, using the same interface.

[![MOSAIC hardware overview with local and remote connection tabs][mosaic-overview]][mosaic-overview]

## Key capabilities

- **Broad hardware coverage** for CPUs, GPUs, memory, mainboards, embedded
  controllers, storage and S.M.A.R.T., network adapters, batteries, displays,
  ACPI thermal zones, coolers, power supplies, UPS devices and external
  power monitors
- **Live sensor monitoring** with configurable sensor visibility, update
  and rediscovery intervals per hardware category
- **Sensor favorites** with current readings and short trends across local and
  remote connections
- **Sensor warnings, history and graphs**, including optional service-side
  recording to SQLite
- **On-screen display** for pinned live readings and short trends
- **Local and remote sessions** with saved connection profiles and multiple
  systems accessible from the same application
- **Supported hardware controls**, including fan controls on compatible devices
- **Reports and reusable snapshots** with hardware details, sensor screenshots
  and JSON exports that can be reopened as read-only sessions
- **Connection security** with token authentication, optional TLS and
  role-based service permissions
- **Integrated updates and repair** with package verification and preservation
  of application data
- **Localized interface** that defaults to the supported system language
  and applies language changes dynamically
- **Accessibility features** with keyboard navigation, scalable text,
  screen-reader names and status announcements
- **Optional Stream Deck integration** for live sensor values and graphs on
  Windows

Available sensors and controls depend on the hardware, firmware, installed
drivers and permissions of the monitored system.

## Screenshots

Select any screenshot to view it at full size.

| Live sensor readings | Favorite sensors |
| --- | --- |
| [![Expanded memory temperature and clock sensors][mosaic-sensors]][mosaic-sensors] | [![Favorite sensors from several systems with five-minute trends][mosaic-favorites]][mosaic-favorites] |

| Sensor history | Seasonal effects |
| --- | --- |
| [![History chart comparing temperature and power readings][mosaic-history]][mosaic-history] | [![MOSAIC hardware overview with optional seasonal decorations][mosaic-effects]][mosaic-effects] |

[mosaic-overview]: https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitor-Screenshots/master/Screenshots/Main.png
[mosaic-sensors]: https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitor-Screenshots/master/Screenshots/SensorsMain.png
[mosaic-favorites]: https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitor-Screenshots/master/Screenshots/Favorites.png
[mosaic-history]: https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitor-Screenshots/master/Screenshots/SensorHistory.png
[mosaic-effects]: https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitor-Screenshots/master/Screenshots/SpecialEffects.png

## Accessibility

MOSAIC supports keyboard navigation for all controls. The global font size
scales text and control dimensions. Icon-only controls provide descriptive
names for screen readers.

Screen readers receive announcements when a connection changes state, a sensor
warning starts or clears, or an export completes. During blocking operations,
the busy overlay receives focus and restores the previous focus afterward.
Seasonal animations can be disabled in the Special effects settings.

Accessibility is an ongoing effort and some parts of MOSAIC may not yet be
fully accessible. If you encounter a barrier, please open an issue describing
what you tried and what did not work so it can be improved.

## Download and get started

Get the Windows or Linux application archive from the
[releases page](https://github.com/Blacktempel/BlackSharp.HardwareMonitor/releases).

Releases that include the optional Stream Deck plugin provide it as a separate
archive.

| Operating system | Package name | Application |
| --- | --- | --- |
| Windows x64 | `BlackSharp.HardwareMonitor-windows-x64-*.7z` | `MOSAIC.exe` |
| Linux x64 | `BlackSharp.HardwareMonitor-linux-x64-*.7z` | `MOSAIC` |

1. Download the package for your operating system and extract the complete
   archive to a folder. For extraction, use 7-Zip or another tool that supports
   the 7z format.
2. Check the [requirements](#requirements) for your platform and package type.
3. Open the **MOSAIC** application from the extracted folder.
4. On first launch, choose the local connection or add a remote connection with
   the target service's address and authentication settings. You can dismiss
   the setup and add connections later.

Keep the application, service, tray and updater files together. The client
starts the local service when a local connection needs it. Remote connections
use the service on the configured host.

## Supported platforms

| Operating system | Support | Implementation |
| --- | --- | --- |
| Windows x64 | ✅ | Avalonia desktop client, local service and HAWK hardware access |
| Linux x64 | ✅ | Avalonia desktop client, local service and Linux hardware interfaces |
| Other | ❌ | Application packages are not currently provided |

A Windows client can connect to a Linux service and a Linux client can connect
to a Windows service. Hardware support is determined by the service machine,
not by the operating system running the client.

## Requirements

### Runtime and package types

MOSAIC currently targets `.NET 10`.

- **Standard packages** require the correct runtime to be installed.
- **Single-file packages** include the .NET runtime. Extract the entire package;
  the service, tray and updater are separate companion applications.

The platform requirements below also apply to packages that include the runtime.

### Windows

Local monitoring requires administrator permissions for the service and bundled
HAWK driver. These are not required when the client is used only with a remote
service.

### Linux

- An X11 session or XWayland when the desktop runs on Wayland
- The X11, ICE, SM and Fontconfig runtime libraries (`libx11-6`, `libice6`,
  `libsm6` and `libfontconfig1` on Debian and Ubuntu)
- PolicyKit with `/usr/bin/pkexec` and an active authentication agent for the
  elevated local service

PolicyKit and local hardware permissions are not required when the client is
used only with a remote service. The desktop runtime libraries are still needed.

## Local and remote monitoring

The default local connection uses a Windows named pipe or a Linux Unix-domain
socket. The client verifies the privileged service before sending requests and
the service authorizes the desktop account selected at launch. Local connections
do not require a token or TLS certificate.

To monitor another computer over TCP, enable remote connections in that
computer's service settings and add a matching connection profile in the client.
TCP remote access is disabled by default.
A separate TCP profile can also target `127.0.0.1` using a TCP credential.

Each session has its own connection settings, so local and remote systems can
be monitored in separate tabs. The service controls which hardware data,
configuration options and administrative operations the authenticated role can
access.

The service can optionally be registered to start at system boot. This is disabled
by default. It requires a trusted deployment whose executables, dependencies and
service configuration cannot be modified by unprivileged accounts. The desktop
tray companion has a separate login setting.

For remote connections:

- Use a strong authentication token.
- Restrict the listening interface and network access to the intended clients.
- Enable TLS on untrusted networks.
- Keep untrusted certificates disabled outside controlled development systems.
- Grant administrative permissions only to trusted credentials.

## Reports and exported hardware data

Use the export menu to export different types of diagnostic reports.
Each export creates a new folder in the selected directory.

Open a hardware-data JSON file with `--hardware-data <path.json>` or a
sensor-history SQLite database with `--sensor-history <path.db>` (or a compatible
`.sqlite` recording). Both open as read-only sessions.
Imported sessions exist only for the current application session and provide
no live readings or hardware controls.

Reports are useful for diagnostics, comparing systems and sharing information
about missing or unexpected sensor readings. Review exports for authentication
details, serial numbers and other sensitive information before sharing them.

## Sensor recording
The sensor recording control in a live connection records the readings received
by the client into `Sensors.csv` and `Sensors.sqlite` in the chosen output
location.

## Stream Deck integration

The optional
[BlackSharp Sensors plugin](BlackSharp.HardwareMonitor.StreamDeck/README.md)
puts live sensor values and graphs on Stream Deck keys and Stream Deck +
encoder displays. Select sensors from local or remote services and customize
labels, history, thresholds and colors.

The plugin runs on Windows and requires the official Elgato Stream Deck
application and a running monitoring service.

## Updates and repair

Use the application's update check to look for a newer release. The updater
selects the matching platform package and checks its hash against the published
checksum before replacing application files. Optional binary signature
verification uses Authenticode on Windows.

MOSAIC stores application data in the `HardwareMonitor/` subdirectory next to
the executables. It contains client and service settings, logs and saved sensor
data. The updater preserves this subdirectory during updates and repairs. Back
it up if you want to keep your configuration when replacing or moving the
folder manually.

Update and repair operations use the packaged updater. Keep the service and
client on matching application versions when updating local or remote systems.

## Built on the BlackSharp libraries

MOSAIC combines reusable libraries that can also power your own applications:

| Repository | Purpose |
| --- | --- |
| [BlackSharp.HardwareMonitoring](https://github.com/Blacktempel/BlackSharp.HardwareMonitoring) | Client and service communication, monitoring backends and application-update components |
| [BlackSharp.Hardware](https://github.com/Blacktempel/BlackSharp.Hardware) | Cross-platform hardware discovery, sensor telemetry, diagnostics and supported controls |
| [BlackSharp.Driver](https://github.com/Blacktempel/BlackSharp.Driver) | Low-level hardware access through HAWK on Windows and native backends on Linux |

## Projects

| Project | Purpose |
| --- | --- |
| [`BlackSharp.HardwareMonitor`](BlackSharp.HardwareMonitor/) | Application launcher and packaging |
| [`BlackSharp.HardwareMonitor.UI`](BlackSharp.HardwareMonitor.UI/) | Avalonia application, views and client-side services |
| [`BlackSharp.HardwareMonitor.MVVM`](BlackSharp.HardwareMonitor.MVVM/) | View models, settings and presentation state |
| [`BlackSharp.HardwareMonitor.Contracts`](BlackSharp.HardwareMonitor.Contracts/) | Application defaults and UI-specific contracts |
| [`BlackSharp.HardwareMonitor.Localization`](BlackSharp.HardwareMonitor.Localization/) | Application translations and culture helpers |
| [`BlackSharp.HardwareMonitor.Service`](BlackSharp.HardwareMonitor.Service/) | Local and remote hardware service host |
| [`BlackSharp.HardwareMonitor.Tray`](BlackSharp.HardwareMonitor.Tray/) | Desktop tray companion |
| [`BlackSharp.HardwareMonitor.Updater`](BlackSharp.HardwareMonitor.Updater/) | Update, repair and self-update application |
| [`BlackSharp.HardwareMonitor.StreamDeck`](BlackSharp.HardwareMonitor.StreamDeck/) | Optional Elgato Stream Deck integration |
| [`UnitTests`](UnitTests/) | Tests for application contracts, view models, localization, the service and Stream Deck integration |

## Build

Use [`BlackSharp.HardwareMonitor.NuGet.slnx`](BlackSharp.HardwareMonitor.NuGet.slnx)
to build with published dependencies. Use
[`BlackSharp.HardwareMonitor.Local.slnx`](BlackSharp.HardwareMonitor.Local.slnx)
to build and debug the sibling checkouts of
[BlackSharp.Driver](https://github.com/Blacktempel/BlackSharp.Driver),
[BlackSharp.Hardware](https://github.com/Blacktempel/BlackSharp.Hardware) and
[BlackSharp.HardwareMonitoring](https://github.com/Blacktempel/BlackSharp.HardwareMonitoring).
For dependencies with both references configured, direct project builds prefer
available sibling projects; set `-p:BlackSharpUseLocalProjects=false` to use
the packages instead.

## Troubleshooting and support

If the application does not start, check the package's runtime requirements and
the platform dependencies listed above. On Linux, also check that the extracted
application and its companion executables have execute permission. The
`HardwareMonitor/` data directory beside the executables must be writable;
there is no fallback directory.

For connection failures, check the service status, host address, listening port,
firewall, authentication token and TLS settings. For missing sensors or controls,
check the monitored machine's hardware support, drivers and service permissions.
Low-level access problems are covered in the
[BlackSharp.Driver documentation](https://github.com/Blacktempel/BlackSharp.Driver).

When reporting an issue, include the MOSAIC version, client and service operating
systems, relevant hardware, whether the connection is local or remote, steps to
reproduce the problem and the relevant logs or hardware report. Remove
authentication tokens and other sensitive information before posting.

## Contributing

Everyone is welcome and encouraged to contribute. Bug reports, translations,
documentation, tests, fixes and improvements to the user interface or platform
support are valuable.

Keep changes focused and follow the existing architecture, naming conventions,
formatting and code style. Include or update tests and documentation where
applicable. Describe the affected platforms and the validation performed in the
pull request.

### AI-assisted contributions

Transparency about the use of artificial intelligence is required. Changes
created entirely by AI must be clearly marked as **AI-generated** in the pull
request description. Changes to which an AI tool contributed must likewise be
marked as **AI-assisted**, even when they were subsequently reviewed or edited
by the contributor. The disclosure should identify the affected parts of the
change. Contributors remain responsible for understanding, reviewing and
testing their submissions, as well as for their correctness, security and
license compliance.

_AI tools have supported the development of this project. This includes visual
assets, documentation and unit testing._

## Support the project

Developing MOSAIC and maintaining its hardware support across Windows and Linux
takes ongoing engineering time, test systems, hardware and infrastructure.
Costs also include the EV code-signing certificate for the Windows driver
release process, alongside continued development and validation of the
underlying libraries.

Donations are entirely voluntary. If MOSAIC helps you understand your hardware,
diagnose a problem or keep an eye on your systems, please consider supporting
its continued development:

[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-EA4AAA?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/Blacktempel)
[![PayPal](https://img.shields.io/badge/PayPal-Donate-003087?logo=paypal&logoColor=white)](https://paypal.me/Blacktempel)

Every contribution helps cover these costs and supports further improvements
to hardware coverage, usability and cross-platform testing.

## License

Licensed under the [Mozilla Public License 2.0](./LICENSE).
