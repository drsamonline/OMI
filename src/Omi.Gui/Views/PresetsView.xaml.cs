using System.Windows.Controls;
using Omi.Gui.ViewModels;

namespace Omi.Gui.Views;

/// <summary>
/// Presets and generated XML preview view.
/// </summary>
public partial class PresetsView : Page
{
    public PresetsView(PresetsViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
