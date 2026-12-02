using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Vernuko.Application.Services;
using Vernuko.BusinessProfiles;
using Vernuko.Core;
using Vernuko.Licensing;
using Vernuko.Mobile.Services;
using Vernuko.Mobile.Store;
using Vernuko.Mobile.Views;

namespace Vernuko.Mobile.Tests;

/// <summary>A scripted App Store.</summary>
public sealed class FakeStore : IStorePurchases
{
    public bool CanPurchase { get; set; } = true;

    /// <summary>The introductory offer set in App Store Connect, as the App Store reports it.</summary>
    public string? FreeTrial { get; set; }

    public StorePurchaseResult NextPurchase { get; set; } = new(StorePurchaseState.Cancelled, null);

    public List<StoreTransaction> Restorable { get; } = [];

    public List<StoreTransaction> Finished { get; } = [];

    public event EventHandler<StoreTransaction>? TransactionArrived;

    public Task<IReadOnlyList<StoreProduct>> LoadProductsAsync(IReadOnlyCollection<string> productIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StoreProduct>>(productIds.Select(id => new StoreProduct(id, Title(id), "Bir yıllık kullanım; iPhone ve iPad.", "1.499,99 ₺", FreeTrial)).ToList());

    public Task<StorePurchaseResult> PurchaseAsync(string productId, CancellationToken ct = default) => Task.FromResult(NextPurchase);

    public Task<IReadOnlyList<StoreTransaction>> RestoreAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<StoreTransaction>>(Restorable.ToList());

    public void Finish(StoreTransaction transaction) => Finished.Add(transaction);

    public void Deliver(StoreTransaction transaction) => TransactionArrived?.Invoke(this, transaction);

    private static string Title(string id) => id switch
    {
        AppStoreProducts.Stok => "Vernuko Stok (yıllık)",
        AppStoreProducts.TeknikServis => "Vernuko Teknik Servis (yıllık)",
        _ => "Vernuko Randevu (yıllık)",
    };
}

/// <summary>A license server that accepts or refuses App Store transactions.</summary>
public sealed class FakeLicenseServer(ILicenseService license) : ILicenseOnlineService
{
    public List<string> AppStoreTransactions { get; } = [];

    public bool Refuse { get; set; }

    public string? UnavailableReason => null;

    public bool IsAvailable => true;

    public Task<Result<LicenseStatus>> ActivateAsync(string licenseKey, CancellationToken ct = default) =>
        Task.FromResult<Result<LicenseStatus>>(new Error("license.invalid_key", "Lisans anahtarı geçersiz."));

    public async Task<Result<LicenseStatus>> ActivateAppStoreAsync(string transactionId, CancellationToken ct = default)
    {
        AppStoreTransactions.Add(transactionId);
        return Refuse ? new Error("license.offline", "Lisans sunucusuna ulaşılamadı.") : await license.RefreshAsync(ct);
    }

