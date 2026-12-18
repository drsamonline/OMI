namespace Omi.Core.Models;

/// <summary>
/// Post-install telemetry and privacy optimization level per <c>plan.md §7.1</c> and <c>§9</c>.
/// </summary>
public enum OptimizationMode
{
    /// <summary>Skip post-install telemetry/privacy patching.</summary>
    None = 0,

    /// <summary>Apply HKCU telemetry/privacy settings and disable Office telemetry scheduled tasks.</summary>
    Standard = 1,

    /// <summary>Apply Standard plus HKLM policies, <c>UseOnlineContent = 0</c>, and delimited hosts entries.</summary>
    Aggressive = 2
}
