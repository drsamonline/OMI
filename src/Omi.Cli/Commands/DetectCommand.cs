using System.CommandLine;
using Omi.Core.Models;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli detect</c> command.
/// </summary>
public static class DetectCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services)
    {
        Command cmd = new("detect", "Detect existing Click-to-Run Office installation.");
        cmd.SetAction(parseResult =>
        {
            OperationResult result = services.Detect.GetStatus();
            return CommandHelpers.WriteResult(parseResult, globals, result);
        });
        return cmd;
    }
}
