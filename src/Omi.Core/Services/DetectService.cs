using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.Native;

namespace Omi.Core.Services;

/// <summary>
/// Inspects <c>HKLM\SOFTWARE\Microsoft\Office\ClickToRun\Configuration</c> to report installed Office state.
/// </summary>
public sealed class DetectService : IDetectService
{
    private readonly IRegistryReader _registry;

    /// <summary>
    /// Initializes a new <see cref="DetectService"/>.
    /// </summary>
    public DetectService(IRegistryReader registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
    }

    /// <inheritdoc />
    public ExistingOfficeInstall Detect()
    {
        if (!_registry.KeyExists(PreflightService.ClickToRunConfigKey))
        {
            return new ExistingOfficeInstall(false, null, null, null, null, null, null);
        }

        string? releaseIds = _registry.GetString(PreflightService.ClickToRunConfigKey, "ProductReleaseIds");
        string? version = _registry.GetString(PreflightService.ClickToRunConfigKey, "VersionToReport");
        string? rawChannel = _registry.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannel");
        string? channelId = _registry.GetString(PreflightService.ClickToRunConfigKey, "UpdateChannelId");
        string? rawPlatform = _registry.GetString(PreflightService.ClickToRunConfigKey, "Platform");
        string? clientFolder = _registry.GetString(PreflightService.ClickToRunConfigKey, "ClientFolder");

        bool installed = !string.IsNullOrWhiteSpace(releaseIds) || !string.IsNullOrWhiteSpace(version);
        if (!installed)
        {
            return new ExistingOfficeInstall(false, null, null, null, null, null, null);
        }

        string? arch = TryNormalizeArch(rawPlatform);
        ChannelInfo? matchedChannel = ProductCatalog.FindChannel(channelId)
            ?? ProductCatalog.FindChannel(rawChannel);
        string? resolvedChannel = matchedChannel?.OdtValue ?? rawChannel;

        return new ExistingOfficeInstall(
            IsInstalled: true,
            ProductReleaseIds: releaseIds,
            Channel: resolvedChannel,
            UpdateChannelId: channelId,
            Arch: arch,
            Version: version,
            ClientFolder: clientFolder);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetExcludedApps(string? productId = null)
    {
        ExistingOfficeInstall existing = Detect();
        if (!existing.IsInstalled)
        {
            return [];
        }

        string? effectiveProduct = !string.IsNullOrWhiteSpace(productId)
            ? productId.Trim()
            : existing.ProductReleaseIds?
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault();

        string? rawExcluded = !string.IsNullOrWhiteSpace(effectiveProduct)
            ? _registry.GetString(PreflightService.ClickToRunConfigKey, $"{effectiveProduct}.ExcludedApps")
            : null;

        rawExcluded ??= _registry.GetString(PreflightService.ClickToRunConfigKey, "ExcludedApps");
        if (string.IsNullOrWhiteSpace(rawExcluded))
        {
            return [];
        }

        List<string> normalized = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (string token in rawExcluded.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (ExcludeAppIds.IsValid(token))
            {
                string canonical = ExcludeAppIds.Normalize(token);
                if (seen.Add(canonical))
                {
                    normalized.Add(canonical);
                }
            }
        }

        normalized.Sort(StringComparer.Ordinal);
        return normalized;
    }

    /// <inheritdoc />
    public OperationResult GetStatus()
    {
        ExistingOfficeInstall existing = Detect();
        if (!existing.IsInstalled)
        {
            return OperationResult.Fail(
                ExitCode.OfficeNotInstalled,
                "No Click-to-Run Office installation detected.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["IsInstalled"] = "False"
                });
        }

        IReadOnlyList<string> excluded = GetExcludedApps();
        HashSet<string> excludedSet = new(excluded, StringComparer.OrdinalIgnoreCase);
        List<string> installedApps = ExcludeAppIds.All
            .Where(app => !excludedSet.Contains(app))
            .ToList();

        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["IsInstalled"] = "True",
            ["ProductReleaseIds"] = existing.ProductReleaseIds ?? string.Empty,
            ["Channel"] = existing.Channel ?? string.Empty,
            ["UpdateChannelId"] = existing.UpdateChannelId ?? string.Empty,
            ["Arch"] = existing.Arch ?? string.Empty,
            ["Version"] = existing.Version ?? string.Empty,
            ["ClientFolder"] = existing.ClientFolder ?? string.Empty,
            ["InstalledApps"] = string.Join(",", installedApps),
            ["ExcludedApps"] = string.Join(",", excluded)
        };

        return OperationResult.Ok("Detected existing Click-to-Run Office installation.", details);
    }

    internal static string? TryNormalizeArch(string? rawArch)
    {
        if (string.IsNullOrWhiteSpace(rawArch))
        {
            return null;
        }

        return rawArch.Trim().ToLowerInvariant() switch
        {
            "64" or "x64" or "amd64" => "64",
            "32" or "x86" => "32",
            _ => null
        };
    }
}
