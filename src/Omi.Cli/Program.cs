using Omi.Cli;
using Omi.Cli.Commands;

string? logOverride = ExtractLogFlag(args);
using OmiCliServices services = OmiCliServices.CreateDefault(logOverride);
return await OmiCliApplication.RunAsync(args, services).ConfigureAwait(false);

static string? ExtractLogFlag(string[] cliArgs)
{
    for (int i = 0; i < cliArgs.Length; i++)
    {
        string arg = cliArgs[i];
        if (arg.StartsWith("--log=", StringComparison.OrdinalIgnoreCase))
        {
            return arg["--log=".Length..];
        }

        if (string.Equals(arg, "--log", StringComparison.OrdinalIgnoreCase) && i + 1 < cliArgs.Length)
        {
            return cliArgs[i + 1];
        }
    }

    return null;
}
