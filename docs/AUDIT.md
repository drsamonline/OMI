# Audit — office-micro-installer

**Repository:** https://github.com/drsamonline/OMI
**Audit date:** 2026-12-18
**Version audited:** 1.1.0
**Auditor:** static analysis + test execution where the toolchain allowed

## How this audit was run

| Check | Tool | Result |
| --- | --- | --- |
| Repository cloned from GitHub and compared with the delivered archive | `git clone` | matches |
| All JSON config and data files parsed | `python json.load` | all files parsed, 0 invalid |
| Python byte-compiled | `python -m py_compile` | n/a — no Python |
| Python linted | `ruff check` (default rules) | n/a |
| Python test suite | `pytest gui/tests` | n/a |
| Workflow YAML parsed | `yaml.safe_load` | `ci.yml` and the new `release.yml` both parse |
| Repository's own doc guard | `docs/check_docs.py` | n/a |
| Rust compiled / tested | `cargo test` | **not run** |
| .NET compiled / tested | `dotnet build` / `dotnet test` | **not run** |

### What could not be verified here, and why

The audit ran on Linux with no Rust toolchain, no .NET SDK and no C compiler, and the
sandbox cannot reach `static.rust-lang.org` or `dot.net`. So:

- **No `cargo build`, `cargo test`, `cargo clippy` or `dotnet build` was executed.** Any statement
  below about Rust or C# behaviour comes from reading the code, not from running it.
- **No Windows behaviour was observed.** WPF windows, `winpeshl.ini`, registry writes, WMI
  queries and `winget`/`officec2rclient` interactions are all outside what this environment can run.
- The first GitHub Actions run on `windows-latest` is the real proof for anything compiled.

Where a claim rests on reading code rather than running it, the finding says so.

## Verified findings

- **The delivered archive could not be extracted correctly on a POSIX system.** `OMI-github.zip`
  uses backslashes as path separators, so `src\Omi.Core\...` became a single unopenable directory
  name. Only 13 of 180 files survived a normal `unzip`. Re-extracted with path normalisation and
  pushed the full 180-file tree. **The archive itself should be rebuilt with forward slashes**, or
  the repo is the only complete copy.
- `dotnet build` / `dotnet test` — **not run** (no .NET SDK, and `dot.net` is not reachable from
  this sandbox).
- `.github/workflows/ci.yml` already builds Release with `TreatWarningsAsErrors` and runs
  `dotnet test`. That is the right gate and it already exists; nothing to add there.
- **No release workflow existed** while every sibling project had one. Added
  `.github/workflows/release.yml`: restore, build, test, publish self-contained single-file
  executables for `Omi.Cli` and `Omi.Gui`, checksum, publish.
- **No `SECURITY.md`, `PRIVACY.md`, `CONTRIBUTING.md` or `CHANGELOG.md`.** All four added, written
  around the invariants the code already enforces (explicit elevation, verified downloads,
  argv-only process spawning, path-checked registry writes, reversible telemetry edits).
- `STATE.md` carried a local developer path (`G:\Users\Admin\Desktop\...`) in a public
  repository. Replaced with the repository URL.
- The architecture is disciplined: `Omi.Core` holds services behind interfaces
  (`IInstallService`, `ITelemetryService`, `IRegistryReader`, …), with `Native/` isolating every
  Windows P/Invoke, and both front-ends as thin shells. 14 test files under `tests/`.

## Observations from reading the code

- **`prompt.md` is an agent execution brief** sitting in the repository root of a public repo.
  It is not harmful, but it is working material rather than product documentation. Consider moving
  it to `docs/internal/` or removing it, and the same for `plan.md` if the design intent now lives
  in the README.
- `REPOLIST.txt` lists two upstream repositories used for code and inspiration
  (`MaximeriX/SimpleOfficeInstaller`, `farag2/Install-Office`). That is good practice — but if any
  code was derived from them, the licence obligations belong in `NOTICE.md`, not just a link list.
  Worth confirming before this repo gets wider attention.
- The `Omi.Core` interfaces are broad (`ITelemetryService`, `IOfficeAuditService`, …). Broad
  interfaces make the test doubles easy and the implementations hard to vary; that trade is
  acceptable here because there is one implementation each.
- `Directory.Build.props` sets `LangVersion 12` centrally, which is the right place for it.

## Risks worth tracking

1. **Licence provenance.** `REPOLIST.txt` names two upstream projects. If any code, XML or
   registry knowledge came from them, attribution and licence terms must be explicit. This is the
   single item most likely to cause a problem later, and it is cheap to settle now.
2. **Elevation surface.** A tool that mutates Office, the registry and scheduled tasks will be
   flagged by endpoint protection on managed machines. That is expected, but the README should say
   so rather than leaving the first user to discover it.
3. **Idempotency under partial failure.** The checkpoint store exists; the guarantee is only as
   good as its tests. `CheckpointStoreTests.cs` covers it — confirm the interrupted-mid-operation
   case is among them.
4. **The `.zip` path-separator bug** means any automated pipeline consuming that archive gets a
   broken tree. Fix at the packaging end.

## Changed in this pass

- Rebuilt and pushed the complete 180-file source tree (the archive lost 167 files).
- Added `.github/workflows/release.yml`.
- Added `SECURITY.md`, `PRIVACY.md`, `CONTRIBUTING.md`, `CHANGELOG.md`.
- `STATE.md`: local developer path replaced with the repository URL.
- Added `docs/AUDIT.md` and `docs/PLAN.md`.

## Not verified — test these on Windows

1. `dotnet restore && dotnet build -c Release && dotnet test -c Release` on Windows.
2. `dotnet publish` for both front-ends as self-contained single-file, then run each on a clean VM.
3. A full install → modify → channel switch → telemetry apply → revert cycle, with a registry and
   scheduled-task diff captured before and after.
4. Interrupt an operation mid-download and confirm the checkpoint resumes rather than restarts.

