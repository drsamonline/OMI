# Privacy

OMI runs entirely on the local machine.

- **No analytics, no crash reporting, no account.** The application contains no telemetry of its own.
- **Network use is limited to Microsoft endpoints.** The only outbound traffic is the Office Deployment Tool download and `setup.exe` fetching content from Microsoft's CDN, both initiated by the user.
- **Local state stays local.** Checkpoints, logs and presets are written under `%LOCALAPPDATA%\OMI` and are never uploaded.
- **What OMI changes on the system.** The tool writes Office configuration XML, registry values for update channels, hosts-file entries for telemetry endpoints (when the user selects that option) and scheduled-task state. Each of these is recorded so it can be reverted.
