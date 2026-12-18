namespace Omi.Core.Models;

/// <summary>
/// Target registry and scheduled-task scope for telemetry operations.
/// </summary>
public enum TelemetryScope
{
    /// <summary>Current user (<c>HKCU</c>) telemetry and privacy entries only.</summary>
    User = 0,

    /// <summary>Machine-wide (<c>HKLM</c>) policies, Office scheduled tasks, and optional hosts entries.</summary>
    Machine = 1,

    /// <summary>Both user (<c>HKCU</c>) and machine (<c>HKLM</c>) scopes.</summary>
    Both = 2
}