    public Task<Result<LicenseStatus>> RefreshAsync(CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(license.Current);

    public Task AutoRefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task<Result<LicenseStatus>> DeactivateAsync(CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(license.Current);

    public Task<Result<LicenseStatus>> SyncTrialAsync(CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(license.Current);
}

public class AppStoreLicensingTests
{
    private static async Task<(Phone Phone, FakeStore Store, FakeLicenseServer Server)> StartAsync(Device device, BusinessMode mode, string label, bool withServer = true)
    {
        var store = new FakeStore();
        FakeLicenseServer? server = null;
        var phone = await Phone.StartAsync(device, mode, label, platform => platform.Store = store, services =>
        {
            if (withServer)
            {
                services.AddSingleton<ILicenseOnlineService>(sp => server = new FakeLicenseServer(sp.GetRequiredService<ILicenseService>()));
            }
        });
        await phone.LoginDemoAsync(mode);
        _ = phone.Host.Services.GetRequiredService<ILicenseOnlineService>();
        return (phone, store, server!);
    }

    private static async Task<AppStoreLicensing> OpenLicenseAsync(Phone phone)
    {
        await phone.GoAsync("settings");
        var settings = phone.Root.GetVisualDescendants().OfType<Views.Pages.SettingsView>().Single();
        settings.Section = "license";
        await phone.SettleAsync();
        var view = phone.Root.GetVisualDescendants().OfType<Views.Pages.LicensePurchaseView>().Single();
        await phone.SettleAsync();
        return Assert.IsType<AppStoreLicensing>(view.DataContext);
    }

    [AvaloniaFact]
    public async Task Buying_the_program_subscription_activates_the_license_and_finishes_the_purchase()
    {
        BindingErrors.Sink.Take();
        var (phone, store, server) = await StartAsync(Device.IPhone, BusinessMode.Stok, "lisans-stok");
        await using var _ = phone;
        var vm = await OpenLicenseAsync(phone);
        Assert.True(vm.CanBuy);
        var product = Assert.Single(vm.Products);
        Assert.Equal(AppStoreProducts.Stok, product.Id);
        phone.Shot("01-abonelik");
        Expect.NoBindingErrors("lisans abonelik");

        var tx = new StoreTransaction(AppStoreProducts.Stok, "2000000111", "2000000111", Restored: false);
        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Purchased, tx);
        await vm.BuyCommand.ExecuteAsync(product);
        Assert.Equal(["2000000111"], server.AppStoreTransactions);
        Assert.Contains(tx, store.Finished);
        Assert.Equal("Teşekkürler, lisansınız etkin.", vm.InfoMessage);
        await phone.SettleAsync();
        phone.Shot("02-satin-alindi");
        Expect.NoBindingErrors("lisans satın alındı");
    }

    [AvaloniaFact]
    public async Task A_purchase_the_server_could_not_license_stays_open_for_the_next_start()
    {
        var (phone, store, server) = await StartAsync(Device.IPhone, BusinessMode.Randevu, "lisans-hata");
        await using var _ = phone;
        var vm = await OpenLicenseAsync(phone);
        server.Refuse = true;
        var tx = new StoreTransaction(AppStoreProducts.Randevu, "2000000222", null, Restored: false);
        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Purchased, tx);
        await vm.BuyCommand.ExecuteAsync(vm.Products.Single());
        Assert.Empty(store.Finished);
        Assert.Contains("bir sonraki açılışta", vm.ErrorMessage, StringComparison.Ordinal);

        // At the next start the App Store delivers it again; now the server answers.
        server.Refuse = false;
        store.Deliver(tx);
        await phone.SettleAsync();
        Assert.Contains(tx, store.Finished);
    }

    [AvaloniaFact]
    public async Task Pending_cancelled_and_restored_purchases()
    {
        var (phone, store, server) = await StartAsync(Device.IPad, BusinessMode.TeknikServis, "lisans-geri");
        await using var _ = phone;
        var vm = await OpenLicenseAsync(phone);
        Assert.Equal(AppStoreProducts.TeknikServis, vm.ProductId);

        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Pending, null);
        await vm.BuyCommand.ExecuteAsync(vm.Products.Single());
        Assert.Contains("onay bekliyor", vm.InfoMessage, StringComparison.Ordinal);

        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Cancelled, null);
        await vm.BuyCommand.ExecuteAsync(vm.Products.Single());
        Assert.Null(vm.ErrorMessage);
        Assert.Empty(server.AppStoreTransactions);

        // Restore: the newest purchase of this program is licensed; older and other programs' ones are finished.
        var old = new StoreTransaction(AppStoreProducts.TeknikServis, "1000", "1000", Restored: true);
        var other = new StoreTransaction(AppStoreProducts.Randevu, "1500", "1500", Restored: true);
        var latest = new StoreTransaction(AppStoreProducts.TeknikServis, "2000", "1000", Restored: true);
        store.Restorable.AddRange([old, other, latest]);
        await vm.RestoreCommand.ExecuteAsync(null);
        Assert.Equal(["2000"], server.AppStoreTransactions);
        Assert.Equal(3, store.Finished.Count);
        phone.Shot("01-geri-yuklendi");
        Expect.NoBindingErrors("lisans geri yükleme ipad");
    }

    [AvaloniaFact]
    public async Task A_renewal_delivered_at_start_waits_for_the_owner_to_sign_in()
    {
        var store = new FakeStore();
        FakeLicenseServer? server = null;
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "lisans-yenileme", p => p.Store = store,
            services => services.AddSingleton<ILicenseOnlineService>(sp => server = new FakeLicenseServer(sp.GetRequiredService<ILicenseService>())));

