using FluentAssertions;
using Omi.Core.Configuration;
using Omi.Core.Services;

namespace Omi.Core.Tests;

public sealed class UserPresetStoreTests : IDisposable
{
    private readonly string _presetDir = Path.Combine(Path.GetTempPath(), $"omi-preset-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task SaveListAndLoadRoundTripPresetJson()
    {
        UserPresetStore store = new(_presetDir);
        ConfigurationModel model = PresetService.Expand(PresetService.BarebonesPresetName, product: "ProPlus2024Retail");

        string path = await store.SaveAsync("clinic-barebones", model);
        File.Exists(path).Should().BeTrue();

        store.ListNames().Should().Equal("clinic-barebones");
        ConfigurationModel? loaded = await store.LoadAsync("clinic-barebones");
        Assert.NotNull(loaded);
        loaded.Product.Should().Be("ProPlus2024Retail");
        loaded.ExcludeApps.Should().Equal(model.ExcludeApps);
    }

    public void Dispose()
    {
        if (Directory.Exists(_presetDir))
        {
            Directory.Delete(_presetDir, recursive: true);
        }
    }
}
