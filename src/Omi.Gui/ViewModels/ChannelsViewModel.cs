using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.Services;

namespace Omi.Gui.ViewModels;

/// <summary>
/// ViewModel for reading and switching Click-to-Run update channels (filtering internal rings unless Developer Mode is active).
/// </summary>
public sealed partial class ChannelsViewModel : ObservableObject
{
    private readonly IChannelService _channel;
    private readonly MainWindowViewModel _shell;

    [ObservableProperty]
    private string _currentChannelText = "Unknown";

    [ObservableProperty]
    private string _currentChannelGuid = "—";

    [ObservableProperty]
    private ChannelInfo _selectedChannel;

    [ObservableProperty]
    private string _targetBuildVersion = string.Empty;

    [ObservableProperty]
    private bool _silentUpdate;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(SwitchChannelCommand))]
    [NotifyCanExecuteChangedFor(nameof(UpdateNowCommand))]
    private bool _isBusy;

    public ChannelsViewModel(IChannelService channel, MainWindowViewModel shell)
    {
        _channel = channel;
        _shell = shell;
        _shell.PropertyChanged += OnShellPropertyChanged;

        Channels = new ObservableCollection<ChannelInfo>();
        _selectedChannel = ProductCatalog.FindChannel(ProductCatalog.DefaultChannel) ?? ProductCatalog.Channels[0];
        RefreshChannelList(ProductCatalog.DefaultChannel);
        Refresh();
    }

    public MainWindowViewModel Shell => _shell;
    public ObservableCollection<ChannelInfo> Channels { get; }

    private bool CanRun => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private void Refresh()
    {
        OperationResult res = _channel.GetCurrentChannel();
        if (!res.Success || res.Details is null)
        {
            CurrentChannelText = res.Message;
            CurrentChannelGuid = "—";
            return;
        }

        CurrentChannelText = res.Details.GetValueOrDefault("DisplayName", "Unknown");
        CurrentChannelGuid = res.Details.GetValueOrDefault("UpdateChannelId", "—");
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task SwitchChannelAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            OperationResult res = await _channel.SetAsync(new ChannelRequest(SelectedChannel.OdtValue), cancellationToken);
            StatusMessage = res.Message;
            Refresh();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task UpdateNowAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            StatusMessage = "Checking and updating installed Office build...";
            string? version = string.IsNullOrWhiteSpace(TargetBuildVersion) ? null : TargetBuildVersion.Trim();
            OperationResult res = await _channel.UpdateAsync(
                new UpdateRequest(TargetVersion: version, Silent: SilentUpdate),
                cancellationToken);
            StatusMessage = res.Message;
            Refresh();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(MainWindowViewModel.IsDeveloperMode), StringComparison.Ordinal))
        {
            RefreshChannelList();
        }
    }

    private void RefreshChannelList(string? preferredId = null)
    {
        string? prev = preferredId ?? SelectedChannel?.Id;
        Channels.Clear();
        foreach (ChannelInfo channel in ProductCatalog.Channels)
        {
            if (_shell.IsDeveloperMode
                || channel.Category is ChannelCategory.Production or ChannelCategory.Preview or ChannelCategory.PerpetualVL)
            {
                Channels.Add(channel);
            }
        }

        SelectedChannel = Channels.FirstOrDefault(c => string.Equals(c.Id, prev, StringComparison.OrdinalIgnoreCase))
            ?? Channels.FirstOrDefault(c => string.Equals(c.Id, ProductCatalog.DefaultChannel, StringComparison.OrdinalIgnoreCase))
            ?? Channels[0];
    }
}
