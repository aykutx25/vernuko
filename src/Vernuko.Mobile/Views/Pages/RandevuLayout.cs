using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Vernuko.Presentation.Common;

namespace Vernuko.Mobile.Randevu;

/// <summary>
/// List and detail of the Randevu screens. Side by side when <see cref="IsWide"/> (iPad landscape); otherwise one at a
/// time, the detail replacing the list while <see cref="ShowDetail"/> is set (iPhone, iPad portrait). The first child is
/// the list, the second the detail; each brings its own scroll viewer. One of the two has a fixed width
/// (<see cref="MasterWidth"/>, or <see cref="DetailWidth"/> when that is set), the other takes the rest.
/// </summary>
public sealed class MasterDetail : Panel
{
    public static readonly StyledProperty<bool> IsWideProperty = AvaloniaProperty.Register<MasterDetail, bool>(nameof(IsWide));

    public static readonly StyledProperty<bool> ShowDetailProperty = AvaloniaProperty.Register<MasterDetail, bool>(nameof(ShowDetail));

    public static readonly StyledProperty<double> MasterWidthProperty = AvaloniaProperty.Register<MasterDetail, double>(nameof(MasterWidth), 380);

    public static readonly StyledProperty<double> DetailWidthProperty = AvaloniaProperty.Register<MasterDetail, double>(nameof(DetailWidth), double.NaN);

    public static readonly StyledProperty<double> GapProperty = AvaloniaProperty.Register<MasterDetail, double>(nameof(Gap), 1);

    static MasterDetail()
    {
        AffectsMeasure<MasterDetail>(IsWideProperty, ShowDetailProperty, MasterWidthProperty, DetailWidthProperty, GapProperty);
    }

    public bool IsWide
    {
        get => GetValue(IsWideProperty);
        set => SetValue(IsWideProperty, value);
    }

    public bool ShowDetail
    {
        get => GetValue(ShowDetailProperty);
        set => SetValue(ShowDetailProperty, value);
    }

    public double MasterWidth
    {
        get => GetValue(MasterWidthProperty);
        set => SetValue(MasterWidthProperty, value);
    }

    public double DetailWidth
    {
        get => GetValue(DetailWidthProperty);
        set => SetValue(DetailWidthProperty, value);
    }

    /// <summary>Space between the two columns (a hairline by default; the panel's background shows through).</summary>
    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsWideProperty || change.Property == ShowDetailProperty)
        {
            UpdateChildren();
        }
    }

    protected override void ChildrenChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        base.ChildrenChanged(sender, e);
        UpdateChildren();
    }

    private void UpdateChildren()
    {
        if (Children.Count < 2)
        {
            return;
        }

        Children[0].IsVisible = IsWide || !ShowDetail;
        Children[1].IsVisible = IsWide || ShowDetail;
    }

    private (double Master, double Detail) Widths(double width)
    {
        if (!double.IsNaN(DetailWidth))
        {
            var detail = Math.Min(DetailWidth, width / 2);
            return (Math.Max(0, width - detail - Gap), detail);
        }

        var master = Math.Min(MasterWidth, width / 2);
        return (master, Math.Max(0, width - master - Gap));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count < 2)
        {
            foreach (var child in Children)
            {
                child.Measure(availableSize);
            }

            return availableSize;
        }

        if (IsWide && !double.IsInfinity(availableSize.Width))
        {
            var (master, detail) = Widths(availableSize.Width);
            Children[0].Measure(availableSize.WithWidth(master));
            Children[1].Measure(availableSize.WithWidth(detail));
        }
        else
        {
            Children[ShowDetail ? 1 : 0].Measure(availableSize);
        }

        return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 0 : availableSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count < 2)
        {
            foreach (var child in Children)
            {
                child.Arrange(new Rect(finalSize));
            }

            return finalSize;
        }

        if (IsWide)
        {
            var (master, detail) = Widths(finalSize.Width);
            Children[0].Arrange(new Rect(0, 0, master, finalSize.Height));
            Children[1].Arrange(new Rect(finalSize.Width - detail, 0, detail, finalSize.Height));
        }
        else
        {
            Children[ShowDetail ? 1 : 0].Arrange(new Rect(finalSize));
        }

        return finalSize;
    }
}

