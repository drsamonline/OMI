using System.Globalization;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;

namespace Omi.Core.Services;

/// <summary>
/// Implements all pre-flight checks defined in <c>plan.md §5.9</c>: existing install detection,
/// architecture mismatch check, running Office process check, disk space, elevation, proxy, and CDN reachability.
/// </summary>
public sealed class PreflightService : IPreflightService
{
    /// <summary>Registry key storing Click-to-Run installation metadata.</summary>
    public const string ClickToRunConfigKey = @"HKLM\SOFTWARE\Microsoft\Office\ClickToRun\Configuration";

    /// <summary>Microsoft Office CDN endpoint probed during network pre-flight.</summary>
    public const string OfficeCdnProbeUrl = OdtService.OfficialOdtSetupUrl;

    private static readonly HashSet<string> WatchedOfficeProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "WINWORD",
        "EXCEL",
        "POWERPNT",
        "OUTLOOK",
        "ONENOTE",
        "MSACCESS",
        "MSPUB",
        "LYNC",
        "GROOVE",
        "TEAMS",
        "MS-TEAMS",
        "WINPROJ",
        "VISIO",
        "OfficeClickToRun"
    };

    private readonly IDetectService _detect;
    private readonly IEnvironmentProbe _environment;
    private readonly IOmiHttpClientFactory _httpClientFactory;
    private readonly ILogService _log;

    /// <summary>
    /// Initializes a new <see cref="PreflightService"/>.
    /// </summary>
    public PreflightService(
        IRegistryReader registry,
        IEnvironmentProbe environment,
        IOmiHttpClientFactory httpClientFactory,
        ILogService log)
        : this(new DetectService(registry), environment, httpClientFactory, log)
    {
    }

    /// <summary>
    /// Initializes a new <see cref="PreflightService"/> sharing an injected <see cref="IDetectService"/>.
    /// </summary>
    public PreflightService(
        IDetectService detect,
        IEnvironmentProbe environment,
        IOmiHttpClientFactory httpClientFactory,
        ILogService log)
    {
        ArgumentNullException.ThrowIfNull(detect);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(log);

        _detect = detect;
        _environment = environment;
        _httpClientFactory = httpClientFactory;
        _log = log;
    }

    /// <inheritdoc />
    public ExistingOfficeInstall DetectExistingInstall() => _detect.Detect();

    /// <inheritdoc />
    public async Task<PreflightReport> EvaluateAsync(
        PreflightRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        List<string> warnings = [];
        List<string> errors = [];

        ExistingOfficeInstall existing = DetectExistingInstall();
        bool archMismatch = false;
        if (existing.IsInstalled
            && !string.IsNullOrWhiteSpace(existing.Arch)
            && !string.IsNullOrWhiteSpace(request.TargetArch))
        {
            string? requestedArch = DetectService.TryNormalizeArch(request.TargetArch);
            if (requestedArch is not null && !string.Equals(existing.Arch, requestedArch, StringComparison.Ordinal))
            {
                archMismatch = true;
                warnings.Add(
                    $"Target architecture '{requestedArch}' differs from existing Click-to-Run install '{existing.Arch}'.");
            }
        }

        List<string> runningOffice = _environment.GetRunningProcessNames()
            .Where(name => WatchedOfficeProcesses.Contains(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (runningOffice.Count > 0)
        {
            string procList = string.Join(", ", runningOffice);
            if (request.BlockIfOfficeRunning)
            {
                errors.Add($"Close running Office processes before continuing: {procList}.");
            }
            else
            {
                warnings.Add($"Running Office processes detected: {procList}.");
            }
        }

        long? availableBytes = null;
        bool sufficientSpace = true;
        if (request.RequiredFreeBytes > 0)
        {
            string probePath = string.IsNullOrWhiteSpace(request.TargetDriveRoot)
                ? Path.GetTempPath()
                : request.TargetDriveRoot;

            availableBytes = _environment.GetAvailableFreeBytes(probePath);
            if (!availableBytes.HasValue || availableBytes.Value < request.RequiredFreeBytes)
            {
                sufficientSpace = false;
                errors.Add(
                    $"Insufficient disk space at '{probePath}': required {request.RequiredFreeBytes} bytes, available {availableBytes?.ToString(CultureInfo.InvariantCulture) ?? "unknown"} bytes.");
            }
        }

        bool isElevated = _environment.IsElevated();
        if (request.RequireElevation && !isElevated)
        {
            errors.Add("Administrator elevation is required for this operation.");
        }

        string? effectiveProxy = OmiHttpClientFactory.ResolveProxyUrl(request.ProxyUrl, _environment);
        bool? networkReachable = null;
        if (request.CheckNetwork)
        {
            networkReachable = await ProbeCdnAsync(effectiveProxy, cancellationToken).ConfigureAwait(false);
            if (networkReachable == false)
            {
                errors.Add("Microsoft Office CDN (officecdn.microsoft.com) is unreachable.");
            }
        }

        PreflightReport report = new(
            ExistingInstall: existing,
            ArchMismatch: archMismatch,
            RunningOfficeProcesses: runningOffice,
            AvailableDiskBytes: availableBytes,
            HasSufficientDiskSpace: sufficientSpace,
            IsElevated: isElevated,
            NetworkReachable: networkReachable,
            EffectiveProxyUrl: effectiveProxy,
            Warnings: warnings,
            Errors: errors);

        foreach (string warning in warnings)
        {
            _log.LogWarn($"Preflight warning: {warning}");
        }

        foreach (string error in errors)
        {
            _log.LogError($"Preflight error: {error}");
        }

        return report;
    }

    /// <inheritdoc />
    public async Task<OperationResult> RunAsync(
        PreflightRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        PreflightReport report = await EvaluateAsync(request, cancellationToken).ConfigureAwait(false);
        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["IsInstalled"] = report.ExistingInstall.IsInstalled.ToString(),
            ["ArchMismatch"] = report.ArchMismatch.ToString(),
            ["RunningOfficeProcesses"] = string.Join(",", report.RunningOfficeProcesses),
            ["HasSufficientDiskSpace"] = report.HasSufficientDiskSpace.ToString(),
            ["IsElevated"] = report.IsElevated.ToString()
        };

        if (report.AvailableDiskBytes.HasValue)
        {
            details["AvailableDiskBytes"] = report.AvailableDiskBytes.Value.ToString(CultureInfo.InvariantCulture);
        }

        if (report.NetworkReachable.HasValue)
        {
            details["NetworkReachable"] = report.NetworkReachable.Value.ToString();
        }

        if (!string.IsNullOrWhiteSpace(report.EffectiveProxyUrl))
        {
            details["EffectiveProxyUrl"] = report.EffectiveProxyUrl;
        }

        if (report.Errors.Count == 0)
        {
            return OperationResult.Ok("Pre-flight checks passed.", details);
        }

        ExitCode code = ExitCode.PreflightFailed;
        if (request.RequireElevation && !report.IsElevated)
        {
            code = ExitCode.ElevationRequired;
        }
        else if (report.NetworkReachable == false && report.RunningOfficeProcesses.Count == 0 && report.HasSufficientDiskSpace)
        {
            code = ExitCode.NetworkFailure;
        }

        return OperationResult.Fail(code, string.Join(" ", report.Errors), details);
    }

    private async Task<bool> ProbeCdnAsync(string? proxyUrl, CancellationToken cancellationToken)
    {
        try
        {
            using HttpClient client = _httpClientFactory.CreateClient(proxyUrl, TimeSpan.FromSeconds(15));
            using HttpRequestMessage head = new(HttpMethod.Head, new Uri(OfficeCdnProbeUrl, UriKind.Absolute));
            using HttpResponseMessage response = await client.SendAsync(
                head,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or UriFormatException)
        {
            _log.LogWarn($"CDN reachability probe failed: {ex.Message}");
            return false;
        }
    }
}
