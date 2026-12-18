using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Omi.Gui.Models;

/// <summary>
/// Interactive tile item representing a single Office application in <c>ExcludeAppIds</c>.
/// </summary>
public sealed partial class AppTileItem : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public AppTileItem(
        string appId,
        string displayName,
        string badgeText,
        string tooltip,
        Color startColor,
        Color endColor,
        bool isSelected)
    {
        AppId = appId;
        DisplayName = displayName;
        BadgeText = badgeText;
        Tooltip = tooltip;
        StartColor = startColor;
        EndColor = endColor;
        BorderBrush = new SolidColorBrush(startColor);
        BorderBrush.Freeze();

        SelectedGradientBrush = new LinearGradientBrush(startColor, endColor, 45.0);
        SelectedGradientBrush.Freeze();

        UnselectedTintBrush = new SolidColorBrush(Color.FromArgb(24, startColor.R, startColor.G, startColor.B));
        UnselectedTintBrush.Freeze();

        _isSelected = isSelected;
    }

    public string AppId { get; }
    public string DisplayName { get; }
    public string BadgeText { get; }
    public string Tooltip { get; }
    public Color StartColor { get; }
    public Color EndColor { get; }
    public SolidColorBrush BorderBrush { get; }
    public LinearGradientBrush SelectedGradientBrush { get; }
    public SolidColorBrush UnselectedTintBrush { get; }
}
