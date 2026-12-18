# office-micro-installer — Technical Plan

Version: 1.0 (finalized)
Target OS: Windows 10 1809+ (x64 primary, x86 secondary)
Target Office: 2016 / 2019 / 2021 / 2024 / Microsoft 365 Apps (C2R only)
Primary language: C# 12 / .NET 8
Deliverable form: single project tree producing 3 binaries —
  `omi-gui.exe` (WPF), `omi-cli.exe` (console), `omi-core.dll` (shared).

---

## 0. Document control

| Field | Value |
|---|---|
| Owner | _you_ |
| Status | Finalized for agent execution |
| Supersedes | draft 0.1 |
| Hard dependencies | .NET 8 SDK, MSIX/WiX (optional), ODT `setup.exe` (redistributable) |

---

## 1. Project overview

`office-micro-installer` (OMI) is a tool that:

1. Lets the user pick an Office product, architecture, language, update channel,
   and an arbitrary **subset of apps** (from zero apps to full suite).
2. Generates a Microsoft **Office Deployment Tool (ODT)** `configuration.xml`
   reflecting those choices.
3. Downloads the required payload from **Microsoft's official CDN** (via ODT or
   a custom multi-threaded downloader using the ODT manifest).
4. Installs via ODT `setup.exe /configure`.
5. **Post-install**, applies a comprehensive **privacy/telemetry-strip +
   optimization** pass (registry, scheduled tasks, optional hosts entries,
   optional Connected-Experiences disable).
6. Can **modify an existing install** (add/remove apps, change channel,
   re-apply optimizations) **without full reinstall**.
7. Ships with a **colorful tile-style WPF GUI** and a **feature-parity CLI**.

---

## 2. Goals and non-goals

### Goals
- G1: Per-app exclusion (every `ExcludeApp` ID exposed).
- G2: All 5 production channels + both preview channels selectable.
- G3: Full telemetry/privacy strip, re-appliable after Office updates.
- G4: Modify/change-channel on existing install.
- G5: GUI + CLI standalone, shared core.
- G6: Offline cache export (download-only mode).
- G7: Reproducible, idempotent, resumable operations.
- G8: Structured logs + `--json` CLI output for scripting.
- G9: "Barebones" and "Full" named presets.

### Non-goals
- N1: **No activation / licensing bypass.** KMS/MAK handled by user's own key
  or their existing subscription. OMI never touches activation.
- N2: No MSI-based (Office 2013 and older) support.
- N3: No Mac/Linux.
- N4: No modification of Office binaries (we drive ODT + registry only).
- N5: No network interception of Office traffic (hosts-file block is
  opt-in and clearly labelled).

---

## 3. Architecture

```
┌────────────────────────┐   ┌────────────────────────┐
│       omi-gui          │   │       omi-cli          │
│  (WPF, MVVM, WPF-UI)   │   │  (System.CommandLine)  │
└────────────┬───────────┘   └────────────┬───────────┘
             │                            │
             └──────────────┬─────────────┘
                            ▼
               ┌────────────────────────┐
               │       omi-core         │
               │  (class library)       │
               ├────────────────────────┤
               │ ConfigurationModel     │  POCO → ODT XML
               │ OdtService             │  gen XML, invoke setup.exe
               │ DownloadService        │  multi-thread, resume, verify
               │ InstallService         │  state machine, checkpoints
               │ TelemetryService       │  registry + schtasks + hosts
               │ ChannelService         │  read/write UpdateChannel(Id)
               │ DetectService          │  find existing C2R installs
               │ PreflightService       │  running apps, disk, UAC
               │ LogService             │  structured per-run log
               │ PresetService          │  "full", "barebones", custom
               └────────────────────────┘
```

### Operation state machine (used by both GUI and CLI)

```
Detect → Preflight → [Plan] → Download* → Install* → Optimize → Verify → Done
             │                       │           │
             └─ abort if fail        └─ resume from last checkpoint
                                     (* skipped for modify/channel-only ops)

Every state emits a ProgressEvent { step, percent, message, bytesTotal,
bytesDone, subStep }.  GUI binds to it; CLI prints or emits JSON.
```

---

## 4. Repository structure

