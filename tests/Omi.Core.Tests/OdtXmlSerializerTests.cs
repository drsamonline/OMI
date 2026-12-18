using FluentAssertions;
using Omi.Core.Configuration;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class OdtXmlSerializerTests
{
    private const string CanonicalPlanXml =
        "<Configuration ID=\"omi-generated\">\n" +
        "  <Add OfficeClientEdition=\"64\" Channel=\"MonthlyEnterprise\"\n" +
        "       AllowCdnFallback=\"TRUE\" MigrateArch=\"TRUE\">\n" +
        "    <Product ID=\"O365ProPlusRetail\">\n" +
        "      <Language ID=\"en-us\" />\n" +
        "      <Language ID=\"MatchOS\" Fallback=\"en-us\" />\n" +
        "      <ExcludeApp ID=\"Access\" />\n" +
        "      <ExcludeApp ID=\"Bing\" />\n" +
        "      <ExcludeApp ID=\"Groove\" />\n" +
        "      <ExcludeApp ID=\"Lync\" />\n" +
        "      <ExcludeApp ID=\"OneDrive\" />\n" +
        "      <ExcludeApp ID=\"Publisher\" />\n" +
        "      <ExcludeApp ID=\"Teams\" />\n" +
        "    </Product>\n" +
        "  </Add>\n" +
        "  <Updates Enabled=\"TRUE\" Channel=\"MonthlyEnterprise\" />\n" +
        "  <Display Level=\"None\" AcceptEULA=\"TRUE\" />\n" +
        "  <Logging Level=\"Standard\" Path=\"%TEMP%\\omi-odt\" />\n" +
        "  <Property Name=\"SharedComputerLicensing\" Value=\"0\" />\n" +
        "  <Property Name=\"PinIconsToTaskbar\" Value=\"FALSE\" />\n" +
        "  <Property Name=\"SCLCacheOverride\" Value=\"0\" />\n" +
        "</Configuration>";

    public static IEnumerable<object[]> AllProductChannelCombos()
    {
        foreach (ProductInfo product in ProductCatalog.Products)
        {
            foreach (ChannelInfo channel in ProductCatalog.Channels)
            {
                yield return [product.Id, channel.Id, channel.OdtValue];
            }
        }
    }

    [Fact]
    public void SerializeDefaultBarebonesPresetIsByteIdenticalToPlan54()
    {
        ConfigurationModel model = PresetService.Expand(PresetService.BarebonesPresetName);

        string xml = OdtXmlSerializer.Serialize(model);

        xml.Should().Be(CanonicalPlanXml);
    }

    [Fact]
    public void DeserializeCanonicalPlanXmlRoundTripsByteIdentically()
    {
        ConfigurationModel parsed = OdtXmlSerializer.Deserialize(CanonicalPlanXml);

        parsed.ConfigurationId.Should().Be("omi-generated");
        parsed.Product.Should().Be("O365ProPlusRetail");
        parsed.Arch.Should().Be("64");
        parsed.Channel.Should().Be("MonthlyEnterprise");
        parsed.Languages.Should().Equal("en-us", "MatchOS");
        parsed.MatchOsFallback.Should().Be("en-us");
        parsed.ExcludeApps.Should().Equal(
            "Access", "Bing", "Groove", "Lync", "OneDrive", "Publisher", "Teams");
        parsed.SharedComputerLicensing.Should().BeFalse();
        parsed.PinIconsToTaskbar.Should().BeFalse();
        parsed.SclCacheOverride.Should().BeFalse();

        string reserialized = OdtXmlSerializer.Serialize(parsed);
        reserialized.Should().Be(CanonicalPlanXml);
    }

    [Theory]
    [MemberData(nameof(AllProductChannelCombos))]
    public void SerializeAndDeserializeAllProductChannelCombosRoundTripsCleanly(
        string productId,
        string channelId,
        string expectedOdtChannel)
    {
        ConfigurationModel model = new()
        {
            Product = productId,
            Channel = channelId,
            Arch = "x86",
            Languages = ["fr-fr", "MatchOS"],
            MatchOsFallback = "fr-fr",
            ExcludeApps = [ExcludeAppIds.Bing, ExcludeAppIds.Teams],
            SharedComputerLicensing = true,
            PinIconsToTaskbar = true,
            SclCacheOverride = true
        };

        string xml = OdtXmlSerializer.Serialize(model);
        ConfigurationModel roundTripped = OdtXmlSerializer.Deserialize(xml);

        roundTripped.Product.Should().Be(productId);
        roundTripped.Channel.Should().Be(expectedOdtChannel);
        roundTripped.Arch.Should().Be("32");
        roundTripped.Languages.Should().Equal("fr-fr", "MatchOS");
        roundTripped.MatchOsFallback.Should().Be("fr-fr");
        roundTripped.ExcludeApps.Should().Equal(ExcludeAppIds.Bing, ExcludeAppIds.Teams);
        roundTripped.SharedComputerLicensing.Should().BeTrue();
        roundTripped.PinIconsToTaskbar.Should().BeTrue();
        roundTripped.SclCacheOverride.Should().BeTrue();

        OdtXmlSerializer.Serialize(roundTripped).Should().Be(xml);
    }

    [Fact]
    public void SerializeWithSourcePathAndForceShutdownEscapesAndRoundTrips()
    {
        ConfigurationModel model = new()
        {
            SourcePath = @"D:\Cache\Office & Tools",
            ForceAppShutdown = true,
            UpdatesEnabled = false,
            AllowCdnFallback = false,
            MigrateArch = false,
            DisplayLevel = "Full",
            AcceptEula = false,
            LoggingLevel = "Off"
        };

        string xml = OdtXmlSerializer.Serialize(model);
        xml.Should().Contain("SourcePath=\"D:\\Cache\\Office &amp; Tools\"");
        xml.Should().Contain("<Property Name=\"FORCEAPPSHUTDOWN\" Value=\"TRUE\" />");

        ConfigurationModel roundTripped = OdtXmlSerializer.Deserialize(xml);
        roundTripped.SourcePath.Should().Be(@"D:\Cache\Office & Tools");
        roundTripped.ForceAppShutdown.Should().BeTrue();
        roundTripped.UpdatesEnabled.Should().BeFalse();
        roundTripped.AllowCdnFallback.Should().BeFalse();
        roundTripped.MigrateArch.Should().BeFalse();
        roundTripped.DisplayLevel.Should().Be("Full");
        roundTripped.AcceptEula.Should().BeFalse();
        roundTripped.LoggingLevel.Should().Be("Off");
    }

    [Fact]
    public void SerializeRemoveAllEmitsRemoveElementAndRoundTrips()
    {
        ConfigurationModel model = new()
        {
            RemoveAll = true,
            ForceAppShutdown = true
        };

        string xml = OdtXmlSerializer.Serialize(model);
        xml.Should().Contain("<Remove All=\"TRUE\" />");
        xml.Should().NotContain("<Add");

        ConfigurationModel roundTripped = OdtXmlSerializer.Deserialize(xml);
        roundTripped.RemoveAll.Should().BeTrue();
        roundTripped.ForceAppShutdown.Should().BeTrue();
    }

    [Fact]
    public void SerializeWithRemoveMsiAndTargetVersionRoundTripsCleanly()
    {
        ConfigurationModel model = new()
        {
            RemoveMsi = true,
            TargetVersion = "16.0.17928.20156"
        };

        string xml = OdtXmlSerializer.Serialize(model);
        xml.Should().Contain("Version=\"16.0.17928.20156\"");
        xml.Should().Contain("  <RemoveMSI />\n");

        ConfigurationModel roundTripped = OdtXmlSerializer.Deserialize(xml);
        roundTripped.RemoveMsi.Should().BeTrue();
        roundTripped.TargetVersion.Should().Be("16.0.17928.20156");
    }

    [Fact]
    public void SerializeNullOrInvalidInputsThrowExpectedExceptions()
    {
#pragma warning disable CS8625 // Intentionally passing null to verify ArgumentNullException guard.
        Action nullModel = () => OdtXmlSerializer.Serialize(null);
#pragma warning restore CS8625
        nullModel.Should().Throw<ArgumentNullException>();

        Action emptyProduct = () => OdtXmlSerializer.Serialize(new ConfigurationModel { Product = "" });
        emptyProduct.Should().Throw<ArgumentException>();

        Action emptyChannel = () => OdtXmlSerializer.Serialize(new ConfigurationModel { Channel = " " });
        emptyChannel.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void DeserializeWhitespaceThrowsArgumentException(string xml)
    {
        Action act = () => OdtXmlSerializer.Deserialize(xml);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("<not-xml")]
    [InlineData("<WrongRoot />")]
    [InlineData("<Configuration ID=\"x\" />")]
    [InlineData("<Configuration><Add /></Configuration>")]
    [InlineData("<Configuration><Add><Product /></Add></Configuration>")]
    public void DeserializeInvalidStructureThrowsFormatException(string xml)
    {
        Action act = () => OdtXmlSerializer.Deserialize(xml);
        act.Should().Throw<FormatException>();
    }
}
