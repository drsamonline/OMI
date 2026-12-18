using FluentAssertions;
using Omi.Core.StateMachine;

namespace Omi.Core.Tests;

public sealed class CheckpointStoreTests : IDisposable
{
    private readonly string _stateDir = Path.Combine(Path.GetTempPath(), $"omi-chk-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task SaveLoadListAndDeleteRoundTripOperationContext()
    {
        CheckpointStore store = new(_stateDir);
        OperationContext ctx = new()
        {
            OperationId = "install-20261215-01",
            OperationType = "install",
            PlannedConfigurationXml = "<Configuration />"
        };
        ctx.MarkStepCompleted(OperationState.Detect);
        ctx.MarkStepCompleted(OperationState.Preflight);

        await store.SaveAsync(ctx);

        OperationContext? loaded = await store.LoadAsync("install-20261215-01");
        Assert.NotNull(loaded);
        loaded.OperationId.Should().Be("install-20261215-01");
        loaded.CompletedSteps.Should().Equal(OperationState.Detect, OperationState.Preflight);
        loaded.PlannedConfigurationXml.Should().Be("<Configuration />");

        IReadOnlyList<OperationContext> all = await store.ListAsync();
        all.Should().ContainSingle(c => c.OperationId == "install-20261215-01");

        await store.DeleteAsync("install-20261215-01");
        (await store.LoadAsync("install-20261215-01")).Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("...")]
    public async Task LoadAsyncWithInvalidOperationIdThrowsArgumentException(string opId)
    {
        CheckpointStore store = new(_stateDir);
        Func<Task> act = () => store.LoadAsync(opId);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    public void Dispose()
    {
        if (Directory.Exists(_stateDir))
        {
            Directory.Delete(_stateDir, recursive: true);
        }
    }
}
