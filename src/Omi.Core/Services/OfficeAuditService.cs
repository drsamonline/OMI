using System.Globalization;
using Omi.Core.Configuration;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;

namespace Omi.Core.Services;

/// <summary>
/// Performs deep Office environment auditing (C2R, legacy MSI remnants, telemetry drift, tasks, hosts, temp clutter)
/// and safe temporary/cache cleanup without touching Office binaries or product activation.
/// </summary>
public sealed class OfficeAuditService : IOfficeAuditService
{
    private const string UninstallKey64 = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string UninstallKey32 = @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
    private static readonly string[] UninstallKeys = [UninstallKey64, UninstallKey32];

    private readonly IDetectService _detect;
    private readonly IRegistryReader _registry;
    private readonly ISchtasksRunner _schtasks;
    private readonly IHostsFileStore _hosts;
    private readonly IEnvironmentProbe _environment;
    private readonly ILogService _log;
    private readonly string _tempRoot;
    private readonly string _toolsRoot;

    /// <summary>
    /// Initializes a new <see cref="OfficeAuditService"/>.
    /// </summary>
    public OfficeAuditService(
        IDetectService detect,
        IRegistryReader registry,
        ISchtasksRunner schtasks,
        IHostsFileStore hosts,
        IEnvironmentProbe environment,
        ILogService log,
        string? tempRoot = null,
        string? toolsRoot = null)
    {
        ArgumentNullException.ThrowIfNull(detect);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(schtasks);
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(log);

        _detect = detect;
        _registry = registry;
        _schtasks = schtasks;
        _hosts = hosts;
        _environment = environment;
        _log = log;
        _tempRoot = string.IsNullOrWhiteSpace(tempRoot) ? Path.GetTempPath() : Path.GetFullPath(tempRoot.Trim());
        _toolsRoot = string.IsNullOrWhiteSpace(toolsRoot) ? OmiPaths.GetLocalAppDataDirectory("tools") : Path.GetFullPath(toolsRoot.Trim());
    }

    /// <inheritdoc />
    public async Task<OfficeAuditReport> AuditAsync(CancellationToken cancellationToken = default)
    {
        ExistingOfficeInstall existing = _detect.Detect();
        IReadOnlyList<string> excluded = existing.IsInstalled ? _detect.GetExcludedApps() : [];
        HashSet<string> excludedSet = new(excluded, StringComparer.OrdinalIgnoreCase);
        List<string> installedApps = existing.IsInstalled
            ? ExcludeAppIds.All.Where(a => !excludedSet.Contains(a)).ToList()
            : [];

        List<string> legacyMsi = ScanLegacyMsiRemnants();
        List<string> runningProcesses = _environment.GetRunningProcessNames()
            .Where(p => p.Contains("OFFICE", StringComparison.OrdinalIgnoreCase)
                || p is "WINWORD" or "EXCEL" or "POWERPNT" or "OUTLOOK" or "ONENOTE" or "MSACCESS" or "MSPUB" or "WINPROJ" or "VISIO")
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        (int hardened, int total, IReadOnlyList<string> drifted) = TelemetryService.InspectRegistryDrift(_registry);

        int activeTasks = 0;
        foreach (string task in TelemetryService.ScheduledTaskNames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await _schtasks.TaskExistsAsync(task, cancellationToken).ConfigureAwait(false))
            {
                activeTasks++;
            }
        }

        string hostsContent = await _hosts.ReadAsync(cancellationToken).ConfigureAwait(false);
        bool hostsBlocked = hostsContent.Contains(TelemetryService.HostsBeginMarker, StringComparison.Ordinal);
        bool reapplyScheduled = await _schtasks.TaskExistsAsync(TelemetryService.ReapplyTaskName, cancellationToken)
            .ConfigureAwait(false);

        (long cleanableBytes, List<string> cleanablePaths) = MeasureCleanableFootprint();

        List<string> recommendations = [];
        if (drifted.Count > 0)
        {
            recommendations.Add($"Apply telemetry strip: {drifted.Count} of {total} Office privacy settings are not hardened.");
        }

        if (legacyMsi.Count > 0)
        {
            recommendations.Add($"Legacy MSI Office entries detected ({legacyMsi.Count}); enable <RemoveMSI /> before installing C2R.");
        }

        if (cleanableBytes > 0)
        {
            recommendations.Add($"Clean {OmiPaths.FormatByteSize(cleanableBytes)} of ODT/OMI temp clutter across {cleanablePaths.Count} path(s).");
        }

        if (!reapplyScheduled && existing.IsInstalled)
        {
            recommendations.Add("Enable monthly 'OMI Reapply Telemetry' task to guard against Office update resets.");
        }

        int score = CalculateScore(hardened, total, hostsBlocked, legacyMsi.Count, cleanableBytes);

