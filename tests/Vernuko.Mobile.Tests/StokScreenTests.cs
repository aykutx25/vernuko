using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Vernuko.BusinessProfiles;
using Vernuko.Commerce;
using Vernuko.Mobile.Views.Pages;
using Vernuko.Payments;
using Vernuko.Presentation.Dialogs;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Tests;

/// <summary>
/// Vernuko Stok beyond "the page opens": a sale from search to receipt and a return, a product's detail, a goods
/// receipt and a supplier's account, a stock count, and the "Ödeme Al" sheet from the payments page — on an iPhone,
/// an iPad and (sales) an iPad held upright. Each state is screenshotted for review; binding errors fail the test.
/// </summary>
public class StokScreenTests
{
    [AvaloniaTheory]
    [InlineData("iphone")]
    [InlineData("ipad")]
    [InlineData("ipad-dikey")]
    public async Task Stok_sale_from_search_to_return(string deviceName)
    {
        await using var phone = await OpenAsync(deviceName);
        await phone.GoAsync("sales");
        var vm = Assert.IsType<SalesViewModel>(phone.Shell.CurrentPage);
        var view = Find<SalesView>(phone);
        Check(phone, "satis-01-bos");

        vm.Code = "vi";
        await phone.SettleAsync();
        Assert.NotEmpty(vm.ProductResults);
        Check(phone, "satis-02-arama");

        vm.AddProductCommand.Execute(vm.ProductResults.First(p => p.Name.StartsWith("Vida", StringComparison.Ordinal)));
        vm.Code = "Silikon";
        vm.AddProductCommand.Execute(Assert.Single(vm.ProductResults));
        vm.Code = "Uzatma";
        vm.AddProductCommand.Execute(Assert.Single(vm.ProductResults));
        vm.Cart[0].Quantity = "3";
        vm.Cart[2].Quantity = "9";
        await phone.SettleAsync();
        Assert.True(vm.HasStockWarning);
        Check(phone, "satis-03-sepet");

        vm.CustomerSearch = "Hakan";
        await WaitAsync(phone, () => vm.CustomerResults.Count > 0);
        ScrollToEnd(view);
        Check(phone, "satis-04-musteri-ara");

        vm.PickCustomerCommand.Execute(vm.CustomerResults[0]);
        vm.DocumentDiscount = "10";
        vm.Cash = "200";
        vm.Card = "100";
        await phone.SettleAsync();
        ScrollToEnd(view);
        Check(phone, "satis-05-odeme");

        await vm.CompleteCommand.ExecuteAsync(null);
        await phone.SettleAsync();
        Assert.Null(vm.ErrorMessage);
        Assert.Contains("kaydedildi", vm.InfoMessage, StringComparison.Ordinal);
        Assert.Empty(vm.Cart);
        ScrollToTop(view);
        Check(phone, "satis-06-kaydedildi");

        view.Tab = 1;
        await phone.SettleAsync();
        Assert.NotEmpty(vm.TodaySales);
        Check(phone, "satis-07-bugun");

        vm.SelectedSale = vm.TodaySales.First(s => s.Kind == SaleKind.Sale && s.ItemCount > 1);
        await WaitAsync(phone, () => vm.SaleDetail is not null);
        Assert.NotEmpty(vm.ReturnRows);
        Check(phone, "satis-08-ayrinti");

        vm.ReturnRows[0].Quantity = "1";
        await phone.SettleAsync();
        ScrollToEnd(view);
        Check(phone, "satis-09-iade");
    }

    [AvaloniaTheory]
    [InlineData("iphone")]
    [InlineData("ipad")]
    public async Task Stok_products_list_detail_and_new(string deviceName)
    {
        await using var phone = await OpenAsync(deviceName);
        await phone.GoAsync("inventory");
        var vm = Assert.IsType<InventoryViewModel>(phone.Shell.CurrentPage);
        var view = Find<InventoryView>(phone);
        Assert.NotEmpty(vm.Products);
        Check(phone, "urun-01-liste");

        vm.Selected = vm.Products.First(p => p.IsLow);
        await WaitAsync(phone, () => vm.Movements.Count > 0);
        Assert.True(view.IsDetailOpen);
        Check(phone, "urun-02-ayrinti");

        ScrollToEnd(view);
        Check(phone, "urun-03-hareketler-ve-satis");

        view.IsDetailOpen = false;
        view.SearchText = "metre";
        await phone.SettleAsync();
        Assert.Single(view.VisibleProducts);
        ScrollToTop(view);
        Check(phone, "urun-04-arama");

        view.SearchText = "yok böyle bir ürün";
        await phone.SettleAsync();
        Assert.Empty(view.VisibleProducts);
        Check(phone, "urun-05-arama-bos");

        view.SearchText = string.Empty;
        vm.LowOnly = true;
        await phone.SettleAsync();
        Assert.All(view.VisibleProducts, p => Assert.True(p.IsLow));
        Check(phone, "urun-06-kritik");

        vm.NewCommand.Execute(null);
        view.IsDetailOpen = true;
        await phone.SettleAsync();
        Check(phone, "urun-07-yeni");
    }

