using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Omi.Core.Models;
using Omi.Core.Native;
using Omi.Core.Services;

namespace Omi.Gui.ViewModels;

/// <summary>
/// ViewModel for the Dashboard deep audit summary, privacy score, and 1-click hardening/cleanup actions.
/// </summary>
public sealed partial class DashboardViewModel : ObservableObject
{
    private readonly IDetectService _detect;
    private readonly IChannelService _channel;
    private readonly IOfficeAuditService _audit;
    private readonly ITelemetryService _telemetry;
    private readonly MainWindowViewModel _shell;

    [ObservableProperty]
    private string _installStatusText = "Ready";

    [ObservableProperty]
    private string _productSummary = "None";

    [ObservableProperty]
    private string _channelSummary = "—";

    [ObservableProperty]
    private string _architectureSummary = "—";

    [ObservableProperty]
    private string _versionSummary = "—";

    [ObservableProperty]
    private int _privacyScore;

    [ObservableProperty]
    private string _telemetrySummary = "0/14 hardened";

    [ObservableProperty]
    private string _legacyMsiSummary = "0 legacy MSI entries";

    [ObservableProperty]
    private string _cleanableSummary = "0 B temp clutter";

    [ObservableProperty]
    private string _actionMessage = "Run Deep Audit to inspect telemetry drift, legacy MSI remnants, and temp clutter.";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunDeepAuditCommand))]
    [NotifyCanExecuteChangedFor(nameof(FixTelemetryDriftCommand))]
    [NotifyCanExecuteChangedFor(nameof(CleanClutterCommand))]
    [NotifyCanExecuteChangedFor(nameof(UpdateOfficeCommand))]
    private bool _isBusy;

    public DashboardViewModel(
        IDetectService detect,
        IChannelService channel,
        IOfficeAuditService audit,
        ITelemetryService telemetry,
        MainWindowViewModel shell)
    {
        _detect = detect;
        _channel = channel;
        _audit = audit;
        _telemetry = telemetry;
        _shell = shell;
        RefreshSummaryOnly();
    }

    public ObservableCollection<string> Recommendations { get; } = [];
    public MainWindowViewModel Shell => _shell;

    private bool CanRun => !IsBusy;

    private void RefreshSummaryOnly()
    {
        ExistingOfficeInstall existing = _detect.Detect();
        if (!existing.IsInstalled)
        {
            InstallStatusText = "No Click-to-Run Office detected";
            ProductSummary = "Not installed";
            ChannelSummary = "—";
            ArchitectureSummary = "—";
            VersionSummary = "—";
            return;
        }

        InstallStatusText = "Click-to-Run Office installed";
        ProductSummary = existing.ProductReleaseIds ?? "Unknown";
        OperationResult chRes = _channel.GetCurrentChannel();
        ChannelSummary = chRes.Details is not null && chRes.Details.TryGetValue("DisplayName", out string? dn)
            ? dn
            : existing.Channel ?? "Unknown";
        ArchitectureSummary = existing.Arch is not null ? $"{existing.Arch}-bit" : "Unknown";
        VersionSummary = existing.Version ?? "Unknown";
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunDeepAuditAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            RefreshSummaryOnly();
            OfficeAuditReport report = await _audit.AuditAsync(cancellationToken);

            PrivacyScore = report.PrivacyScore;
            TelemetrySummary = $"{report.TelemetryHardenedCount}/{report.TelemetryTotalCount} hardened"
                + (report.HostsBlockActive ? " + hosts blocked" : string.Empty);
            LegacyMsiSummary = report.LegacyMsiEntries.Count == 0
                ? "0 legacy MSI remnants"
                : $"{report.LegacyMsiEntries.Count} legacy MSI remnant(s)";
            CleanableSummary = $"{OmiPaths.FormatByteSize(report.CleanableBytes)} across {report.CleanablePaths.Count} path(s)";

            Recommendations.Clear();
            if (report.Recommendations.Count == 0)
            {
                Recommendations.Add("All Office privacy, MSI, and cache checks are clean.");
            }
            else
            {
                foreach (string rec in report.Recommendations)
                {
                    Recommendations.Add(rec);
                }
            }

            ActionMessage = $"Deep Audit complete: Privacy Score {PrivacyScore}/100.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task FixTelemetryDriftAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            OperationResult res = await _telemetry.ApplyAsync(
                new TelemetryOptions(TelemetryScope.Both, DeleteTasks: false, HostsBlock: false, Reapply: true),
                cancellationToken);
            ActionMessage = res.Message;
        }
        finally
        {
            IsBusy = false;
        }

        await RunDeepAuditAsync(cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task CleanClutterAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            OperationResult res = await _audit.CleanLeftoversAsync(
                includeOdtToolsCache: _shell.IsDeveloperMode,
                cancellationToken);
            ActionMessage = res.Message;
        }
        finally
        {
            IsBusy = false;
        }

        await RunDeepAuditAsync(cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task UpdateOfficeAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            ActionMessage = "Triggering Click-to-Run Office update...";
            OperationResult res = await _channel.UpdateAsync(new UpdateRequest(), cancellationToken);
            ActionMessage = res.Message;
        }
        finally
        {
            IsBusy = false;
        }

        await RunDeepAuditAsync(cancellationToken);
    }
}
