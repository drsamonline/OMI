using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Omi.Core.Configuration;

/// <summary>
/// Bidirectional serializer between <see cref="ConfigurationModel"/> and Microsoft ODT <c>configuration.xml</c>.
/// </summary>
public static class OdtXmlSerializer
{
    private const string OdtTrue = "TRUE";
    private const string OdtFalse = "FALSE";

    /// <summary>
    /// Serializes <paramref name="model"/> to canonical ODT <c>configuration.xml</c> text matching <c>plan.md §5.4</c>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="model"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when required configuration values are invalid.</exception>
    public static string Serialize(ConfigurationModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        string arch = ProductCatalog.NormalizeArch(model.Arch);
        string channel = ResolveOdtChannel(model.Channel);
        string configId = string.IsNullOrWhiteSpace(model.ConfigurationId) ? "omi-generated" : model.ConfigurationId.Trim();
        string displayLevel = string.IsNullOrWhiteSpace(model.DisplayLevel) ? "None" : model.DisplayLevel.Trim();
        string loggingLevel = string.IsNullOrWhiteSpace(model.LoggingLevel) ? "Standard" : model.LoggingLevel.Trim();
        string loggingPath = string.IsNullOrWhiteSpace(model.LoggingPath) ? @"%TEMP%\omi-odt" : model.LoggingPath.Trim();

        StringBuilder sb = new();
        sb.Append("<Configuration ID=\"").Append(EscapeAttr(configId)).Append("\">\n");

        if (model.RemoveAll)
        {
            sb.Append("  <Remove All=\"TRUE\" />\n");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(model.Product))
            {
                throw new ArgumentException("Product ID cannot be empty when generating an <Add> configuration.", nameof(model));
            }

            sb.Append("  <Add OfficeClientEdition=\"").Append(EscapeAttr(arch))
              .Append("\" Channel=\"").Append(EscapeAttr(channel)).Append("\"\n");
            sb.Append("       AllowCdnFallback=\"").Append(FormatBool(model.AllowCdnFallback))
              .Append("\" MigrateArch=\"").Append(FormatBool(model.MigrateArch)).Append('"');

            if (!string.IsNullOrWhiteSpace(model.SourcePath))
            {
                sb.Append(" SourcePath=\"").Append(EscapeAttr(model.SourcePath.Trim())).Append('"');
            }

            if (!string.IsNullOrWhiteSpace(model.TargetVersion))
            {
                sb.Append(" Version=\"").Append(EscapeAttr(model.TargetVersion.Trim())).Append('"');
            }

            sb.Append(">\n");
            sb.Append("    <Product ID=\"").Append(EscapeAttr(model.Product.Trim())).Append("\">\n");

            IReadOnlyList<string> languages = model.Languages.Count > 0
                ? model.Languages
                : [ProductCatalog.DefaultLanguage];

            string fallback = ResolveMatchOsFallback(model, languages);

            foreach (string rawLang in languages)
            {
                if (string.IsNullOrWhiteSpace(rawLang))
                {
                    continue;
                }

                string lang = rawLang.Trim();
                if (string.Equals(lang, ProductCatalog.MatchOsLanguage, StringComparison.OrdinalIgnoreCase))
                {
                    sb.Append("      <Language ID=\"MatchOS\" Fallback=\"")
                      .Append(EscapeAttr(fallback))
                      .Append("\" />\n");
                }
                else
                {
                    sb.Append("      <Language ID=\"").Append(EscapeAttr(lang)).Append("\" />\n");
                }
            }

            foreach (string rawExclude in model.ExcludeApps)
            {
                if (string.IsNullOrWhiteSpace(rawExclude))
                {
                    continue;
                }

                string exclude = ExcludeAppIds.Normalize(rawExclude);
                sb.Append("      <ExcludeApp ID=\"").Append(EscapeAttr(exclude)).Append("\" />\n");
            }

            sb.Append("    </Product>\n");
            sb.Append("  </Add>\n");
            if (model.RemoveMsi)
            {
                sb.Append("  <RemoveMSI />\n");
            }

            sb.Append("  <Updates Enabled=\"").Append(FormatBool(model.UpdatesEnabled))
              .Append("\" Channel=\"").Append(EscapeAttr(channel)).Append("\" />\n");
        }

