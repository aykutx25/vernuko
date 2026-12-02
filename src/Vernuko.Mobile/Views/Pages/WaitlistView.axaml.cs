using Avalonia;
using Avalonia.Interactivity;
using Vernuko.Mobile.Randevu;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Bekleme Listesi: customers waiting for an earlier or a freed slot, each with its actions (book, called, booked,
/// remove); the "add" form next to the list (iPad) or opened from the list (phone, closes again once added).
/// </summary>
public partial class WaitlistView : RandevuPage
{
    public static readonly StyledProperty<WaitlistViewModel?> VmProperty = AvaloniaProperty.Register<WaitlistView, WaitlistViewModel?>(nameof(Vm));

    public WaitlistView()
    {
        InitializeComponent();
    }

    public WaitlistViewModel? Vm
    {
        get => GetValue(VmProperty);
        set => SetValue(VmProperty, value);
    }

    protected override Type? ModelType => typeof(WaitlistViewModel);

    protected override void OnModelChanged(object model) => Vm = (WaitlistViewModel)model;

    protected override void OnModelPropertyChanged(string? propertyName)
    {
        // "Bekleme listesine eklendi…": back to the list on a phone, where the new entry and the message are.
        if (propertyName == nameof(WaitlistViewModel.InfoMessage) && Vm is { HasInfo: true } && IsDetailOpen && !IsWide)
        {
            IsDetailOpen = false;
        }
    }

    private void OnAdd(object? sender, RoutedEventArgs e)
    {
        IsDetailOpen = true;
        ScrollToTop("DetailScroll");
    }

    private void OnBack(object? sender, RoutedEventArgs e) => IsDetailOpen = false;
}
