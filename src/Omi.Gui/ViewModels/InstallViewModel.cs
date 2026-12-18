using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Omi.Core.Configuration;
using Omi.Core.Models;
using Omi.Core.Services;
using Omi.Core.StateMachine;
using Omi.Gui.Models;

namespace Omi.Gui.ViewModels;

/// <summary>
/// ViewModel for configuring and running Office downloads and installations with colorful app tiles.
/// </summary>
public sealed partial class InstallViewModel : ObservableObject
{
    private readonly IInstallService _install;
    private readonly IPreflightService _preflight;
    private readonly MainWindowViewModel _shell;
    private bool _syncingPreset;

    [ObservableProperty]
    private ProductInfo _selectedProduct;

    [ObservableProperty]
    private ChannelInfo _selectedChannel;

    [ObservableProperty]
    private string _selectedArch = ProductCatalog.DefaultArch;

    [ObservableProperty]
    private string _languagesText = "en-us,MatchOS";

    [ObservableProperty]
    private string _selectedPreset = PresetService.BarebonesPresetName;

    [ObservableProperty]
    private OptimizationMode _selectedOptimization = OptimizationMode.Standard;

    [ObservableProperty]
    private string _fromCacheDirectory = string.Empty;

    [ObservableProperty]
    private string _targetVersion = string.Empty;

    [ObservableProperty]
    private bool _removeMsi;

    [ObservableProperty]
    private bool _pinIconsToTaskbar;

    [ObservableProperty]
    private bool _updatesEnabled = true;

    [ObservableProperty]
    private string _excludeAppsSummary = string.Empty;

    [ObservableProperty]
    private ProgressEvent? _latestProgress;