    /// <summary>Teknik Servis has services: the products page also offers the materials a service uses up.</summary>
    [AvaloniaTheory]
    [InlineData("iphone")]
    [InlineData("ipad")]
    public async Task Stok_service_materials_where_there_are_services(string deviceName)
    {
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(deviceName == "ipad" ? Device.IPad : Device.IPhone, BusinessMode.TeknikServis, "stok-ayrinti-servis");
        await phone.LoginDemoAsync(BusinessMode.TeknikServis);
        await phone.GoAsync("inventory");
        var vm = Assert.IsType<InventoryViewModel>(phone.Shell.CurrentPage);
        var view = Find<InventoryView>(phone);
        Assert.Equal("Parça ve Stok", view.PageTitle);
        Assert.NotEmpty(vm.Services);

        view.Tab = 1;
        vm.MaterialService = vm.Services[0];
        await phone.SettleAsync();
        Check(phone, "malzeme-01-bos");

        vm.AddMaterialCommand.Execute(null);
        vm.AddMaterialCommand.Execute(null);
        vm.Materials[1].Quantity = "2";
        await phone.SettleAsync();
        Check(phone, "malzeme-02-satirlar");
    }

    [AvaloniaTheory]
    [InlineData("iphone")]
    [InlineData("ipad")]
    public async Task Stok_goods_receipt_and_supplier_account(string deviceName)
    {
        await using var phone = await OpenAsync(deviceName);
        await phone.GoAsync("purchases");
        var vm = Assert.IsType<PurchasesViewModel>(phone.Shell.CurrentPage);
        var view = Find<PurchasesView>(phone);
        Check(phone, "alis-01-bos");

        vm.SelectedSupplier = vm.Suppliers.First(s => s.Name.StartsWith("Demir", StringComparison.Ordinal));
        vm.DocumentNo = "DTH2026004502";
        vm.Code = "Matkap";
        vm.AddProductCommand.Execute(Assert.Single(vm.ProductResults));
        vm.Code = "Şerit";
        vm.AddProductCommand.Execute(Assert.Single(vm.ProductResults));
        vm.Lines[0].Quantity = "6";
        vm.Lines[1].Discount = "15";
        vm.PayNow = "500";
        await phone.SettleAsync();
        Check(phone, "alis-02-mal-kabul");

        ScrollToEnd(view);
        Check(phone, "alis-03-odeme");

        await vm.SaveReceiptCommand.ExecuteAsync(null);
        await phone.SettleAsync();
        Assert.Null(vm.ErrorMessage);
        Assert.Contains("mal kabul kaydedildi", vm.InfoMessage, StringComparison.Ordinal);
        ScrollToTop(view);
        Check(phone, "alis-04-kaydedildi");

        view.Tab = 1;
        await phone.SettleAsync();
        Check(phone, "alis-05-tedarikciler");

        // The other supplier (the receipt kept the first one chosen): choosing it opens its details.
        vm.SelectedSupplier = vm.Suppliers.First(s => s.Id != vm.SelectedSupplier?.Id);
        await WaitAsync(phone, () => vm.Statement is not null);
        Assert.True(view.IsDetailOpen);
        Check(phone, "alis-06-tedarikci");

        ScrollToEnd(view);
        Check(phone, "alis-07-hesap");

        view.Tab = 2;
        await phone.SettleAsync();
        Assert.NotEmpty(vm.RecentReceipts);
        Check(phone, "alis-08-son-alislar");
    }

