using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Omi.Core.Logging;

namespace Omi.Gui.ViewModels;

/// <summary>
/// ViewModel for tailing the current run log and opening the log folder in Explorer.
/// </summary>
public sealed partial class LogViewModel : ObservableObject
{
    [ObservableProperty]
    private string _logFilePath;

    [ObservableProperty]
    private string _logContent = string.Empty;

    public LogViewModel(ILogService log)
    {
        ArgumentNullException.ThrowIfNull(log);
        _logFilePath = log.LogFilePath;
        Refresh();
    }

    [RelayCommand]
    private void Refresh()
    {
        if (string.IsNullOrWhiteSpace(LogFilePath) || !File.Exists(LogFilePath))
        {
            LogContent = "No log entries written yet.";
            return;
        }

        using FileStream fs = new(LogFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using StreamReader reader = new(fs);
        LogContent = reader.ReadToEnd();
    }

    [RelayCommand]
    private void OpenInExplorer()
    {
        string? dir = Path.GetDirectoryName(LogFilePath);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{dir}\"",
            UseShellExecute = true
        });
    }
}
