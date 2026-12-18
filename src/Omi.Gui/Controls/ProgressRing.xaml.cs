using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Omi.Core.Native;
using Omi.Core.StateMachine;

namespace Omi.Gui.Controls;

/// <summary>
/// Animated circular progress ring and step breadcrumb driven by <see cref="ProgressEvent"/>.
/// </summary>
public partial class ProgressRing : UserControl
{
    private static readonly string[] OrderedSteps =
        ["detect", "preflight", "plan", "download", "install", "optimize", "verify", "done"];

    public static readonly DependencyProperty EventProperty = DependencyProperty.Register(
        nameof(Event),
        typeof(ProgressEvent),
        typeof(ProgressRing),
        new PropertyMetadata(null, OnEventChanged));

    public static readonly DependencyProperty PercentTextProperty = DependencyProperty.Register(
        nameof(PercentText), typeof(string), typeof(ProgressRing), new PropertyMetadata("0%"));

    public static readonly DependencyProperty StepBreadcrumbProperty = DependencyProperty.Register(
        nameof(StepBreadcrumb),
        typeof(string),
        typeof(ProgressRing),
        new PropertyMetadata("Detect → Preflight → Plan → Download → Install → Optimize → Verify → Done"));

    public static readonly DependencyProperty StatusTextProperty = DependencyProperty.Register(
        nameof(StatusText), typeof(string), typeof(ProgressRing), new PropertyMetadata("Ready"));

    public static readonly DependencyProperty BytesSummaryProperty = DependencyProperty.Register(
        nameof(BytesSummary), typeof(string), typeof(ProgressRing), new PropertyMetadata(string.Empty));

    public ProgressRing()
    {
        InitializeComponent();
        UpdateArc(0);
    }

    public ProgressEvent? Event
    {
        get => (ProgressEvent?)GetValue(EventProperty);
        set => SetValue(EventProperty, value);
    }

    public string PercentText
    {
        get => (string)GetValue(PercentTextProperty);
        private set => SetValue(PercentTextProperty, value);
    }

    public string StepBreadcrumb
    {
        get => (string)GetValue(StepBreadcrumbProperty);
        private set => SetValue(StepBreadcrumbProperty, value);
    }

    public string StatusText
    {
        get => (string)GetValue(StatusTextProperty);
        private set => SetValue(StatusTextProperty, value);
    }

    public string BytesSummary
    {
        get => (string)GetValue(BytesSummaryProperty);
        private set => SetValue(BytesSummaryProperty, value);
    }

    private static void OnEventChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ProgressRing ring)
        {
            ring.ApplyEvent(e.NewValue as ProgressEvent);
        }
    }

    private void ApplyEvent(ProgressEvent? evt)
    {
        if (evt is null)
        {
            PercentText = "0%";
            StatusText = "Ready";
            BytesSummary = string.Empty;
            UpdateArc(0);
            return;
        }

        PercentText = $"{evt.Percent}%";
        StatusText = string.IsNullOrWhiteSpace(evt.SubStep)
            ? evt.Message
            : $"{evt.Message} ({evt.SubStep})";

        StepBreadcrumb = BuildBreadcrumb(evt.Step);
        BytesSummary = evt.BytesTotal > 0
            ? $"{OmiPaths.FormatByteSize(evt.BytesDone)} / {OmiPaths.FormatByteSize(evt.BytesTotal)}"
            : string.Empty;

        UpdateArc(evt.Percent);
    }

    private void UpdateArc(int percent)
    {
        double clamped = Math.Clamp(percent, 0, 100);
        if (clamped <= 0)
        {
            ArcPath.Data = Geometry.Empty;
            return;
        }

        const double radius = 19.5;
        const double center = 22.0;
        double angle = clamped >= 100 ? 359.99 : clamped * 3.6;
        double radians = (angle - 90.0) * Math.PI / 180.0;

        Point start = new(center, center - radius);
        Point end = new(
            center + (radius * Math.Cos(radians)),
            center + (radius * Math.Sin(radians)));

        bool isLargeArc = angle > 180.0;
        PathFigure figure = new()
        {
            StartPoint = start,
            IsClosed = false,
            Segments =
            [
                new ArcSegment(end, new Size(radius, radius), 0, isLargeArc, SweepDirection.Clockwise, true)
            ]
        };

        PathGeometry geometry = new([figure]);
        geometry.Freeze();
        ArcPath.Data = geometry;
    }

    private static string BuildBreadcrumb(string activeStep)
    {
        return string.Join(" → ", OrderedSteps.Select(s =>
            string.Equals(s, activeStep, StringComparison.OrdinalIgnoreCase)
                ? $"[{s.ToUpperInvariant()}]"
                : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s)));
    }
}
