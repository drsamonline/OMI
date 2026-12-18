# Project State — `office-micro-installer` (OMI)

- **Last Updated:** `2026-12-16`
- **Repository:** `G:\Users\Admin\Desktop\Laptop_Audit_Optimization_Plan\MICROOFFICE\office-micro-installer`
- **Branch:** `master`
- **Version / Author:** `1.1.0` — Created by **Dr. Sohil Momin** (`https://drsamonline.github.io`) — MIT License

---

## Completed Milestones & Features

1. **M1–M10 Core Architecture, CLI, GUI & Packaging (`b570615`)**
   - `Omi.Core`: Click-to-Run detection, preflight, resumable chunked downloads, ODT XML serializer (`Full`, `Barebones`, `Custom`), state machine with checkpoints, `21` Update Channels (production, preview, perpetual VL, Dogfood/Microsoft internal rings), idempotent telemetry/privacy optimizer (`HKCU`/`HKLM`, 8 scheduled tasks, hosts block), in-place modify & uninstall with rollback.
   - `Omi.Cli`: Full parity commands (`detect`, `audit`, `about`, `list`, `download`, `install`, `modify`, `update`, `channel`, `telemetry`, `uninstall`, `run`) with `--json`, NDJSON streaming, `--dry-run`, `--no-elevate`.
   - `Omi.Gui`: Native WPF (`WPF-UI` + `CommunityToolkit.Mvvm`) desktop app with `--smoke-test` verification.

2. **Audit, DRY Cleanup, Tighter UI, Developer Mode & Binary Compression (`bf8189c`)**
   - Deduplicated Core/Native helpers (`OmiPaths`, `RegistryPathHelper`, `OmiHttpClientFactory.ResolveProxyUrl`, `PreflightService -> IDetectService`).
   - Added `OfficeAuditService` (`audit`, legacy MSI scanner, 14-entry telemetry drift check, hosts/task status, temp clutter scan + `CleanLeftoversAsync`, `0–100` score) and `<RemoveMSI />` + `TargetVersion` XML support.
   - Fixed `ProductCatalog.FindChannel` to resolve full Office CDN URLs (`http://officecdn.microsoft.com/pr/<guid>`).
   - Added global **Developer Mode** toggle (OFF by default) hiding **Presets XML**, **Run Log**, developer install flags, and Dogfood/internal channels.
   - Added `Settings & About` panel and `omi-cli about` attribution (`Dr. Sohil Momin`, `https://drsamonline.github.io`).
   - Compressed self-contained `win-x64` binaries (`EnableCompressionInSingleFile=true`, `PublishTrimmed=true` for CLI with source-generated JSON contexts, English-only resources & stripped XML docs for GUI).

3. **In-Place Click-to-Run Office Update (`7ad069a`)**
   - `IChannelService.UpdateAsync(UpdateRequest)` + `ChannelService.UpdateAsync` wrapping `OfficeC2RClient.exe /update user` (with optional `displaylevel=false`, `forceappshutdown=true`, `updatetoversion=<build>`).
   - `omi-cli update [--target-version] [--silent] [--force-shutdown] [--reapply-telemetry] [--dry-run]`.
   - GUI **Update Office** button on Dashboard and **Update Office Now** (plus Developer Mode `TargetBuildVersion` / `Silent` controls) on Channels.

4. **Full Code Audit Fixes, Optimizations & Compact Windows 10 Colorful GUI**
   - **Core & CLI fixes:** Fixed `InstallService.CloneWithCacheSource` preserving `RemoveMsi` and `TargetVersion`; fixed `ProcessRunner` stdout/stderr thread-safety & post-exit flush (`process.WaitForExit()`); resolved environment proxy in `OdtService.EnsureOdtSetupAsync`; added `ChannelRequest.DryRun` support for `channel --set --dry-run`; supported explicit `.log`/`.txt` file paths in `LogService` and `--log=<path>` + `IDisposable` cleanup in `OmiCliServices`/`Program.cs`; added `--remove-msi` & `--target-version` to `omi-cli run install`.
   - **DRY & Optimization:** Consolidated atomic JSON writes (`OmiPaths.WriteAtomicJsonAsync`), path containment (`OmiPaths.ResolveContainedPath`), filename sanitization (`OmiPaths.SanitizeFileNameSegment`), byte formatting (`OmiPaths.FormatByteSize`), and `WindowsRegistryWriter.OpenBase64KeyOrThrow`.
   - **Compact Windows 10 Colorful GUI & Tooltips:** Resized window to `800×520` (`MinWidth=740`, `MinHeight=470`), switched to crisp Windows 10 backdrop (`WindowBackdropType="None"`) with accent top bar, colorful Metro/Fluent boxes (`OptionCard` with tinted backgrounds & colored borders + 4 KPI tiles on Dashboard), compact `70×62` brand tiles, comprehensive tooltips on every option/control, `IsBusy` `CanExecute` guards, wired `SettingsViewModel` cache/proxy settings through `MainWindowViewModel`, and removed dead XAML/ViewModel code.

---

## Latest Verified Build, Tests & Published Binaries

- **Build (`dotnet build --configuration Release`):** `0` warnings, `0` errors.
- **Tests (`dotnet test --configuration Release --no-build`):**
  - `Omi.Core.Tests`: `1055` passed, `0` failed, `0` skipped.
  - `Omi.Cli.Tests`: `21` passed, `0` failed, `0` skipped.
- **Published `dist\win-x64\` Artifacts (gitignored):**
  - `dist\win-x64\omi-cli.exe` (`11.55 MB` / `12,115,132` bytes, SHA-256 `D35547D3A5607862F0A01A9F0739EB15D377B6523D5D768D7002269FEA594AEC`)
  - `dist\win-x64\omi-gui.exe` (`65.41 MB` / `68,587,152` bytes, SHA-256 `564471F027B419205C0813F3FA9BB60E77A5453E351E68D7002269FEA594AEC`)
- **Smoke Tests:**
  - `dist\win-x64\omi-cli.exe about --json` -> exit `0`
  - `dist\win-x64\omi-cli.exe update --dry-run --json` -> exit `0`
  - `dist\win-x64\omi-cli.exe install --preset barebones --remove-msi --target-version 16.0.17928.20156 --dry-run --json` -> exit `0`
  - `dist\win-x64\omi-cli.exe run install --preset barebones --remove-msi --dry-run --json` -> exit `0`
  - `dist\win-x64\omi-gui.exe --smoke-test` (`OMI_GUI_TEST_MODE=1`) -> exit `0`
