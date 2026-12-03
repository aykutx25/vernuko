using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.BusinessProfiles;
using Vernuko.Core;
using Vernuko.Licensing;
using Vernuko.Mobile.Services;
using Vernuko.Presentation.Common;
using Vernuko.Security;

namespace Vernuko.Mobile.Store;

/// <summary>
/// Ayarlar › Lisans on iPhone/iPad: buy the program's yearly subscription in the App Store, restore earlier
/// purchases, or enter a key bought on the website (allowed by App Store rule 3.1.3(b) because the same license is
/// also sold in the app). The license itself is the same signed document as on Windows.
/// </summary>
public sealed partial class AppStoreLicensing : ViewModelBase
{
    private readonly IStorePurchases? _store;
    private readonly ILicenseOnlineService _online;
    private readonly ILicenseService _license;
    private readonly ISettingsService _settings;
    private readonly UserSession _session;
    private readonly IMobilePlatform _platform;
    private readonly AppStorePending _pending;
    private readonly Presentation.RootViewModel _root;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private bool _isLicensed;

    [ObservableProperty]
    private string _licenseKey = string.Empty;

    [ObservableProperty]
    private string _productId = AppStoreProducts.Randevu;

    public AppStoreLicensing(ILicenseOnlineService online, ILicenseService license, ISettingsService settings, UserSession session, IMobilePlatform platform, MobileStartOptions options, AppStorePending pending, Presentation.RootViewModel root)
    {
        _platform = platform;
        _pending = pending;
        _root = root;
        PrivacyPolicyUrl = options.PrivacyPolicyUrl;
        _store = platform.Store;
        _online = online;
        _license = license;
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
        : !_online.IsAvailable ? "Bu sürümde lisans sunucusu tanımlı değil; satın alma kapalı."
        : !_store.CanPurchase ? "Bu cihazda uygulama içi satın alma kapalı (Ayarlar › Ekran Süresi)."
        : null;

    public bool CanBuy => UnavailableReason is null && CanManage;

    /// <summary>Restoring earlier purchases needs no payment: it also works with purchases switched off in Screen Time.</summary>
    public bool CanRestore => _store is not null && _online.IsAvailable && CanManage;

    /// <summary>
    /// While the section is on screen it follows purchases that arrive by themselves. The view calls this when it
    /// appears and <see cref="Detach"/> when it goes: the list of waiting purchases lives as long as the app, and
    /// would otherwise keep every opened license section alive.
    /// </summary>
    public void Attach()
    {
        _pending.Delivered -= OnDelivered;
        _pending.Delivered += OnDelivered;
    }

    public void Detach() => _pending.Delivered -= OnDelivered;

    public bool HasProducts => Products.Count > 0;

    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var mode = (await _settings.GetBusinessInfoAsync())?.Mode ?? BusinessMode.Randevu;
            ProductId = AppStoreProducts.For(mode);
            await RefreshStatusAsync();
            Products.Clear();
            if (CanBuy)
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
            OnPropertyChanged(nameof(UnavailableReason));
        });
    }

    [RelayCommand]
    private Task BuyAsync(StoreProduct? product) => RunAsync(async () =>
    {
        if (!CanBuy || product is null)
        {
            ErrorMessage = UnavailableReason ?? "Lisans işlemleri için yetkiniz yok.";
            return;
        }

        var result = await _store!.PurchaseAsync(product.Id);
        switch (result.State)
        {
            case StorePurchaseState.Purchased when result.Transaction is { } transaction:
                await DeliverAsync(transaction, announce: true);
                break;
            case StorePurchaseState.Pending:
                InfoMessage = "Satın alma onay bekliyor. Onaylanınca lisans kendiliğinden etkinleşir.";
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
            ErrorMessage = _store is null || !_online.IsAvailable ? UnavailableReason : "Lisans işlemleri için yetkiniz yok.";
            return;
        }

        var restore = await _store!.RestoreAsync();
        var restored = restore.Transactions;
        foreach (var other in restored.Where(t => t.ProductId != ProductId))
        {
            _store.Finish(other);
        }

        // A subscription comes back as one purchase per period. The current period is normally the last one; where the
        // App Store tells the dates they decide, and the others are tried too, so the order never locks anyone out.
        var mine = restored.Where(t => t.ProductId == ProductId).Reverse().OrderByDescending(t => t.PurchasedAtUtc ?? DateTime.MinValue).ToList();
        if (mine.Count == 0)
        {
            if (restore.Cancelled)
            {
                return;
            }

            if (restore.Error is { } error)
            {
                ErrorMessage = "Satın almalar App Store'dan alınamadı" + (string.IsNullOrWhiteSpace(error) ? "." : ": " + error)
                    + " İnternet bağlantınızı ve Apple Hesabı oturumunuzu kontrol edip yeniden deneyin.";
                return;
            }

            InfoMessage = "Bu Apple hesabıyla yapılmış bir Vernuko satın alması bulunamadı.";
            return;
        }

        Error? refusal = null;
        for (var i = 0; i < mine.Count; i++)
        {
            var result = await _pending.DeliverAsync(mine[i]);
            if (result.IsSuccess)
            {
                foreach (var older in mine.Skip(i + 1))
                {
                    _store.Finish(older);
                }

                InfoMessage = "Teşekkürler, lisansınız etkin.";
                return;
            }

            refusal ??= result.Error;
            if (!AppStorePending.IsFinal(result.Error) && result.Error.Code != "appstore.not_found")
            {
                // The server could not be asked (or only the user can clear the refusal): the rest stays for later.
                foreach (var waiting in mine.Skip(i))
                {
                    _pending.Keep(waiting);
                }

                ErrorMessage = result.Error.Message + " Satın almanız kayıtlı; Vernuko lisansı daha sonra kendiliğinden yeniden dener.";
                return;
            }
        }

        // Every period was refused for good (ended, refunded): nothing is pending, so nothing is promised.
        ErrorMessage = refusal!.Message;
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

    private async Task DeliverAsync(StoreTransaction transaction, bool announce)
    {
        var result = await _pending.DeliverAsync(transaction);
        if (result.IsFailure)
        {
            if (AppStorePending.IsFinal(result.Error))
            {
                // The server's last word on this purchase: it was finished, and no retry is promised.
                if (announce)
                {
                    ErrorMessage = result.Error.Message;
                }

                return;
            }

            // Not finished: it waits here (no second request right now) and the App Store delivers it again at the next start.
            _pending.Keep(transaction);
            if (announce)
            {
                ErrorMessage = result.Error.Message + " Satın almanız kayıtlı; Vernuko lisansı bir sonraki açılışta yeniden dener.";
            }

            return;
        }

        if (announce)
        {
            InfoMessage = "Teşekkürler, lisansınız etkin.";
        }
    }

    private async void OnDelivered(object? sender, EventArgs e)
    {
        try
        {
            await RefreshStatusAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    private async Task RefreshStatusAsync()
    {
        var status = await _license.RefreshAsync();
        StatusText = status.Message;
        IsLicensed = status.State is LicenseState.Active or LicenseState.OfflineGrace;
        if (_root.Shell is { } shell)
        {
            // The read-only notice and the status lines follow at once.
            await shell.RefreshStatusAsync();
        }
    }
}
