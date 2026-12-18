using System.Windows.Controls;
using Omi.Gui.ViewModels;

namespace Omi.Gui.Views;

/// <summary>
/// Update channel viewer and switcher view.
/// </summary>
public partial class ChannelsView : Page
{
    public ChannelsView(ChannelsViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
