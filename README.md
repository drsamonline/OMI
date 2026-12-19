# office-micro-installer (OMI)

<!-- visual:start -->
<p align="center">
  <img src="assets/readme/card.svg" alt="OMI: Offline-first, open source - no account, no telemetry." width="100%">
</p>
<!-- visual:end -->

Modular **Microsoft Office Click-to-Run (C2R)** installer, in-place modifier, channel switcher, and idempotent telemetry/privacy optimizer for Windows 10 (1809+) and Windows 11, built on **.NET 8 / C# 12**.

Ships three deliverables from one shared core:
* **`Omi.Core.dll`** — shared state machine, ODT XML serializer, resumable downloader, pre-flight validator, channel switcher, and telemetry engine
* **`omi-cli.exe`** — full-parity CLI (`System.CommandLine`) with structured `--json` and NDJSON event streaming
* **`omi-gui.exe`** — compact `800×520` native WPF Windows 10 desktop UI (`WPF-UI` + `CommunityToolkit.Mvvm`) with colorful Metro/Fluent boxes, `70×62` brand tiles, and full control tooltips

---

## Quickstart

### Prerequisites
* Windows 10 (1809+) or Windows 11 (`x64` primary, `x86` supported for Office target)
* **.NET 8 SDK** (`8.x`) when building from source (published single-file binaries are self-contained)

### Build & Test
```powershell
dotnet build
dotnet test
```

### Publish Self-Contained Single-File Executables
```powershell
.\build\pack-cli.ps1
.\build\pack-gui.ps1
```
Outputs `dist\win-x64\omi-cli.exe`, `dist\win-x64\omi-gui.exe`, and SHA-256 checksums.

### CLI Quickstart
```powershell
# Inspect supported products, channels, ExcludeApp IDs, and presets
omi-cli list products
omi-cli list channels
omi-cli list presets --json

# Detect an existing Click-to-Run Office installation or run deep audit
omi-cli detect --json
omi-cli audit --json
omi-cli audit --clean
omi-cli about

# Preview (dry-run) a barebones Microsoft 365 install
omi-cli install --preset barebones --optimize standard --dry-run

# Install barebones Office + aggressive telemetry strip (elevated)
omi-cli install --preset barebones --optimize aggressive

# Stream NDJSON progress events for automation (also supports --remove-msi and --target-version)
omi-cli run install --preset barebones --optimize standard --json

# Modify an existing install in place (no full reinstall)
omi-cli modify --add Publisher --remove Access,Teams

# Update the currently installed Office build in place (optionally pin a build or reapply telemetry)
omi-cli update
omi-cli update --silent --reapply-telemetry
omi-cli update --target-version 16.0.18526.20168 --dry-run --json

# Switch update channel (or preview with --dry-run) and re-apply telemetry strip after Office updates
omi-cli channel --set MonthlyEnterprise
omi-cli channel --set Current --dry-run --json
omi-cli telemetry apply --reapply --scope both
```

---

## Feature Matrix (`plan.md §6`)

| ID | Feature | Implementation |
|---|---|---|
| F-01 | Product / arch / language picker | `ProductCatalog`, `OdtXmlSerializer`, `InstallView`, `omi-cli install` |
| F-02 | Per-app include / exclude (`12` IDs) | `ExcludeAppIds`, `AppTile` grid, `--exclude` / `--add` / `--remove` |
| F-03 | Channel picker (`21` C2R channels) | `ProductCatalog.Channels` (all `plan.md §5.2` + `PerpetualVL*` + `Dogfood*` + `Microsoft*`) |
| F-04 | Presets (`full`, `barebones`, `custom`) | `PresetService.Expand`, `UserPresetStore` JSON, GUI preset chips |
| F-05 | Download-only mode | `omi-cli download`, `InstallRequest.DownloadOnly` |
| F-06 | Install from offline cache | `--from-cache <dir>`, `InstallView` cache input |
| F-07 | Modify existing install in place | `ModifyService.ModifyAsync` with checkpointed ODT XML rollback |
| F-08 | Channel change + verification | `ChannelService.SetAsync` (`UpdateChannel` + `UpdateChannelId` + `OfficeC2RClient.exe`) |
| F-09 | Idempotent telemetry strip | `TelemetryService.ApplyAsync` / `RevertAsync` (`HKCU`, `HKLM`, 8 tasks, `# OMI-BEGIN`/`# OMI-END` hosts) |
| F-10 | Barebones default preset | Excludes `Access`, `Bing`, `Groove`, `Lync`, `OneDrive`, `Publisher`, `Teams`; disables Connected Experiences |
| F-11 | Clean uninstall | `omi-cli uninstall --all` (`<Remove All="TRUE" />`) + GUI Danger confirmation |
| F-12 | Detect existing installation | `DetectService.GetStatus()`, `omi-cli detect`, `DashboardView` |
| F-13 | Resumable operations | `CheckpointStore` (`%LOCALAPPDATA%\OMI\state\`) + chunked `.omi-download-state.json` |
| F-14 | Structured logging | `LogService` (`%LOCALAPPDATA%\OMI\logs\<timestamp>-<op>.log`) |
| F-15 | CLI `--json` output | `JsonFormatter` across all commands + NDJSON on `run <op> --json` |
| F-16 | Standardized exit codes | `ExitCode` enum (`0, 1, 2, 3, 4, 5, 6, 7, 8, 10`) |
| F-17 | GUI live progress | `ProgressRing` control bound to `ProgressEvent` (breadcrumb + percent + bytes) |
| F-18 | Reapply optimizations | `omi-cli telemetry apply --reapply`, GUI button, and optional `OMI Reapply Telemetry` monthly task |

---

## Screenshots

* `[Placeholder: Dashboard View — 4 colorful Windows 10 KPI tiles, Click-to-Run detection card, Privacy Score, & quick actions]`
* `[Placeholder: Install View — Compact 70×62 colorful Office app tiles, preset chips, tooltips, and ProgressRing]`
* `[Placeholder: Telemetry View — Colorful privacy protection box, HKCU/HKLM scope controls, task list, and monthly reapply opt-in]`

---

## What OMI Does NOT Do

* **No activation or licensing bypass:** OMI never touches KMS, MAK, HWID, token stores, or product licensing. Bring your own Microsoft 365 subscription or valid product key.
* **No MSI-based Office support:** Office 2013 and older MSI installers are out of scope; only Click-to-Run (Office 2016 / 2019 / 2021 / 2024 / Microsoft 365 Apps) is supported.
* **No direct `%ProgramFiles%\Microsoft Office` mutations:** All product installations, modifications, and removals are delegated strictly to Microsoft's official ODT (`setup.exe`) and `OfficeC2RClient.exe`.
* **No non-Windows platforms:** Windows 10 (1809+) and Windows 11 only.
* **No silent hosts modification:** Hosts-file blocking is strictly opt-in (`--hosts-block` / aggressive mode), confirmed in GUI, and isolated between `# OMI-BEGIN` and `# OMI-END` markers.

---

## Author & License

* **Created by:** Dr. Sohil Momin
* **Website:** [https://drsamonline.github.io](https://drsamonline.github.io)
* **License:** [MIT](LICENSE)