# Plan — office-micro-installer

**Repository:** https://github.com/drsamonline/OMI
**Written:** 2026-12-18

## Where it stands

A well-structured .NET 8 Office C2R installer: one shared core behind interfaces, a
`System.CommandLine` CLI with structured JSON output, and a compact WPF GUI. Native Windows access
is isolated in `Native/`, which is the right boundary. It is the only C# project in the portfolio,
it already has a build-and-test CI gate, and it is the one that most needs its licensing story
settled before it gets attention.

## Now — this fortnight

1. **Settle licence provenance.** Read `REPOLIST.txt`'s two upstream projects, compare the
   registry keys, ODT XML shapes and exclusion IDs against them, and write a `NOTICE.md` that
   states what was original and what was derived. Acceptance: a `NOTICE.md` exists and the README
   links it.
2. **Fix the packaging.** Ship archives with forward-slash paths and add a CI step that extracts
   the built zip in a Linux container to prove it. Acceptance: `unzip` on Linux yields the full tree.
3. **Document the endpoint-protection reality.** A short README section on what antivirus and
   Intune will flag, and why, with the exact files involved.

## Next — one to three months

4. **A dry-run/plan mode** across every mutating command (`--what-if`), printing the exact ODT
   XML, registry writes and scheduled tasks before anything happens.
5. **Preset portability.** `UserPresetStore` exists; add export/import so a tuned Office profile can
   move between machines.
6. **Move `prompt.md` and `plan.md` to `docs/internal/`** so the repo root reads as a product.

## Later — once the above is green

7. An audit report export (what Office build, channel, apps installed, telemetry state) as a
   single PDF or JSON, for a technician handing a machine back.
8. Consider merging the CLI and GUI into one binary with a `--gui` switch, as the Rust projects do.

## What to reuse from your own fleet

- **`MyChrome`** — downloads a payload, unpacks it beside the executable, runs it with its own
  profile, no installer, no admin rights. The closest precedent for OMI's download-and-run model.
- **`GENTOOL`** — diagnose, shim, patch and repackage legacy Win32 software. Relevant if OMI ever
  has to handle an Office build that C2R will not repair.
- **`All4ONE`** — 403 portable Windows tools; check for an Office inventory or hashing utility
  before writing one.
- **`backup`** — snapshot before any change to the elevation or registry paths.
- **`audit`** — the fleet change log; record OMI's milestones there so the fleet view stays true.


## Non-goals

- No activation, KMS, MAK or licence circumvention of any kind. `plan.md §2 N1` already states
  this; it stays.
- No direct edits inside `%ProgramFiles%\Microsoft Office` — everything goes through ODT or
  `OfficeC2RClient.exe`.
- No telemetry of OMI's own.

## Definition of done per milestone

A milestone ships when CI is green with `TreatWarningsAsErrors`, the published single-file
binaries run on a clean Windows VM, and any new privileged operation has a checkpoint and a revert
path documented in `SECURITY.md`.
