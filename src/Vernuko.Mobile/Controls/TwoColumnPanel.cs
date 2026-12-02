using Avalonia;
using Avalonia.Controls;

namespace Vernuko.Mobile.Controls;

/// <summary>
/// Two columns when there is room (iPad landscape: main column + a side column of <see cref="SideWidth"/>), one
/// column on a phone (main first, then side). Hidden children take no space.
/// </summary>
public sealed class TwoColumnPanel : Panel
{
    public static readonly StyledProperty<double> SideWidthProperty = AvaloniaProperty.Register<TwoColumnPanel, double>(nameof(SideWidth), 360);

    public static readonly StyledProperty<double> TwoColumnsFromProperty = AvaloniaProperty.Register<TwoColumnPanel, double>(nameof(TwoColumnsFrom), 760);

    public static readonly StyledProperty<double> GapProperty = AvaloniaProperty.Register<TwoColumnPanel, double>(nameof(Gap), 16);

    static TwoColumnPanel()
    {
        AffectsMeasure<TwoColumnPanel>(SideWidthProperty, TwoColumnsFromProperty, GapProperty);
    }

    public double SideWidth
    {
        get => GetValue(SideWidthProperty);
        set => SetValue(SideWidthProperty, value);
    }

    public double TwoColumnsFrom
    {
        get => GetValue(TwoColumnsFromProperty);
        set => SetValue(TwoColumnsFromProperty, value);
    }

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    private bool IsTwoColumns(double width) => !double.IsInfinity(width) && width >= TwoColumnsFrom && Visible().Count == 2;

    private List<Control> Visible() => Children.Where(c => c.IsVisible).Take(2).ToList();

    protected override Size MeasureOverride(Size availableSize)
    {
        var children = Visible();
        if (IsTwoColumns(availableSize.Width))
        {
            var side = Math.Min(SideWidth, availableSize.Width / 2);
            var main = availableSize.Width - side - Gap;
            children[0].Measure(new Size(main, availableSize.Height));
            children[1].Measure(new Size(side, availableSize.Height));
            return new Size(availableSize.Width, Math.Max(children[0].DesiredSize.Height, children[1].DesiredSize.Height));
        }

        double height = 0, width = 0;
        foreach (var child in children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            height += child.DesiredSize.Height;
            width = Math.Max(width, child.DesiredSize.Width);
        }

        if (children.Count == 2)
        {
            height += Gap;
        }

        return new Size(double.IsInfinity(availableSize.Width) ? width : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = Visible();
        if (IsTwoColumns(finalSize.Width))
        {
            var side = Math.Min(SideWidth, finalSize.Width / 2);
            var main = finalSize.Width - side - Gap;
            children[0].Arrange(new Rect(0, 0, main, finalSize.Height));
            children[1].Arrange(new Rect(main + Gap, 0, side, finalSize.Height));
            return finalSize;
        }

        double y = 0;
        foreach (var child in children)
        {
            child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height));
            y += child.DesiredSize.Height + Gap;
        }

        return finalSize;
    }
}