```
office-micro-installer/
├─ plan.md
├─ prompt.md
├─ README.md
├─ LICENSE
├─ Directory.Build.props
├─ omi.sln
├─ src/
│  ├─ Omi.Core/
│  │  ├─ Configuration/
│  │  │  ├─ ConfigurationModel.cs
│  │  │  ├─ ProductCatalog.cs          # product IDs, channels, GUIDs
│  │  │  ├─ ExcludeAppIds.cs           # complete ExcludeApp enum/const
│  │  │  └─ OdtXmlSerializer.cs        # POCO <-> configuration.xml
│  │  ├─ Services/
│  │  │  ├─ OdtService.cs
│  │  │  ├─ DownloadService.cs
│  │  │  ├─ InstallService.cs
│  │  │  ├─ TelemetryService.cs
│  │  │  ├─ ChannelService.cs
│  │  │  ├─ DetectService.cs
│  │  │  ├─ PreflightService.cs
│  │  │  └─ PresetService.cs
│  │  ├─ StateMachine/
│  │  │  ├─ OperationContext.cs
│  │  │  ├─ OperationState.cs
│  │  │  ├─ ProgressEvent.cs
│  │  │  └─ CheckpointStore.cs
│  │  ├─ Models/
│  │  │  ├─ InstallRequest.cs
│  │  │  ├─ ModifyRequest.cs
│  │  │  ├─ ChannelRequest.cs
│  │  │  ├─ TelemetryOptions.cs
│  │  │  └─ OperationResult.cs
│  │  ├─ Logging/
│  │  │  └─ LogService.cs
│  │  └─ Native/
│  │     ├─ SchtasksInterop.cs
│  │     └─ ElevationHelper.cs
│  ├─ Omi.Cli/
│  │  ├─ Program.cs
│  │  ├─ Commands/
│  │  │  ├─ InstallCommand.cs
│  │  │  ├─ ModifyCommand.cs
│  │  │  ├─ ChannelCommand.cs
│  │  │  ├─ TelemetryCommand.cs
│  │  │  ├─ DownloadCommand.cs
│  │  │  ├─ UninstallCommand.cs
│  │  │  ├─ DetectCommand.cs
│  │  │  └─ ListCommand.cs
│  │  └─ Output/
│  │     ├─ TextFormatter.cs
│  │     └─ JsonFormatter.cs
│  └─ Omi.Gui/
│     ├─ App.xaml / App.xaml.cs
│     ├─ MainWindow.xaml
│     ├─ Views/             # one per Operation step / feature
│     │  ├─ DashboardView.xaml
│     │  ├─ InstallView.xaml
│     │  ├─ ModifyView.xaml
│     │  ├─ TelemetryView.xaml
│     │  ├─ ChannelsView.xaml
│     │  ├─ PresetsView.xaml
│     │  ├─ LogView.xaml
│     │  └─ SettingsView.xaml
│     ├─ ViewModels/
│     ├─ Themes/
│     │  ├─ ColorfulTiles.xaml
│     │  ├─ Win10Accent.xaml
│     │  └─ Icons.xaml
│     └─ Controls/
│        ├─ AppTile.xaml
│        ├─ OptionCard.xaml
│        └─ ProgressRing.xaml
├─ tools/
│  ├─ odt/                 # ODT setup.exe + odt-config.xml (fetch on build)
│  └─ scripts/
│     ├─ fetch-odt.ps1
│     └─ sign.ps1
├─ tests/
│  ├─ Omi.Core.Tests/
│  │  ├─ OdtXmlSerializerTests.cs
│  │  ├─ TelemetryServiceTests.cs
│  │  ├─ ChannelServiceTests.cs
│  │  └─ PresetServiceTests.cs
│  └─ Omi.Cli.Tests/
│     └─ CommandTests.cs
└─ build/
   ├─ pack-gui.ps1
   ├─ pack-cli.ps1
   └─ installer.iss          # optional Inno Setup wrapper
```

---

## 5. Verified technical reference (the part you must not get wrong)

### 5.1 Product IDs (ODT `Product ID=`)

