using Omi.Core.Logging;
using Omi.Core.Native;
using Omi.Core.Services;
using Omi.Core.StateMachine;
using Omi.Gui.ViewModels;
using Omi.Gui.Views;
using Wpf.Ui.Abstractions;

namespace Omi.Gui.Services;

/// <summary>
/// Hand-rolled DI-lite composition root and <see cref="INavigationViewPageProvider"/> for <c>Omi.Gui</c>.
/// </summary>
public sealed class OmiServiceContainer : INavigationViewPageProvider, IDisposable
{
    private readonly LogService? _ownedLog;
    private readonly DownloadService? _ownedDownload;

    public OmiServiceContainer(
        IDetectService detect,
        IPreflightService preflight,
        IDownloadService download,
        IOdtService odt,
        IInstallService install,
        ITelemetryService telemetry,
        IChannelService channel,
        IModifyService modify,
        IOfficeAuditService audit,
        ILogService log)
    {
        Detect = detect;
        Preflight = preflight;
        Download = download;
        Odt = odt;
        Install = install;
        Telemetry = telemetry;
        Channel = channel;
        Modify = modify;
        Audit = audit;
        Log = log;

        MainWindowViewModel = new MainWindowViewModel();
        DashboardViewModel = new DashboardViewModel(detect, channel, audit, telemetry, MainWindowViewModel);
        InstallViewModel = new InstallViewModel(install, preflight, MainWindowViewModel);
        ModifyViewModel = new ModifyViewModel(detect, modify, audit, MainWindowViewModel);
        TelemetryViewModel = new TelemetryViewModel(telemetry, MainWindowViewModel);
        ChannelsViewModel = new ChannelsViewModel(channel, MainWindowViewModel);
        PresetsViewModel = new PresetsViewModel();
        LogViewModel = new LogViewModel(log);
        SettingsViewModel = new SettingsViewModel(MainWindowViewModel);
    }

    private OmiServiceContainer(
        LogService ownedLog,
        DownloadService ownedDownload,
        IDetectService detect,
        IPreflightService preflight,
        IOdtService odt,
        IInstallService install,
        ITelemetryService telemetry,
        IChannelService channel,
        IModifyService modify,
        IOfficeAuditService audit)
        : this(detect, preflight, ownedDownload, odt, install, telemetry, channel, modify, audit, ownedLog)
    {
        _ownedLog = ownedLog;
        _ownedDownload = ownedDownload;
    }

    public IDetectService Detect { get; }
    public IPreflightService Preflight { get; }
    public IDownloadService Download { get; }
    public IOdtService Odt { get; }
    public IInstallService Install { get; }
    public ITelemetryService Telemetry { get; }
    public IChannelService Channel { get; }
    public IModifyService Modify { get; }
    public IOfficeAuditService Audit { get; }
    public ILogService Log { get; }

    public MainWindowViewModel MainWindowViewModel { get; }
    public DashboardViewModel DashboardViewModel { get; }
    public InstallViewModel InstallViewModel { get; }
    public ModifyViewModel ModifyViewModel { get; }
    public TelemetryViewModel TelemetryViewModel { get; }
    public ChannelsViewModel ChannelsViewModel { get; }
    public PresetsViewModel PresetsViewModel { get; }
    public LogViewModel LogViewModel { get; }
    public SettingsViewModel SettingsViewModel { get; }

    public static OmiServiceContainer CreateDefault()
    {
        LogService log = new("gui");
        ProcessRunner processRunner = new();
        WindowsRegistryReader regReader = new();
        WindowsRegistryWriter regWriter = new();
        WindowsEnvironmentProbe envProbe = new();
        OmiHttpClientFactory httpFactory = new();
        SchtasksInterop schtasks = new(processRunner);
        WindowsHostsFileStore hosts = new();
        CheckpointStore checkpoints = new();

        DetectService detect = new(regReader);
        PreflightService preflight = new(detect, envProbe, httpFactory, log);
        DownloadService download = new(httpFactory, log);
        OdtService odt = new(processRunner, httpFactory, log);
        TelemetryService telemetry = new(regWriter, schtasks, hosts, log);
        InstallService install = new(preflight, download, odt, checkpoints, log, telemetry);
        ChannelService channel = new(regReader, regWriter, envProbe, processRunner, detect, log);
        ModifyService modify = new(detect, preflight, odt, channel, checkpoints, log, telemetry);
        OfficeAuditService audit = new(detect, regReader, schtasks, hosts, envProbe, log);

        return new OmiServiceContainer(log, download, detect, preflight, odt, install, telemetry, channel, modify, audit);
    }

    public object? GetPage(Type pageType)
    {
        if (pageType == typeof(DashboardView))
        {
            return new DashboardView(DashboardViewModel);
        }

        if (pageType == typeof(InstallView))
        {
            return new InstallView(InstallViewModel);
        }

        if (pageType == typeof(ModifyView))
        {
            return new ModifyView(ModifyViewModel);
        }

        if (pageType == typeof(TelemetryView))
        {
            return new TelemetryView(TelemetryViewModel);
        }

        if (pageType == typeof(ChannelsView))
        {
            return new ChannelsView(ChannelsViewModel);
        }

        if (pageType == typeof(PresetsView))
        {
            return new PresetsView(PresetsViewModel);
        }

        if (pageType == typeof(LogView))
        {
            return new LogView(LogViewModel);
        }

        if (pageType == typeof(SettingsView))
        {
            return new SettingsView(SettingsViewModel);
        }

        return null;
    }

    public void Dispose()
    {
        _ownedDownload?.Dispose();
        _ownedLog?.Dispose();
    }
}
