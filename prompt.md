# prompt.md — Agent Execution Brief

You are an autonomous senior .NET engineer tasked with building **office-micro-installer (OMI)** from scratch. Read `plan.md` in the repository root **first, in full**, and treat it as the single source of truth for architecture, technical constants, feature IDs, exit codes, and acceptance criteria. This file tells you *how to work*; `plan.md` tells you *what to build*.

---

## 0. Operating rules (non-negotiable)

1. **Read `plan.md` end-to-end before writing a single line of code.** Every registry path, GUID, product ID, ExcludeApp ID, scheduled-task name, and exit code in `plan.md` is authoritative. Do not invent, "improve", or guess these values.
2. **Never bypass activation.** OMI touches ODT + registry + scheduled tasks only. No KMS/MAK/activation code, ever. If asked, refuse and cite `plan.md §2 N1`.
3. **Never modify `%ProgramFiles%\Microsoft Office` directly.** All Office mutations go through ODT `setup.exe /configure` or `OfficeC2RClient.exe`.
4. **Idempotency is a contract, not a suggestion.** Every telemetry patch, every registry write, every checkpoint must be safe to re-run. `plan.md §9` defines the exact semantics.
5. **One source of truth for logic.** GUI and CLI must call the same `Omi.Core` services. **Zero business logic in ViewModels or Command handlers** — they translate inputs to `Omi.Core` calls and translate `ProgressEvent`s to UI/output.
6. **Do not proceed past a milestone until its tests are green.** `plan.md §12` defines milestones M1–M10. Report status after each.
7. **Ask before assuming** when a decision is not covered by `plan.md`. Do not silently pick. Surface the ambiguity, propose the simplest option consistent with the plan, and wait.
8. **All work in English.** Code comments in English. Commit messages in English (Conventional Commits).

---

## 1. Environment setup (do this first)

```powershell
# Verify prerequisites
dotnet --version          # must be 8.x
git --version
```

If `dotnet` is not 8.x, stop and report. Do not attempt to install SDKs without explicit approval.

Then scaffold per `plan.md §4`:

```powershell
git init office-micro-installer
cd office-micro-installer
dotnet new sln -n omi
dotnet new classlib -n Omi.Core -o src/Omi.Core -f net8.0
dotnet new console  -n Omi.Cli  -o src/Omi.Cli  -f net8.0
dotnet new wpf      -n Omi.Gui  -o src/Omi.Gui  -f net8.0-windows
dotnet new xunit    -n Omi.Core.Tests -o tests/Omi.Core.Tests -f net8.0
dotnet new xunit    -n Omi.Cli.Tests  -o tests/Omi.Cli.Tests  -f net8.0
dotnet sln add src/Omi.Core src/Omi.Cli src/Omi.Gui tests/Omi.Core.Tests tests/Omi.Cli.Tests
dotnet add src/Omi.Cli reference src/Omi.Core
dotnet add src/Omi.Gui reference src/Omi.Core
dotnet add tests/Omi.Core.Tests reference src/Omi.Core
dotnet add tests/Omi.Cli.Tests  reference src/Omi.Cli src/Omi.Core
```

Add NuGet packages (pin versions, do not use floating):

- `Omi.Core`: none required (BCL only) — keep it dependency-light.
- `Omi.Cli`: `System.CommandLine` (stable), `System.Text.Json` (inbox on net8, no package needed).
- `Omi.Gui`: `WPF-UI` (lepoco), `CommunityToolkit.Mvvm`.
- `Omi.Core.Tests`: `xunit`, `FluentAssertions`, `NSubstitute`.
- `Omi.Cli.Tests`: same + reference `Omi.Cli`.

Create `Directory.Build.props` at repo root with:
```xml
<Project>
  <PropertyGroup>
    <LangVersion>12</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <InvariantGlobalization>false</InvariantGlobalization>
  </PropertyGroup>
</Project>
```

Copy `plan.md` and this `prompt.md` into the repo root. Commit as `chore: bootstrap`.

---

## 2. Milestone plan (execute in order, one commit per milestone)

You will work through **M1 → M10**. For each milestone:

1. Re-read the relevant `plan.md` sections.
2. Implement.
3. Write/update tests.
4. Run `dotnet build` and `dotnet test` — all green.
5. Commit with a message like `feat(core): M1 configuration model + ODT serializer`.
6. Emit a **status block** (format in §5) and **stop** — wait for my "continue" before starting the next milestone.

