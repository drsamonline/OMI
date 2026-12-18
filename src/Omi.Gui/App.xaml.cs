using System.Diagnostics;
using System.Windows;
using Omi.Gui.Services;

namespace Omi.Gui;

/// <summary>
/// Application composition root managing <see cref="OmiServiceContainer"/> lifetime.
/// </summary>
public partial class App : Application
{
    private OmiServiceContainer? _container;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _container = OmiServiceContainer.CreateDefault();
        MainWindow window = new(_container);
        MainWindow = window;

        bool smokeMode = string.Equals(Environment.GetEnvironmentVariable("OMI_GUI_TEST_MODE"), "1", StringComparison.Ordinal)
            || e.Args.Any(a => string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase));

        if (smokeMode)
        {
            _container.MainWindowViewModel.IsDeveloperMode = true;
            using BindingErrorCollector bindingListener = new();
            window.Show();
            foreach (Type viewType in global::Omi.Gui.MainWindow.AllViewTypes)
            {
                if (!window.NavigateTo(viewType))
                {
                    _container.Log.LogError($"Smoke test failed to navigate to {viewType.FullName}");
                    Shutdown(1);
                    return;
                }
            }

            foreach (string err in bindingListener.Errors)
            {
                _container.Log.LogError($"Smoke test binding error: {err}");
            }

            window.Close();
            Shutdown(bindingListener.Errors.Count == 0 ? 0 : 2);
            return;
        }

        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _container?.Dispose();
        base.OnExit(e);
    }

    private sealed class BindingErrorCollector : TraceListener
    {
        public List<string> Errors { get; } = [];

        public BindingErrorCollector()
        {
            PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error | SourceLevels.Warning;
            PresentationTraceSources.DataBindingSource.Listeners.Add(this);
        }

        public override void Write(string? message)
        {
            if (!string.IsNullOrWhiteSpace(message))
            {
                Errors.Add(message);
            }
        }

        public override void WriteLine(string? message)
        {
            if (!string.IsNullOrWhiteSpace(message))
            {
                Errors.Add(message);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                PresentationTraceSources.DataBindingSource.Listeners.Remove(this);
            }

            base.Dispose(disposing);
        }
    }
}
