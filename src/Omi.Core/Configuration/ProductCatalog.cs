using System.Collections.ObjectModel;

namespace Omi.Core.Configuration;

/// <summary>
/// Authoritative catalog of Office Click-to-Run product IDs, update channels, and channel GUIDs.
/// </summary>
public static class ProductCatalog
{
    /// <summary>Default Office product ID used by OMI.</summary>
    public const string DefaultProductId = "O365ProPlusRetail";

    /// <summary>Default Office update channel ODT value used by OMI.</summary>
    public const string DefaultChannel = "MonthlyEnterprise";

    /// <summary>Default Office architecture (<c>OfficeClientEdition</c>).</summary>
    public const string DefaultArch = "64";

    /// <summary>Default BCP-47 language tag.</summary>
    public const string DefaultLanguage = "en-us";

    /// <summary>Special ODT language token that tracks the Windows OS display language.</summary>
    public const string MatchOsLanguage = "MatchOS";

    /// <summary>Base Microsoft Office CDN prefix.</summary>
    public const string OfficeCdnPrefix = "http://officecdn.microsoft.com/pr/";

    /// <summary>
    /// All supported Office Click-to-Run products (includes every SKU from <c>plan.md §5.1</c> plus volume LTSC SKUs).
    /// </summary>
    public static IReadOnlyList<ProductInfo> Products { get; } = new ReadOnlyCollection<ProductInfo>(
        [
            new("O365ProPlusRetail", "Microsoft 365 Apps for enterprise", "Microsoft 365"),
            new("O365BusinessRetail", "Microsoft 365 Apps for business", "Microsoft 365"),
            new("O365HomePremRetail", "Microsoft 365 Family / Personal", "Microsoft 365"),
            new("O365SmallBusPremRetail", "Microsoft 365 Small Business", "Microsoft 365"),
            new("O365EduCloudRetail", "Microsoft 365 Education", "Microsoft 365"),

            new("ProPlus2024Retail", "Office Professional Plus 2024", "Office 2024"),
            new("ProPlus2021Retail", "Office Professional Plus 2021", "Office 2021"),
            new("ProPlus2019Retail", "Office Professional Plus 2019", "Office 2019"),
            new("ProPlus2016Retail", "Office Professional Plus 2016", "Office 2016"),

            new("Professional2024Retail", "Office Professional 2024", "Office 2024"),
            new("Professional2021Retail", "Office Professional 2021", "Office 2021"),
            new("Professional2019Retail", "Office Professional 2019", "Office 2019"),

            new("Standard2024Retail", "Office Standard 2024", "Office 2024"),
            new("Standard2021Retail", "Office Standard 2021", "Office 2021"),
            new("Standard2019Retail", "Office Standard 2019", "Office 2019"),

            new("ProPlus2024Volume", "Office LTSC Professional Plus 2024 (Volume)", "Office 2024 LTSC", IsVolume: true),
            new("ProPlus2021Volume", "Office LTSC Professional Plus 2021 (Volume)", "Office 2021 LTSC", IsVolume: true),
            new("ProPlus2019Volume", "Office Professional Plus 2019 (Volume)", "Office 2019 VL", IsVolume: true),
            new("Standard2024Volume", "Office LTSC Standard 2024 (Volume)", "Office 2024 LTSC", IsVolume: true),
            new("Standard2021Volume", "Office LTSC Standard 2021 (Volume)", "Office 2021 LTSC", IsVolume: true),
            new("Standard2019Volume", "Office Standard 2019 (Volume)", "Office 2019 VL", IsVolume: true),

            new("VisioPro2024Retail", "Visio Professional 2024", "Visio"),
            new("VisioPro2021Retail", "Visio Professional 2021", "Visio"),
            new("VisioPro2019Retail", "Visio Professional 2019", "Visio"),
            new("VisioStd2024Retail", "Visio Standard 2024", "Visio"),
            new("VisioStd2021Retail", "Visio Standard 2021", "Visio"),
            new("VisioStd2019Retail", "Visio Standard 2019", "Visio"),
            new("VisioPro2024Volume", "Visio LTSC Professional 2024 (Volume)", "Visio LTSC", IsVolume: true),
            new("VisioPro2021Volume", "Visio LTSC Professional 2021 (Volume)", "Visio LTSC", IsVolume: true),
            new("VisioPro2019Volume", "Visio Professional 2019 (Volume)", "Visio VL", IsVolume: true),
            new("VisioStd2024Volume", "Visio LTSC Standard 2024 (Volume)", "Visio LTSC", IsVolume: true),
            new("VisioStd2021Volume", "Visio LTSC Standard 2021 (Volume)", "Visio LTSC", IsVolume: true),
            new("VisioStd2019Volume", "Visio Standard 2019 (Volume)", "Visio VL", IsVolume: true),

            new("ProjectPro2024Retail", "Project Professional 2024", "Project"),
            new("ProjectPro2021Retail", "Project Professional 2021", "Project"),
            new("ProjectPro2019Retail", "Project Professional 2019", "Project"),
            new("ProjectStd2024Retail", "Project Standard 2024", "Project"),
            new("ProjectStd2021Retail", "Project Standard 2021", "Project"),
            new("ProjectStd2019Retail", "Project Standard 2019", "Project"),
            new("ProjectPro2024Volume", "Project Professional 2024 (Volume)", "Project LTSC", IsVolume: true),
            new("ProjectPro2021Volume", "Project Professional 2021 (Volume)", "Project LTSC", IsVolume: true),
            new("ProjectPro2019Volume", "Project Professional 2019 (Volume)", "Project VL", IsVolume: true),
            new("ProjectStd2024Volume", "Project Standard 2024 (Volume)", "Project LTSC", IsVolume: true),
            new("ProjectStd2021Volume", "Project Standard 2021 (Volume)", "Project LTSC", IsVolume: true),
            new("ProjectStd2019Volume", "Project Standard 2019 (Volume)", "Project VL", IsVolume: true)
        ]);

