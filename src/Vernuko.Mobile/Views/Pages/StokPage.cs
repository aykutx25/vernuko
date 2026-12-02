using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.VisualTree;
using Vernuko.Core;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Base of the Vernuko Stok screens (sales, products, purchases, counting). Adds what the view models leave to the
/// screen: the tab chosen with the segmented control, the phone's list → detail step (on the iPad both are shown
/// side by side), and whether the shell shows its side menu — then there is no tab bar under the page, so a bar
/// fixed at the bottom of the page keeps clear of the home indicator itself.
/// </summary>
public class StokPage : MobilePage
{
    public static readonly StyledProperty<int> TabProperty = AvaloniaProperty.Register<StokPage, int>(nameof(Tab));

    public static readonly StyledProperty<bool> IsDetailOpenProperty = AvaloniaProperty.Register<StokPage, bool>(nameof(IsDetailOpen));

    public static readonly StyledProperty<bool> ShellIsWideProperty = AvaloniaProperty.Register<StokPage, bool>(nameof(ShellIsWide));

    private ShellView? _shell;
    private INotifyPropertyChanged? _vm;
    private bool _attached;

    /// <summary>The segmented control's choice (0 = first).</summary>
    public int Tab
    {
        get => GetValue(TabProperty);
        set => SetValue(TabProperty, value);
    }

    /// <summary>Phone: the detail replaces the list (a back button returns). The iPad shows both and ignores it.</summary>
    public bool IsDetailOpen
    {
        get => GetValue(IsDetailOpenProperty);
        set => SetValue(IsDetailOpenProperty, value);
    }

    /// <summary>True when the shell shows the side menu (iPad), i.e. there is no tab bar below this page.</summary>
    public bool ShellIsWide
    {
        get => GetValue(ShellIsWideProperty);
        set => SetValue(ShellIsWideProperty, value);
    }

    /// <summary>Selects the tab named by the button's Tag ("0", "1"…) and goes back to the list.</summary>
    protected void SelectTab(object? sender)
    {
        if (sender is Control { Tag: string tag } && int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tab))
        {
            IsDetailOpen = false;
            Tab = tab;
        }
    }

    /// <summary>A quantity typed as text, one up or down, kept between <paramref name="min"/> and <paramref name="max"/>.</summary>
    protected static string Step(string? text, int delta, int min, int max = int.MaxValue)
    {
        var value = int.TryParse(text, NumberStyles.Integer, TurkishText.Culture, out var q) ? q : min;
        return Math.Clamp(value + delta, min, Math.Max(min, max)).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The view model is on screen (attached and bound): start listening to it.</summary>
    protected virtual void OnViewModelAttached(object viewModel)
    {
    }

    /// <summary>The view left the screen or got another view model: stop listening.</summary>
    protected virtual void OnViewModelDetached(object viewModel)
    {
    }

    protected virtual void OnViewModelChanged(string? propertyName)
    {
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        _shell = this.FindAncestorOfType<ShellView>();
        if (_shell is not null)
        {
            _shell.PropertyChanged += OnShellPropertyChanged;
            ShellIsWide = _shell.IsWide;
        }

        Hook();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        if (_shell is not null)
        {
            _shell.PropertyChanged -= OnShellPropertyChanged;
            _shell = null;
        }

        Hook();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Hook();
    }

    /// <summary>Listens to the view model only while on screen: view models outlive their views.</summary>
    private void Hook()
    {
        var vm = _attached ? DataContext as INotifyPropertyChanged : null;
        if (ReferenceEquals(vm, _vm))
        {
            return;
        }

        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnVmPropertyChanged;
            OnViewModelDetached(_vm);
        }

        _vm = vm;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnVmPropertyChanged;
            OnViewModelAttached(_vm);
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e) => OnViewModelChanged(e.PropertyName);

    private void OnShellPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ShellView.IsWideProperty && _shell is not null)
        {
            ShellIsWide = _shell.IsWide;
        }
    }
}

/// <summary>Converters of the Stok screens (the app-wide ones are in <see cref="Converters"/>).</summary>
public static class StokConverters
{
    /// <summary>True when the bound tab number equals the parameter ("0", "1"…).</summary>
    public static readonly IValueConverter TabIs = new FuncValueConverter<int, string?, bool>((tab, p) =>
        int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n == tab);

    /// <summary>Kuruş above zero (an amount owed, put on account).</summary>
    public static readonly IValueConverter LongPositive = new FuncValueConverter<long, bool>(v => v > 0);

    /// <summary>A whole number above zero (a sale's returned quantity).</summary>
    public static readonly IValueConverter IntPositive = new FuncValueConverter<int, bool>(v => v > 0);

    /// <summary>A quantity below zero (stock going out).</summary>
    public static readonly IValueConverter IntNegative = new FuncValueConverter<int, bool>(v => v < 0);

    /// <summary>Kuruş below zero (a payment that lowers a balance).</summary>
    public static readonly IValueConverter LongNegative = new FuncValueConverter<long, bool>(v => v < 0);

    /// <summary>A stock movement's quantity with its sign: "+12", "−3".</summary>
    public static readonly IValueConverter WithSign =new FuncValueConverter<int, string>(n => n.ToString("+0;−0;0", TurkishText.Culture));

    /// <summary>A KDV rate as "%20".</summary>
    public static readonly IValueConverter Percent = new FuncValueConverter<int, string>(n => "%" + n.ToString(CultureInfo.InvariantCulture));

    /// <summary>Kuruş amounts added up, as money ("KDV hariç" + "KDV" = the receipt's total).</summary>
    public static readonly IMultiValueConverter MoneySum = new FuncMultiValueConverter<object?, string>((IReadOnlyList<object?> values) =>
        new Money(values.OfType<long>().Sum()).ToDisplayString());

    /// <summary>True when both bound values are the same item (the row the detail shows).</summary>
    public static readonly IMultiValueConverter Same = new FuncMultiValueConverter<object?, bool>((IReadOnlyList<object?> values) =>
        values.Count == 2 && values[0] is not null && Equals(values[0], values[1]));
}

/// <summary>Icons the Stok screens need beyond the app's set (Themes/Icons.axaml), on the same 24×24 grid.</summary>
public static class StokIcons
{
    public static readonly Geometry Minus = Geometry.Parse("M 5 12 L 19 12");

    public static readonly Geometry Barcode = Geometry.Parse("M 4 6 L 4 18 M 7 6 L 7 18 M 10 6 L 10 18 M 14 6 L 14 18 M 17 6 L 17 18 M 20 6 L 20 18");

    public static readonly Geometry Return = Geometry.Parse("M 9 14 L 4 9 L 9 4 M 4 9 L 15 9 A 5 5 0 0 1 15 19 L 11 19");
}
