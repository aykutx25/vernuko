using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Vernuko.Mobile.Randevu;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Raporlar: the period (quick choices or two dates), the numbers as tiles (two columns on a phone, four on an iPad),
/// how busy each person and service was as bars, and commissions for users with the financial permission.
/// </summary>
public partial class ReportsView : RandevuPage
{
    public static readonly StyledProperty<string> RangeProperty = AvaloniaProperty.Register<ReportsView, string>(nameof(Range), "month");

    public static readonly StyledProperty<double> StaffMaxProperty = AvaloniaProperty.Register<ReportsView, double>(nameof(StaffMax), 1);

    public static readonly StyledProperty<double> ServiceMaxProperty = AvaloniaProperty.Register<ReportsView, double>(nameof(ServiceMax), 1);

    private ReportsViewModel? _vm;

    public ReportsView()
    {
        InitializeComponent();
    }

    /// <summary>The quick period last chosen (today, week, month, lastMonth); empty for dates picked by hand.</summary>
    public string Range
    {
        get => GetValue(RangeProperty);
        set => SetValue(RangeProperty, value);
    }

    /// <summary>The busiest person's count: the bars are relative to it.</summary>
    public double StaffMax
    {
        get => GetValue(StaffMaxProperty);
        set => SetValue(StaffMaxProperty, value);
    }

    public double ServiceMax
    {
        get => GetValue(ServiceMaxProperty);
        set => SetValue(ServiceMaxProperty, value);
    }

    protected override Type? ModelType => typeof(ReportsViewModel);

    protected override void OnModelChanged(object model)
    {
        _vm = (ReportsViewModel)model;
        // The page keeps its period while the app is open: the chip says which one is shown, not always "Bu ay".
        Range = _vm.QuickRange;
        UpdateBars();
    }

    protected override void OnModelPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(ReportsViewModel.Report) or nameof(ReportsViewModel.ByStaff) or nameof(ReportsViewModel.ByService))
        {
            UpdateBars();
        }
    }

    private void UpdateBars()
    {
        StaffMax = Math.Max(1, _vm?.ByStaff.Select(l => l.Count).DefaultIfEmpty().Max() ?? 1);
        ServiceMax = Math.Max(1, _vm?.ByService.Select(l => l.Count).DefaultIfEmpty().Max() ?? 1);
    }

    private void OnRange(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: string range } && _vm is not null)
        {
            Range = range;
            _vm.RangeCommand.Execute(range);
        }
    }

    private void OnShow(object? sender, RoutedEventArgs e)
    {
        Range = string.Empty;
        _vm?.LoadCommand.Execute(null);
    }
}
