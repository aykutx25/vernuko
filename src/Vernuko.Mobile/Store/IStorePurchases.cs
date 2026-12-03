using Vernuko.BusinessProfiles;

namespace Vernuko.Mobile.Store;

/// <summary>
/// A subscription as the App Store shows it: price in the user's currency and the introductory free trial
/// ("İlk 7 gün ücretsiz"), both from Apple. Apple shows the final terms in its own payment sheet.
/// </summary>
public sealed record StoreProduct(string Id, string Title, string Description, string Price, string? FreeTrial = null)
{
    public bool HasFreeTrial => FreeTrial is not null;

    /// <summary>The billed amount, the most prominent price on the screen (App Store rule).</summary>
    public string PricePerYear => Price + " / yıl";

    public string BuyText => HasFreeTrial ? "Ücretsiz denemeyi başlat" : "Abone ol";
}

/// <summary>
/// A completed App Store purchase (new, renewed or restored) that still has to be turned into a license.
/// <paramref name="PurchasedAtUtc"/>: when the App Store says it was made (a subscription has one per period).
/// </summary>
public sealed record StoreTransaction(string ProductId, string TransactionId, string? OriginalTransactionId, bool Restored, DateTime? PurchasedAtUtc = null);

/// <summary>
/// What "restore purchases" brought back. <paramref name="Error"/>: the App Store could not be asked (no network, the
/// Apple Account sign-in failed) — not the same as "nothing was ever bought". <paramref name="Cancelled"/>: the user
/// closed Apple's sign-in.
/// </summary>
public sealed record StoreRestoreResult(IReadOnlyList<StoreTransaction> Transactions, string? Error = null, bool Cancelled = false);

public enum StorePurchaseState
{
    Purchased,
    Cancelled,

    /// <summary>Waiting for approval (Ask to Buy, payment check): the purchase arrives later by itself.</summary>
    Pending,
    Failed,
}

public sealed record StorePurchaseResult(StorePurchaseState State, StoreTransaction? Transaction, string? Error = null);

/// <summary>
/// In-app purchases of the iPhone/iPad app (StoreKit in the iOS app). A purchase is finished — acknowledged to the
/// App Store — only after the license server has issued the license, so a purchase interrupted by a network
/// problem is delivered again at the next start.
/// </summary>
public interface IStorePurchases
{
    /// <summary>False when purchases are turned off on the device (Screen Time restrictions).</summary>
    bool CanPurchase { get; }

    Task<IReadOnlyList<StoreProduct>> LoadProductsAsync(IReadOnlyCollection<string> productIds, CancellationToken ct = default);

    Task<StorePurchaseResult> PurchaseAsync(string productId, CancellationToken ct = default);

    /// <summary>The user's earlier purchases of this app (another device, a reinstall). Needs no payment, so it works with purchases switched off too.</summary>
    Task<StoreRestoreResult> RestoreAsync(CancellationToken ct = default);

    /// <summary>Tells the App Store this purchase is dealt with: the license is on this device, or it can never become one.</summary>
    void Finish(StoreTransaction transaction);

    /// <summary>Purchases delivered outside a purchase call: renewals, approved Ask to Buy, ones interrupted earlier.</summary>
    event EventHandler<StoreTransaction>? TransactionArrived;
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
}
