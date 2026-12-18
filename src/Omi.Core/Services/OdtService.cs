using System.Globalization;
using Omi.Core.Configuration;
using Omi.Core.Logging;
using Omi.Core.Models;
using Omi.Core.Native;

namespace Omi.Core.Services;

/// <summary>
/// Locates or downloads Microsoft ODT <c>setup.exe</c>, serializes <c>configuration.xml</c>,
/// and invokes <c>setup.exe /download</c> or <c>/configure</c> without a shell.
/// </summary>
public sealed class OdtService : IOdtService
{
    /// <summary>
    /// Official Microsoft Office Content Delivery Network URL for the standalone ODT <c>setup.exe</c> bootstrapper.
    /// </summary>
    public const string OfficialOdtSetupUrl = "https://officecdn.microsoft.com/pr/wsus/setup.exe";

    private readonly IProcessRunner _processRunner;
    private readonly IOmiHttpClientFactory _httpClientFactory;
    private readonly ILogService _log;
    private readonly string _toolsCacheDirectory;
    private readonly string _workRootDirectory;

    /// <summary>
    /// Initializes a new <see cref="OdtService"/>.
    /// </summary>
    /// <param name="processRunner">Process execution abstraction.</param>
    /// <param name="httpClientFactory">HTTP client factory for fetching ODT if not cached locally.</param>
    /// <param name="log">Structured per-run logger.</param>
    /// <param name="toolsCacheDirectory">Optional override for cached ODT tools directory.</param>
    /// <param name="workRootDirectory">Optional override for per-operation temp config directories.</param>
    public OdtService(
        IProcessRunner processRunner,
        IOmiHttpClientFactory httpClientFactory,
        ILogService log,
        string? toolsCacheDirectory = null,
        string? workRootDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(processRunner);
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(log);

        _processRunner = processRunner;
        _httpClientFactory = httpClientFactory;
        _log = log;
        _toolsCacheDirectory = string.IsNullOrWhiteSpace(toolsCacheDirectory)
            ? GetDefaultToolsCacheDirectory()
            : toolsCacheDirectory.Trim();
        _workRootDirectory = string.IsNullOrWhiteSpace(workRootDirectory)
            ? Path.GetTempPath()
            : workRootDirectory.Trim();
    }

    /// <inheritdoc />
    public async Task<OperationResult> EnsureOdtSetupAsync(
        string? explicitSetupPath = null,
        string? proxyUrl = null,
        CancellationToken cancellationToken = default)
    {
        string? existing = FindExistingSetupExe(explicitSetupPath);
        if (existing is not null)
        {
            _log.LogInfo($"Using existing ODT setup.exe at '{existing}'.");
            return OperationResult.Ok(
                $"Located ODT setup.exe at '{existing}'.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["SetupExePath"] = existing
                });
        }

        if (!string.IsNullOrWhiteSpace(explicitSetupPath))
        {
            return OperationResult.Fail(
                ExitCode.BadArgs,
                $"Specified ODT setup.exe path '{explicitSetupPath}' does not exist.");
        }

        string targetDir = Path.Combine(_toolsCacheDirectory, "odt");
        Directory.CreateDirectory(targetDir);

        string destination = Path.Combine(targetDir, "setup.exe");
        string tempFile = destination + ".tmp";

        _log.LogInfo($"Downloading ODT setup.exe from '{OfficialOdtSetupUrl}' to '{destination}'.");