/// <summary>
/// Equal tiles in as many columns as fit (at least <see cref="MinTileWidth"/> wide, at most <see cref="MaxColumns"/>);
/// one column below <see cref="SingleColumnBelow"/>. Tiles of a row share its height. Hidden children take no space.
/// </summary>
public sealed class TileGrid : Panel
{
    public static readonly StyledProperty<double> MinTileWidthProperty = AvaloniaProperty.Register<TileGrid, double>(nameof(MinTileWidth), 150);

    public static readonly StyledProperty<int> MaxColumnsProperty = AvaloniaProperty.Register<TileGrid, int>(nameof(MaxColumns), 4);

    public static readonly StyledProperty<double> SingleColumnBelowProperty = AvaloniaProperty.Register<TileGrid, double>(nameof(SingleColumnBelow));

    public static readonly StyledProperty<double> GapProperty = AvaloniaProperty.Register<TileGrid, double>(nameof(Gap), 10);

    static TileGrid()
    {
        AffectsMeasure<TileGrid>(MinTileWidthProperty, MaxColumnsProperty, SingleColumnBelowProperty, GapProperty);
    }

    public double MinTileWidth
    {
        get => GetValue(MinTileWidthProperty);
        set => SetValue(MinTileWidthProperty, value);
    }

    public int MaxColumns
    {
        get => GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    public double SingleColumnBelow
    {
        get => GetValue(SingleColumnBelowProperty);
        set => SetValue(SingleColumnBelowProperty, value);
    }

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    /// <summary>Never more columns than tiles: a lone field (price without duration) takes the whole row.</summary>
    private int Columns(double width, int count)
    {
        var max = Math.Max(1, Math.Min(MaxColumns, count));
        if (double.IsInfinity(width))
        {
            return max;
        }

        if (width < SingleColumnBelow)
        {
            return 1;
        }

        var n = (int)((width + Gap) / (MinTileWidth + Gap));
        return Math.Clamp(n, 1, max);
    }

    private List<Control> Visible() => Children.Where(c => c.IsVisible).ToList();

    protected override Size MeasureOverride(Size availableSize)
    {
        var children = Visible();
        var columns = Columns(availableSize.Width, children.Count);
        var tile = double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : Math.Max(0, Math.Floor((availableSize.Width - (Gap * (columns - 1))) / columns));
        double height = 0, widest = 0;
        for (var start = 0; start < children.Count; start += columns)
        {
            double row = 0;
            foreach (var child in children.Skip(start).Take(columns))
            {
                child.Measure(new Size(tile, double.PositiveInfinity));
                row = Math.Max(row, child.DesiredSize.Height);
                widest = Math.Max(widest, child.DesiredSize.Width);
            }

            height += row + (start > 0 ? Gap : 0);
        }

        var width = double.IsInfinity(availableSize.Width) ? (widest * Math.Min(columns, children.Count)) + (Gap * Math.Max(0, Math.Min(columns, children.Count) - 1)) : availableSize.Width;
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = Visible();
        var columns = Columns(finalSize.Width, children.Count);
        var step = (finalSize.Width + Gap) / columns;
        double y = 0;
        for (var start = 0; start < children.Count; start += columns)
        {
            var row = children.Skip(start).Take(columns).ToList();
            var height = row.Max(c => c.DesiredSize.Height);
            for (var i = 0; i < row.Count; i++)
            {
                // Whole points: fractional tile edges were rounded past the panel and clipped (a missing right border).
                var left = Math.Round(i * step);
                var right = Math.Min(finalSize.Width, Math.Round(((i + 1) * step) - Gap));
                row[i].Arrange(new Rect(left, y, Math.Max(0, right - left), height));
            }

            y += height + Gap;
        }

        return finalSize;
    }
}

/// <summary>
/// Base of the Randevu list/detail pages. Keeps the page's own view model (<see cref="ModelType"/>) even while the shell
/// swaps pages and the old view briefly inherits the next page's view model; listens to it only while on screen (the
/// shell keeps view models alive, views come and go). <see cref="IsDetailOpen"/>: the detail replaces the list on a
/// phone.
/// </summary>
public class RandevuPage : Vernuko.Mobile.Views.MobilePage
{
    public static readonly StyledProperty<bool> IsDetailOpenProperty = AvaloniaProperty.Register<RandevuPage, bool>(nameof(IsDetailOpen));

