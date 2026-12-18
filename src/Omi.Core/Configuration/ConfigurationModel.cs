namespace Omi.Core.Configuration;

/// <summary>
/// Declarative configuration model mapped 1:1 to an Office Deployment Tool <c>configuration.xml</c>.
/// </summary>
public sealed class ConfigurationModel
{
    /// <summary>Root <c>&lt;Configuration ID="..."&gt;</c> identifier.</summary>
    public string ConfigurationId { get; set; } = "omi-generated";

    /// <summary>Primary ODT <c>Product ID</c> (for example, <c>O365ProPlusRetail</c>).</summary>
    public string Product { get; set; } = ProductCatalog.DefaultProductId;

    /// <summary>Target Office architecture (<c>"64"</c> or <c>"32"</c>).</summary>
    public string Arch { get; set; } = ProductCatalog.DefaultArch;

    /// <summary>Ordered BCP-47 language tags and/or <c>MatchOS</c>.</summary>
    public List<string> Languages { get; set; } = [ProductCatalog.DefaultLanguage, ProductCatalog.MatchOsLanguage];

    /// <summary>Optional fallback language used on <c>&lt;Language ID="MatchOS" Fallback="..." /&gt;</c>.</summary>
    public string? MatchOsFallback { get; set; } = ProductCatalog.DefaultLanguage;

    /// <summary>ODT update channel value (for example, <c>MonthlyEnterprise</c>).</summary>
    public string Channel { get; set; } = ProductCatalog.DefaultChannel;

    /// <summary>ODT <c>ExcludeApp ID</c> values to omit from installation.</summary>
    public List<string> ExcludeApps { get; set; } = [];

    /// <summary>Optional local/UNC source cache path for offline installation.</summary>
    public string? SourcePath { get; set; }

    /// <summary>Whether ODT may fall back to the Microsoft CDN if a local source misses a language.</summary>
    public bool AllowCdnFallback { get; set; } = true;

    /// <summary>Whether ODT migrates existing 32-bit/64-bit installs to <see cref="Arch"/>.</summary>
    public bool MigrateArch { get; set; } = true;

    /// <summary>Whether Click-to-Run automatic updates are enabled.</summary>
    public bool UpdatesEnabled { get; set; } = true;

    /// <summary>ODT <c>Display Level</c> (<c>"None"</c> or <c>"Full"</c>).</summary>
    public string DisplayLevel { get; set; } = "None";

    /// <summary>Whether EULA acceptance is automated.</summary>
    public bool AcceptEula { get; set; } = true;

    /// <summary>ODT logging verbosity (<c>"Off"</c> or <c>"Standard"</c>).</summary>
    public string LoggingLevel { get; set; } = "Standard";

    /// <summary>ODT log output directory.</summary>
    public string LoggingPath { get; set; } = @"%TEMP%\omi-odt";

    /// <summary>ODT <c>SharedComputerLicensing</c> property (<c>1</c> or <c>0</c>).</summary>
    public bool SharedComputerLicensing { get; set; }

    /// <summary>ODT <c>PinIconsToTaskbar</c> property (<c>TRUE</c> or <c>FALSE</c>).</summary>
    public bool PinIconsToTaskbar { get; set; }

    /// <summary>ODT <c>SCLCacheOverride</c> property (<c>1</c> or <c>0</c>).</summary>
    public bool SclCacheOverride { get; set; }

    /// <summary>Whether to emit <c>&lt;Remove All="TRUE" /&gt;</c> instead of <c>&lt;Add&gt;</c>.</summary>
    public bool RemoveAll { get; set; }

    /// <summary>Whether to emit <c>&lt;RemoveMSI /&gt;</c> to remove legacy MSI-based Office installations before C2R install.</summary>
    public bool RemoveMsi { get; set; }

    /// <summary>Optional specific ODT build version pin (<c>Version="16.0.xxxx.yyyy"</c>).</summary>
    public string? TargetVersion { get; set; }

    /// <summary>Whether to force-close running Office processes during ODT execution.</summary>
    public bool ForceAppShutdown { get; set; }
}