### M1 — Core model + serializer
- `ConfigurationModel.cs`: POCO with `Product`, `Arch`, `Languages[]`, `Channel`, `ExcludeApps[]`, `SharedComputerLicensing`, `PinIconsToTaskbar`.
- `ProductCatalog.cs`: static data for **every** product ID in `plan.md §5.1` and **every** channel in `§5.2` (with both ODT value and GUID).
- `ExcludeAppIds.cs`: `const` strings for all 12 IDs in `plan.md §5.3`.
- `OdtXmlSerializer.cs`: `Serialize(ConfigurationModel) → string` producing XML byte-identical to `plan.md §5.4` given the same inputs; `Deserialize(string) → ConfigurationModel` round-trips cleanly.
- `PresetService.cs`: `Expand("full" | "barebones" | custom) → ConfigurationModel` per `plan.md §5.3`.
- **Tests**: golden-file round-trip for all product×channel combos (use `[Theory]` with `[MemberData]`), preset snapshot tests.

### M2 — ODT service + download
- `OdtService.cs`: locate/fetch ODT `setup.exe` (from `tools/odt/`, else from Microsoft's official URL — document URL in code comment), write `configuration.xml` to a per-op temp dir, invoke `setup.exe /download` or `/configure` with proper args, capture stdout/stderr, return exit code + log path.
- `DownloadService.cs`: multi-threaded chunked downloader for the ODT manifest; resumable (persist chunk map to disk); verify SHA-256 against manifest; honour `--proxy`.
- `PreflightService.cs`: implement **every** check in `plan.md §5.9`.
- `LogService.cs`: structured per-run log to `%LOCALAPPDATA%\OMI\logs\<timestamp>-<op>.log` (see `plan.md §6 F-14`).
- **Tests**: mock `Process` invocation for `OdtService`; test `PreflightService` against a fake registry reader.

### M3 — Install + state machine
- `OperationContext.cs`, `OperationState.cs`, `ProgressEvent.cs` (per `plan.md §3`).
- `CheckpointStore.cs`: JSON at `%LOCALAPPDATA%\OMI\state\<opid>.json`, atomic write (temp + move).
- `InstallService.cs`: drives `Detect → Preflight → Download → Install → Optimize → Verify → Done`, emits `ProgressEvent` on an `IProgress<ProgressEvent>`, resumes from checkpoint on restart.
- **Tests**: state machine transitions with a fake ODT runner; checkpoint resume test (kill mid-download, restart, assert no re-download).

### M4 — Telemetry engine
- `TelemetryService.cs`: `Apply(TelemetryOptions)` and `Revert(TelemetryOptions)` implementing **exactly** `plan.md §5.5`.
  - Registry writes via `Microsoft.Win32.Registry` — abstract behind `IRegistryWriter` for testability.
  - Scheduled tasks via `SchtasksInterop.cs` (shell out to `schtasks.exe /Change /TN <name> /DISABLE`; parse exit code).
  - Hosts block: read `%SystemRoot%\System32\drivers\etc\hosts`, write a delimited `# OMI-BEGIN` / `# OMI-END` section atomically.
- `TelemetryOptions.cs`: `Scope {User, Machine, Both}`, `DeleteTasks`, `HostsBlock`, `Reapply`.
- **Tests**: fake `IRegistryWriter` + fake `ISchtasksRunner`; assert every entry from §5.5 is written; assert idempotency (call twice, assert identical write set); assert revert restores defaults per §9.

### M5 — Channel + modify
- `ChannelService.cs`:
  - `Get()`: read `UpdateChannel` and `UpdateChannelId` from `HKLM\SOFTWARE\Microsoft\Office\ClickToRun\Configuration`.
  - `Set(channel)`: write **both** values (GUID from `ProductCatalog`), then invoke `OfficeC2RClient.exe /update user` elevated; verify by re-read; return `OperationResult`.
- `ModifyService.cs`: build delta `configuration.xml` from current install state + `--add`/`--remove`; run ODT `/configure`; on non-zero, rollback to previous XML from checkpoint (per `plan.md §10`).
- **Tests**: mock registry; mock `OfficeC2RClient` invocation; rollback test with simulated failure.

### M6 — Full CLI
- `Omi.Cli` using `System.CommandLine` stable. Every command in `plan.md §7.1`, every global flag in `§7.2`, exit codes in `§7.3`, NDJSON output in `§7.4`.
- `ElevationHelper.cs`: detect elevation via `WindowsPrincipal.IsInRole(Administrator)`; if required and not elevated, re-exec with `runas` verb unless `--no-elevate`; if `--no-elevate`, exit 4.
- **Tests**: command parsing tests, golden NDJSON snapshots for `--json`, exit-code contract tests against fake services.

### M7 — GUI skeleton
- `Omi.Gui` WPF app with `WPF-UI` `NavigationView` hosting all **8 views** from `plan.md §8.2`. Stub each view; wire each to its `Omi.Core` service via a `ViewModel` (CommunityToolkit.Mvvm).
- `App.xaml.cs`: DI-lite composition root (hand-rolled or `Microsoft.Extensions.DependencyInjection`).
- App manifest: `requireAdministrator`.
- **Acceptance**: `omi-gui.exe` launches, all 8 views reachable, no binding errors in Output window.

### M8 — GUI theme
- `Themes/ColorfulTiles.xaml`: `AppTile` control (96×96, rounded 8px, 2px colored border, brand hue per app — exact hexes in `plan.md §8.1`), hover lift, selected gradient state.
- `Themes/Win10Accent.xaml`: bind accent to `SystemParameters.WindowGlassBrush`.
- `Controls/ProgressRing.xaml`: driven by `ProgressEvent` (step breadcrumb + percent + bytes).
- **Acceptance**: install view visually matches "colorful Win 10 tile" theme; progress ring animates during a real install.

### M9 — Presets + reapply
- GUI: preset chips on Install view; "Reapply optimizations" button on Telemetry view.
- CLI: `--preset` already wired in M6; add `--reapply` handling (already in §7.1) and verify it works.
- Optional scheduled task `OMI Reapply Telemetry` (opt-in via a checkbox in Telemetry view) that runs `omi-cli telemetry apply --reapply` monthly.
- **Acceptance**: end-to-end `omi-cli install --preset barebones --optimize aggressive` on a clean VM; then `omi-cli telemetry apply --reapply` is a no-op (idempotency proof).

### M10 — Packaging + docs
- `build/pack-gui.ps1` → `omi-gui.exe` (self-contained single-file, `PublishSingleFile=true`, `SelfContained=true`, `RuntimeIdentifier=win-x64`).
- `build/pack-cli.ps1` → same for `omi-cli.exe`.
- `README.md`: quickstart, feature table mapped to `plan.md §6`, screenshot placeholders, explicit "what OMI does NOT do" section (activation, MSI Office).
- `LICENSE`: MIT (or your choice — confirm with me first).
- `build/installer.iss` (optional Inno Setup wrapper; only if I ask).

---

## 3. Coding standards

- **Nullability**: `enable`. No `!` null-forgiving operators except at interop boundaries with a comment.
- **Warnings as errors**: keep it on. Suppress with justification comment + `#pragma warning disable` line scoped to the smallest possible block.
- **Async**: `Task`-based, `CancellationToken` on every public async method. No `async void` except event handlers.
- **Exceptions**: no exceptions for control flow. `OperationResult { Success, ExitCode, Message, Details }` is the return type for all service entry points.
- **Logging**: `LogService` injectable; no `Console.Write` in `Omi.Core`.
- **Tests**: `xunit` + `FluentAssertions`. Aim ≥80% line coverage on `Omi.Core`.
- **File naming**: one public type per file, filename matches type.
- **XML docs**: on every public API in `Omi.Core`.
- **No magic strings**: ODT attribute names, registry paths, task names all live in `ProductCatalog` / `TelemetryService` consts, referenced everywhere.

---

## 4. What NOT to do

- ❌ Do not add activation, KMS, MAK, HWID, or license-handling code.
- ❌ Do not download from non-Microsoft URLs.
- ❌ Do not modify `%ProgramFiles%\Microsoft Office` directly.
- ❌ Do not write `configuration.xml` with hardcoded values — always via `OdtXmlSerializer`.
- ❌ Do not duplicate registry paths between GUI and CLI — both use `TelemetryService` / `ChannelService`.
- ❌ Do not "improve" values from `plan.md §5` (GUIDs, product IDs, task names) — those are verified and authoritative.
- ❌ Do not skip tests to hit a milestone.
- ❌ Do not use WinUI 3 — plan specifies WPF for Win 10 native support.
- ❌ Do not add third-party UI libraries beyond `WPF-UI` without asking.
- ❌ Do not force-push, rebase published branches, or rewrite history.

---

## 5. Status report format (emit at end of every milestone)

```
### Milestone M<N> — <title>

**Status:** DONE | BLOCKED | PARTIAL

**Commits:**
- <sha> <message>

**Files added/changed:** <count> (list paths if <15, else summarize)

**Tests:** <passed>/<total>  |  Coverage (Core): <xx>%

**Build:** ✅ clean  |  ⚠️ warnings: <count>  |  ❌ errors: <count>

**Acceptance check:**
- [ ] <criterion from plan.md §12 for this milestone>
- [ ] ...

**Notes / deviations from plan.md:**
- <any, with rationale>

**Open questions for you:**
- <list, or "none">

**Next milestone ready to start on your "continue":** M<N+1> — <title>
```

If BLOCKED, stop immediately and report the blocker in the status block. Do not attempt workarounds that violate §0.

---

## 6. Start now

Begin with **M1** only. Do not start M2 until I reply "continue".

Sequence for this turn:
1. Verify environment (dotnet 8.x).
2. Scaffold repo per §1.
3. Implement M1 per §2.
4. Run `dotnet build` + `dotnet test`.
5. Commit.
6. Emit the status block from §5.

If any prerequisite fails (no dotnet 8.x, no git, no write access), report immediately in the status block with `Status: BLOCKED` and stop.