| Family | ID |
|---|---|
| Microsoft 365 Apps for enterprise | `O365ProPlusRetail` |
| Microsoft 365 Apps for business | `O365BusinessRetail` |
| Office Professional Plus 2024 | `ProPlus2024Retail` |
| Office Professional Plus 2021 | `ProPlus2021Retail` |
| Office Professional Plus 2019 | `ProPlus2019Retail` |
| Office Professional Plus 2016 | `ProPlus2016Retail` |
| Office Professional 2024/2021/2019 | `Professional2024Retail` / `…2021Retail` / `…2019Retail` |
| Office Standard 2024/2021/2019 | `Standard2024Retail` / `…2021Retail` / `…2019Retail` |
| Visio Professional 2024/2021/2019 | `VisioPro2024Retail` / `…2021Retail` / `…2019Retail` |
| Visio Standard 2024/2021/2019 | `VisioStd2024Retail` / `…2021Retail` / `…2019Retail` |
| Project Professional 2024/2021/2019 | `ProjectPro2024Retail` / `…2021Retail` / `…2019Retail` |
| Project Standard 2024/2021/2019 | `ProjectStd2024Retail` / `…2021Retail` / `…2019Retail` |

### 5.2 Update channels (ODT `Channel=` and registry `UpdateChannelId`)

| Display name | ODT value | Registry GUID |
|---|---|---|
| Current | `Current` | `492350f6-3a01-4f97-b9c0-c7c6ddf67d60` |
| Current Preview | `CurrentPreview` | `64256afe-f5d9-4f86-8936-8840a6a4f5be` |
| Monthly Enterprise | `MonthlyEnterprise` | `55336b82-a18d-4dd6-b5f6-9e5095c314a6` |
| Semi-Annual Enterprise | `SemiAnnual` | `7ffbc6bf-bc32-4f92-8982-f9dd17fd3114` |
| Semi-Annual Enterprise (Preview) | `SemiAnnualPreview` | `b8f9b850-328d-4355-9145-c59439a0c4cf` |
| Beta Channel | `BetaChannel` | `5440fd1f-7ec2-4511-a24d-29a1c5ce23eb` |

Registry location: `HKLM\SOFTWARE\Microsoft\Office\ClickToRun\Configuration`
values `UpdateChannel` (string) **and** `UpdateChannelId` (GUID string).
Write **both**, then optionally run `OfficeC2RClient.exe /update user`.

### 5.3 ExcludeApp IDs (complete list, current MS docs)

`Access`, `Bing`, `Excel`, `Groove`, `Lync`, `OneDrive`, `OneNote`, `Outlook`,
`PowerPoint`, `Publisher`, `Teams`, `Word`.

Preset definitions:

- **Full suite** — exclude only `Bing` (optional) and `Teams` (optional).
- **Barebones** — exclude everything except user-selected core app(s);
  default preset excludes `Access`, `Bing`, `Groove`, `Lync`, `OneDrive`,
  `Publisher`, `Teams`, and any other unselected app.
- **Custom** — user toggles each ID.

### 5.4 ODT XML template (canonical)

```xml
<Configuration ID="omi-generated">
  <Add OfficeClientEdition="64" Channel="MonthlyEnterprise"
       AllowCdnFallback="TRUE" MigrateArch="TRUE">
    <Product ID="O365ProPlusRetail">
      <Language ID="en-us" />
      <Language ID="MatchOS" Fallback="en-us" />
      <ExcludeApp ID="Access" />
      <ExcludeApp ID="Bing" />
      <ExcludeApp ID="Groove" />
      <ExcludeApp ID="Lync" />
      <ExcludeApp ID="OneDrive" />
      <ExcludeApp ID="Publisher" />
      <ExcludeApp ID="Teams" />
    </Product>
  </Add>
  <Updates Enabled="TRUE" Channel="MonthlyEnterprise" />
  <Display Level="None" AcceptEULA="TRUE" />
  <Logging Level="Standard" Path="%TEMP%\omi-odt" />
  <Property Name="SharedComputerLicensing" Value="0" />
  <Property Name="PinIconsToTaskbar" Value="FALSE" />
  <Property Name="SCLCacheOverride" Value="0" />
</Configuration>
```

### 5.5 Telemetry / privacy strip (all entries idempotent)

**Registry (HKCU, applied for the installing user):**
```
HKCU\Software\Microsoft\Office\16.0\Common\Telemetry
    EnableTelemetry                = DWORD 0
    DisableTelemetry               = DWORD 1
HKCU\Software\Microsoft\Office\16.0\Common\Feedback
    Enabled                        = DWORD 0
    IncludeEmail                   = DWORD 0
HKCU\Software\Microsoft\Office\16.0\Common\General
    ShownFirstRunOptin             = DWORD 1
HKCU\Software\Microsoft\Office\16.0\Common\Privacy
    DisconnectedState              = DWORD 2
    UserContentDisabled            = DWORD 1
    DownloadContentDisabled        = DWORD 1
    ConnectedExperiencesDisabled   = DWORD 1
HKCU\Software\Microsoft\Office\16.0\Common\ExperimentConfigs\Ecs
    (leave; do not forge ECS values)
```

