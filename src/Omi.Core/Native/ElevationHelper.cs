using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Principal;
using Omi.Core.Models;

namespace Omi.Core.Native;

/// <summary>
/// Windows elevation detector and single-shot <c>runas</c> re-launcher per <c>plan.md §10</c>.
/// </summary>
public sealed class ElevationHelper : IElevationHelper
{
    private const string RelaunchedEnvVar = "OMI_ELEVATED_RELAUNCH";

    /// <inheritdoc />
    public bool IsElevated()
    {
        return IsCurrentProcessAdministrator();
    }

    /// <inheritdoc />
    public int? EnsureElevatedOrRelaunch(IReadOnlyList<string> args, bool noElevate)
    {
        if (IsCurrentProcessAdministrator())
        {
            return null;
        }

        if (noElevate || !OperatingSystem.IsWindows())
        {
            return (int)ExitCode.ElevationRequired;
        }

        if (string.Equals(Environment.GetEnvironmentVariable(RelaunchedEnvVar), "1", StringComparison.Ordinal))
        {
            return (int)ExitCode.ElevationRequired;
        }

        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return (int)ExitCode.ElevationRequired;
        }

        return RelaunchElevatedWindows(exePath, args);
    }

    /// <summary>
    /// Detects Administrator membership via <see cref="WindowsPrincipal.IsInRole(WindowsBuiltInRole)"/>.
    /// </summary>
    public static bool IsCurrentProcessAdministrator()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        WindowsPrincipal principal = new(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    [SupportedOSPlatform("windows")]
    private static int RelaunchElevatedWindows(string exePath, IReadOnlyList<string> args)
    {
        string escapedArgs = string.Join(" ", args.Select(QuoteArg));
        ProcessStartInfo psi = new()
        {
            FileName = exePath,
            Arguments = escapedArgs,
            UseShellExecute = true,
            Verb = "runas"
        };

        try
        {
            using Process? child = Process.Start(psi);
            if (child is null)
            {
                return (int)ExitCode.ElevationRequired;
            }

            child.WaitForExit();
            return child.ExitCode;
        }
        catch (Win32Exception)
        {
            // User declined UAC prompt or elevation failed.
            return (int)ExitCode.ElevationRequired;
        }
    }

    private static string QuoteArg(string arg)
    {
        if (string.IsNullOrEmpty(arg))
        {
            return "\"\"";
        }

        if (!arg.Any(c => char.IsWhiteSpace(c) || c == '"'))
        {
            return arg;
        }

        return $"\"{arg.Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
    }
}