    /// <summary>
    /// All supported Click-to-Run update channels (the 6 authoritative <c>plan.md §5.2</c> entries plus
    /// PerpetualVL LTSC, Insiders LTSC, Dogfood, and Microsoft internal channels).
    /// </summary>
    public static IReadOnlyList<ChannelInfo> Channels { get; } = new ReadOnlyCollection<ChannelInfo>(
        [
            // Authoritative channels from plan.md §5.2 (values and GUIDs preserved verbatim)
            CreateChannel(
                id: "Current",
                odtValue: "Current",
                displayName: "Current",
                guid: "492350f6-3a01-4f97-b9c0-c7c6ddf67d60",
                category: ChannelCategory.Production,
                "Monthly", "Production::CC"),
            CreateChannel(
                id: "CurrentPreview",
                odtValue: "CurrentPreview",
                displayName: "Current Preview",
                guid: "64256afe-f5d9-4f86-8936-8840a6a4f5be",
                category: ChannelCategory.Preview,
                "FirstReleaseCurrent", "Targeted", "Insiders::CC"),
            CreateChannel(
                id: "MonthlyEnterprise",
                odtValue: "MonthlyEnterprise",
                displayName: "Monthly Enterprise",
                guid: "55336b82-a18d-4dd6-b5f6-9e5095c314a6",
                category: ChannelCategory.Production,
                "Production::MEC"),
            CreateChannel(
                id: "SemiAnnual",
                odtValue: "SemiAnnual",
                displayName: "Semi-Annual Enterprise",
                guid: "7ffbc6bf-bc32-4f92-8982-f9dd17fd3114",
                category: ChannelCategory.Production,
                "Deferred", "Broad", "Production::DC"),
            CreateChannel(
                id: "SemiAnnualPreview",
                odtValue: "SemiAnnualPreview",
                displayName: "Semi-Annual Enterprise (Preview)",
                guid: "b8f9b850-328d-4355-9145-c59439a0c4cf",
                category: ChannelCategory.Preview,
                "FirstReleaseDeferred", "Production::FRDC"),
            CreateChannel(
                id: "BetaChannel",
                odtValue: "BetaChannel",
                displayName: "Beta Channel",
                guid: "5440fd1f-7ec2-4511-a24d-29a1c5ce23eb",
                category: ChannelCategory.Preview,
                "InsiderFast", "5440fd1f-7ecb-4221-8110-145efaa6372f"),

            // Perpetual Volume Licensed (LTSC / Office 2019-2024) channels
            CreateChannel(
                id: "PerpetualVL2024",
                odtValue: "PerpetualVL2024",
                displayName: "Office LTSC 2024 Perpetual Enterprise",
                guid: "7983bac0-e531-40cf-be00-fd24fe66619c",
                category: ChannelCategory.PerpetualVL,
                "Production::LTSC2024", "LTSC2024"),
            CreateChannel(
                id: "PerpetualVL2021",
                odtValue: "PerpetualVL2021",
                displayName: "Office LTSC 2021 Perpetual Enterprise",
                guid: "5030841d-c919-4594-8d2d-84ae4f96e58e",
                category: ChannelCategory.PerpetualVL,
                "Production::LTSC2021", "LTSC2021"),
            CreateChannel(
                id: "PerpetualVL2019",
                odtValue: "PerpetualVL2019",
                displayName: "Office 2019 Perpetual Enterprise",
                guid: "f2e724c1-748f-4b47-8fb8-8e0d210e9208",
                category: ChannelCategory.PerpetualVL,
                "Production::LTSC", "LTSC2019"),

            // Insiders LTSC & DevMain CDN channel
            CreateChannel(
                id: "InsidersDevMain",
                odtValue: "BetaChannel",
                displayName: "Beta Channel (Insiders::DevMain CDN)",
                guid: "5440fd1f-7ecb-4221-8110-145efaa6372f",
                category: ChannelCategory.Preview,
                "Insiders::DevMain"),
            CreateChannel(
                id: "InsidersLTSC",
                odtValue: "InsidersLTSC",
                displayName: "Office LTSC Preview (Insiders::LTSC)",
                guid: "2e148de9-61c8-4051-b103-4af54baffbb4",
                category: ChannelCategory.Preview,
                "Insiders::LTSC"),

            // Dogfood channels
            CreateChannel(
                id: "DogfoodDevMain",
                odtValue: "DogfoodDevMain",
                displayName: "Dogfood DevMain",
                guid: "ea4a4090-de26-49d7-93c1-91bff9e53fc3",
                category: ChannelCategory.Dogfood,
                "Dogfood::DevMain"),
            CreateChannel(
                id: "DogfoodCC",
                odtValue: "DogfoodCC",
                displayName: "Dogfood Current",
                guid: "f3260cf1-a92c-4c75-b02e-d64c0a86a968",
                category: ChannelCategory.Dogfood,
                "Dogfood::CC"),
            CreateChannel(
                id: "DogfoodFRDC",
                odtValue: "DogfoodFRDC",
                displayName: "Dogfood Semi-Annual Preview",
                guid: "834504cc-dc55-4c6d-9e71-e024d0253f6d",
                category: ChannelCategory.Dogfood,
                "Dogfood::FRDC"),
            CreateChannel(
                id: "DogfoodDCEXT",
                odtValue: "DogfoodDCEXT",
                displayName: "Dogfood Semi-Annual Extended",
                guid: "c4a7726f-06ea-48e2-a13a-9d78849eb706",
                category: ChannelCategory.Dogfood,
                "Dogfood::DCEXT"),

            // Microsoft internal channels
            CreateChannel(
                id: "MicrosoftDevMain",
                odtValue: "MicrosoftDevMain",
                displayName: "Microsoft Internal DevMain",
                guid: "b61285dd-d9f7-41f2-9757-8f61cba4e9c8",
                category: ChannelCategory.Internal,
                "Microsoft::DevMain"),
            CreateChannel(
                id: "MicrosoftCC",
                odtValue: "MicrosoftCC",
                displayName: "Microsoft Internal Current",
                guid: "5462eee5-1e97-495b-9370-853cd873bb07",
                category: ChannelCategory.Internal,
                "Microsoft::CC"),
            CreateChannel(
                id: "MicrosoftFRDC",
                odtValue: "MicrosoftFRDC",
                displayName: "Microsoft Internal Semi-Annual Preview",
                guid: "9a3b7ff2-58ed-40fd-add5-1e5158059d1c",
                category: ChannelCategory.Internal,
                "Microsoft::FRDC"),
            CreateChannel(
                id: "MicrosoftDC",
                odtValue: "MicrosoftDC",
                displayName: "Microsoft Internal Semi-Annual",
                guid: "f4f024c8-d611-4748-a7e0-02b6e754c0fe",
                category: ChannelCategory.Internal,
                "Microsoft::DC"),
            CreateChannel(
                id: "MicrosoftLTSC2024",
                odtValue: "MicrosoftLTSC2024",
                displayName: "Microsoft Internal LTSC 2024",
                guid: "c02d8fe6-5242-4da8-972f-82ee55e00671",
                category: ChannelCategory.Internal,
                "Microsoft::LTSC2024"),
            CreateChannel(
                id: "MicrosoftLTSC2021",
                odtValue: "MicrosoftLTSC2021",
                displayName: "Microsoft Internal LTSC 2021",
                guid: "86752282-5841-4120-ac80-db03ae6b5fdb",
                category: ChannelCategory.Internal,
                "Microsoft::LTSC2021")
        ]);

