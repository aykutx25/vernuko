using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Vernuko.Application;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Alış ve Tedarikçiler in three tabs: goods receipt (lines, then totals and payment), suppliers (list → details,
/// payment and account; side by side on the iPad) and the last 60 days' receipts.
/// </summary>
public partial class PurchasesView : StokPage
{
    public static readonly StyledProperty<PurchasesViewModel?> ModelProperty = AvaloniaProperty.Register<PurchasesView, PurchasesViewModel?>(nameof(Model));

    public PurchasesView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// The page's view model for rows inside lists (commands, the chosen supplier). Unlike DataContext it never
    /// turns into the next page's view model while this view is being replaced.
    /// </summary>
    public PurchasesViewModel? Model
    {
        get => GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    private PurchasesViewModel? Vm => DataContext as PurchasesViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is PurchasesViewModel vm)
        {
            Model = vm;
        }
    }

    protected override void OnViewModelChanged(string? propertyName)
    {
        // Suppliers tab: a chosen supplier opens its details on the phone (the receipt tab picks one too; it stays there).
        if (propertyName == nameof(PurchasesViewModel.SelectedSupplier) && Tab == 1 && Vm?.SelectedSupplier is not null && !IsDetailOpen)
        {
            OpenDetail();
        }
    }

    private void OpenDetail()
    {
        IsDetailOpen = true;
        if (!IsWide)
        {
            Scroller.Offset = default;
        }
    }

    private void OnTab(object? sender, RoutedEventArgs e) => SelectTab(sender);

    private void OnSupplierTapped(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SupplierDto supplier } && Vm is { } vm)
        {
            vm.SelectedSupplier = supplier;
            OpenDetail();
        }
    }

    private void OnNewSupplier(object? sender, RoutedEventArgs e)
    {
        Vm?.NewSupplierCommand.Execute(null);
        OpenDetail();
    }

    private void OnBack(object? sender, RoutedEventArgs e) => IsDetailOpen = false;

    private void OnMore(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ReceiptLine line })
        {
            line.Quantity = Step(line.Quantity, 1, 1);
        }
    }

    private void OnLess(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ReceiptLine line })
        {
            line.Quantity = Step(line.Quantity, -1, 1);
        }
    }
}
