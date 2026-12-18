using System.Collections.ObjectModel;
using Omi.Core.Configuration;

namespace Omi.Core.Services;

/// <summary>
/// Expands named installation presets (<c>full</c>, <c>barebones</c>, <c>custom</c>) into
/// deterministic <see cref="ConfigurationModel"/> instances per <c>plan.md §5.3</c>.
/// </summary>
public sealed class PresetService
{
    /// <summary>Canonical name of the full-suite preset.</summary>
    public const string FullPresetName = "full";

    /// <summary>Canonical name of the barebones preset.</summary>
    public const string BarebonesPresetName = "barebones";

    /// <summary>Canonical name of the custom preset.</summary>
    public const string CustomPresetName = "custom";

    private static readonly IReadOnlyList<string> FullDefaultExcludes =
        new ReadOnlyCollection<string>([ExcludeAppIds.Bing, ExcludeAppIds.Teams]);

    private static readonly IReadOnlyList<string> BarebonesDefaultCoreApps =
        new ReadOnlyCollection<string>(
            [
                ExcludeAppIds.Excel,
                ExcludeAppIds.OneNote,
                ExcludeAppIds.Outlook,
                ExcludeAppIds.PowerPoint,
                ExcludeAppIds.Word
            ]);

    private static readonly IReadOnlyList<string> BarebonesDefaultExcludes =
        new ReadOnlyCollection<string>(
            [
                ExcludeAppIds.Access,
                ExcludeAppIds.Bing,
                ExcludeAppIds.Groove,
                ExcludeAppIds.Lync,
                ExcludeAppIds.OneDrive,
                ExcludeAppIds.Publisher,
                ExcludeAppIds.Teams
            ]);

    private static readonly IReadOnlyList<PresetInfo> BuiltInPresets = new ReadOnlyCollection<PresetInfo>(
        [
            new(
                FullPresetName,
                "Full Suite",
                "Installs the full Office suite while optionally excluding Bing and Teams.",
                FullDefaultExcludes),
            new(
                BarebonesPresetName,
                "Barebones",
                "Installs only selected core apps (Word, Excel, PowerPoint, OneNote, Outlook by default) and excludes the rest.",
                BarebonesDefaultExcludes),
            new(
                CustomPresetName,
                "Custom",
                "Uses an explicit user-supplied ExcludeApp list.",
                Array.Empty<string>())
        ]);

    /// <summary>
    /// Returns metadata for all built-in presets.
    /// </summary>
    public static IReadOnlyList<PresetInfo> ListPresets() => BuiltInPresets;

    /// <summary>
    /// Expands <paramref name="presetName"/> (<c>full</c>, <c>barebones</c>, or <c>custom</c>) into a <see cref="ConfigurationModel"/>.
    /// </summary>
    /// <param name="presetName">Preset name (case-insensitive).</param>
    /// <param name="product">Optional Office product ID; defaults to <see cref="ProductCatalog.DefaultProductId"/>.</param>
    /// <param name="channel">Optional channel name or GUID; defaults to <see cref="ProductCatalog.DefaultChannel"/>.</param>
    /// <param name="arch">Optional architecture (<c>64</c>/<c>x64</c> or <c>32</c>/<c>x86</c>); defaults to <c>64</c>.</param>
    /// <param name="languages">Optional language list; defaults to <c>["en-us", "MatchOS"]</c>.</param>
    /// <param name="coreApps">For <c>barebones</c>, the apps to keep installed; if omitted, uses Word/Excel/PowerPoint/OneNote/Outlook.</param>
    /// <param name="customExcludeApps">For <c>custom</c> (or explicit <c>full</c> overrides), exact <c>ExcludeApp</c> IDs to exclude.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="presetName"/> or any option is invalid.</exception>
    public static ConfigurationModel Expand(
        string presetName,
        string? product = null,
        string? channel = null,
        string? arch = null,
        IReadOnlyList<string>? languages = null,
        IReadOnlyList<string>? coreApps = null,
        IReadOnlyList<string>? customExcludeApps = null)
    {
        if (string.IsNullOrWhiteSpace(presetName))
        {
            throw new ArgumentException("Preset name cannot be null or whitespace.", nameof(presetName));
        }

        string resolvedProduct = ResolveProduct(product);
        string resolvedChannel = ResolveChannel(channel);
        string resolvedArch = string.IsNullOrWhiteSpace(arch)
            ? ProductCatalog.DefaultArch
            : ProductCatalog.NormalizeArch(arch);

        List<string> resolvedLanguages = languages is { Count: > 0 }
            ? languages.Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()).ToList()
            : [ProductCatalog.DefaultLanguage, ProductCatalog.MatchOsLanguage];