    [AvaloniaTheory]
    [InlineData("iphone")]
    [InlineData("ipad")]
    public async Task Stok_count_and_reorder(string deviceName)
    {
        await using var phone = await OpenAsync(deviceName);
        await phone.GoAsync("stocktools");
        var vm = Assert.IsType<StockToolsViewModel>(phone.Shell.CurrentPage);
        var view = Find<StockToolsView>(phone);
        Assert.NotEmpty(vm.VisibleRows);
        Check(phone, "sayim-01");

        vm.VisibleRows[0].Counted = "9";
        vm.VisibleRows[1].Counted = vm.VisibleRows[1].Product.Stock.ToString(System.Globalization.CultureInfo.InvariantCulture);
        vm.CountNote = "Ay sonu sayımı";
        await phone.SettleAsync();
        Check(phone, "sayim-02-girildi");

        vm.Filter = "A-";
        await phone.SettleAsync();
        Check(phone, "sayim-03-suz");

        vm.Filter = string.Empty;
        await vm.ApplyCountCommand.ExecuteAsync(null);
        await phone.SettleAsync();
        Assert.Null(vm.ErrorMessage);
        Assert.NotNull(vm.InfoMessage);
        Check(phone, "sayim-04-kaydedildi");

        view.Tab = 1;
        await phone.SettleAsync();
        Assert.NotEmpty(vm.Reorder);
        ScrollToTop(view);
        Check(phone, "sayim-05-siparis");
    }

    [AvaloniaTheory]
    [InlineData("iphone")]
    [InlineData("ipad")]
    public async Task Stok_payment_sheet_from_the_payments_page(string deviceName)
    {
        await using var phone = await OpenAsync(deviceName);
        await phone.GoAsync("payments");
        var page = Assert.IsType<PaymentsViewModel>(phone.Shell.CurrentPage);
        page.CustomerSearch = "Hakan";
        await WaitAsync(phone, () => page.CustomerResults.Count > 0);
        page.PaymentCustomer = page.CustomerResults[0];
        await phone.SettleAsync();
        var sheet = Assert.IsType<PaymentDialogViewModel>(phone.Shell.Overlay);
        await WaitAsync(phone, () => sheet.BalanceText.Length > 0);
        Assert.Single(phone.Root.GetVisualDescendants().OfType<PaymentDialogView>());
        Check(phone, "odeme-01-sheet");

        sheet.Amount = "250";
        sheet.Method = PaymentDialogViewModel.Methods.First(m => m.Value == PaymentMethod.GiftCard);
        sheet.GiftCardCode = "HK-0000-0000";
        await sheet.CheckGiftCardCommand.ExecuteAsync(null);
        await phone.SettleAsync();
        Check(phone, "odeme-02-hediye-karti");

        sheet.Method = PaymentDialogViewModel.Methods.First(m => m.Value == PaymentMethod.Card);
        sheet.Description = "Şantiye malzemesi";
        await sheet.SaveCommand.ExecuteAsync(null);
        await phone.SettleAsync();
        Assert.Null(phone.Shell.Overlay);
        Assert.Equal("Ödeme kaydedildi.", page.InfoMessage);
        Check(phone, "odeme-03-kaydedildi");
    }


    private static async Task<Phone> OpenAsync(string deviceName)
    {
        var device = deviceName switch
        {
            "ipad" => Device.IPad,
            "ipad-dikey" => Device.IPadPortrait,
            _ => Device.IPhone,
        };
        BindingErrors.Sink.Take();
        var phone = await Phone.StartAsync(device, BusinessMode.Stok, "stok-ayrinti");
        await phone.LoginDemoAsync(BusinessMode.Stok);
        return phone;
    }

    private static T Find<T>(Phone phone)
        where T : Control =>
        phone.Root.GetVisualDescendants().OfType<T>().FirstOrDefault() ?? throw new InvalidOperationException(typeof(T).Name + " is not on screen.");

    /// <summary>Screenshot, then: no binding errors, no "not on the phone yet" placeholder.</summary>
    private static void Check(Phone phone, string name)
    {
        phone.Shot(name);
        Expect.NoBindingErrors($"{phone.Device.Name} {name}");
        Assert.Empty(phone.MissingScreens());
    }

    private static ScrollViewer Scroller(Control view) => view.GetVisualDescendants().OfType<ScrollViewer>().First();

    private static void ScrollToEnd(Control view)
    {
        var scroller = Scroller(view);
        scroller.UpdateLayout();
        scroller.Offset = new Vector(0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height));
        scroller.UpdateLayout();
    }

    private static void ScrollToTop(Control view)
    {
        Scroller(view).Offset = default;
        view.UpdateLayout();
    }

    /// <summary>Waits for debounced searches and loads that run after a property change.</summary>
    private static async Task WaitAsync(Phone phone, Func<bool> condition)
    {
        for (var i = 0; i < 60 && !condition(); i++)
        {
            await Task.Delay(25);
            await phone.SettleAsync();
        }

        Assert.True(condition(), "Timed out waiting for the screen to update.");
        await phone.SettleAsync();
    }
}
