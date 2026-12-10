using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.BusinessProfiles;
using Vernuko.Licensing;
using Vernuko.Mobile.Services;
using Vernuko.Presentation.Common;
using Vernuko.Security;

namespace Vernuko.Mobile.Store;

/// <summary>
/// Ayarlar › Lisans on iPhone/iPad: buy the program's yearly subscription in the App Store or restore it. The App
/// Store subscription of the Apple Account is the license; StoreKit answers on the device and no Vernuko server is
/// asked. A key bought elsewhere can be entered only in a build that was given a license server.
/// </summary>
public sealed partial class AppStoreLicensing : ViewModelBase
{
    private readonly IStorePurchases? _store;
    private readonly ILicenseOnlineService _online;
    private readonly ILicenseService _license;
    private readonly IStoreLicense _storeLicense;
    private readonly ISettingsService _settings;
    private readonly UserSession _session;
    private readonly IMobilePlatform _platform;
    private readonly AppStoreSubscription _subscription;
    private readonly Presentation.RootViewModel _root;

    [ObservableProperty]
    private string _statusText = string.Empty;

    /// <summary>The App Store subscription allows writing now: the buy button gives way to "manage".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowProducts))]
    private bool _isSubscribed;

    [ObservableProperty]
    private string _licenseKey = string.Empty;

    [ObservableProperty]
    private string _productId = AppStoreProducts.Randevu;

    public AppStoreLicensing(ILicenseOnlineService online, ILicenseService license, IStoreLicense storeLicense, ISettingsService settings, UserSession session,
        IMobilePlatform platform, MobileStartOptions options, AppStoreSubscription subscription, Presentation.RootViewModel root)
    {
        _platform = platform;
        _subscription = subscription;
        _root = root;
        PrivacyPolicyUrl = options.PrivacyPolicyUrl;
        _store = platform.Store;
        _online = online;
        _license = license;
        _storeLicense = storeLicense;
        _settings = settings;
        _session = session;
    }

    public ObservableCollection<StoreProduct> Products { get; } = [];

    /// <summary>Apple's page where the user manages or cancels App Store subscriptions.</summary>
    public static Uri ManageSubscriptionsUrl { get; } = new("https://apps.apple.com/account/subscriptions");

    /// <summary>Apple's standard licence agreement (EULA), linked next to the subscription as the App Store requires.</summary>
    public static Uri TermsOfUseUrl { get; } = new("https://www.apple.com/legal/internet-services/itunes/dev/stdeula/");

    public Uri? PrivacyPolicyUrl { get; }

    public bool HasPrivacyPolicy => PrivacyPolicyUrl is not null;

    public bool CanManage => _session.Has(Permission.LicenseManage);

    /// <summary>Null when purchases can be made here; otherwise why not (shown instead of the buy button).</summary>
    public string? UnavailableReason =>
        _store is null ? "App Store satın alması yalnızca iPhone ve iPad uygulamasında yapılır."
        : !CanManage ? "Abonelik işlemlerini yalnızca lisansı yönetme yetkisi olan kullanıcı yapabilir."
        : !_store.CanPurchase ? "Bu cihazda uygulama içi satın alma kapalı (Ayarlar › Ekran Süresi)."
        : null;

    public bool CanBuy => UnavailableReason is null;

    /// <summary>Restoring earlier purchases needs no payment: it also works with purchases switched off in Screen Time.</summary>
    public bool CanRestore => _store is not null && CanManage;

    /// <summary>The subscription with its price and buy button: while there is something to buy.</summary>
    public bool ShowProducts => CanBuy && !IsSubscribed;

    /// <summary>The terms, the privacy policy and Apple's subscription page: wherever the App Store is.</summary>
    public bool ShowStoreLinks => _store is not null;

    /// <summary>A license key is asked for only where a license server can check it (not in the App Store build).</summary>
    public bool CanEnterKey => _online.IsAvailable && CanManage;

    /// <summary>
    /// While the section is on screen it follows what the App Store reports by itself. The view calls this when it
    /// appears and <see cref="Detach"/> when it goes: the subscription service lives as long as the app, and would
    /// otherwise keep every opened license section alive.
    /// </summary>
    public void Attach()
    {
        _subscription.Changed -= OnSubscriptionChanged;
        _subscription.Changed += OnSubscriptionChanged;
    }

    public void Detach() => _subscription.Changed -= OnSubscriptionChanged;

    public bool HasProducts => Products.Count > 0;

    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var mode = (await _settings.GetBusinessInfoAsync())?.Mode ?? BusinessMode.Randevu;
            ProductId = AppStoreProducts.For(mode);
            await _subscription.RefreshAsync();
            await RefreshStatusAsync();
            Products.Clear();
            if (ShowProducts)
            {
                foreach (var product in await _store!.LoadProductsAsync([ProductId]))
                {
                    Products.Add(product);
                }

                if (Products.Count == 0)
                {
                    InfoMessage = "App Store'a şu an ulaşılamıyor; ürün bilgisi alınamadı. İnternet bağlantınızı kontrol edip yeniden deneyin.";
                }
            }

