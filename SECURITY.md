# Security Policy

OMI modifies an installed Microsoft Office Click-to-Run stack, so the following invariants are part of the security surface, not just the feature set.

1. **Elevation is explicit and scoped.** Privileged operations go through `IElevationHelper`; nothing silently re-launches itself elevated without a user-visible prompt.
2. **Downloads are verified.** The resumable downloader validates size and hash from the ODT configuration before the payload is handed to `setup.exe`.
3. **No shell interpolation.** `ProcessRunner` spawns via argv arrays; no `cmd /c` string concatenation of user input.
4. **Registry writes are path-checked.** `RegistryPathHelper` rejects paths outside the Office and telemetry hives the tool is meant to touch.
5. **Telemetry changes are reversible.** Every hosts-file and scheduled-task edit records the prior state so `omi telemetry revert` can restore it.
6. **No telemetry of our own.** The tool sends nothing anywhere; it only changes Windows-side Office telemetry settings the user asked to change.

## Reporting
Open a private security advisory on this repository rather than a public issue.
