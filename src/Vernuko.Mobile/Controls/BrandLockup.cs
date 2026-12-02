using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Vernuko.Mobile.Controls;

/// <summary>The Vernuko logo with the program's name next to it ("Vernuko Stok"), as on the website and in Windows.</summary>
public sealed class BrandLockup : StackPanel
{
    public static readonly StyledProperty<string?> ProgramNameProperty = AvaloniaProperty.Register<BrandLockup, string?>(nameof(ProgramName));

    public static readonly StyledProperty<double> MarkHeightProperty = AvaloniaProperty.Register<BrandLockup, double>(nameof(MarkHeight), 26);

    public static readonly StyledProperty<IBrush?> BrandBrushProperty = AvaloniaProperty.Register<BrandLockup, IBrush?>(nameof(BrandBrush));

    private readonly Avalonia.Controls.Shapes.Path _mark = new() { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
    private readonly Avalonia.Controls.Shapes.Path _word = new() { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _program = new() { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.Medium };

    public BrandLockup()
    {
        Orientation = Orientation.Horizontal;
        Children.Add(_mark);
        Children.Add(_word);
        Children.Add(_program);
        Apply();
    }

    public string? ProgramName
    {
        get => GetValue(ProgramNameProperty);
        set => SetValue(ProgramNameProperty, value);
    }

    public double MarkHeight
    {
        get => GetValue(MarkHeightProperty);
        set => SetValue(MarkHeightProperty, value);
    }

    public IBrush? BrandBrush
    {
        get => GetValue(BrandBrushProperty);
        set => SetValue(BrandBrushProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _mark.Data = Resource("LogoMark") as Geometry;
        _word.Data = Resource("LogoWordmark") as Geometry;
        Apply();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ProgramNameProperty || change.Property == MarkHeightProperty || change.Property == BrandBrushProperty)
        {
            Apply();
        }
    }

    private object? Resource(string key) => this.TryFindResource(key, out var value) ? value : null;

    private void Apply()
    {
        var brush = BrandBrush ?? Resource("BrandLogoBrush") as IBrush ?? Brushes.Black;
        var h = MarkHeight;
        _mark.Height = h;
        _mark.Fill = brush;
        _word.Height = h * 0.73;
        _word.Margin = new Thickness(h * 0.3, 0, 0, 0);
        _word.Fill = brush;
        _program.Text = ProgramName;
        _program.IsVisible = !string.IsNullOrEmpty(ProgramName);
        _program.FontSize = h * 0.92;
        _program.Foreground = brush;
        _program.Margin = new Thickness(h * 0.27, 0, 0, h * 0.04);
    }
}