**Registry (HKLM, policy-level — requires elevation):**
```
HKLM\Software\Policies\Microsoft\Office\16.0\Common\Privacy
    DisableTelemetry               = DWORD 1
    DisableAriaTelemetry           = DWORD 1
    DisableCustomerExperienceImprovementProgram = DWORD 1
    DisableConnectedExperience     = DWORD 1
HKLM\Software\Policies\Microsoft\Office\16.0\Common\Internet
    UseOnlineContent               = DWORD 0
```

**Scheduled tasks (disable; do not delete by default — allow re-enable):**
```
\Microsoft\Office\OfficeTelemetryAgentFallBack
\Microsoft\Office\OfficeTelemetryAgentFallBack2016
\Microsoft\Office\OfficeTelemetryAgentLogOn
\Microsoft\Office\OfficeTelemetryAgentLogOn2016
\Microsoft\Office\OfficeInventoryAgentFallBack
\Microsoft\Office\OfficeInventoryAgentFallBack2016
\Microsoft\Office\OfficeInventoryAgentLogOn
\Microsoft\Office\OfficeInventoryAgentLogOn2016
```
Use `schtasks /Change /TN "<name>" /DISABLE` (reversible). Provide a
"delete instead" advanced toggle.

**Optional hosts entries (aggressive mode, opt-in, clearly labelled):**
Append `0.0.0.0 <host>` for known telemetry endpoints; store the block under
a delimited section `# OMI-BEGIN` … `# OMI-END` so it is cleanly removable.

### 5.6 Change-channel on existing install (two-step, both implemented)

1. Write `UpdateChannel` + `UpdateChannelId` under
   `HKLM\SOFTWARE\Microsoft\Office\ClickToRun\Configuration`.
2. Trigger: `OfficeC2RClient.exe /update user` (elevated), or
   `OfficeC2RClient.exe /changesetting Channel=<odtValue>` as a fallback.
3. Verify by re-reading the registry value.

### 5.7 Modify-existing-install

Re-issue `setup.exe /configure <modified.xml>`; ODT handles the delta. Do not
uninstall/reinstall. Preflight: ensure `WINWORD.EXE` etc. are not running
(`PreflightService.EnsureOfficeClosed()`).

### 5.8 Uninstall

- `setup.exe /configure <config-with-Remove>` **or**
- `OfficeC2RClient.exe /uninstall` (where available).
Prefer the ODT `<Remove All="TRUE" />` form for consistency.

### 5.9 Pre-flight checks

- Existing C2R install present? (read `ClickToRun\Configuration`)
- Matching architecture? (warn on mismatch)
- Office processes running? (list & offer to close)
- Disk space ≥ requested (download cache + install)
- Elevation: required for install/modify/channel/telemetry-HKLM.
  GUI manifest: `requireAdministrator`. CLI: detect and self-elevate once,
  or honour `--no-elevate` and fail fast with a clear message.
- Network reachable to `officecdn.microsoft.com` (HEAD request).
- Proxy: honour `HTTPS_PROXY` env var; expose `--proxy` CLI flag.

---

## 6. Feature specification (numbered, testable)

| ID | Feature | Acceptance |
|---|---|---|
| F-01 | Product/arch/lang picker | XML contains chosen values; tested in serializer tests |
| F-02 | Per-app include/exclude | Every ExcludeApp ID toggle round-trips to XML |
| F-03 | Channel picker (7) | Selected channel written to XML and (for modify) to registry pair |
| F-04 | Presets (`Full`, `Barebones`, `Custom`) | Preset expands deterministically; snapshot-tested |
| F-05 | Download-only mode | Cache populated; no install performed |
| F-06 | Install from cache | Uses cached payload; no network when cache complete |
| F-07 | Modify existing | Add/remove app without full reinstall |
| F-08 | Channel change | Registry pair matches + update triggered + verify |
| F-09 | Telemetry strip | All §5.5 entries applied; idempotent re-run; `--reapply` |
| F-10 | Barebones preset | Excludes all non-core by default; disables Connected Experiences |
| F-11 | Uninstall | Removes C2R via ODT Remove |
| F-12 | Detect | Lists existing C2R installs, channel, arch, version |
| F-13 | Resumable operations | Kill mid-download; resume continues without re-download |
| F-14 | Structured log | Per-run file under `%LOCALAPPDATA%\OMI\logs\` |
| F-15 | CLI `--json` | Every command supports machine-readable output |
| F-16 | Exit codes | See §7.3 |
| F-17 | GUI live progress | ProgressEvent-bound; sub-step + bytes shown |
| F-18 | Reapply optimizations | `omi-cli telemetry apply --reapply` and GUI button |

---

## 7. CLI specification

Executable: `omi-cli.exe`
Framework: `System.CommandLine` (stable) — supports completion, help, parsing.

### 7.1 Command surface

```
omi-cli detect [--json]
omi-cli list products|channels|exclude-apps|presets
omi-cli download --product <id> --channel <ch> --arch <x64|x86>
                 --lang <bcp47>[,<bcp47>...] --exclude <id>[,<id>...]
                 [--cache <dir>] [--proxy <url>]
