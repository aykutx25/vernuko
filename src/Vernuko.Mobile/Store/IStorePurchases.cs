using Vernuko.BusinessProfiles;
using Vernuko.Licensing;

namespace Vernuko.Mobile.Store;

/// <summary>
/// A subscription as the App Store shows it: price in the user's currency and the introductory free trial
/// ("İlk 7 gün ücretsiz"), both from Apple. The free trial is set only when this Apple Account can still get it.
/// Apple shows the final terms in its own payment sheet.
/// </summary>
public sealed record StoreProduct(string Id, string Title, string Description, string Price, string? FreeTrial = null)
{
    public bool HasFreeTrial => FreeTrial is not null;

    /// <summary>The billed amount, the most prominent price on the screen (App Store rule).</summary>
    public string PricePerYear => Price + " / yıl";

    public string BuyText => HasFreeTrial ? "Ücretsiz denemeyi başlat" : "Abone ol";
}

public enum StorePurchaseState
{
    Purchased,
    Cancelled,

    /// <summary>Waiting for approval (Ask to Buy, payment check): the purchase arrives later by itself.</summary>
    Pending,
    Failed,
}

public sealed record StorePurchaseResult(StorePurchaseState State, string? Error = null);

/// <summary>
/// "Restore purchases": the App Store was asked again for this Apple Account's purchases. <paramref name="Error"/>:
/// it could not be asked (no network, the Apple Account sign-in failed) — not the same as "nothing was ever bought".
/// <paramref name="Cancelled"/>: the user closed Apple's sign-in.
/// </summary>
public sealed record StoreSyncResult(string? Error = null, bool Cancelled = false)
{
    public bool Ok => Error is null && !Cancelled;
}

/// <summary>StoreKit did not answer (not: "there is no subscription"). What was last known stays in force.</summary>
public sealed class StoreUnavailableException(string message) : Exception(message);

/// <summary>
/// In-app purchases of the iPhone/iPad app (StoreKit in the iOS app). The App Store itself is the license: StoreKit
/// says on the device, with Apple's signature checked, whether this Apple Account is subscribed. Nothing is sent to
/// a Vernuko server.
/// </summary>
public interface IStorePurchases
{
    /// <summary>False when purchases are turned off on the device (Screen Time restrictions).</summary>
    bool CanPurchase { get; }

    Task<IReadOnlyList<StoreProduct>> LoadProductsAsync(IReadOnlyCollection<string> productIds, CancellationToken ct = default);

    Task<StorePurchaseResult> PurchaseAsync(string productId, CancellationToken ct = default);

    /// <summary>
    /// Asks the App Store again for the purchases of this Apple Account (Apple may ask for its password). Needs no
    /// payment, so it works with purchases switched off too.
    /// </summary>
    Task<StoreSyncResult> SyncAsync(CancellationToken ct = default);

    /// <summary>
    /// What the App Store says now about this Apple Account's subscription to the product; null: never bought.
    /// Answered from the device's own copy when there is no network. Throws <see cref="StoreUnavailableException"/>
    /// when StoreKit could not be asked.
    /// </summary>
    Task<StoreSubscription?> GetSubscriptionAsync(string productId, CancellationToken ct = default);

    /// <summary>The App Store reported a change by itself: a renewal, an approved Ask to Buy, a refund.</summary>
    event EventHandler? Changed;
}

/// <summary>The App Store product of each program (yearly auto-renewable subscriptions, one subscription group).</summary>
public static class AppStoreProducts
{
    public const string Randevu = "vernuko.randevu.yillik";
    public const string Stok = "vernuko.stok.yillik";
    public const string TeknikServis = "vernuko.servis.yillik";

    public static string For(BusinessMode mode) => mode switch
    {
        BusinessMode.Stok => Stok,
        BusinessMode.TeknikServis => TeknikServis,
        _ => Randevu,
    };

    /// <summary>The App Store product that unlocks a program (<see cref="LicenseProducts"/>).</summary>
    public static string ForProgram(string licenseProduct) => licenseProduct switch
    {
        LicenseProducts.Stok => Stok,
        LicenseProducts.TeknikServis => TeknikServis,
        _ => Randevu,
    };

    /// <summary>The program (<see cref="LicenseProducts"/>) an App Store product unlocks; null: not one of Vernuko's.</summary>
    public static string? ProgramOf(string storeProductId) => storeProductId switch
    {
        Randevu => LicenseProducts.Randevu,
        Stok => LicenseProducts.Stok,
        TeknikServis => LicenseProducts.TeknikServis,
        _ => null,
    };
}
