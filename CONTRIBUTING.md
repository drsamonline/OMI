# Contributing to OMI

## Quality Gates
```powershell
dotnet build --configuration Release
dotnet test --configuration Release
```

`TreatWarningsAsErrors` is on, so a warning is a build failure. Keep it that way.

## Ground Rules
1. **Core stays UI-free.** `Omi.Core` must not reference WPF. Both `omi-cli` and `omi-gui` are thin shells over it.
2. **Every privileged action is idempotent.** Re-running an operation must not double-apply a registry write or a scheduled task.
3. **`--json` output is a contract.** Changing a field name or shape in the CLI's JSON output is a breaking change; note it in `CHANGELOG.md`.
4. **Checkpoints before mutation.** Long operations write a checkpoint first so a failed run can resume or roll back.
5. **No new NuGet dependency without a note** in the pull request explaining what it replaces or why it is needed.

## Commit Style
Conventional Commits: `feat:`, `fix:`, `docs:`, `refactor:`, `test:`, `chore:`.
