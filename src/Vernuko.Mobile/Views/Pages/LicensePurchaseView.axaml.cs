using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Vernuko.Mobile.Store;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>Placed in Ayarlar › Lisans; takes its own view model from the app's services.</summary>
public partial class LicensePurchaseView : UserControl
{
    public LicensePurchaseView()
    {
        InitializeComponent();
    }

    protected override async void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is AppStoreLicensing shown)
        {
            shown.Attach();
            return;
        }

        if (this.FindAncestorOfType<RootView>()?.Host is not { } host)
        {
            return;
        }

        var vm = host.Services.GetRequiredService<AppStoreLicensing>();
        vm.Attach();
        DataContext = vm;
        try
        {
            await vm.LoadAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            vm.ErrorMessage = "Lisans bilgisi alınamadı.";
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (DataContext as AppStoreLicensing)?.Detach();
        base.OnDetachedFromVisualTree(e);
    }
}
