using System.CommandLine;
using Omi.Core.Models;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli audit [--clean] [--clean-tools]</c> command.
/// </summary>
public static class AuditCommand
{
    public static Command Create(GlobalOptions globals, OmiCliServices services)
    {
        Option<bool> cleanOpt = new("--clean")
        {
            Description = "Remove temporary ODT/OMI working directories detected by the audit."
        };
        Option<bool> cleanToolsOpt = new("--clean-tools")
        {
            Description = "Also remove cached ODT setup.exe under %LOCALAPPDATA%\\OMI\\tools\\odt."
        };

        Command cmd = new("audit", "Audit Click-to-Run state, legacy MSI remnants, telemetry drift, and temp clutter.")
        {
            cleanOpt, cleanToolsOpt
        };

        cmd.SetAction(async (parseResult, ct) =>
        {
            using CancellationTokenSource timeoutCts = CommandHelpers.CreateTimeoutTokenSource(parseResult, globals, ct);

            if (parseResult.GetValue(cleanOpt) || parseResult.GetValue(cleanToolsOpt))
            {
                if (parseResult.GetValue(globals.DryRun))
                {
                    OperationResult dryAudit = await services.Audit.RunAuditAsync(timeoutCts.Token).ConfigureAwait(false);
                    return CommandHelpers.WriteResult(parseResult, globals, dryAudit);
                }

                OperationResult cleanRes = await services.Audit.CleanLeftoversAsync(
                    includeOdtToolsCache: parseResult.GetValue(cleanToolsOpt),
                    cancellationToken: timeoutCts.Token).ConfigureAwait(false);
                return CommandHelpers.WriteResult(parseResult, globals, cleanRes);
            }

            OperationResult auditRes = await services.Audit.RunAuditAsync(timeoutCts.Token).ConfigureAwait(false);
            return CommandHelpers.WriteResult(parseResult, globals, auditRes);
        });

        return cmd;
    }
}