    [ObservableProperty]
    private string _statusMessage = "Pick a preset or click tiles, then click Install (Ctrl+Enter).";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunInstallCommand))]
    [NotifyCanExecuteChangedFor(nameof(RunDownloadOnlyCommand))]
    [NotifyCanExecuteChangedFor(nameof(RunDryRunCommand))]
    [NotifyCanExecuteChangedFor(nameof(CheckPreflightCommand))]
    private bool _isBusy;

    public InstallViewModel(IInstallService install, IPreflightService preflight, MainWindowViewModel shell)
    {
        _install = install;
        _preflight = preflight;
        _shell = shell;
        _shell.PropertyChanged += OnShellPropertyChanged;

        Products = new ObservableCollection<ProductInfo>(ProductCatalog.Products);
        Channels = new ObservableCollection<ChannelInfo>();
        Architectures = ["64", "32"];
        LanguageSuggestions =
        [
            "en-us,MatchOS",
            "en-us",
            "en-gb,MatchOS",
            "de-de,MatchOS",
            "fr-fr,MatchOS",
            "es-es,MatchOS",
            "hi-in,MatchOS",
            "ja-jp,MatchOS"
        ];
        OptimizationModes = [OptimizationMode.None, OptimizationMode.Standard, OptimizationMode.Aggressive];
        AppTiles = BuildAppTiles();

        foreach (AppTileItem tile in AppTiles)
        {
            tile.PropertyChanged += OnTilePropertyChanged;
        }

        _selectedProduct = ProductCatalog.FindProduct(ProductCatalog.DefaultProductId) ?? ProductCatalog.Products[0];
        _selectedChannel = ProductCatalog.FindChannel(ProductCatalog.DefaultChannel) ?? ProductCatalog.Channels[0];
        RefreshChannels(ProductCatalog.DefaultChannel);
        ApplyPresetToTiles(SelectedPreset);
    }

    public MainWindowViewModel Shell => _shell;
    public ObservableCollection<ProductInfo> Products { get; }
    public ObservableCollection<ChannelInfo> Channels { get; }
    public ObservableCollection<AppTileItem> AppTiles { get; }
    public IReadOnlyList<string> Architectures { get; }
    public IReadOnlyList<string> LanguageSuggestions { get; }
    public IReadOnlyList<OptimizationMode> OptimizationModes { get; }

    partial void OnSelectedPresetChanged(string value) => ApplyPresetToTiles(value);

    [RelayCommand]
    private void SelectPreset(string? presetName)
    {
        if (!string.IsNullOrWhiteSpace(presetName))
        {
            SelectedPreset = presetName;
        }
    }

    private bool CanRun => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunInstallAsync(CancellationToken cancellationToken)
    {
        await ExecuteInstallCoreAsync(downloadOnly: false, dryRun: false, cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunDownloadOnlyAsync(CancellationToken cancellationToken)
    {
        await ExecuteInstallCoreAsync(downloadOnly: true, dryRun: false, cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunDryRunAsync(CancellationToken cancellationToken)
    {
        await ExecuteInstallCoreAsync(downloadOnly: false, dryRun: true, cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task CheckPreflightAsync(CancellationToken cancellationToken)
    {
        string? proxy = string.IsNullOrWhiteSpace(_shell.ProxyUrl) ? null : _shell.ProxyUrl.Trim();
        OperationResult res = await _preflight.RunAsync(
            new PreflightRequest(
                TargetArch: SelectedArch,
                TargetDriveRoot: string.IsNullOrWhiteSpace(_shell.CacheDirectory) ? null : _shell.CacheDirectory,
                CheckNetwork: true,
                RequireElevation: false,
                ProxyUrl: proxy),
            cancellationToken);
        StatusMessage = res.Message;
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(MainWindowViewModel.IsDeveloperMode), StringComparison.Ordinal))
        {
            RefreshChannels();
        }
    }

    private void RefreshChannels(string? preferredId = null)
    {
        string? previousId = preferredId ?? SelectedChannel?.Id;
        Channels.Clear();

        foreach (ChannelInfo channel in ProductCatalog.Channels)
        {
            if (_shell.IsDeveloperMode
                || channel.Category is ChannelCategory.Production or ChannelCategory.Preview or ChannelCategory.PerpetualVL)
            {
                Channels.Add(channel);
            }
        }

        SelectedChannel = Channels.FirstOrDefault(c => string.Equals(c.Id, previousId, StringComparison.OrdinalIgnoreCase))
            ?? Channels.FirstOrDefault(c => string.Equals(c.Id, ProductCatalog.DefaultChannel, StringComparison.OrdinalIgnoreCase))
            ?? Channels[0];
    }

    private async Task ExecuteInstallCoreAsync(bool downloadOnly, bool dryRun, CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        LatestProgress = ProgressEvent.Create(downloadOnly ? "download" : "install", OperationState.Pending, 0, "Starting...");
        try
        {
            List<string> langs = LanguagesText
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();

            List<string> excluded = AppTiles
                .Where(t => !t.IsSelected)
                .Select(t => t.AppId)
                .ToList();

            ConfigurationModel model = PresetService.Expand(
                PresetService.CustomPresetName,
                SelectedProduct.Id,
                SelectedChannel.OdtValue,
                SelectedArch,
                langs.Count > 0 ? langs : null,
                customExcludeApps: excluded);

            model.RemoveMsi = RemoveMsi;
            model.PinIconsToTaskbar = PinIconsToTaskbar;
            model.UpdatesEnabled = UpdatesEnabled;
            model.TargetVersion = string.IsNullOrWhiteSpace(TargetVersion) ? null : TargetVersion.Trim();

            InstallRequest req = new(
                Configuration: model,
                CacheDirectory: string.IsNullOrWhiteSpace(_shell.CacheDirectory) ? null : _shell.CacheDirectory.Trim(),
                FromCacheDirectory: string.IsNullOrWhiteSpace(FromCacheDirectory) ? null : FromCacheDirectory.Trim(),
                ProxyUrl: string.IsNullOrWhiteSpace(_shell.ProxyUrl) ? null : _shell.ProxyUrl.Trim(),
                Optimize: SelectedOptimization,
                DownloadOnly: downloadOnly,
                DryRun: dryRun);

            Progress<ProgressEvent> progress = new(evt =>
            {
                LatestProgress = evt;
                StatusMessage = $"{evt.Step}: {evt.Message}";
            });

            OperationResult result = await _install.ExecuteAsync(req, progress, cancellationToken);
            StatusMessage = result.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnTilePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_syncingPreset && string.Equals(e.PropertyName, nameof(AppTileItem.IsSelected), StringComparison.Ordinal))
        {
            UpdateExcludeSummaryFromTiles();
        }
    }

    private void ApplyPresetToTiles(string presetName)
    {
        _syncingPreset = true;
        try
        {
            ConfigurationModel model = PresetService.Expand(presetName);
            HashSet<string> excludedSet = new(model.ExcludeApps, StringComparer.OrdinalIgnoreCase);
            foreach (AppTileItem tile in AppTiles)
            {
                tile.IsSelected = !excludedSet.Contains(tile.AppId);
            }
        }
        finally
        {
            _syncingPreset = false;
        }

        UpdateExcludeSummaryFromTiles();
    }

    private void UpdateExcludeSummaryFromTiles()
    {
        List<string> excluded = AppTiles
            .Where(t => !t.IsSelected)
            .Select(t => t.AppId)
            .ToList();

        ExcludeAppsSummary = excluded.Count == 0
            ? "All 12 Office components included (0 excluded)."
            : $"Included: {12 - excluded.Count}/12 • Excluded: {string.Join(", ", excluded)}";
    }

    private static ObservableCollection<AppTileItem> BuildAppTiles()
    {
        return
        [
            Tile(ExcludeAppIds.Word, "Word", "W", "Microsoft Word — Document processor. Click to toggle include/exclude.", "#185ABD", "#2D74DB"),
            Tile(ExcludeAppIds.Excel, "Excel", "X", "Microsoft Excel — Spreadsheets & data analysis. Click to toggle include/exclude.", "#107C41", "#209E58"),
            Tile(ExcludeAppIds.PowerPoint, "PowerPoint", "P", "Microsoft PowerPoint — Presentations & slides. Click to toggle include/exclude.", "#C43E1C", "#E05B38"),
            Tile(ExcludeAppIds.Outlook, "Outlook", "O", "Microsoft Outlook — Email, calendar & contacts. Click to toggle include/exclude.", "#0078D4", "#2899F5"),
            Tile(ExcludeAppIds.OneNote, "OneNote", "N", "Microsoft OneNote — Digital notebooks. Click to toggle include/exclude.", "#7719AA", "#9C37D1"),
            Tile(ExcludeAppIds.Teams, "Teams", "T", "Microsoft Teams — Chat & meetings client (excluded in Barebones & Full presets).", "#5059C9", "#727AE8"),
            Tile(ExcludeAppIds.Access, "Access", "A", "Microsoft Access — Desktop relational database (excluded in Barebones).", "#A4373A", "#C94E52"),
            Tile(ExcludeAppIds.Publisher, "Publisher", "Pb", "Microsoft Publisher — Desktop page layout (excluded in Barebones).", "#077568", "#0D9C8B"),
            Tile(ExcludeAppIds.OneDrive, "OneDrive", "OD", "OneDrive desktop sync client (excluded in Barebones).", "#0364B8", "#1B82DB"),
            Tile(ExcludeAppIds.Bing, "Bing", "B", "Microsoft Search in Bing browser extension (excluded in Barebones & Full presets).", "#008373", "#0CA694"),
            Tile(ExcludeAppIds.Groove, "Groove", "G", "Legacy OneDrive for Business sync client (Groove, excluded in Barebones).", "#0F703B", "#1A9452"),
            Tile(ExcludeAppIds.Lync, "Lync", "L", "Legacy Skype for Business (Lync) client (excluded in Barebones).", "#00AFF0", "#38C6F9")
        ];
    }

    private static AppTileItem Tile(string id, string name, string badge, string tooltip, string startHex, string endHex)
    {
        Color start = (Color)ColorConverter.ConvertFromString(startHex);
        Color end = (Color)ColorConverter.ConvertFromString(endHex);
        return new AppTileItem(id, name, badge, tooltip, start, end, isSelected: true);
    }
}