            OnPropertyChanged(nameof(HasProducts));
            OnPropertyChanged(nameof(CanBuy));
            OnPropertyChanged(nameof(CanRestore));
            OnPropertyChanged(nameof(ShowProducts));
            OnPropertyChanged(nameof(UnavailableReason));
        });
    }

    [RelayCommand]
    private Task BuyAsync(StoreProduct? product) => RunAsync(async () =>
    {
        if (!CanBuy || product is null)
        {
            ErrorMessage = UnavailableReason ?? "Abonelik bilgisi alınamadı.";
            return;
        }

        var result = await _store!.PurchaseAsync(product.Id);
        switch (result.State)
        {
            case StorePurchaseState.Purchased:
                await _subscription.RefreshAsync();
                await RefreshStatusAsync();
                InfoMessage = IsSubscribed
                    ? "Teşekkürler, aboneliğiniz etkin."
                    : "Satın alma tamamlandı. Abonelik birkaç dakika içinde kendiliğinden etkinleşir; etkinleşmezse \"Satın alımları geri yükle\"ye dokunun.";
                break;
            case StorePurchaseState.Pending:
                InfoMessage = "Satın alma onay bekliyor. Onaylanınca abonelik kendiliğinden etkinleşir.";
                break;
            case StorePurchaseState.Failed:
                ErrorMessage = "Satın alma tamamlanamadı" + (string.IsNullOrWhiteSpace(result.Error) ? "." : ": " + result.Error);
                break;
            default:
                // Cancelled by the user: nothing to say.
                break;
        }
    });

    [RelayCommand]
    private Task RestoreAsync() => RunAsync(async () =>
    {
        if (!CanRestore)
        {
            ErrorMessage = _store is null ? UnavailableReason : "Abonelik işlemlerini yalnızca lisansı yönetme yetkisi olan kullanıcı yapabilir.";
            return;
        }

        var sync = await _store!.SyncAsync();
        if (sync.Cancelled)
        {
            return;
        }

        // Asked even when the App Store could not be reached: StoreKit also answers from the device's own copy.
        var answered = await _subscription.RefreshAsync() is not null;
        await RefreshStatusAsync();
        if (IsSubscribed)
        {
            InfoMessage = "Aboneliğiniz bu cihazda etkin.";
        }
        else if (sync.Error is { } error || !answered)
        {
            ErrorMessage = "Satın almalar App Store'dan alınamadı" + (string.IsNullOrWhiteSpace(sync.Error) ? "." : ": " + sync.Error)
                + " İnternet bağlantınızı ve Apple Hesabı oturumunuzu kontrol edip yeniden deneyin.";
        }
        else if (_storeLicense.Subscription is { } ended)
        {
            // There was a subscription and it is over (ended, refunded): said as the App Store reports it.
            ErrorMessage = ended.Message;
        }
        else
        {
            InfoMessage = "Bu Apple Hesabıyla bu program için yapılmış bir Vernuko aboneliği bulunamadı.";
        }
    });

    [RelayCommand]
    private Task ActivateKeyAsync() => RunAsync(async () =>
    {
        var result = await _online.ActivateAsync(LicenseKey.Trim());
        if (Check(result))
        {
            LicenseKey = string.Empty;
            await RefreshStatusAsync();
            InfoMessage = "Lisans etkinleştirildi.";
        }
    });

    [RelayCommand]
    private void OpenTerms() => _platform.OpenUri(TermsOfUseUrl);

    [RelayCommand]
    private void ManageSubscription() => _platform.OpenUri(ManageSubscriptionsUrl);

    [RelayCommand]
    private void OpenPrivacyPolicy()
    {
        if (PrivacyPolicyUrl is { } url)
        {
            _platform.OpenUri(url);
        }
    }

    // The App Store's notice can arrive on any thread; what is on screen changes on the UI thread.
    private void OnSubscriptionChanged(object? sender, EventArgs e) => Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
    {
        try
        {
            var wasSubscribed = IsSubscribed;
            await RefreshStatusAsync();
            if (wasSubscribed != IsSubscribed)
            {
                // What was said about the earlier state ("teşekkürler", "onay bekliyor") no longer holds.
                InfoMessage = null;
                ErrorMessage = null;
            }

            if (wasSubscribed && !IsSubscribed && CanBuy && Products.Count == 0)
            {
                // The subscription ended while the section was open: the offer comes back.
                await LoadAsync();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    });

    private async Task RefreshStatusAsync()
    {
        var status = await _license.RefreshAsync();
        StatusText = status.Message;
        IsSubscribed = _storeLicense.Subscription is { CanWrite: true };
        if (_root.Shell is { } shell)
        {
            // The read-only notice and the status lines follow at once, and so does "Lisans durumu" above this section.
            await shell.RefreshStatusAsync();
            if (shell.CurrentPage is Presentation.Pages.SettingsViewModel settings)
            {
                settings.LicenseText = status.Message;
            }
        }
    }
}
