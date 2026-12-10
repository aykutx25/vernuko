using Avalonia.Controls;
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

/// <summary>A scripted App Store: what StoreKit would answer on the device.</summary>
public sealed class FakeStore : IStorePurchases
{
    public bool CanPurchase { get; set; } = true;

    /// <summary>The introductory offer set in App Store Connect, as the App Store reports it.</summary>
    public string? FreeTrial { get; set; }

    public StorePurchaseResult NextPurchase { get; set; } = new(StorePurchaseState.Cancelled);

    /// <summary>What a completed purchase makes the App Store answer from then on; null: the App Store lists it later.</summary>
    public StoreSubscription? Bought { get; set; }

    public StoreSyncResult NextSync { get; set; } = new();

    /// <summary>The App Store's answer per product.</summary>
    public Dictionary<string, StoreSubscription> Subscriptions { get; } = [];

    /// <summary>Set: StoreKit does not answer.</summary>
    public string? Unavailable { get; set; }

    public int Asked { get; private set; }

    public int Synced { get; private set; }

    public event EventHandler? Changed;

    public Task<IReadOnlyList<StoreProduct>> LoadProductsAsync(IReadOnlyCollection<string> productIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StoreProduct>>(productIds.Select(id => new StoreProduct(id, Title(id), "Bir yıllık kullanım; iPhone ve iPad.", "1.499,99 ₺", FreeTrial)).ToList());

    public Task<StorePurchaseResult> PurchaseAsync(string productId, CancellationToken ct = default)
    {
        if (NextPurchase.State == StorePurchaseState.Purchased && Bought is { } bought)
        {
            Subscriptions[productId] = bought;
        }

        return Task.FromResult(NextPurchase);
    }

    public Task<StoreSyncResult> SyncAsync(CancellationToken ct = default)
    {
        Synced++;
        return Task.FromResult(NextSync);
    }

    public Task<StoreSubscription?> GetSubscriptionAsync(string productId, CancellationToken ct = default)
    {
        Asked++;
        return Unavailable is { } reason
            ? throw new StoreUnavailableException(reason)
            : Task.FromResult(Subscriptions.GetValueOrDefault(productId));
    }

    /// <summary>The App Store reports a change by itself (a renewal, an approved Ask to Buy, a refund).</summary>
    public void Report(StoreSubscription subscription)
    {
        Subscriptions[subscription.StoreProductId] = subscription;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static string Title(string id) => id switch
    {
        AppStoreProducts.Stok => "Vernuko Stok (yıllık)",
        AppStoreProducts.TeknikServis => "Vernuko Teknik Servis (yıllık)",
        _ => "Vernuko Randevu (yıllık)",
    };
}

/// <summary>A license server, for a build that was given one: it only says that it is there.</summary>
public sealed class FakeLicenseServer(ILicenseService license) : ILicenseOnlineService
{
    public List<string> AppStoreTransactions { get; } = [];

    public string? UnavailableReason => null;

    public bool IsAvailable => true;

    public Task<Result<LicenseStatus>> ActivateAsync(string licenseKey, CancellationToken ct = default) =>
        Task.FromResult<Result<LicenseStatus>>(new Error("license.invalid_key", "Lisans anahtarı geçersiz."));

    public Task<Result<LicenseStatus>> ActivateAppStoreAsync(string transactionId, bool arrivedByItself = false, CancellationToken ct = default)
    {
        AppStoreTransactions.Add(transactionId);
        return Task.FromResult<Result<LicenseStatus>>(license.Current);
    }

    public Task<Result<LicenseStatus>> RefreshAsync(CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(license.Current);

    public Task AutoRefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task<Result<LicenseStatus>> DeactivateAsync(CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(license.Current);

    public Task<Result<LicenseStatus>> SyncTrialAsync(CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(license.Current);
}

/// <summary>
/// iPhone/iPad: the App Store subscription of the Apple Account is the license. StoreKit answers on the device; the
/// app has no license server and sends nothing to one.
/// </summary>
public class AppStoreLicensingTests
{
    /// <summary>The tests' clock (<see cref="FixedClock.BusinessMorning"/>).</summary>
    private static readonly DateTime Now = new(2026, 12, 2, 7, 30, 0, DateTimeKind.Utc);

    private static StoreSubscription Subscription(BusinessMode mode, DateTime expires, bool entitled = true, bool trial = false,
        StoreRenewalState state = StoreRenewalState.Subscribed, bool? renews = true, DateTime? revoked = null, string transaction = "2000000111") => new()
        {
            Product = mode switch { BusinessMode.Stok => LicenseProducts.Stok, BusinessMode.TeknikServis => LicenseProducts.TeknikServis, _ => LicenseProducts.Randevu },
            StoreProductId = AppStoreProducts.For(mode),
            TransactionId = transaction,
            OriginalTransactionId = "2000000111",
            PurchasedAtUtc = Now,
            ExpiresUtc = expires,
            RevokedAtUtc = revoked,
            Entitled = entitled,
            IsTrial = trial,
            State = state,
            WillAutoRenew = renews,
            SignedAtUtc = Now,
        };

    private static async Task<(Phone Phone, FakeStore Store)> StartAsync(Device device, BusinessMode mode, string label)
    {
        var store = new FakeStore();
        var phone = await Phone.StartAsync(device, mode, label, platform => platform.Store = store);
        await phone.LoginDemoAsync(mode);
        return (phone, store);
    }

    /// <summary>A new installation as the App Store app starts: no trial of its own, set up with the wizard.</summary>
    private static async Task<Phone> SetUpNewAsync(FakeStore store, string label)
    {
        var phone = await Phone.StartAsync(Device.IPhone, null, label, p => p.Store = store);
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
        return phone;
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

    private static Task<Result<Guid>> AddCustomerAsync(Phone phone) =>
        phone.Host.Services.GetRequiredService<CustomerService>().CreateAsync(new Customers.CustomerDetails("Ayşe", "Kara", "0532 456 78 90"), allowDuplicates: true);

    private static bool Shows(Phone phone, string text) =>
        phone.Root.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text is { } shown && shown.Contains(text, StringComparison.Ordinal));

    [AvaloniaFact]
    public async Task Buying_the_program_subscription_activates_it_on_the_device_without_a_server()
    {
        BindingErrors.Sink.Take();
        var (phone, store) = await StartAsync(Device.IPhone, BusinessMode.Stok, "lisans-stok");
        await using var _ = phone;
        var vm = await OpenLicenseAsync(phone);
        Assert.True(vm.CanBuy);
        Assert.False(vm.IsSubscribed);
        var product = Assert.Single(vm.Products);
        Assert.Equal(AppStoreProducts.Stok, product.Id);
        phone.Shot("01-abonelik");
        Expect.NoBindingErrors("lisans abonelik");

        // The App Store build has no license server: nothing to enter a key into, nowhere to send a purchase.
        Assert.False(phone.Host.Services.GetRequiredService<ILicenseOnlineService>().IsAvailable);
        Assert.False(vm.CanEnterKey);
        Assert.False(Shows(phone, "Lisans anahtarım var"));

        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Purchased);
        store.Bought = Subscription(BusinessMode.Stok, Now.AddYears(1));
        await vm.BuyCommand.ExecuteAsync(product);
        await phone.SettleAsync();
        Assert.Equal("Teşekkürler, aboneliğiniz etkin.", vm.InfoMessage);
        Assert.True(vm.IsSubscribed);
        Assert.False(vm.ShowProducts);
        Assert.Contains("Abonelik etkin; 02.12.2027 tarihinde yenilenir.", vm.StatusText, StringComparison.Ordinal);
        Assert.True(Shows(phone, "Bu Apple Hesabının aboneliği bu cihazda etkin."));
        Assert.False(Shows(phone, "Abone ol"));

        // "Lisans durumu" above the section says the same.
        Assert.True(Shows(phone, "Abonelik etkin; 02.12.2027 tarihinde yenilenir."));
        phone.Shot("02-satin-alindi");
        Expect.NoBindingErrors("lisans satın alındı");
    }

    [AvaloniaFact]
    public async Task Without_a_subscription_the_app_is_read_only_and_the_free_trial_opens_it()
    {
        // App Store rule: a subscription's free trial is Apple's introductory offer, so the app has none of its own.
        BindingErrors.Sink.Take();
        var store = new FakeStore { FreeTrial = "İlk 7 gün ücretsiz" };
        await using var phone = await SetUpNewAsync(store, "abonelik-yok");

        var license = phone.Host.Services.GetRequiredService<ILicenseService>();
        Assert.Equal(AccessMode.ReadOnly, (await license.RefreshAsync()).Mode);
        Assert.True(phone.Shell.LicenseReadOnly);
        Assert.True((await AddCustomerAsync(phone)).IsFailure);
        phone.Shot("01-salt-okunur");

        // The notice's button opens Ayarlar › Lisans with the subscription.
        var open = phone.Root.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Lisans ve abonelik");
        open.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await phone.SettleAsync();
        Assert.Equal("license", phone.Root.GetVisualDescendants().OfType<Views.Pages.SettingsView>().Single().Section);
        var vm = Assert.IsType<AppStoreLicensing>(phone.Root.GetVisualDescendants().OfType<Views.Pages.LicensePurchaseView>().Single().DataContext);
        await phone.SettleAsync();
        var product = Assert.Single(vm.Products);
        Assert.Equal("Ücretsiz denemeyi başlat", product.BuyText);
        phone.Shot("02-lisans");

        // Starting Apple's free trial opens writing at once; the App Store alone was asked.
        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Purchased);
        store.Bought = Subscription(BusinessMode.Randevu, Now.AddDays(7), trial: true);
        await vm.BuyCommand.ExecuteAsync(product);
        await phone.SettleAsync();
        Assert.Equal("Teşekkürler, aboneliğiniz etkin.", vm.InfoMessage);
        Assert.StartsWith("Ücretsiz deneme: 7 gün kaldı.", vm.StatusText, StringComparison.Ordinal);
        Assert.False(phone.Shell.LicenseReadOnly);
        Assert.True((await AddCustomerAsync(phone)).IsSuccess);
        phone.Shot("03-deneme-basladi");

        // Apple refunds the purchase: read-only again, the records stay, and the offer is back on the open screen.
        store.Report(Subscription(BusinessMode.Randevu, Now.AddDays(7), entitled: false, trial: true, state: StoreRenewalState.Revoked, revoked: Now));
        await phone.SettleAsync();
        await phone.SettleAsync();
        Assert.True(phone.Shell.LicenseReadOnly);
        Assert.False(vm.IsSubscribed);
        Assert.Contains("iade etti veya iptal etti", vm.StatusText, StringComparison.Ordinal);
        // (Was: "Teşekkürler, aboneliğiniz etkin." stayed on screen next to the refund.)
        Assert.Null(vm.InfoMessage);
        Assert.Single(vm.Products);
        Assert.True((await AddCustomerAsync(phone)).IsFailure);
        Assert.NotEmpty((await phone.Host.Services.GetRequiredService<CustomerService>().SearchAsync("Ayşe")).Value);
        phone.Shot("04-iade");
        Expect.NoBindingErrors("abonelik yok");
    }

    [AvaloniaFact]
    public async Task A_purchase_the_app_store_lists_a_moment_later_activates_by_itself()
    {
        var store = new FakeStore();
        await using var phone = await SetUpNewAsync(store, "lisans-gecikme");
        var vm = await OpenLicenseAsync(phone);

        // Paid, but StoreKit does not list the subscription yet: no thanks for something that is not there, no error.
        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Purchased);
        await vm.BuyCommand.ExecuteAsync(vm.Products.Single());
        Assert.Contains("kendiliğinden etkinleşir", vm.InfoMessage, StringComparison.Ordinal);
        Assert.Null(vm.ErrorMessage);
        Assert.True(phone.Shell.LicenseReadOnly);

        // The App Store's own notice brings it; nobody touches anything.
        store.Report(Subscription(BusinessMode.Randevu, Now.AddYears(1)));
        await phone.SettleAsync();
        Assert.True(vm.IsSubscribed);
        Assert.False(phone.Shell.LicenseReadOnly);
        Assert.True((await AddCustomerAsync(phone)).IsSuccess);
    }

    [AvaloniaFact]
    public async Task Pending_cancelled_and_failed_purchases()
    {
        var (phone, store) = await StartAsync(Device.IPad, BusinessMode.TeknikServis, "lisans-bekleyen");
        await using var _ = phone;
        var vm = await OpenLicenseAsync(phone);
        Assert.Equal(AppStoreProducts.TeknikServis, vm.ProductId);

        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Cancelled);
        await vm.BuyCommand.ExecuteAsync(vm.Products.Single());
        Assert.Null(vm.ErrorMessage);
        Assert.Null(vm.InfoMessage);

        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Failed, "Ödeme yöntemi reddedildi.");
        await vm.BuyCommand.ExecuteAsync(vm.Products.Single());
        Assert.Equal("Satın alma tamamlanamadı: Ödeme yöntemi reddedildi.", vm.ErrorMessage);
        Assert.False(vm.IsSubscribed);

        // Ask to Buy: the parent approves later, and the App Store reports it by itself.
        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Pending);
        await vm.BuyCommand.ExecuteAsync(vm.Products.Single());
        Assert.Contains("onay bekliyor", vm.InfoMessage, StringComparison.Ordinal);
        Assert.False(vm.IsSubscribed);
        store.Report(Subscription(BusinessMode.TeknikServis, Now.AddYears(1)));
        await phone.SettleAsync();
        Assert.True(vm.IsSubscribed);
        Assert.False(vm.ShowProducts);
        Assert.Null(vm.InfoMessage);
        phone.Shot("01-onaylandi");
        Expect.NoBindingErrors("lisans bekleyen ipad");
    }

    [AvaloniaFact]
    public async Task Restoring_asks_the_app_store_and_tells_an_error_from_no_purchase()
    {
        var (phone, store) = await StartAsync(Device.IPhone, BusinessMode.Randevu, "lisans-geri-yukle");
        await using var _ = phone;
        var vm = await OpenLicenseAsync(phone);

        // The App Store could not be asked: that is not "nothing was ever bought".
        store.NextSync = new StoreSyncResult("İnternet bağlantısı yok.");
        await vm.RestoreCommand.ExecuteAsync(null);
        Assert.Contains("App Store'dan alınamadı: İnternet bağlantısı yok.", vm.ErrorMessage, StringComparison.Ordinal);
        Assert.Null(vm.InfoMessage);

        // The user closed Apple's sign-in: nothing to say.
        store.NextSync = new StoreSyncResult(Cancelled: true);
        await vm.RestoreCommand.ExecuteAsync(null);
        Assert.Null(vm.ErrorMessage);
        Assert.Null(vm.InfoMessage);

        // Asked, and this Apple Account never bought this program. Another program's subscription does not count.
        store.NextSync = new StoreSyncResult();
        store.Subscriptions[AppStoreProducts.Stok] = Subscription(BusinessMode.Stok, Now.AddYears(1));
        await vm.RestoreCommand.ExecuteAsync(null);
        Assert.Contains("bulunamadı", vm.InfoMessage, StringComparison.Ordinal);
        Assert.False(vm.IsSubscribed);

        // StoreKit itself does not answer.
        store.Unavailable = "App Store yanıt vermedi.";
        await vm.RestoreCommand.ExecuteAsync(null);
        Assert.Contains("App Store'dan alınamadı.", vm.ErrorMessage, StringComparison.Ordinal);
        store.Unavailable = null;

        // Purchases are switched off in Screen Time: restoring needs no payment and still works.
        store.CanPurchase = false;
        await vm.LoadAsync();
        Assert.False(vm.CanBuy);
        Assert.True(vm.CanRestore);
        Assert.Contains("Ekran Süresi", vm.UnavailableReason, StringComparison.Ordinal);

        // A subscription that is over is said as it is; no retry is promised.
        store.Subscriptions[AppStoreProducts.Randevu] = Subscription(BusinessMode.Randevu, Now.AddDays(-40), entitled: false, state: StoreRenewalState.Expired, renews: false);
        await vm.RestoreCommand.ExecuteAsync(null);
        Assert.StartsWith("Abonelik süresi doldu.", vm.ErrorMessage, StringComparison.Ordinal);
        Assert.False(vm.IsSubscribed);

        // The subscription of this Apple Account, bought on another device: it is here after the restore.
        var synced = store.Synced;
        store.Subscriptions[AppStoreProducts.Randevu] = Subscription(BusinessMode.Randevu, Now.AddDays(200));
        await vm.RestoreCommand.ExecuteAsync(null);
        Assert.Equal(synced + 1, store.Synced);
        Assert.Equal("Aboneliğiniz bu cihazda etkin.", vm.InfoMessage);
        Assert.True(vm.IsSubscribed);
        phone.Shot("01-geri-yuklendi");
        Expect.NoBindingErrors("lisans geri yükleme");
    }

    [AvaloniaFact]
    public async Task A_renewal_or_a_refund_reaches_the_license_with_nobody_signed_in()
    {
        var store = new FakeStore();
        var clock = new MutableClock(new DateTimeOffset(Now, TimeSpan.Zero));
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "lisans-yenileme", p => p.Store = store, clock: clock);
        var subscription = phone.Host.Services.GetRequiredService<IStoreLicense>();
        Assert.IsType<Presentation.LoginViewModel>(phone.Vm.Screen);
        Assert.Null(subscription.Subscription);

        // The App Store hands over the purchase right after launch: nobody is signed in, and on a counter iPad the
        // owner may not sign in for months.
        store.Report(Subscription(BusinessMode.Randevu, Now.AddDays(30)));
        await phone.SettleAsync();
        Assert.True(subscription.Subscription!.CanWrite);

        // The period ends while the App Store still shows the old one (no network): three days, then closed.
        clock.Advance(TimeSpan.FromDays(31));
        await phone.Host.RunPeriodicWorkAsync();
        Assert.Equal(LicenseState.OfflineGrace, subscription.Subscription!.State);
        Assert.True(subscription.Subscription.CanWrite);
        clock.Advance(TimeSpan.FromDays(3));
        await phone.Host.RunPeriodicWorkAsync();
        Assert.False(subscription.Subscription!.CanWrite);

        // The open app asks again by itself and finds the renewal.
        store.Subscriptions[AppStoreProducts.Randevu] = Subscription(BusinessMode.Randevu, Now.AddDays(395), transaction: "2000000222");
        await phone.Host.RunPeriodicWorkAsync();
        Assert.True(subscription.Subscription!.CanWrite);
        Assert.Equal(LicenseState.Active, subscription.Subscription.State);

        // StoreKit does not answer for a while: what was last known stays in force.
        store.Unavailable = "App Store yanıt vermedi.";
        await phone.Host.RunPeriodicWorkAsync();
        Assert.True(subscription.Subscription!.CanWrite);
        store.Unavailable = null;

        // A refund arrives the same way.
        store.Report(Subscription(BusinessMode.Randevu, Now.AddDays(395), entitled: false, state: StoreRenewalState.Revoked, revoked: clock.GetUtcNow().UtcDateTime, transaction: "2000000222"));
        await phone.SettleAsync();
        Assert.False(subscription.Subscription!.CanWrite);
        Assert.Contains("iade etti veya iptal etti", subscription.Subscription.Message, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Signing_in_asks_the_app_store_so_a_restored_backup_or_a_new_device_is_subscribed_at_once()
    {
        // The Apple Account is already subscribed (bought on another device) before anyone signs in here. The App
        // Store is asked once the sign-in has finished. (Was: asked from inside the sign-in's own database
        // transaction, so the license could not be written and every sign-in waited 30 seconds for it.)
        var store = new FakeStore();
        store.Subscriptions[AppStoreProducts.Randevu] = Subscription(BusinessMode.Randevu, Now.AddDays(100));
        await using var phone = await SetUpNewAsync(store, "lisans-ilk-giris");
        await phone.SettleAsync();
        Assert.False(phone.Shell.LicenseReadOnly);
        Assert.True((await AddCustomerAsync(phone)).IsSuccess);
        var vm = await OpenLicenseAsync(phone);
        Assert.True(vm.IsSubscribed);
        Assert.Empty(vm.Products);
    }

    [AvaloniaFact]
    public async Task The_free_trial_is_shown_under_the_billed_price()
    {
        var (phone, store) = await StartAsync(Device.IPhone, BusinessMode.Randevu, "ucretsiz-deneme");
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
    public async Task Only_the_owner_buys_or_restores()
    {
        var (phone, store) = await StartAsync(Device.IPhone, BusinessMode.Randevu, "lisans-yetki");
        await using var _ = phone;
        var users = phone.Host.Services.GetRequiredService<UserAdminService>();
        Assert.True((await users.CreateAsync("ayse", "Ayşe Yıldız", "Mudur-2026!x", Security.SystemRole.Manager)).IsSuccess);
        phone.Shell.LogoutCommand.Execute(null);
        await phone.SettleAsync();
        var login = Assert.IsType<Presentation.LoginViewModel>(phone.Vm.Screen);
        login.Username = "ayse";
        login.Password = "Mudur-2026!x";
        await login.LoginCommand.ExecuteAsync(null);
        await phone.SettleAsync();
        Assert.IsType<Presentation.ShellViewModel>(phone.Vm.Screen);

        var vm = phone.Host.Services.GetRequiredService<AppStoreLicensing>();
        await vm.LoadAsync();
        Assert.False(vm.CanBuy);
        Assert.False(vm.CanRestore);
        Assert.Contains("yalnızca lisansı yönetme yetkisi olan kullanıcı", vm.UnavailableReason, StringComparison.Ordinal);
        Assert.Empty(vm.Products);
        var synced = store.Synced;
        await vm.RestoreCommand.ExecuteAsync(null);
        await vm.BuyCommand.ExecuteAsync(new StoreProduct(AppStoreProducts.Randevu, "Vernuko Randevu", string.Empty, "1.499,99 ₺"));
        Assert.Equal(synced, store.Synced);
        Assert.Contains("yalnızca lisansı yönetme yetkisi olan kullanıcı", vm.ErrorMessage, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Without_a_store_the_section_says_why_and_asks_for_no_license_key()
    {
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "lisans-yok");
        await phone.LoginDemoAsync(BusinessMode.Randevu);
        var vm = await OpenLicenseAsync(phone);
        Assert.False(vm.CanBuy);
        Assert.False(vm.CanRestore);
        Assert.False(vm.CanEnterKey);
        Assert.Contains("yalnızca iPhone ve iPad uygulamasında", vm.UnavailableReason, StringComparison.Ordinal);
        Assert.False(Shows(phone, "Lisans anahtarım var"));
        Assert.False(Shows(phone, "Satın alımları geri yükle"));
        phone.Shot("01-magaza-yok");
        Expect.NoBindingErrors("lisans mağaza yok");
    }

    [AvaloniaFact]
    public async Task A_build_that_was_given_a_license_server_still_takes_a_license_key()
    {
        var store = new FakeStore();
        FakeLicenseServer? server = null;
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "lisans-anahtar", p => p.Store = store,
            services => services.AddSingleton<ILicenseOnlineService>(sp => server = new FakeLicenseServer(sp.GetRequiredService<ILicenseService>())));
        await phone.LoginDemoAsync(BusinessMode.Randevu);
        var vm = await OpenLicenseAsync(phone);
        Assert.True(vm.CanEnterKey);
        Assert.True(Shows(phone, "Lisans anahtarım var"));

        // The App Store purchase never goes to that server either.
        store.NextPurchase = new StorePurchaseResult(StorePurchaseState.Purchased);
        store.Bought = Subscription(BusinessMode.Randevu, Now.AddYears(1));
        await vm.BuyCommand.ExecuteAsync(vm.Products.Single());
        Assert.True(vm.IsSubscribed);
        Assert.Empty(server!.AppStoreTransactions);
    }
}
