using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Omi.Gui.Controls;

/// <summary>
/// Accent-bordered option card container used across OMI views.
/// </summary>
public partial class OptionCard : UserControl
{
    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(
        nameof(Header), typeof(string), typeof(OptionCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(OptionCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(OptionCard), new PropertyMetadata(SystemParameters.WindowGlassBrush));

    public static readonly DependencyProperty BoxBackgroundProperty = DependencyProperty.Register(
        nameof(BoxBackground),
        typeof(Brush),
        typeof(OptionCard),
        new PropertyMetadata(new SolidColorBrush(Color.FromArgb(12, 128, 128, 128))));

    public static readonly DependencyProperty BoxBorderBrushProperty = DependencyProperty.Register(
        nameof(BoxBorderBrush),
        typeof(Brush),
        typeof(OptionCard),
        new PropertyMetadata(new SolidColorBrush(Color.FromArgb(40, 0, 0, 0))));

    public static readonly DependencyProperty CardContentProperty = DependencyProperty.Register(
        nameof(CardContent), typeof(object), typeof(OptionCard), new PropertyMetadata(null));

    public OptionCard()
    {
        InitializeComponent();
    }

    public string Header
    {
        get => (string)GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public Brush BoxBackground
    {
        get => (Brush)GetValue(BoxBackgroundProperty);
        set => SetValue(BoxBackgroundProperty, value);
    }

    public Brush BoxBorderBrush
    {
        get => (Brush)GetValue(BoxBorderBrushProperty);
        set => SetValue(BoxBorderBrushProperty, value);
    }

    public object? CardContent
    {
        get => GetValue(CardContentProperty);
        set => SetValue(CardContentProperty, value);
    }
}
