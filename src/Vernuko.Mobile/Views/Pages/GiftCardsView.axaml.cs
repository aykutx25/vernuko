using Avalonia.Controls;
using Avalonia.Interactivity;
using Vernuko.Application.Services;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>Hediye kartları inside the payments screen. A tap on a valid card shows it (no code to type).</summary>
public partial class GiftCardsView : UserControl
{
    public GiftCardsView()
    {
        InitializeComponent();
    }

    private void OnShowCard(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GiftCardsViewModel vm && sender is Control { DataContext: GiftCardDto card })
        {
            vm.LookupCode = card.Code;
            vm.Found = card;
        }
    }
}
