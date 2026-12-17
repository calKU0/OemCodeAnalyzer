using System.Windows;
using System.Windows.Controls;

namespace OemCodeAnalyzer.App.Common;

/// <summary>
/// Scroll viewer for a whole window: the content fills the window like without it, but never gets smaller than
/// <see cref="ContentMinWidth"/> x <see cref="ContentMinHeight"/> - on a small screen scroll bars appear instead
/// of buttons and fields being cut off or overlapping.
/// </summary>
/// <remarks>
/// A plain ScrollViewer measures its content with infinite size, which would break the star rows and the
/// virtualization of the data grids. Here the content always gets a finite size: the window size or the minimum.
/// </remarks>
public sealed class FitScrollViewer : ScrollViewer
{
    public static readonly DependencyProperty ContentMinWidthProperty = DependencyProperty.Register(
        nameof(ContentMinWidth), typeof(double), typeof(FitScrollViewer),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ContentMinHeightProperty = DependencyProperty.Register(
        nameof(ContentMinHeight), typeof(double), typeof(FitScrollViewer),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public FitScrollViewer()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Focusable = false;
        IsTabStop = false;
    }

    /// <summary>Minimum width of the content (including its margin).</summary>
    public double ContentMinWidth
    {
        get => (double)GetValue(ContentMinWidthProperty);
        set => SetValue(ContentMinWidthProperty, value);
    }

    /// <summary>Minimum height of the content (including its margin).</summary>
    public double ContentMinHeight
    {
        get => (double)GetValue(ContentMinHeightProperty);
        set => SetValue(ContentMinHeightProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (Content is FrameworkElement content && !double.IsInfinity(constraint.Width) && !double.IsInfinity(constraint.Height))
        {
            // A scroll bar in one direction takes space from the other one.
            var narrow = constraint.Width < ContentMinWidth;
            var low = constraint.Height < ContentMinHeight;
            var width = Math.Max(ContentMinWidth, constraint.Width - (low ? SystemParameters.VerticalScrollBarWidth : 0));
            var height = Math.Max(ContentMinHeight, constraint.Height - (narrow ? SystemParameters.HorizontalScrollBarHeight : 0));

            SetSize(content, FrameworkElement.WidthProperty, width - content.Margin.Left - content.Margin.Right);
            SetSize(content, FrameworkElement.HeightProperty, height - content.Margin.Top - content.Margin.Bottom);
        }

        return base.MeasureOverride(constraint);
    }

    private static void SetSize(FrameworkElement content, DependencyProperty property, double value)
    {
        value = Math.Max(0, Math.Floor(value));
        if (!((double)content.GetValue(property)).Equals(value))
        {
            content.SetValue(property, value);
        }
    }
}
