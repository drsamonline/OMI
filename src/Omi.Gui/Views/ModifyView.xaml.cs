using System.Windows.Controls;
using Omi.Gui.ViewModels;

namespace Omi.Gui.Views;

/// <summary>
/// In-place modify and uninstall view.
/// </summary>
public partial class ModifyView : Page
{
    public ModifyView(ModifyViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
