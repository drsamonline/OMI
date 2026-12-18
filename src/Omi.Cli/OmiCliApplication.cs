using System.CommandLine;
using Omi.Cli.Commands;
using Omi.Core.Models;

namespace Omi.Cli;

/// <summary>
/// Builds and invokes the <c>omi-cli</c> <see cref="RootCommand"/> using <c>System.CommandLine</c>.
/// </summary>
public static class OmiCliApplication
{
    /// <summary>
    /// Constructs the full <see cref="RootCommand"/> tree wired to <paramref name="services"/>.
    /// </summary>
    public static RootCommand BuildRootCommand(OmiCliServices services, IReadOnlyList<string>? rawArgs = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        IReadOnlyList<string> argsList = rawArgs ?? [];

        RootCommand root = new("office-micro-installer (omi-cli) — modular Office C2R installer & privacy optimizer.");
        GlobalOptions globals = new();
        globals.AddTo(root);

        root.Add(DetectCommand.Create(globals, services));
        root.Add(AuditCommand.Create(globals, services));
        root.Add(AboutCommand.Create(globals));
        root.Add(ListCommand.Create(globals));
        root.Add(DownloadCommand.Create(globals, services));
        root.Add(InstallCommand.Create(globals, services, argsList));
        root.Add(ModifyCommand.Create(globals, services, argsList));
        root.Add(UpdateCommand.Create(globals, services, argsList));
        root.Add(ChannelCommand.Create(globals, services, argsList));
        root.Add(TelemetryCommand.Create(globals, services, argsList));
        root.Add(UninstallCommand.Create(globals, services, argsList));
        root.Add(RunCommand.Create(globals, services, argsList));

        return root;
    }

    /// <summary>
    /// Parses and executes <paramref name="args"/>, returning a standardized <see cref="ExitCode"/> integer.
    /// </summary>
    public static async Task<int> RunAsync(
        string[] args,
        OmiCliServices services,
        TextWriter? stdout = null,
        TextWriter? stderr = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(services);

        RootCommand root = BuildRootCommand(services, args);
        ParseResult parseResult = root.Parse(args);

        TextWriter outWriter = stdout ?? Console.Out;
        TextWriter errWriter = stderr ?? Console.Error;

        InvocationConfiguration config = new()
        {
            Output = outWriter,
            Error = errWriter
        };

        if (parseResult.Errors.Count > 0)
        {
            foreach (var parseError in parseResult.Errors)
            {
                errWriter.WriteLine(parseError.Message);
            }

            return (int)ExitCode.BadArgs;
        }

        return await parseResult.InvokeAsync(config, cancellationToken).ConfigureAwait(false);
    }
}
