using FluentAssertions;
using NSubstitute;
using Omi.Core.Native;

namespace Omi.Core.Tests;

public sealed class SchtasksInteropTests
{
    [Fact]
    public async Task TaskExistsChangeStateAndDeleteInvokeSchtasksWithExactArguments()
    {
        IProcessRunner runner = Substitute.For<IProcessRunner>();
        runner.RunAsync("schtasks.exe", Arg.Any<IReadOnlyList<string>>(), null, Arg.Any<CancellationToken>())
            .Returns(new ProcessRunResult(0, "SUCCESS", ""));

        SchtasksInterop sut = new(runner);
        const string task = @"\Microsoft\Office\OfficeTelemetryAgentFallBack";

        bool exists = await sut.TaskExistsAsync(task);
        ProcessRunResult disable = await sut.ChangeTaskStateAsync(task, enable: false);
        ProcessRunResult enable = await sut.ChangeTaskStateAsync(task, enable: true);
        ProcessRunResult delete = await sut.DeleteTaskAsync(task);

        exists.Should().BeTrue();
        disable.ExitCode.Should().Be(0);
        enable.ExitCode.Should().Be(0);
        delete.ExitCode.Should().Be(0);

        await runner.Received(1).RunAsync(
            "schtasks.exe",
            Arg.Is<IReadOnlyList<string>>(a => a.SequenceEqual(new[] { "/Query", "/TN", task })),
            null,
            Arg.Any<CancellationToken>());

        await runner.Received(1).RunAsync(
            "schtasks.exe",
            Arg.Is<IReadOnlyList<string>>(a => a.SequenceEqual(new[] { "/Change", "/TN", task, "/DISABLE" })),
            null,
            Arg.Any<CancellationToken>());

        await runner.Received(1).RunAsync(
            "schtasks.exe",
            Arg.Is<IReadOnlyList<string>>(a => a.SequenceEqual(new[] { "/Change", "/TN", task, "/ENABLE" })),
            null,
            Arg.Any<CancellationToken>());

        await runner.Received(1).RunAsync(
            "schtasks.exe",
            Arg.Is<IReadOnlyList<string>>(a => a.SequenceEqual(new[] { "/Delete", "/TN", task, "/F" })),
            null,
            Arg.Any<CancellationToken>());
    }
}
