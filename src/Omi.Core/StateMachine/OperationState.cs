namespace Omi.Core.StateMachine;

/// <summary>
/// Lifecycle states of an OMI installation, download, or modification workflow per <c>plan.md §3</c>.
/// </summary>
public enum OperationState
{
    /// <summary>Operation created but not yet started.</summary>
    Pending = 0,

    /// <summary>Inspecting existing Office Click-to-Run installations.</summary>
    Detect = 1,

    /// <summary>Validating elevation, running Office processes, disk space, and CDN reachability.</summary>
    Preflight = 2,

    /// <summary>Generating and validating ODT <c>configuration.xml</c>.</summary>
    Plan = 3,

    /// <summary>Downloading Office installation payload to local cache.</summary>
    Download = 4,

    /// <summary>Running ODT <c>setup.exe /configure</c>.</summary>
    Install = 5,

    /// <summary>Applying post-install telemetry and privacy optimizations.</summary>
    Optimize = 6,

    /// <summary>Verifying resulting Office Click-to-Run state.</summary>
    Verify = 7,

    /// <summary>Operation completed cleanly.</summary>
    Done = 8,

    /// <summary>Operation aborted due to an error.</summary>
    Failed = 9,

    /// <summary>Operation cancelled before completion.</summary>
    Cancelled = 10
}
