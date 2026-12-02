using Avalonia.Controls;
using Vernuko.Mobile.Views.Pages;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile;

public sealed partial class ViewLocator
{
    /// <summary>Service tickets, customers (all three programs) with their records and private notes, gift cards.</summary>
    static partial void RegisterServis(Dictionary<Type, Func<Control>> views)
    {
        views[typeof(ServiceTicketsViewModel)] = () => new ServiceTicketsView();
        views[typeof(CustomersViewModel)] = () => new CustomersView();
        views[typeof(CustomerRecordsViewModel)] = () => new CustomerRecordsView();
        views[typeof(PrivateNotesViewModel)] = () => new PrivateNotesView();
        views[typeof(GiftCardsViewModel)] = () => new GiftCardsView();
    }
}
