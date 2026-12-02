using Avalonia;
using Avalonia.Interactivity;
using Vernuko.Mobile.Randevu;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Paket &amp; Seanslar: sold session packages with what is left of them; a package's sessions, history and corrections
/// next to the list (iPad) or in its place (phone). "Paket satışı" opens the sale sheet (<see cref="SellPackageDialogView"/>).
/// </summary>
public partial class PackagesView : RandevuPage
{
    public static readonly StyledProperty<PackagesViewModel?> VmProperty = AvaloniaProperty.Register<PackagesView, PackagesViewModel?>(nameof(Vm));

    public PackagesView()
    {
        InitializeComponent();
    }

    public PackagesViewModel? Vm
    {
        get => GetValue(VmProperty);
        set => SetValue(VmProperty, value);
    }

    protected override Type? ModelType => typeof(PackagesViewModel);

    protected override void OnModelChanged(object model)
    {
        Vm = (PackagesViewModel)model;
        IsDetailOpen = Vm.Selected is not null;
    }

    protected override void OnModelPropertyChanged(string? propertyName)
    {
        if (propertyName == nameof(PackagesViewModel.Selected) && Vm is { } vm)
        {
            // A reload re-selects the same package: the detail stays open; picking another one starts at its top.
            if (vm.Selected is not null && !IsDetailOpen)
            {
                ScrollToTop("DetailScroll");
            }

            IsDetailOpen = vm.Selected is not null;
        }
    }

    private void OnBack(object? sender, RoutedEventArgs e)
    {
        if (Vm is { } vm)
        {
            vm.Selected = null;
        }

        IsDetailOpen = false;
    }
}
