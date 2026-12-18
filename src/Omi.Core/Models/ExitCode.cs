namespace Omi.Core.Models;

/// <summary>
/// Standardized CLI and operation exit codes defined in <c>plan.md §7.3</c>.
/// </summary>
public enum ExitCode
{
    /// <summary>Operation completed successfully.</summary>
    Success = 0,

    /// <summary>Generic or unexpected failure.</summary>
    GenericFailure = 1,

    /// <summary>Invalid command-line arguments or configuration inputs.</summary>
    BadArgs = 2,

    /// <summary>Pre-flight check failed (for example, Office running or insufficient disk space).</summary>
    PreflightFailed = 3,

    /// <summary>Administrator elevation is required but was refused or blocked by <c>--no-elevate</c>.</summary>
    ElevationRequired = 4,

    /// <summary>Network or CDN communication failure.</summary>
    NetworkFailure = 5,

    /// <summary>Office Deployment Tool <c>setup.exe</c> returned a non-zero exit code.</summary>
    OdtFailed = 6,

    /// <summary>Telemetry or privacy strip was only partially applied.</summary>
    TelemetryPartial = 7,

    /// <summary>Post-operation verification did not match the requested state.</summary>
    VerificationMismatch = 8,

    /// <summary>No existing Click-to-Run Office installation was detected.</summary>
    OfficeNotInstalled = 10
}