omi-cli install  (same args) [--from-cache <dir>] [--preset <name>]
                 [--optimize none|standard|aggressive]
omi-cli modify   --add <id>[,…] --remove <id>[,…] [--channel <ch>]
                 [--optimize …]
omi-cli channel  --set <ch> | --get
omi-cli telemetry apply   [--scope user|machine|both]
                          [--delete-tasks] [--hosts-block] [--reapply]
omi-cli telemetry revert  [--scope …]
omi-cli uninstall [--all]
omi-cli run <operation> --json        # structured event stream on stdout
```

### 7.2 Global flags
`--json`, `--quiet`, `--verbose`, `--log <path>`, `--no-elevate`,
`--proxy <url>`, `--timeout <sec>`, `--dry-run`.

### 7.3 Exit codes

| Code | Meaning |
|---|---|
| 0 | Success |
| 1 | Generic failure |
| 2 | Bad args |
| 3 | Preflight failed (Office running / insufficient space) |
| 4 | Elevation required but refused |
| 5 | Network failure |
| 6 | ODT returned non-zero |
| 7 | Telemetry patch partially applied |
| 8 | Verification mismatch after modify/channel |
| 10 | Office not installed (for modify/channel/uninstall) |

### 7.4 JSON event contract (for `run --json`)
One JSON object per line (NDJSON):
```json
{"ts":"2025-01-01T00:00:00Z","op":"install","step":"download","subStep":"part-3","percent":42,"bytesDone":104857600,"bytesTotal":250000000,"message":"…"}
```

---

## 8. GUI specification (WPF, colorful Win 10 tile theme)

### 8.1 Stack
- **WPF** on **.NET 8** (Win 10 native; no WinUI 3 OS-version gate).
- **WPF-UI (lepoco/wpfui)** for Fluent primitives (NavigationView, themes).
- **CommunityToolkit.Mvvm** for `[ObservableProperty]` / `[RelayCommand]`.
- Custom **`ColorfulTiles.xaml`** ResourceDictionary layered on top:
  - Each `AppTile` uses a 6-color accent palette derived from
    `SystemParameters.WindowGlassBrush` + fixed brand hues
    (Word blue `#185ABD`, Excel green `#107C41`, PowerPoint orange `#C43E1C`,
    Outlook blue `#0078D4`, OneNote purple `#7719AA`, Teams indigo `#5059C9`).
  - Tiles are 96×96 rounded (8px radius), 2px colored border, hover lift
    via `ScaleTransform` + `DropShadowEffect`, selected state = filled
    gradient + white foreground.
- Windows 10 accent colour respected via `SystemParameters.WindowGlassBrush`.

### 8.2 Views (one per top-level nav)

1. **Dashboard** — existing install summary card (product / channel / arch /
   version / last optimization date), quick actions.
2. **Install** — product selector → architecture → language(s) → channel →
   **App Tile grid** (multi-select, colored) → preset chips → advanced
   (exclude OneDrive/Teams/Bing toggles) → summary → Install button.
3. **Modify** — current apps with add/remove, channel dropdown, Reapply
   optimizations.
4. **Telemetry** — checklist of §5.5 entries, scope selector, Apply / Revert,
   "aggressive (hosts)" toggle with warning banner.
5. **Channels** — current channel read-out, switch button, verify result.
6. **Presets** — edit/save named presets as JSON.
7. **Log** — live tail of current run log, open-in-explorer.
8. **Settings** — cache path, proxy, theme (light/dark/auto), language of UI.