        // The App Store hands over the renewal right after launch: nobody is signed in yet.
        var renewal = new StoreTransaction(AppStoreProducts.Randevu, "3000", "1000", Restored: false);
        store.Deliver(renewal);
        await phone.SettleAsync();
        var pending = phone.Host.Services.GetRequiredService<AppStorePending>();
        Assert.Single(pending.Waiting);
        Assert.Empty(store.Finished);

        await phone.LoginDemoAsync(BusinessMode.Randevu);
        await pending.DeliverWaitingAsync();
        Assert.Contains("3000", server!.AppStoreTransactions);
        Assert.Contains(renewal, store.Finished);
        Assert.Empty(pending.Waiting);
    }

    [AvaloniaFact]
    public async Task Without_a_subscription_the_app_is_read_only_and_points_to_the_subscription()
    {
        // App Store rule: a subscription's free trial is Apple's introductory offer, so the app has none of its own.
        BindingErrors.Sink.Take();
        var store = new FakeStore();
        await using var phone = await Phone.StartAsync(Device.IPhone, null, "abonelik-yok", p => p.Store = store);
        var wizard = Assert.IsType<Presentation.SetupWizardViewModel>(phone.Vm.Screen);
        wizard.SelectProfileCommand.Execute(wizard.Profiles.First(p => p.Profile.Mode == BusinessMode.Randevu));
        wizard.BusinessName = "Işıl Güzellik";
        wizard.AdminDisplayName = "Işıl Kara";
        wizard.AdminUsername = "isil";
        wizard.AdminPassword = "Guzellik-2026!";
        wizard.AdminPasswordConfirm = "Guzellik-2026!";
        wizard.EnableBackup = false;
        await wizard.FinishCommand.ExecuteAsync(null);
        wizard.RecoveryKeyWrittenDown = true;
        await wizard.StartUsingCommand.ExecuteAsync(null);
        await phone.SettleAsync();

        var status = await phone.Host.Services.GetRequiredService<ILicenseService>().RefreshAsync();
        Assert.Equal(AccessMode.ReadOnly, status.Mode);
        Assert.True(phone.Shell.LicenseReadOnly);
        var created = await phone.Host.Services.GetRequiredService<CustomerService>().CreateAsync(new Customers.CustomerDetails("Ayşe", "Kara", "0532 456 78 90"), allowDuplicates: true);
        Assert.True(created.IsFailure);
        phone.Shot("01-salt-okunur");

        // The notice's button opens Ayarlar › Lisans with the subscription.
        var open = phone.Root.GetVisualDescendants().OfType<Avalonia.Controls.Button>().Single(b => b.Content as string == "Lisans ve abonelik");
        open.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        await phone.SettleAsync();
        Assert.Equal("license", phone.Root.GetVisualDescendants().OfType<Views.Pages.SettingsView>().Single().Section);
        phone.Shot("02-lisans");
        Expect.NoBindingErrors("abonelik yok");
    }

    [AvaloniaFact]
    public async Task The_free_trial_is_shown_under_the_billed_price()
    {
        var (phone, store, _) = await StartAsync(Device.IPhone, BusinessMode.Randevu, "ucretsiz-deneme");
        await using var _phone = phone;
        store.FreeTrial = "İlk 7 gün ücretsiz";
        var vm = await OpenLicenseAsync(phone);
        await vm.LoadAsync();
        await phone.SettleAsync();
        var product = vm.Products.Single();
        Assert.Equal("İlk 7 gün ücretsiz", product.FreeTrial);
        Assert.Equal("Ücretsiz denemeyi başlat", product.BuyText);
        Assert.Equal("1.499,99 ₺ / yıl", product.PricePerYear);
        phone.Shot("01-deneme");
        Expect.NoBindingErrors("ücretsiz deneme");
    }

    [AvaloniaFact]
    public async Task Without_a_store_or_a_license_server_the_section_says_why()
    {
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "lisans-yok");
        await phone.LoginDemoAsync(BusinessMode.Randevu);
        var vm = await OpenLicenseAsync(phone);
        Assert.False(vm.CanBuy);
        Assert.Contains("yalnızca iPhone ve iPad uygulamasında", vm.UnavailableReason, StringComparison.Ordinal);
        phone.Shot("01-magaza-yok");
        Expect.NoBindingErrors("lisans mağaza yok");
    }
}
