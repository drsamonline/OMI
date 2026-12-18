using System.CommandLine;
using Omi.Cli.Output;
using Omi.Core.Models;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli about</c> command displaying creator &amp; website attribution.
/// </summary>
public static class AboutCommand
{
    public static Command Create(GlobalOptions globals)
    {
        Command cmd = new("about", "Show version, author, and website information.");
        cmd.SetAction(parseResult =>
        {
            TextWriter stdout = parseResult.InvocationConfiguration.Output;
            if (parseResult.GetValue(globals.Json))
            {
                CliAboutPayload payload = new(
                    OmiAbout.ApplicationName,
                    OmiAbout.Version,
                    OmiAbout.Author,
                    OmiAbout.Website,
                    OmiAbout.License);
                stdout.WriteLine(JsonFormatter.FormatAbout(payload));
            }
            else
            {
                stdout.WriteLine($"{OmiAbout.ApplicationName} v{OmiAbout.Version}");
                stdout.WriteLine($"Created by: {OmiAbout.Author}");
                stdout.WriteLine($"Website:    {OmiAbout.Website}");
                stdout.WriteLine($"License:    {OmiAbout.License}");
            }

            return (int)ExitCode.Success;
        });

        return cmd;
    }
}
