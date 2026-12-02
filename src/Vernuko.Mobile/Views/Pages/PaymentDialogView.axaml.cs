using Avalonia.Controls;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// "Ödeme Al" sheet (payments page, appointments, customers): amount, method chips, gift card, deposit, note. The
/// shell shows it from the bottom; the sheet brings its own scrolling, buttons and home-indicator space.
/// </summary>
public partial class PaymentDialogView : UserControl
{
    public PaymentDialogView()
    {
        InitializeComponent();
    }
}
