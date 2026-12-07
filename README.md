# PingMonitor

A small desktop app for **Windows and Linux** that continuously pings up to three computers side by side.
Styled after Windows 11 Fluent Design (cards, accent buttons, toggle switch), with light and dark mode.

![PingMonitor pinging two hosts: one answers (green OK), one cannot be resolved (red NO REPLY)](docs/app-light.png)

## Features

- Green **OK** with reply time when the host answers, red **NO REPLY** on timeout or error
- The status box blinks three times when a host goes from OK to NO REPLY or back
- The five latest reply times per host, newest first
- Interval 3 or 5 seconds (shared by all panels)
- Remembers the 20 most recently used addresses in a drop-down, plus the interval and the last address in each panel
- Remove a saved address: open the drop-down, highlight it and press **Delete**, or right-click the address field
  and choose *Remove from list* (or *Clear list*)
- Optional logging (**Log to file**): one CSV row per ping, one file per day, saved next to the program as
  `ping-YYYY-MM-DD.csv` with the columns `Date;Time;Host;IP;Status;ms` (semicolon-separated so Excel
  with Swedish/European settings splits the columns). If the file is open in Excel, rows are kept in
  memory and written as soon as the file is free again
- **Show graph** creates `ping-report-YYYY-MM-DD.html` from today's log and opens it in the browser:
  summary per host (average, min, max, 95th percentile, lost pings) and a reply-time chart with
  hover values, drag-to-zoom, time ranges and a per-minute table. The page is self-contained and
  works offline; *Open another log…* on the page shows any other day's CSV

<details>
<summary>Dark mode and the HTML report</summary>

![PingMonitor in dark mode](docs/app-dark.png)

**Show graph** creates a self-contained report from the day's log (example data):

![PingMonitor report with summary cards and a reply-time chart](docs/report.png)

</details>

## Download

| Platform | File | How to run |
|---|---|---|
| Windows 10/11, Server 2016+ | [PingMonitor-windows.zip](download/PingMonitor-windows.zip) (version 2.1.1, 0.1 MB) | Unzip and run `PingMonitor.exe`. Also available unzipped: [PingMonitor.exe](download/PingMonitor.exe) |
| Linux x64 (e.g. Linux Mint, Ubuntu) | [PingMonitor-linux.zip](download/PingMonitor-linux.zip) (15 MB) | Unzip, then run `./PingMonitor`, or `sh install.sh` to add it to the menu |

Open the file on GitHub and click *Download raw file*. Neither version needs an installer or admin rights.

**Windows:** SmartScreen may warn the first time since the file is unsigned: choose *More info* → *Run anyway*.

**Linux:** if the file isn't executable after unpacking, run `chmod +x PingMonitor`.
`install.sh` copies the app to `~/.local/share/PingMonitor` and adds a menu entry (no `sudo` needed);
`uninstall.sh` removes it again.

## Requirements and file locations

| | Windows | Linux |
|---|---|---|
| Runs on | Windows 10/11, Windows Server 2016+ | x64 desktop Linux (tested on Linux Mint) |
| Runtime | .NET Framework 4.8 (built into current Windows) | Nothing – .NET 10 is included in the file |
| Settings | `%AppData%\PingMonitor\settings.json` | `~/.config/PingMonitor/settings.json` |
| Logs and reports | Next to `PingMonitor.exe` | Next to `PingMonitor` (`~/.local/share/PingMonitor` when installed) |
| Display | Follows display scaling and high-contrast themes | Follows the system light/dark setting |

## Build

Both versions build from Windows or Linux with the .NET SDK.

**Windows version** (WinForms, .NET Framework 4.8, needs .NET SDK 8 or later):

```bash
dotnet build PingMonitor.csproj -c Release -o out
```

The output is `out/PingMonitor.exe` (~140 KB).

**Linux version** ([Avalonia](https://avaloniaui.net/) 11, needs .NET SDK 10), in [`linux/`](linux/):

```bash
dotnet publish linux/PingMonitor.Linux.csproj -c Release -o linux/out
```

The output is a trimmed, self-contained single file `linux/out/PingMonitor` (~21 MB, starts in under a second).
The two versions share the logging, settings and report code (`PingLog.cs`, `Settings.cs`, `ReportBuilder.cs`, `report.html`).

## License

[MIT](LICENSE)
