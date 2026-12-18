using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Omi.Core.Models;
using Wpf.Ui.Appearance;

namespace Omi.Gui.ViewModels;

/// <summary>
/// ViewModel for preferences, Developer Mode toggle, and About attribution (<see cref="OmiAbout"/>).
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly MainWindowViewModel _shell;

    [ObservableProperty]
    private string _cacheDirectory;

    [ObservableProperty]
    private string _proxyUrl;

    [ObservableProperty]
    private string _selectedTheme = "Light";

    [ObservableProperty]
    private string _statusMessage = "Settings ready.";

    public SettingsViewModel(MainWindowViewModel shell)
    {
        _shell = shell;
        _cacheDirectory = shell.CacheDirectory;
        _proxyUrl = shell.ProxyUrl;
    }

    public MainWindowViewModel Shell => _shell;
    public IReadOnlyList<string> Themes { get; } = ["Light", "Dark", "System"];

    public string AppDisplayName { get; } = OmiAbout.ApplicationName;
    public string AppVersion { get; } = $"v{OmiAbout.Version}";
    public string AuthorName { get; } = OmiAbout.Author;
    public string WebsiteUrl { get; } = OmiAbout.Website;
    public string LicenseName { get; } = OmiAbout.License;

    [RelayCommand]
    private void ApplySettings()
    {
        string trimmedProxy = ProxyUrl.Trim();
        if (!string.IsNullOrEmpty(trimmedProxy)
            && (!Uri.TryCreate(trimmedProxy, UriKind.Absolute, out Uri? parsedUri)
                || (parsedUri.Scheme != Uri.UriSchemeHttp && parsedUri.Scheme != Uri.UriSchemeHttps)))
        {
            StatusMessage = "Invalid proxy URL. Expected http:// or https:// URL.";
            return;
        }

        ApplicationTheme theme = SelectedTheme switch
        {
            "Dark" => ApplicationTheme.Dark,
            "Light" => ApplicationTheme.Light,
            _ => ApplicationTheme.Unknown
        };

        if (theme == ApplicationTheme.Unknown)
        {
            ApplicationThemeManager.ApplySystemTheme();
        }
        else
        {
            ApplicationThemeManager.Apply(theme);
        }

        _shell.CacheDirectory = string.IsNullOrWhiteSpace(CacheDirectory)
            ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "omi-cache")
            : CacheDirectory.Trim();
        _shell.ProxyUrl = trimmedProxy;
        CacheDirectory = _shell.CacheDirectory;
        ProxyUrl = trimmedProxy;

        StatusMessage = $"Applied '{SelectedTheme}' theme and runtime preferences.";
    }

    [RelayCommand]
    private void OpenWebsite()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = WebsiteUrl,
            UseShellExecute = true
        });
    }
}
