using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Omi.Core.Models;

namespace Omi.Gui.ViewModels;

/// <summary>
/// Shell ViewModel coordinating global title, Developer Mode, and shared cache/proxy preferences.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty]
    private string _applicationTitle = OmiAbout.ApplicationName;

    [ObservableProperty]
    private string _statusBanner = $"Created by {OmiAbout.Author} • {OmiAbout.Website}";

    [ObservableProperty]
    private bool _isDeveloperMode;

    [ObservableProperty]
    private string _cacheDirectory = Path.Combine(Path.GetTempPath(), "omi-cache");

    [ObservableProperty]
    private string _proxyUrl = Environment.GetEnvironmentVariable("HTTPS_PROXY") ?? string.Empty;
}