### 8.3 Visual acceptance
- Every view reachable in ≤2 clicks from Dashboard.
- All long ops show the shared progress ring + step breadcrumb.
- All destructive actions (uninstall, hosts block) require an explicit
  confirmation dialog with a red primary button.
- Keyboard: full nav by `Ctrl+Tab`, install by `Ctrl+Enter`.

---

## 9. Telemetry & optimization engine (behavior contract)

- **Standard** (`--optimize standard`): apply §5.5 HKCU entries, disable
  scheduled tasks (reversible), no hosts writes.
- **Aggressive** (`--optimize aggressive`): Standard + HKLM policy entries +
  hosts block + set `UseOnlineContent = 0`.
- **None**: skip.
- **Idempotency**: every patch writes the same value regardless of current
  state; re-running produces zero functional diff (only a log line).
- **Revert**: restore known-good defaults (HKCU telemetry keys deleted,
  HKLM policy values set to 0 not deleted, tasks re-enabled, hosts section
  removed).
- **Re-apply after Office update**: exposed as `telemetry apply --reapply`
  and a GUI button; additionally scheduled as an optional user task
  (`OMI Reapply Telemetry`) if the user opts in.

---

## 10. Safety, elevation, rollback

- **Elevation**: GUI manifest `requireAdministrator`. CLI: if not elevated
  and operation requires it, re-exec once with `runas` verb unless
  `--no-elevate`; if `--no-elevate`, exit code 4 with clear message.
- **Preflight abort** (exit 3) before any mutation.
- **Checkpointing**: `InstallService` and `ModifyService` persist a
  `CheckpointStore` file under `%LOCALAPPDATA%\OMI\state\<opid>.json` after
  each step; resume reads it and continues.
- **Rollback on failed modify**: if ODT returns non-zero, re-run with the
  previous `configuration.xml` (kept in the checkpoint) before reporting
  failure. If rollback also fails, log and surface both errors.
- **Never** delete Office binaries, never touch activation, never modify
  `%ProgramFiles%\Microsoft Office` directly.

---

## 11. Testing strategy

- **Unit**: serializer round-trip (every product/channel/exclude combo),
  `ChannelService` registry abstraction (mocked), `PresetService`
  snapshot tests, `TelemetryService` against a fake registry/schtasks shim.
- **Integration (Windows-only CI)**: `detect`, `download` (small subset),
  `telemetry apply` on a clean VM snapshot; verify with a `verify.ps1`.
- **CLI contract**: golden NDJSON snapshots for `--json` output.
- **GUI smoke**: launch, navigate all views, no binding errors in output.
- **Manual matrix**: Win 10 1809 / 21H2 / Win 11 23H2; Office 2019 / 2021 /
  2024 / M365; x64 / x86.

---

## 12. Deliverables & milestones

| # | Milestone | Deliverable |
|---|---|---|
| M1 | Core model + serializer | `Omi.Core` compiles; unit tests green |
| M2 | ODT service + download | `omi-cli download` works end-to-end |
| M3 | Install + state machine | `omi-cli install` works on clean VM |
| M4 | Telemetry engine | `telemetry apply/revert` idempotent tests green |
| M5 | Channel + modify | `channel --set` verified on VM; `modify` add/remove verified |
| M6 | Full CLI | All commands + exit codes + `--json` |
| M7 | GUI skeleton | NavigationView, all 8 views stubbed, binds to same services |
| M8 | GUI theme | Colorful tiles, Win 10 accent, progress ring |
| M9 | Presets + reapply | Full + Barebones + reapply flows |
| M10 | Packaging + docs | `omi-gui.exe`, `omi-cli.exe`, README, LICENSE |

---

## 13. Open questions / risks

| Risk | Mitigation |
|---|---|
| Office updates re-enable telemetry tasks | `--reapply` + optional scheduled reapply task |
| Hosts block can break Windows Update/Store | Opt-in + clearly documented; never default |
| ODT redistribution terms | Fetch ODT at first run from Microsoft's official URL (documented in README) |
| Antivirus flags registry/task edits | Code-sign binaries; document behavior in README; no obfuscation |
| Modify on mismatched arch | Preflight hard-fail (exit 3) with guidance |
| Activation not handled | Explicitly out of scope; dashboard shows activation state read-only |
| `OfficeC2RClient /changesetting` variability | Registry pair is primary; CLI command is fallback |