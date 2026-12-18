using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Omi.Core.Models;
using Omi.Core.Services;

namespace Omi.Gui.ViewModels;

/// <summary>
/// ViewModel for applying, re-applying, and reverting Office telemetry/privacy patches.
/// </summary>
public sealed partial class TelemetryViewModel : ObservableObject
{
    private readonly ITelemetryService _telemetry;
    private readonly MainWindowViewModel _shell;

    [ObservableProperty]
    private TelemetryScope _selectedScope = TelemetryScope.Both;

    [ObservableProperty]
    private bool _deleteTasks;

    [ObservableProperty]
    private bool _hostsBlock;

    [ObservableProperty]
    private bool _scheduleMonthlyReapply;

    [ObservableProperty]
    private string _statusMessage = "Ready to harden or revert Office 16.0 telemetry.";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReapplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(RevertCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToggleMonthlyReapplyCommand))]
    private bool _isBusy;

    public TelemetryViewModel(ITelemetryService telemetry, MainWindowViewModel shell)
    {
        _telemetry = telemetry;
        _shell = shell;
    }

    public MainWindowViewModel Shell => _shell;

    private bool CanRun => !IsBusy;

    public IReadOnlyList<TelemetryScope> Scopes { get; } =
        [TelemetryScope.User, TelemetryScope.Machine, TelemetryScope.Both];

    public IReadOnlyList<string> ManagedTasks { get; } = TelemetryService.ScheduledTaskNames;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ApplyAsync(CancellationToken cancellationToken)
    {
        await RunTelemetryAsync(revert: false, reapply: false, cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ReapplyAsync(CancellationToken cancellationToken)
    {
        await RunTelemetryAsync(revert: false, reapply: true, cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RevertAsync(CancellationToken cancellationToken)
    {
        await RunTelemetryAsync(revert: true, reapply: false, cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ToggleMonthlyReapplyAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            OperationResult res = await _telemetry.ConfigureReapplyTaskAsync(
                ScheduleMonthlyReapply,
                cancellationToken: cancellationToken);
            StatusMessage = res.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RunTelemetryAsync(bool revert, bool reapply, CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        if (!revert && HostsBlock && !Controls.ConfirmDangerDialog.Confirm(
            "Confirm Aggressive Hosts Block",
            "Adding telemetry host blocks modifies %SystemRoot%\\System32\\drivers\\etc\\hosts under a # OMI-BEGIN / # OMI-END section. Continue?",
            "Apply Hosts Block"))
        {
            StatusMessage = "Telemetry apply cancelled.";
            return;
        }

        IsBusy = true;
        try
        {
            TelemetryOptions options = new(SelectedScope, DeleteTasks, HostsBlock, reapply);
            OperationResult res = revert
                ? await _telemetry.RevertAsync(options, cancellationToken)
                : await _telemetry.ApplyAsync(options, cancellationToken);
            StatusMessage = res.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
