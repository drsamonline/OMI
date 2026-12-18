using System.Windows;
using Wpf.Ui.Controls;

namespace Omi.Gui.Controls;

/// <summary>
/// Confirmation dialog with a red Danger primary button for destructive actions per <c>plan.md §8.3</c>.
/// </summary>
public partial class ConfirmDangerDialog : FluentWindow
{
    public ConfirmDangerDialog(string title, string message, string confirmButtonText)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        BodyText.Text = message;
        DangerButton.Content = confirmButtonText;
    }

    public static bool Confirm(string title, string message, string confirmButtonText)
    {
        ConfirmDangerDialog dialog = new(title, message, confirmButtonText);
        if (Application.Current?.MainWindow is Window owner && owner.IsLoaded)
        {
            dialog.Owner = owner;
        }

        return dialog.ShowDialog() == true;
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
