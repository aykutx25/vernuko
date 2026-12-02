using Avalonia.Controls;
using Vernuko.Mobile.Views.Pages;
using Vernuko.Presentation.Dialogs;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile;

public sealed partial class ViewLocator
{
    /// <summary>Vernuko Randevu: home, calendar and the appointment form, staff, services, packages, waitlist, reports.</summary>
    static partial void RegisterRandevu(Dictionary<Type, Func<Control>> views)
    {
        views[typeof(HomeViewModel)] = () => new HomeView();
        views[typeof(AppointmentsViewModel)] = () => new AppointmentsView();
        views[typeof(AppointmentEditorViewModel)] = () => new AppointmentEditorView();
        views[typeof(StaffViewModel)] = () => new StaffView();
        views[typeof(CatalogViewModel)] = () => new CatalogView();
        views[typeof(PackagesViewModel)] = () => new PackagesView();
        views[typeof(SellPackageDialogViewModel)] = () => new SellPackageDialogView();
        views[typeof(WaitlistViewModel)] = () => new WaitlistView();
        views[typeof(ReportsViewModel)] = () => new ReportsView();
    }
}