    private static readonly Dictionary<string, ProductInfo> ProductsById =
        Products.ToDictionary(p => p.Id, p => p, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Looks up a product by its ODT <c>Product ID</c> (case-insensitive).
    /// </summary>
    public static ProductInfo? FindProduct(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return ProductsById.TryGetValue(id.Trim(), out ProductInfo? product) ? product : null;
    }

    /// <summary>
    /// Looks up a channel by its ID, ODT value, display name, GUID, or legacy alias (case-insensitive).
    /// </summary>
    public static ChannelInfo? FindChannel(string? nameOrGuid)
    {
        if (string.IsNullOrWhiteSpace(nameOrGuid))
        {
            return null;
        }

        string needle = nameOrGuid.Trim();
        if (needle.StartsWith("https://officecdn.microsoft.com/pr/", StringComparison.OrdinalIgnoreCase))
        {
            needle = string.Concat("http://officecdn.microsoft.com/pr/", needle.AsSpan("https://officecdn.microsoft.com/pr/".Length));
        }

        foreach (ChannelInfo channel in Channels)
        {
            if (string.Equals(channel.Id, needle, StringComparison.OrdinalIgnoreCase)
                || string.Equals(channel.OdtValue, needle, StringComparison.OrdinalIgnoreCase)
                || string.Equals(channel.DisplayName, needle, StringComparison.OrdinalIgnoreCase)
                || string.Equals(channel.UpdateChannelId, needle, StringComparison.OrdinalIgnoreCase)
                || string.Equals(channel.CdnBaseUrl, needle, StringComparison.OrdinalIgnoreCase))
            {
                return channel;
            }
        }

        foreach (ChannelInfo channel in Channels)
        {
            if (channel.Aliases.Any(alias => string.Equals(alias, needle, StringComparison.OrdinalIgnoreCase)))
            {
                return channel;
            }
        }

        return null;
    }

    /// <summary>
    /// Normalizes <c>x64</c>/<c>64</c> and <c>x86</c>/<c>32</c> into ODT <c>OfficeClientEdition</c> values (<c>"64"</c> or <c>"32"</c>).
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when <paramref name="arch"/> is not a supported architecture.</exception>
    public static string NormalizeArch(string? arch)
    {
        if (string.IsNullOrWhiteSpace(arch))
        {
            throw new ArgumentException("Architecture cannot be null or whitespace.", nameof(arch));
        }

        return arch.Trim().ToLowerInvariant() switch
        {
            "64" or "x64" or "amd64" => "64",
            "32" or "x86" => "32",
            _ => throw new ArgumentException($"Unsupported architecture '{arch}'. Expected '64'/'x64' or '32'/'x86'.", nameof(arch))
        };
    }

    private static ChannelInfo CreateChannel(
        string id,
        string odtValue,
        string displayName,
        string guid,
        ChannelCategory category,
        params string[] aliases)
    {
        return new ChannelInfo(
            Id: id,
            OdtValue: odtValue,
            DisplayName: displayName,
            UpdateChannelId: guid,
            CdnBaseUrl: OfficeCdnPrefix + guid,
            Category: category,
            Aliases: new ReadOnlyCollection<string>(aliases));
    }
}