        try
        {
            string? effectiveProxy = OmiHttpClientFactory.ResolveProxyUrl(proxyUrl);
            using HttpClient client = _httpClientFactory.CreateClient(effectiveProxy, TimeSpan.FromMinutes(2));
            using HttpResponseMessage response = await client.GetAsync(
                new Uri(OfficialOdtSetupUrl, UriKind.Absolute),
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                string message = $"Failed to download ODT setup.exe: HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).";
                _log.LogError(message);
                return OperationResult.Fail(ExitCode.NetworkFailure, message);
            }

            await using (FileStream fs = new(tempFile, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await response.Content.CopyToAsync(fs, cancellationToken).ConfigureAwait(false);
            }

            FileInfo info = new(tempFile);
            if (!info.Exists || info.Length == 0)
            {
                OmiPaths.TryDeleteFile(tempFile);
                const string emptyMsg = "Downloaded ODT setup.exe was empty.";
                _log.LogError(emptyMsg);
                return OperationResult.Fail(ExitCode.NetworkFailure, emptyMsg);
            }

            File.Move(tempFile, destination, overwrite: true);
            _log.LogInfo($"Downloaded ODT setup.exe ({info.Length} bytes) to '{destination}'.");

            return OperationResult.Ok(
                $"Downloaded ODT setup.exe to '{destination}'.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["SetupExePath"] = destination
                });
        }
        catch (OperationCanceledException)
        {
            OmiPaths.TryDeleteFile(tempFile);
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            OmiPaths.TryDeleteFile(tempFile);
            string message = $"Failed to fetch ODT setup.exe: {ex.Message}";
            _log.LogError(message);
            return OperationResult.Fail(ExitCode.NetworkFailure, message);
        }
    }

    /// <inheritdoc />
    public Task<OperationResult> RunDownloadAsync(
        ConfigurationModel model,
        string? explicitSetupPath = null,
        string? proxyUrl = null,
        CancellationToken cancellationToken = default)
    {
        return RunOdtCommandAsync("/download", model, explicitSetupPath, proxyUrl, cancellationToken);
    }

    /// <inheritdoc />
    public Task<OperationResult> RunConfigureAsync(
        ConfigurationModel model,
        string? explicitSetupPath = null,
        string? proxyUrl = null,
        CancellationToken cancellationToken = default)
    {
        return RunOdtCommandAsync("/configure", model, explicitSetupPath, proxyUrl, cancellationToken);
    }

    private async Task<OperationResult> RunOdtCommandAsync(
        string odtVerb,
        ConfigurationModel model,
        string? explicitSetupPath,
        string? proxyUrl,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        OperationResult setupResult = await EnsureOdtSetupAsync(explicitSetupPath, proxyUrl, cancellationToken)
            .ConfigureAwait(false);
        if (!setupResult.Success
            || setupResult.Details is null
            || !setupResult.Details.TryGetValue("SetupExePath", out string? setupExePath))
        {
            return setupResult;
        }

        string xml;
        try
        {
            xml = OdtXmlSerializer.Serialize(model);
        }
        catch (ArgumentException ex)
        {
            _log.LogError($"Invalid configuration model: {ex.Message}");
            return OperationResult.Fail(ExitCode.BadArgs, ex.Message);
        }

        string opDir = Path.Combine(_workRootDirectory, $"omi-op-{Guid.NewGuid():N}");
        Directory.CreateDirectory(opDir);
        string configXmlPath = Path.Combine(opDir, "configuration.xml");
        await File.WriteAllTextAsync(configXmlPath, xml, cancellationToken).ConfigureAwait(false);

        _log.LogInfo($"Invoking ODT: '{setupExePath}' {odtVerb} '{configXmlPath}'.");

        ProcessRunResult runResult = await _processRunner.RunAsync(
            setupExePath,
            [odtVerb, configXmlPath],
            workingDirectory: opDir,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(runResult.StandardOutput))
        {
            _log.LogInfo($"ODT stdout: {runResult.StandardOutput}");
        }

        if (!string.IsNullOrWhiteSpace(runResult.StandardError))
        {
            _log.LogWarn($"ODT stderr: {runResult.StandardError}");
        }

        OdtExecutionResult odtResult = new(
            Success: runResult.ExitCode == 0,
            ProcessExitCode: runResult.ExitCode,
            SetupExePath: setupExePath,
            ConfigXmlPath: configXmlPath,
            LogDirectory: model.LoggingPath,
            StandardOutput: runResult.StandardOutput,
            StandardError: runResult.StandardError);

        Dictionary<string, string> details = new(StringComparer.Ordinal)
        {
            ["SetupExePath"] = odtResult.SetupExePath,
            ["ConfigXmlPath"] = odtResult.ConfigXmlPath,
            ["LogDirectory"] = odtResult.LogDirectory,
            ["ProcessExitCode"] = odtResult.ProcessExitCode.ToString(CultureInfo.InvariantCulture),
            ["StandardOutput"] = odtResult.StandardOutput,
            ["StandardError"] = odtResult.StandardError
        };

        if (odtResult.Success)
        {
            _log.LogInfo($"ODT {odtVerb} completed successfully (exit code 0).");
            return OperationResult.Ok($"ODT {odtVerb} completed successfully.", details);
        }

        string failMsg = $"ODT {odtVerb} exited with code {odtResult.ProcessExitCode}.";
        _log.LogError(failMsg);
        return OperationResult.Fail(ExitCode.OdtFailed, failMsg, details);
    }

    private string? FindExistingSetupExe(string? explicitSetupPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitSetupPath))
        {
            string full = Path.GetFullPath(explicitSetupPath.Trim());
            return File.Exists(full) ? full : null;
        }

        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "tools", "odt", "setup.exe"),
            Path.Combine(Directory.GetCurrentDirectory(), "tools", "odt", "setup.exe"),
            Path.Combine(_toolsCacheDirectory, "odt", "setup.exe")
        ];

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    private static string GetDefaultToolsCacheDirectory() => OmiPaths.GetLocalAppDataDirectory("tools");
}
