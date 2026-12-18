using FluentAssertions;
using Omi.Core.Configuration;

namespace Omi.Core.Tests;

public sealed class ProductCatalogTests
{
    [Theory]
    [InlineData("O365ProPlusRetail")]
    [InlineData("O365BusinessRetail")]
    [InlineData("ProPlus2024Retail")]
    [InlineData("ProPlus2021Retail")]
    [InlineData("ProPlus2019Retail")]
    [InlineData("ProPlus2016Retail")]
    [InlineData("Professional2024Retail")]
    [InlineData("Professional2021Retail")]
    [InlineData("Professional2019Retail")]
    [InlineData("Standard2024Retail")]
    [InlineData("Standard2021Retail")]
    [InlineData("Standard2019Retail")]
    [InlineData("VisioPro2024Retail")]
    [InlineData("VisioPro2021Retail")]
    [InlineData("VisioPro2019Retail")]
    [InlineData("VisioStd2024Retail")]
    [InlineData("VisioStd2021Retail")]
    [InlineData("VisioStd2019Retail")]
    [InlineData("ProjectPro2024Retail")]
    [InlineData("ProjectPro2021Retail")]
    [InlineData("ProjectPro2019Retail")]
    [InlineData("ProjectStd2024Retail")]
    [InlineData("ProjectStd2021Retail")]
    [InlineData("ProjectStd2019Retail")]
    public void FindProductContainsAllPlan51Products(string productId)
    {
        ProductCatalog.FindProduct(productId.ToLowerInvariant()).Should().NotBeNull()
            .And.Subject.As<ProductInfo>().Id.Should().Be(productId);
    }

    [Theory]
    [InlineData("Current", "492350f6-3a01-4f97-b9c0-c7c6ddf67d60")]
    [InlineData("CurrentPreview", "64256afe-f5d9-4f86-8936-8840a6a4f5be")]
    [InlineData("MonthlyEnterprise", "55336b82-a18d-4dd6-b5f6-9e5095c314a6")]
    [InlineData("SemiAnnual", "7ffbc6bf-bc32-4f92-8982-f9dd17fd3114")]
    [InlineData("SemiAnnualPreview", "b8f9b850-328d-4355-9145-c59439a0c4cf")]
    [InlineData("BetaChannel", "5440fd1f-7ec2-4511-a24d-29a1c5ce23eb")]
    [InlineData("PerpetualVL2024", "7983bac0-e531-40cf-be00-fd24fe66619c")]
    [InlineData("PerpetualVL2021", "5030841d-c919-4594-8d2d-84ae4f96e58e")]
    [InlineData("PerpetualVL2019", "f2e724c1-748f-4b47-8fb8-8e0d210e9208")]
    [InlineData("DogfoodDevMain", "ea4a4090-de26-49d7-93c1-91bff9e53fc3")]
    public void FindChannelResolvesExactChannelAndGuid(string odtChannel, string expectedGuid)
    {
        ChannelInfo? byName = ProductCatalog.FindChannel(odtChannel);
        ChannelInfo? byGuid = ProductCatalog.FindChannel(expectedGuid);
        ChannelInfo? byCdnHttp = ProductCatalog.FindChannel($"http://officecdn.microsoft.com/pr/{expectedGuid}");
        ChannelInfo? byCdnHttps = ProductCatalog.FindChannel($"https://officecdn.microsoft.com/pr/{expectedGuid}");

        byName.Should().NotBeNull();
        Assert.NotNull(byName);
        byName.OdtValue.Should().Be(odtChannel);
        byName.UpdateChannelId.Should().Be(expectedGuid);
        byName.CdnBaseUrl.Should().Be($"http://officecdn.microsoft.com/pr/{expectedGuid}");
        byGuid.Should().Be(byName);
        byCdnHttp.Should().Be(byName);
        byCdnHttps.Should().Be(byName);
    }

    [Fact]
    public void ChannelsHaveUniqueIdsAndValidGuids()
    {
        ProductCatalog.Channels.Should().HaveCountGreaterThanOrEqualTo(20);
        ProductCatalog.Channels.Select(c => c.Id).Should().OnlyHaveUniqueItems();
        ProductCatalog.Channels.Select(c => c.UpdateChannelId).Should().OnlyHaveUniqueItems();

        foreach (ChannelInfo channel in ProductCatalog.Channels)
        {
            Guid.TryParse(channel.UpdateChannelId, out _).Should().BeTrue($"channel {channel.Id} must have a valid GUID");
        }
    }

    [Fact]
    public void ExcludeAppIdsContainsAll12CanonicalIds()
    {
        ExcludeAppIds.All.Should().Equal(
            "Access", "Bing", "Excel", "Groove", "Lync", "OneDrive",
            "OneNote", "Outlook", "PowerPoint", "Publisher", "Teams", "Word");

        ExcludeAppIds.IsValid("powerpoint").Should().BeTrue();
        ExcludeAppIds.IsValid("unknown").Should().BeFalse();
        ExcludeAppIds.Normalize("onedrive").Should().Be("OneDrive");
    }

    [Theory]
    [InlineData("64", "64")]
    [InlineData("x64", "64")]
    [InlineData("amd64", "64")]
    [InlineData("32", "32")]
    [InlineData("x86", "32")]
    public void NormalizeArchValidInputsReturnOdtEdition(string input, string expected)
    {
        ProductCatalog.NormalizeArch(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("arm64")]
    public void NormalizeArchInvalidInputsThrowArgumentException(string input)
    {
        Action act = () => ProductCatalog.NormalizeArch(input);
        act.Should().Throw<ArgumentException>();
    }
}
