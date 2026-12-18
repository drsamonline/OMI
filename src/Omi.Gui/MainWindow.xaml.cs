using System.Windows;
using System.Windows.Input;
using Omi.Gui.Services;
using Omi.Gui.ViewModels;
using Omi.Gui.Views;
using Wpf.Ui.Controls;

namespace Omi.Gui;

/// <summary>
/// Main Fluent navigation shell hosting all 8 OMI views.
/// </summary>
public partial class MainWindow : FluentWindow
{
    private readonly MainWindowViewModel _viewModel;
    private int _currentViewIndex;

    /// <summary>
    /// All 8 top-level navigation views defined in <c>plan.md §8.2</c>.
    /// </summary>
    public static IReadOnlyList<Type> AllViewTypes { get; } =
    [
        typeof(DashboardView),
        typeof(InstallView),
        typeof(ModifyView),
        typeof(TelemetryView),
        typeof(ChannelsView),
        typeof(PresetsView),
        typeof(LogView),
        typeof(SettingsView)
    ];

    public MainWindow(OmiServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(container);

        _viewModel = container.MainWindowViewModel;
        DataContext = _viewModel;
        InitializeComponent();

        RootNavigation.SetPageProviderService(container);
        Loaded += OnLoaded;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    public bool NavigateTo(Type pageType)
    {
        int idx = -1;
        for (int i = 0; i < AllViewTypes.Count; i++)
        {
            if (AllViewTypes[i] == pageType)
            {
                idx = i;
                break;
            }
        }

        if (idx >= 0)
        {
            _currentViewIndex = idx;
        }

        if (RootNavigation.SelectedItem?.TargetPageType == pageType)
        {
            return true;
        }

        return RootNavigation.Navigate(pageType);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        NavigateTo(typeof(DashboardView));
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.Control)
        {
            _currentViewIndex = (_currentViewIndex + 1) % AllViewTypes.Count;
            NavigateTo(AllViewTypes[_currentViewIndex]);
            e.Handled = true;
        }
    }
}
