using System.Windows.Controls;
using Omi.Gui.ViewModels;

namespace Omi.Gui.Views;

/// <summary>
/// Install workflow view.
/// </summary>
public partial class InstallView : Page
{
    public InstallView(InstallViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
