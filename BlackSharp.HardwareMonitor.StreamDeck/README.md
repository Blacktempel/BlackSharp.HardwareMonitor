# Hardware Sensors for Stream Deck

`BlackSharp.HardwareMonitor.StreamDeck` is a Windows x64 plugin for the Elgato
Stream Deck application. Its reusable Sensor action displays live data from a
local or remote monitoring service on keys and encoder slots.

## Screenshot

[![Stream Deck keys showing live power and temperature readings with trend graphs][stream-deck-screenshot]][stream-deck-screenshot]

[stream-deck-screenshot]: https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitor-Screenshots/master/Screenshots/StreamDeck.png

## Requirements

- Windows 10 or newer, x64
- Elgato Stream Deck 6.9 or newer
- .NET 10 Runtime (Windows x64) for the standard plugin package
- A running service that implements the BlackSharp.HardwareMonitoring protocol

Start the service separately. The built-in local profile connects over an
authenticated named pipe at the default endpoint. For TCP connections, including
to a service on the same computer, create a connection profile with the service's
host and port.

[MOSAIC](../README.md) ships with a compatible monitoring service for
Windows and Linux. Use MOSAIC to explore your hardware and the plugin to keep
your chosen sensor readings visible on Stream Deck.

## Install

Download the latest
[release](https://github.com/Blacktempel/BlackSharp.HardwareMonitor/releases)
with StreamDeck for Windows.
Extract it and open the `com.blacksharp.hardwaremonitor.streamDeckPlugin` installer.
The installer requires the .NET 10 x64 runtime to be installed separately.
Start the monitoring service, then add a Sensor action, select a connection
and sensor in its settings.

## Features

- Multiple independent Sensor action instances
- Keypad and Stream Deck + encoder/touch-strip surfaces
- Local and simultaneous remote service profiles
- TLS and optional untrusted-certificate mode for controlled environments
- Per-user DPAPI protection for remote authentication tokens
- Hierarchical hardware and sensor selection with search
- Adaptive value precision, units, labels and sensor-kind glyphs
- Value-only, value-plus-graph and graph-focused layouts
- Configurable history, graph range, thresholds and colors
- Service-managed sensor warnings, per-action warning and critical thresholds
- Connecting, offline and no-data states
- Automatic language selection and manual selection of supported languages
- Official manifest localization for the languages recognized by Stream Deck

Key presses, dial rotation and touch gestures intentionally do not trigger commands at the moment.
The action is display-only, while the plugin still sends artwork and connection requests to the relevant systems.

## Supported .NET versions

| .NET version | Support |
| --- | --- |
| .NET 10 | ✅ |

## Supported platforms

| Operating system | Support | Implementation |
| --- | --- | --- |
| Windows | ✅ | Windows x64 plugin and DPAPI token protection |
| Linux | ❌ | No plugin package; the Windows plugin can connect to a compatible service on Linux |
| Other | ❌ | No plugin package is currently provided |

## Architecture

The plugin process registers directly with the Stream Deck WebSocket.
`SensorActionController` routes events to the visible actions. Each action
instance keeps its settings and graph history.
`ConnectionManager` creates at most one `ConnectionSession` per active profile,
so multiple actions share the same service subscription and immutable latest
snapshot. Dynamic artwork is generated as SVG and sent with `setImage` for keys
or `setFeedback` for the custom 200 × 100 encoder layout.

Profile configuration is stored under
`%LOCALAPPDATA%\BlackSharp\HardwareMonitor\StreamDeck\profiles.json`.
Remote tokens are encrypted with Windows DPAPI for the current user before
that file is written. Plaintext tokens are never copied into Stream Deck settings,
returned to the property inspector or written to plugin logs. Runtime logs are
stored in `%LOCALAPPDATA%\BlackSharp\HardwareMonitor\StreamDeck\Logs\plugin.log`.

## Build and local test

From this project directory in PowerShell:

```powershell
.\Scripts\Build-Plugin.ps1 -Configuration Release -Pack
```

This publishes a Windows x64 process and stages the complete
plugin under `bin\Artifacts\com.blacksharp.hardwaremonitor.sdPlugin`.
Add `-IncludeDotNetRuntime` to publish a self-contained executable instead.
`Versions/STREAMDECK.VERSION` sets the executable version and the staged
manifest version. The manifest appends a fourth component (`.0`).
`-Pack` requires the Elgato CLI to validate the package and create an installable
`.streamDeckPlugin` file.

For direct testing in the locally installed Stream Deck application:

```powershell
.\Scripts\Install-Development.ps1
```

The script enables developer mode, creates a Windows junction for the staged
directory and restarts the Stream Deck application so it reloads the development
configuration and plugin manifest.
When Stream Deck is still running with elevated privileges after an installation
or update, Windows displays one UAC prompt so the script can stop that instance
and restart it normally. Subsequent code or packaged-file changes can be
applied by rebuilding and running `Scripts\Restart-Plugin.ps1`.

Run `Scripts\Uninstall-Development.ps1` to remove the development junction. It
leaves the staged build, regular plugin installations and per-user data intact.

## Configuration behavior

The local profile is fixed and cannot be deleted. A remote profile accepts a
name, host, TCP port, TLS choice, optional untrusted-certificate choice and
authentication token. Editing a profile with an empty token field preserves
its encrypted existing token. Deleting a remote profile stops its active shared
connection; action instances that reference it render an offline state until
another profile is selected.

Action settings are persisted by Stream Deck and contain only visual options,
non-secret profile, hardware and sensor identifiers, and the last known
hardware and sensor display names. Profile and sensor changes are saved
immediately. Threshold comparisons normally activate when the live value is
greater than or equal to the configured warning or critical value. Inverted
comparisons activate when the live value is less than or equal to the
configured threshold.

Active service warning rules color matching sensor actions with the configured
warning color. A per-action critical threshold takes priority. The plugin
refreshes service rule definitions while its shared profile connection runs.

Graph-enabled layouts draw a visible line from the first live sample onward.
History uses the publication time of the connection snapshot, so unchanged
readings in new snapshots can extend the graph as a flat segment.

## Localization

Shared localization resources provide standard connection and sensor terms.
The property inspector also uses plugin-specific translations.

The language preference is global to the plugin, is persisted in the local
plugin configuration.
