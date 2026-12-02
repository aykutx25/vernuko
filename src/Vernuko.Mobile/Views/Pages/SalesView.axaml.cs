using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Vernuko.Application;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Satış (counter sale). Phone: search and cart, then customer and payment, with the total and "Satışı tamamla" in
/// a bar fixed above the tab bar; today's sales open one at a time. iPad: cart and checkout side by side, today's
/// sales next to the chosen sale's detail and return.
/// </summary>
public partial class SalesView : StokPage
{
    public static readonly StyledProperty<SalesViewModel?> ModelProperty = AvaloniaProperty.Register<SalesView, SalesViewModel?>(nameof(Model));

    public SalesView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// The page's view model for rows inside lists (commands, the chosen sale). Unlike DataContext it never turns
    /// into the next page's view model while this view is being replaced.
    /// </summary>
    public SalesViewModel? Model
    {
        get => GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    private SalesViewModel? Vm => DataContext as SalesViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is SalesViewModel vm)
        {
            Model = vm;
        }
    }

    protected override void OnViewModelChanged(string? propertyName)
    {
        // Phone: a chosen sale replaces the list; start at its top.
        if (propertyName == nameof(SalesViewModel.SelectedSale) && !IsWide && Vm?.SelectedSale is not null)
        {
            Scroller.Offset = default;
        }
    }

    private void OnTab(object? sender, RoutedEventArgs e) => SelectTab(sender);

    private void OnMore(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: CartLine line })
        {
            line.Quantity = Step(line.Quantity, 1, 1);
        }
    }

    private void OnLess(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: CartLine line })
        {
            line.Quantity = Step(line.Quantity, -1, 1);
        }
    }

    private void OnReturnMore(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ReturnRow row })
        {
            row.Quantity = Step(row.Quantity, 1, 0, row.Line.ReturnableQuantity);
        }
    }

    private void OnReturnLess(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ReturnRow row })
        {
            row.Quantity = Step(row.Quantity, -1, 0, row.Line.ReturnableQuantity);
        }
    }

    private void OnSaleTapped(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SaleSummaryDto sale } && Vm is { } vm)
        {
            vm.SelectedSale = sale;
        }
    }

    private void OnBack(object? sender, RoutedEventArgs e)
    {
        if (Vm is { } vm)
        {
            vm.SelectedSale = null;
        }
    }
}