        return new OfficeAuditReport(
            ExistingInstall: existing,
            InstalledApps: installedApps,
            ExcludedApps: excluded,
            LegacyMsiEntries: legacyMsi,
            RunningOfficeProcesses: runningProcesses,
            TelemetryHardenedCount: hardened,
            TelemetryTotalCount: total,
            DriftedTelemetryEntries: drifted,
            ActiveScheduledTasksCount: activeTasks,
            HostsBlockActive: hostsBlocked,
            ReapplyTaskScheduled: reapplyScheduled,
            CleanableBytes: cleanableBytes,
            CleanablePaths: cleanablePaths,
            PrivacyScore: score,
            Recommendations: recommendations);
    }

    /// <inheritdoc />
    public async Task<OperationResult> RunAuditAsync(CancellationToken cancellationToken = default)
    {
        OfficeAuditReport report = await AuditAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["IsInstalled"] = report.ExistingInstall.IsInstalled.ToString(),
            ["ProductReleaseIds"] = report.ExistingInstall.ProductReleaseIds ?? string.Empty,
            ["Channel"] = report.ExistingInstall.Channel ?? string.Empty,
            ["Version"] = report.ExistingInstall.Version ?? string.Empty,
            ["LegacyMsiCount"] = report.LegacyMsiEntries.Count.ToString(CultureInfo.InvariantCulture),
            ["TelemetryHardened"] = $"{report.TelemetryHardenedCount}/{report.TelemetryTotalCount}",
            ["HostsBlockActive"] = report.HostsBlockActive.ToString(),
            ["ReapplyTaskScheduled"] = report.ReapplyTaskScheduled.ToString(),
            ["CleanableBytes"] = report.CleanableBytes.ToString(CultureInfo.InvariantCulture),
            ["PrivacyScore"] = report.PrivacyScore.ToString(CultureInfo.InvariantCulture),
            ["Recommendations"] = string.Join(" | ", report.Recommendations)
        };

        _log.LogInfo($"Office audit completed: score={report.PrivacyScore}/100, telemetry={report.TelemetryHardenedCount}/{report.TelemetryTotalCount}, cleanable={report.CleanableBytes}B.");
        return OperationResult.Ok(
            $"Audit complete: privacy score {report.PrivacyScore}/100, {report.TelemetryHardenedCount}/{report.TelemetryTotalCount} hardened, {report.LegacyMsiEntries.Count} legacy MSI entries.",
            details);
    }

    /// <inheritdoc />
    public Task<OperationResult> CleanLeftoversAsync(
        bool includeOdtToolsCache = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        (long _, List<string> paths) = MeasureCleanableFootprint();
        if (includeOdtToolsCache)
        {
            string odtDir = Path.Combine(_toolsRoot, "odt");
            if (Directory.Exists(odtDir) && !paths.Contains(odtDir, StringComparer.OrdinalIgnoreCase))
            {
                paths.Add(odtDir);
            }
        }

        long bytesFreed = 0;
        int removedCount = 0;

        foreach (string path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            long size = MeasureDirectoryBytes(path);
            OmiPaths.TryDeleteDirectory(path);
            if (!Directory.Exists(path))
            {
                bytesFreed += size;
                removedCount++;
            }
        }

        _log.LogInfo($"Cleaned {removedCount} temp/cache folder(s), freed {bytesFreed} bytes.");
        return Task.FromResult(OperationResult.Ok(
            $"Cleaned {removedCount} folder(s) ({OmiPaths.FormatByteSize(bytesFreed)} freed).",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["RemovedFolders"] = removedCount.ToString(CultureInfo.InvariantCulture),
                ["BytesFreed"] = bytesFreed.ToString(CultureInfo.InvariantCulture)
            }));
    }

    private List<string> ScanLegacyMsiRemnants()
    {
        List<string> found = [];
        foreach (string rootKey in UninstallKeys)
        {
            foreach (string sub in _registry.GetSubKeyNames(rootKey))
            {
                bool looksLikeLegacyOfficeId = sub.StartsWith("Office14.", StringComparison.OrdinalIgnoreCase)
                    || sub.StartsWith("Office15.", StringComparison.OrdinalIgnoreCase)
                    || sub.StartsWith("Office16.", StringComparison.OrdinalIgnoreCase);

                if (!looksLikeLegacyOfficeId)
                {
                    continue;
                }

                string fullSub = $"{rootKey}\\{sub}";
                string? displayName = _registry.GetString(fullSub, "DisplayName");
                found.Add(string.IsNullOrWhiteSpace(displayName) ? sub : $"{displayName} ({sub})");
            }
        }

        return found
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private (long Bytes, List<string> Paths) MeasureCleanableFootprint()
    {
        List<string> paths = [];
        long totalBytes = 0;

        if (Directory.Exists(_tempRoot))
        {
            string odtLogDir = Path.Combine(_tempRoot, "omi-odt");
            if (Directory.Exists(odtLogDir))
            {
                paths.Add(odtLogDir);
                totalBytes += MeasureDirectoryBytes(odtLogDir);
            }

            foreach (string opDir in Directory.EnumerateDirectories(_tempRoot, "omi-op-*", SearchOption.TopDirectoryOnly))
            {
                paths.Add(opDir);
                totalBytes += MeasureDirectoryBytes(opDir);
            }
        }

        return (totalBytes, paths);
    }

    private static long MeasureDirectoryBytes(string path)
    {
        if (!Directory.Exists(path))
        {
            return 0;
        }

        long sum = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                sum += new FileInfo(file).Length;
            }
        }
        catch (IOException)
        {
            // Ignore transient/locked files while measuring.
        }
        catch (UnauthorizedAccessException)
        {
            // Ignore unreadable paths.
        }

        return sum;
    }

    private static int CalculateScore(
        int hardened,
        int total,
        bool hostsBlocked,
        int legacyMsiCount,
        long cleanableBytes)
    {
        int score = total > 0 ? (int)Math.Round(hardened * 80.0 / total) : 0;
        if (hostsBlocked)
        {
            score += 10;
        }

        if (legacyMsiCount == 0)
        {
            score += 5;
        }

        if (cleanableBytes == 0)
        {
            score += 5;
        }

        return Math.Clamp(score, 0, 100);
    }
}