        if (resolvedLanguages.Count == 0)
        {
            resolvedLanguages.Add(ProductCatalog.DefaultLanguage);
        }

        string? fallback = resolvedLanguages.FirstOrDefault(
            l => !string.Equals(l, ProductCatalog.MatchOsLanguage, StringComparison.OrdinalIgnoreCase))
            ?? ProductCatalog.DefaultLanguage;

        List<string> excludes = presetName.Trim().ToLowerInvariant() switch
        {
            FullPresetName => BuildFullExcludes(customExcludeApps),
            BarebonesPresetName => BuildBarebonesExcludes(coreApps),
            CustomPresetName => BuildCustomExcludes(customExcludeApps),
            _ => throw new ArgumentException($"Unknown preset '{presetName}'. Expected 'full', 'barebones', or 'custom'.", nameof(presetName))
        };

        ConfigurationModel model = new()
        {
            Product = resolvedProduct,
            Channel = resolvedChannel,
            Arch = resolvedArch,
            MatchOsFallback = fallback,
            SharedComputerLicensing = false,
            PinIconsToTaskbar = false,
            SclCacheOverride = false
        };

        model.Languages.Clear();
        model.Languages.AddRange(resolvedLanguages);
        model.ExcludeApps.AddRange(excludes);
        return model;
    }

    private static string ResolveProduct(string? product)
    {
        if (string.IsNullOrWhiteSpace(product))
        {
            return ProductCatalog.DefaultProductId;
        }

        ProductInfo? found = ProductCatalog.FindProduct(product);
        return found is not null ? found.Id : product.Trim();
    }

    private static string ResolveChannel(string? channel)
    {
        if (string.IsNullOrWhiteSpace(channel))
        {
            return ProductCatalog.DefaultChannel;
        }

        ChannelInfo? found = ProductCatalog.FindChannel(channel);
        return found is not null ? found.OdtValue : channel.Trim();
    }

    private static List<string> BuildFullExcludes(IReadOnlyList<string>? customExcludeApps)
    {
        if (customExcludeApps is null)
        {
            return [.. FullDefaultExcludes];
        }

        return NormalizeExcludeList(customExcludeApps);
    }

    private static List<string> BuildBarebonesExcludes(IReadOnlyList<string>? coreApps)
    {
        IReadOnlyList<string> keepApps = coreApps is { Count: > 0 }
            ? NormalizeExcludeList(coreApps)
            : BarebonesDefaultCoreApps;

        HashSet<string> keepSet = new(keepApps, StringComparer.OrdinalIgnoreCase);

        return ExcludeAppIds.All
            .Where(id => !keepSet.Contains(id))
            .ToList();
    }

    private static List<string> BuildCustomExcludes(IReadOnlyList<string>? customExcludeApps)
    {
        if (customExcludeApps is null)
        {
            return [];
        }

        return NormalizeExcludeList(customExcludeApps);
    }

    private static List<string> NormalizeExcludeList(IEnumerable<string> rawIds)
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        List<string> result = [];

        foreach (string rawId in rawIds)
        {
            string normalized = ExcludeAppIds.Normalize(rawId);
            if (seen.Add(normalized))
            {
                result.Add(normalized);
            }
        }

        result.Sort(StringComparer.Ordinal);
        return result;
    }
}
