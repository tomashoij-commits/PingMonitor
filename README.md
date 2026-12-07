# PingMonitor

A small Windows app that continuously pings up to three computers side by side,
styled after Windows 11 Fluent Design (cards, accent buttons, toggle switch, Segoe Fluent Icons).
Follows Windows high-contrast themes.

- Green **OK** with reply time when the host answers, red **NO REPLY** on timeout or error
- The status box blinks three times when a host goes from OK to NO REPLY or back
- The five latest reply times per host, newest first
- Interval 3 or 5 seconds (shared by all panels)
- Remembers the 20 most recently used addresses in a drop-down, plus the interval and the last address in each panel
  (stored in `%AppData%\PingMonitor\settings.json`)
- Remove a saved address: open the drop-down, highlight it and press **Delete**, or right-click the address field
  and choose *Remove from list* (or *Clear list*)
- Optional logging (**Log to file**): one CSV row per ping, one file per day, saved next to the exe as
  `ping-YYYY-MM-DD.csv` with the columns `Date;Time;Host;IP;Status;ms` (semicolon-separated so Excel
  with Swedish/European settings splits the columns). If the file is open in Excel, rows are kept in
  memory and written as soon as the file is free again
- **Show graph** creates `ping-report-YYYY-MM-DD.html` from today's log and opens it in the browser:
  summary per host (average, min, max, 95th percentile, lost pings) and a reply-time chart with
  hover values, drag-to-zoom, time ranges and a per-minute table. The page is self-contained and
  works offline; *Open another log…* on the page shows any other day's CSV

![PingMonitor pinging two hosts: one answers (green OK), one cannot be resolved (red NO REPLY)](docs/app-light.png)

<details>
<summary>Dark mode and the HTML report</summary>

![PingMonitor in dark mode](docs/app-dark.png)

**Show graph** creates a self-contained report from the day's log (example data):

![PingMonitor report with summary cards and a reply-time chart](docs/report.png)

</details>

## Download

| Platform | File | Notes |
|---|---|---|
| Windows 10/11, Server 2016+ | [PingMonitor-windows.zip](download/PingMonitor-windows.zip) (version 2.1.1) | Unzip and run `PingMonitor.exe`. Also available unzipped: [PingMonitor.exe](download/PingMonitor.exe) |
| Linux x64 (e.g. Linux Mint) | [PingMonitor-linux.zip](download/PingMonitor-linux.zip) | Unzip, then run `./PingMonitor` or `sh install.sh` to add it to the menu |

Open the file on GitHub and click *Download raw file*.
Windows SmartScreen may warn the first time since the file is unsigned: choose *More info* → *Run anyway*.

## Requirements

Windows 10 or 11, or Windows Server 2016 and later (tested on Server 2016). Runs on .NET Framework 4.8, which is built into current Windows versions, so nothing needs to be installed. On older systems without 4.8, install it from Microsoft first.

## Build

```bash
dotnet build -c Release -o out
```

Works from Windows or Linux with the .NET SDK (8 or later); the output is `out/PingMonitor.exe`.

## Linux version

A desktop version for Linux (x64, e.g. Linux Mint) lives in [`linux/`](linux/). It is built with
[Avalonia](https://avaloniaui.net/) on .NET 10, has the same features and Fluent look (light and dark),
and shares the logging, settings and report code with the Windows version.

Build a self-contained single file (no .NET needed on the target):

```bash
dotnet publish linux/PingMonitor.Linux.csproj -c Release -o linux/out
```

`linux/packaging/install.sh` installs it for the current user and adds it to the menu.
The trimmed binary is ~21 MB (startup ~0.7 s); a zipped build is in [`download/`](download/).
