using System.Windows.Controls;
using Omi.Gui.ViewModels;

namespace Omi.Gui.Views;

/// <summary>
/// Application settings view.
/// </summary>
public partial class SettingsView : Page
{
    public SettingsView(SettingsViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