        sb.Append("  <Display Level=\"").Append(EscapeAttr(displayLevel))
          .Append("\" AcceptEULA=\"").Append(FormatBool(model.AcceptEula)).Append("\" />\n");
        sb.Append("  <Logging Level=\"").Append(EscapeAttr(loggingLevel))
          .Append("\" Path=\"").Append(EscapeAttr(loggingPath)).Append("\" />\n");
        sb.Append("  <Property Name=\"SharedComputerLicensing\" Value=\"")
          .Append(model.SharedComputerLicensing ? "1" : "0").Append("\" />\n");
        sb.Append("  <Property Name=\"PinIconsToTaskbar\" Value=\"")
          .Append(FormatBool(model.PinIconsToTaskbar)).Append("\" />\n");
        sb.Append("  <Property Name=\"SCLCacheOverride\" Value=\"")
          .Append(model.SclCacheOverride ? "1" : "0").Append("\" />\n");

        if (model.ForceAppShutdown)
        {
            sb.Append("  <Property Name=\"FORCEAPPSHUTDOWN\" Value=\"TRUE\" />\n");
        }

        sb.Append("</Configuration>");
        return sb.ToString();
    }

    /// <summary>
    /// Deserializes ODT <c>configuration.xml</c> text back into a <see cref="ConfigurationModel"/>.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when <paramref name="xml"/> is null or whitespace.</exception>
    /// <exception cref="FormatException">Thrown when <paramref name="xml"/> is not valid ODT XML.</exception>
    public static ConfigurationModel Deserialize(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            throw new ArgumentException("ODT XML cannot be null or whitespace.", nameof(xml));
        }

        XDocument document;
        try
        {
            document = XDocument.Parse(xml, LoadOptions.None);
        }
        catch (XmlException ex)
        {
            throw new FormatException($"Invalid ODT XML: {ex.Message}", ex);
        }

        XElement? root = document.Root;
        if (root is null || !string.Equals(root.Name.LocalName, "Configuration", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("Root element must be <Configuration>.");
        }

        ConfigurationModel model = new()
        {
            ConfigurationId = (string?)root.Attribute("ID") ?? "omi-generated",
            Languages = []
        };

        XElement? removeElement = root.Element("Remove");
        if (removeElement is not null)
        {
            model.RemoveAll = ParseOdtBool((string?)removeElement.Attribute("All"), defaultValue: true);
        }

        XElement? addElement = root.Element("Add");
        if (addElement is not null)
        {
            string? edition = (string?)addElement.Attribute("OfficeClientEdition");
            if (!string.IsNullOrWhiteSpace(edition))
            {
                model.Arch = ProductCatalog.NormalizeArch(edition);
            }

            string? addChannel = (string?)addElement.Attribute("Channel");
            if (!string.IsNullOrWhiteSpace(addChannel))
            {
                model.Channel = ResolveOdtChannel(addChannel);
            }

            model.AllowCdnFallback = ParseOdtBool((string?)addElement.Attribute("AllowCdnFallback"), defaultValue: true);
            model.MigrateArch = ParseOdtBool((string?)addElement.Attribute("MigrateArch"), defaultValue: true);
            model.SourcePath = (string?)addElement.Attribute("SourcePath");
            model.TargetVersion = (string?)addElement.Attribute("Version");
            model.RemoveMsi = root.Element("RemoveMSI") is not null;

            XElement? productElement = addElement.Element("Product")
                ?? throw new FormatException("<Add> must contain a <Product> element.");

            model.Product = (string?)productElement.Attribute("ID")
                ?? throw new FormatException("<Product> must define an ID attribute.");

            foreach (XElement langElement in productElement.Elements("Language"))
            {
                string? langId = (string?)langElement.Attribute("ID");
                if (string.IsNullOrWhiteSpace(langId))
                {
                    continue;
                }

                model.Languages.Add(langId.Trim());
                if (string.Equals(langId.Trim(), ProductCatalog.MatchOsLanguage, StringComparison.OrdinalIgnoreCase))
                {
                    string? fallback = (string?)langElement.Attribute("Fallback");
                    if (!string.IsNullOrWhiteSpace(fallback))
                    {
                        model.MatchOsFallback = fallback.Trim();
                    }
                }
            }

            foreach (XElement excludeElement in productElement.Elements("ExcludeApp"))
            {
                string? excludeId = (string?)excludeElement.Attribute("ID");
                if (!string.IsNullOrWhiteSpace(excludeId))
                {
                    model.ExcludeApps.Add(ExcludeAppIds.Normalize(excludeId));
                }
            }
        }
        else if (!model.RemoveAll)
        {
            throw new FormatException("<Configuration> must contain either <Add> or <Remove>.");
        }

        XElement? updatesElement = root.Element("Updates");
        if (updatesElement is not null)
        {
            model.UpdatesEnabled = ParseOdtBool((string?)updatesElement.Attribute("Enabled"), defaultValue: true);
            string? updatesChannel = (string?)updatesElement.Attribute("Channel");
            if (!string.IsNullOrWhiteSpace(updatesChannel) && addElement is null)
            {
                model.Channel = ResolveOdtChannel(updatesChannel);
            }
        }

        XElement? displayElement = root.Element("Display");
        if (displayElement is not null)
        {
            model.DisplayLevel = (string?)displayElement.Attribute("Level") ?? "None";
            model.AcceptEula = ParseOdtBool((string?)displayElement.Attribute("AcceptEULA"), defaultValue: true);
        }

        XElement? loggingElement = root.Element("Logging");
        if (loggingElement is not null)
        {
            model.LoggingLevel = (string?)loggingElement.Attribute("Level") ?? "Standard";
            model.LoggingPath = (string?)loggingElement.Attribute("Path") ?? @"%TEMP%\omi-odt";
        }

        foreach (XElement prop in root.Elements("Property"))
        {
            string? name = (string?)prop.Attribute("Name");
            string? value = (string?)prop.Attribute("Value");
            if (string.IsNullOrWhiteSpace(name) || value is null)
            {
                continue;
            }

            if (string.Equals(name, "SharedComputerLicensing", StringComparison.OrdinalIgnoreCase))
            {
                model.SharedComputerLicensing = ParseOdtBool(value, defaultValue: false);
            }
            else if (string.Equals(name, "PinIconsToTaskbar", StringComparison.OrdinalIgnoreCase))
            {
                model.PinIconsToTaskbar = ParseOdtBool(value, defaultValue: false);
            }
            else if (string.Equals(name, "SCLCacheOverride", StringComparison.OrdinalIgnoreCase))
            {
                model.SclCacheOverride = ParseOdtBool(value, defaultValue: false);
            }
            else if (string.Equals(name, "FORCEAPPSHUTDOWN", StringComparison.OrdinalIgnoreCase))
            {
                model.ForceAppShutdown = ParseOdtBool(value, defaultValue: false);
            }
        }

        if (model.Languages.Count == 0 && !model.RemoveAll)
        {
            model.Languages.Add(ProductCatalog.DefaultLanguage);
        }

        return model;
    }

    private static string ResolveOdtChannel(string? channel)
    {
        if (string.IsNullOrWhiteSpace(channel))
        {
            throw new ArgumentException("Channel cannot be null or whitespace.", nameof(channel));
        }

        ChannelInfo? known = ProductCatalog.FindChannel(channel);
        return known is not null ? known.OdtValue : channel.Trim();
    }

    private static string ResolveMatchOsFallback(ConfigurationModel model, IReadOnlyList<string> languages)
    {
        if (!string.IsNullOrWhiteSpace(model.MatchOsFallback))
        {
            return model.MatchOsFallback.Trim();
        }

        foreach (string lang in languages)
        {
            if (!string.IsNullOrWhiteSpace(lang)
                && !string.Equals(lang.Trim(), ProductCatalog.MatchOsLanguage, StringComparison.OrdinalIgnoreCase))
            {
                return lang.Trim();
            }
        }

        return ProductCatalog.DefaultLanguage;
    }

    private static string EscapeAttr(string value)
    {
        return SecurityElement.Escape(value) ?? value;
    }

    private static string FormatBool(bool value) => value ? OdtTrue : OdtFalse;

    private static bool ParseOdtBool(string? value, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return value.Trim().ToUpperInvariant() switch
        {
            "TRUE" or "1" or "YES" => true,
            "FALSE" or "0" or "NO" => false,
            _ => defaultValue
        };
    }
}