    public static readonly StyledProperty<Thickness> DetailBorderProperty = AvaloniaProperty.Register<RandevuPage, Thickness>(nameof(DetailBorder));

    private System.ComponentModel.INotifyPropertyChanged? _model;
    private bool _subscribed;

    public bool IsDetailOpen
    {
        get => GetValue(IsDetailOpenProperty);
        set => SetValue(IsDetailOpenProperty, value);
    }

    /// <summary>A hairline between list and detail when they are side by side.</summary>
    public Thickness DetailBorder
    {
        get => GetValue(DetailBorderProperty);
        set => SetValue(DetailBorderProperty, value);
    }

    protected virtual Type? ModelType => null;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is System.ComponentModel.INotifyPropertyChanged model && ModelType?.IsInstanceOfType(model) == true && !ReferenceEquals(model, _model))
        {
            Unsubscribe();
            _model = model;
            OnModelChanged(model);
            if (Avalonia.VisualTree.VisualExtensions.IsAttachedToVisualTree(this))
            {
                Subscribe();
            }
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Unsubscribe();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsWideProperty)
        {
            DetailBorder = IsWide ? new Thickness(1, 0, 0, 0) : default;
        }
    }

    /// <summary>The page's view model arrived (set the typed property the bindings use).</summary>
    protected virtual void OnModelChanged(object model)
    {
    }

    protected virtual void OnModelPropertyChanged(string? propertyName)
    {
    }

    /// <summary>Scrolls the named scroll viewer to the top (a newly opened detail starts at its title).</summary>
    protected void ScrollToTop(string name) => this.FindControl<ScrollViewer>(name)?.ScrollToHome();

    private void Subscribe()
    {
        if (_model is null || _subscribed)
        {
            return;
        }

        _model.PropertyChanged += OnModelPropertyChanged;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (_model is null || !_subscribed)
        {
            return;
        }

        _model.PropertyChanged -= OnModelPropertyChanged;
        _subscribed = false;
    }

    private void OnModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => OnModelPropertyChanged(e.PropertyName);
}

/// <summary>Small converters of the Randevu screens.</summary>
public static class RandevuConverters
{
    /// <summary>"Selin Demir" → "SD" (avatar circles).</summary>
    public static readonly IValueConverter Initials = new FuncValueConverter<string?, string>(Formatting.Initials);

    /// <summary>A session change for the ledger: +2, -1, 0.</summary>
    public static readonly IValueConverter SessionDelta = new FuncValueConverter<int, string>(n => n.ToString("+0;-0;0", CultureInfo.InvariantCulture));

    /// <summary>A short day for upcoming lists: "2 Ara".</summary>
    public static readonly IValueConverter ShortDay = new FuncValueConverter<object?, string>(value => value is DateTime d
        ? d.ToString("d MMM", Vernuko.Core.TurkishText.Culture)
        : string.Empty);

    /// <summary>True for an amount above zero (kuruş as long).</summary>
    public static readonly IValueConverter PositiveAmount = new FuncValueConverter<long, bool>(n => n > 0);

    /// <summary>0–100 → the sweep of a progress ring in degrees.</summary>
    public static readonly IValueConverter PercentSweep = new FuncValueConverter<int, double>(p => Math.Clamp(p, 0, 100) * 3.6);

    /// <summary>A whole number as "%12".</summary>
    public static readonly IValueConverter Percent = new FuncValueConverter<int, string>(p => "%" + p.ToString(CultureInfo.InvariantCulture));
}
