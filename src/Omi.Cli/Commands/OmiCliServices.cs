using Omi.Core.Logging;
using Omi.Core.Native;
using Omi.Core.Services;
using Omi.Core.StateMachine;

namespace Omi.Cli.Commands;

/// <summary>
/// Service dependency container injected into CLI command handlers for production and testing.
/// </summary>
public sealed record OmiCliServices(
    IDetectService Detect,
    IPreflightService Preflight,
    IDownloadService Download,
    IOdtService Odt,
    IInstallService Install,
    ITelemetryService Telemetry,
    IChannelService Channel,
    IModifyService Modify,
    IElevationHelper Elevation,
    ILogService Log,
    IOfficeAuditService? AuditService = null) : IDisposable
{
    /// <summary>
    /// Resolves the active <see cref="IOfficeAuditService"/> (or falls back if omitted in unit mocks).
    /// </summary>
    public IOfficeAuditService Audit => AuditService ?? throw new InvalidOperationException("AuditService not configured.");

    /// <inheritdoc />
    public void Dispose()
    {
        if (Download is IDisposable disposableDownload)
        {
            disposableDownload.Dispose();
        }

        if (Log is IDisposable disposableLog)
        {
            disposableLog.Dispose();
        }
    }

    /// <summary>
    /// Creates the default production service graph backed by Windows OS adapters.
    /// </summary>
    public static OmiCliServices CreateDefault(string? logDirectory = null)
    {
        LogService log = new("cli", logDirectory);
        ProcessRunner processRunner = new();
        WindowsRegistryReader regReader = new();
        WindowsRegistryWriter regWriter = new();
        WindowsEnvironmentProbe envProbe = new();
        OmiHttpClientFactory httpFactory = new();
        SchtasksInterop schtasks = new(processRunner);
        WindowsHostsFileStore hosts = new();
        CheckpointStore checkpoints = new();

        DetectService detect = new(regReader);
        PreflightService preflight = new(detect, envProbe, httpFactory, log);
        DownloadService download = new(httpFactory, log);
        OdtService odt = new(processRunner, httpFactory, log);
        TelemetryService telemetry = new(regWriter, schtasks, hosts, log);
        InstallService install = new(preflight, download, odt, checkpoints, log, telemetry);
        ChannelService channel = new(regReader, regWriter, envProbe, processRunner, detect, log);
        ModifyService modify = new(detect, preflight, odt, channel, checkpoints, log, telemetry);
        OfficeAuditService audit = new(detect, regReader, schtasks, hosts, envProbe, log);
        ElevationHelper elevation = new();

        return new OmiCliServices(
            Detect: detect,
            Preflight: preflight,
            Download: download,
            Odt: odt,
            Install: install,
            Telemetry: telemetry,
            Channel: channel,
            Modify: modify,
            Elevation: elevation,
            Log: log,
            AuditService: audit);
    }
}
