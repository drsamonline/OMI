using FluentAssertions;
using Omi.Core.Configuration;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class PresetServiceTests
{
    [Fact]
    public void ListPresetsReturnsFullBarebonesAndCustom()
    {
        IReadOnlyList<PresetInfo> presets = PresetService.ListPresets();

        presets.Select(p => p.Name).Should().Equal("full", "barebones", "custom");
    }

    [Fact]
    public void ExpandFullPresetExcludesOnlyBingAndTeamsByDefault()
    {
        ConfigurationModel model = PresetService.Expand("full");

        model.Product.Should().Be("O365ProPlusRetail");
        model.Channel.Should().Be("MonthlyEnterprise");
        model.Arch.Should().Be("64");
        model.Languages.Should().Equal("en-us", "MatchOS");
        model.ExcludeApps.Should().Equal("Bing", "Teams");
    }

    [Fact]
    public void ExpandBarebonesWithCustomCoreAppsExcludesEverythingElse()
    {
        ConfigurationModel model = PresetService.Expand(
            "barebones",
            product: "ProPlus2024Retail",
            channel: "Current",
            arch: "x86",
            languages: ["en-gb"],
            coreApps: ["word", "EXCEL"]);

        model.Product.Should().Be("ProPlus2024Retail");
        model.Channel.Should().Be("Current");
        model.Arch.Should().Be("32");
        model.Languages.Should().Equal("en-gb");
        model.ExcludeApps.Should().NotContain(ExcludeAppIds.Word);
        model.ExcludeApps.Should().NotContain(ExcludeAppIds.Excel);
        model.ExcludeApps.Should().HaveCount(ExcludeAppIds.All.Count - 2);
    }

    [Fact]
    public void ExpandCustomPresetUsesNormalizedExplicitExcludes()
    {
        ConfigurationModel model = PresetService.Expand(
            "CUSTOM",
            channel: "7983bac0-e531-40cf-be00-fd24fe66619c",
            customExcludeApps: ["teams", "Access", "teams"]);

        model.Channel.Should().Be("PerpetualVL2024");
        model.ExcludeApps.Should().Equal("Access", "Teams");
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown-preset")]
    public void ExpandInvalidPresetNameThrowsArgumentException(string presetName)
    {
        Action act = () => PresetService.Expand(presetName);
        act.Should().Throw<ArgumentException>();
    }
}
