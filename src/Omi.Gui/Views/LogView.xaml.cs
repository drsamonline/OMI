using System.Windows.Controls;
using Omi.Gui.ViewModels;

namespace Omi.Gui.Views;

/// <summary>
/// Live run log viewer.
/// </summary>
public partial class LogView : Page
{
    public LogView(LogViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
