using Avalonia.Controls;
using Vernuko.Mobile.Views.Pages;
using Vernuko.Presentation.Dialogs;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile;

public sealed partial class ViewLocator
{
    /// <summary>Vernuko Stok: the counter, products and stock, purchases, counting; and the "Ödeme Al" sheet.</summary>
    static partial void RegisterStok(Dictionary<Type, Func<Control>> views)
    {
        views[typeof(SalesViewModel)] = () => new SalesView();
        views[typeof(InventoryViewModel)] = () => new InventoryView();
        views[typeof(PurchasesViewModel)] = () => new PurchasesView();
        views[typeof(StockToolsViewModel)] = () => new StockToolsView();
        views[typeof(PaymentDialogViewModel)] = () => new PaymentDialogView();
    }
}
