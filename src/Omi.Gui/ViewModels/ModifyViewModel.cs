using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.Services;
using Omi.Core.StateMachine;

namespace Omi.Gui.ViewModels;

/// <summary>
/// ViewModel for in-place app additions/removals, legacy MSI cleanup, and Click-to-Run uninstallation.
/// </summary>
public sealed partial class ModifyViewModel : ObservableObject
{
    private readonly IDetectService _detect;
    private readonly IModifyService _modify;
    private readonly IOfficeAuditService _audit;
    private readonly MainWindowViewModel _shell;

    [ObservableProperty]
    private string _currentSummary = "Click Refresh to inspect installed apps.";

    [ObservableProperty]
    private string _addAppsText = string.Empty;

    [ObservableProperty]
    private string _removeAppsText = string.Empty;

    [ObservableProperty]
    private string _targetChannel = string.Empty;

    [ObservableProperty]
    private bool _cleanLeftoversAfterUninstall = true;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyModifyCommand))]
    [NotifyCanExecuteChangedFor(nameof(UninstallAllCommand))]
    private bool _isBusy;

    public ModifyViewModel(
        IDetectService detect,
        IModifyService modify,
        IOfficeAuditService audit,
        MainWindowViewModel shell)
    {
        _detect = detect;
        _modify = modify;
        _audit = audit;
        _shell = shell;
        ChannelIds = ProductCatalog.Channels.Select(c => c.OdtValue).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Refresh();
    }

    public MainWindowViewModel Shell => _shell;
    public IReadOnlyList<string> ChannelIds { get; }

    private bool CanRun => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private void Refresh()
    {
        OperationResult status = _detect.GetStatus();
        if (!status.Success || status.Details is null)
        {
            CurrentSummary = status.Message;
            return;
        }

        string installed = status.Details.GetValueOrDefault("InstalledApps", string.Empty);
        string excluded = status.Details.GetValueOrDefault("ExcludedApps", string.Empty);
        CurrentSummary = $"Installed: {installed} | Excluded: {excluded}";
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ApplyModifyAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            List<string> add = ParseCsv(AddAppsText);
            List<string> remove = ParseCsv(RemoveAppsText);
            Progress<ProgressEvent> progress = new(evt => StatusMessage = $"{evt.Step}: {evt.Message}");
            string? proxy = string.IsNullOrWhiteSpace(_shell.ProxyUrl) ? null : _shell.ProxyUrl.Trim();

            OperationResult res = await _modify.ModifyAsync(
                new ModifyRequest(
                    AddApps: add,
                    RemoveApps: remove,
                    Channel: string.IsNullOrWhiteSpace(TargetChannel) ? null : TargetChannel.Trim(),
                    ProxyUrl: proxy),
                progress,
                cancellationToken);

            StatusMessage = res.Message;
            Refresh();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task UninstallAllAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        if (!Controls.ConfirmDangerDialog.Confirm(
            "Confirm Office Uninstall",
            "This will remove all installed Microsoft Office Click-to-Run applications on this PC.",
            "Uninstall Office"))
        {
            StatusMessage = "Uninstall cancelled.";
            return;
        }

        IsBusy = true;
        try
        {
            Progress<ProgressEvent> progress = new(evt => StatusMessage = $"{evt.Step}: {evt.Message}");
            string? proxy = string.IsNullOrWhiteSpace(_shell.ProxyUrl) ? null : _shell.ProxyUrl.Trim();
            OperationResult res = await _modify.UninstallAsync(
                all: true,
                proxyUrl: proxy,
                progress: progress,
                cancellationToken: cancellationToken);
            if (res.Success && CleanLeftoversAfterUninstall)
            {
                await _audit.CleanLeftoversAsync(includeOdtToolsCache: _shell.IsDeveloperMode, cancellationToken);
            }

            StatusMessage = res.Message;
            Refresh();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static List<string> ParseCsv(string raw)
    {
        return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }
}
