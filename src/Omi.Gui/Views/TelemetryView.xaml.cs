using System.Windows.Controls;
using Omi.Gui.ViewModels;

namespace Omi.Gui.Views;

/// <summary>
/// Telemetry and privacy hardening view.
/// </summary>
public partial class TelemetryView : Page
{
    public TelemetryView(TelemetryViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
