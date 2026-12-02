using Avalonia;
using Avalonia.Controls;

namespace Vernuko.Mobile.Controls;

/// <summary>
/// Equal columns that never ask for more than the available width (the iPhone tab bar). UniformGrid asks for
/// columns × the widest child, which layout rounding can push past the screen edge by a point or two.
/// </summary>
public sealed class EqualColumns : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var visible = Children.Where(c => c.IsVisible).ToList();
        if (visible.Count == 0)
        {
            return default;
        }

        var cell = double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : availableSize.Width / visible.Count;
        double height = 0, widest = 0;
        foreach (var child in visible)
        {
            child.Measure(new Size(cell, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);
            widest = Math.Max(widest, child.DesiredSize.Width);
        }

        return new Size(double.IsInfinity(availableSize.Width) ? widest * visible.Count : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var visible = Children.Where(c => c.IsVisible).ToList();
        if (visible.Count == 0)
        {
            return finalSize;
        }

        var cell = finalSize.Width / visible.Count;
        for (var i = 0; i < visible.Count; i++)
        {
            visible[i].Arrange(new Rect(i * cell, 0, cell, finalSize.Height));
        }

        return finalSize;
    }
}
