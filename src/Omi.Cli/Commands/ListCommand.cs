using System.CommandLine;
using Omi.Cli.Output;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.Services;

namespace Omi.Cli.Commands;

/// <summary>
/// Builds the <c>omi-cli list</c> command (<c>products|channels|exclude-apps|presets</c>).
/// </summary>
public static class ListCommand
{
    public static Command Create(GlobalOptions globals)
    {
        Argument<string> kindArg = new("kind")
        {
            Description = "Catalog category: products, channels, exclude-apps, or presets."
        };

        Command cmd = new("list", "List supported products, channels, ExcludeApp IDs, or presets.")
        {
            kindArg
        };

        cmd.SetAction(parseResult =>
        {
            string kind = (parseResult.GetValue(kindArg) ?? string.Empty).Trim().ToLowerInvariant();
            bool json = parseResult.GetValue(globals.Json);
            TextWriter stdout = parseResult.InvocationConfiguration.Output;

            switch (kind)
            {
                case "products":
                    if (json)
                    {
                        stdout.WriteLine(JsonFormatter.FormatProducts(ProductCatalog.Products));
                    }
                    else
                    {
                        foreach (ProductInfo p in ProductCatalog.Products)
                        {
                            stdout.WriteLine($"{p.Id,-24} {p.Family,-18} {p.DisplayName}");
                        }
                    }

                    return (int)ExitCode.Success;

                case "channels":
                    if (json)
                    {
                        stdout.WriteLine(JsonFormatter.FormatChannels(ProductCatalog.Channels));
                    }
                    else
                    {
                        foreach (ChannelInfo c in ProductCatalog.Channels)
                        {
                            stdout.WriteLine($"{c.Id,-20} {c.Category,-12} {c.UpdateChannelId}  {c.DisplayName}");
                        }
                    }

                    return (int)ExitCode.Success;

                case "exclude-apps":
                    if (json)
                    {
                        stdout.WriteLine(JsonFormatter.FormatStrings(ExcludeAppIds.All));
                    }
                    else
                    {
                        foreach (string id in ExcludeAppIds.All)
                        {
                            stdout.WriteLine(id);
                        }
                    }

                    return (int)ExitCode.Success;

                case "presets":
                    IReadOnlyList<PresetInfo> presets = PresetService.ListPresets();
                    if (json)
                    {
                        stdout.WriteLine(JsonFormatter.FormatPresets(presets));
                    }
                    else
                    {
                        foreach (PresetInfo preset in presets)
                        {
                            stdout.WriteLine($"{preset.Name,-12} {preset.DisplayName} — {preset.Description}");
                        }
                    }

                    return (int)ExitCode.Success;

                default:
                    OperationResult bad = OperationResult.Fail(
                        ExitCode.BadArgs,
                        $"Unknown list kind '{kind}'. Expected: products, channels, exclude-apps, or presets.");
                    return CommandHelpers.WriteResult(parseResult, globals, bad);
            }
        });

        return cmd;
    }
}
