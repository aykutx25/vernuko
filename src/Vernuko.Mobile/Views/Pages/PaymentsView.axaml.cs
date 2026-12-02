using Avalonia.Interactivity;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

public partial class PaymentsView : MobilePage
{
    public PaymentsView()
    {
        InitializeComponent();
    }

    private void OnPreviousDay(object? sender, RoutedEventArgs e)
    {
        if (DataContext is PaymentsViewModel vm)
        {
            vm.Date = vm.Date.AddDays(-1);
        }
    }

    private void OnNextDay(object? sender, RoutedEventArgs e)
    {
        if (DataContext is PaymentsViewModel vm)
        {
            vm.Date = vm.Date.AddDays(1);
        }
    }
}
