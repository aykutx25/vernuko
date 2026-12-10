using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Foundation;
using Vernuko.Licensing;
using Vernuko.Mobile.Store;

namespace Vernuko.Mobile.iOS;

/// <summary>
/// App Store purchases with StoreKit 2, through the small Swift library in StoreKit/VernukoStore.swift (StoreKit 2
/// has no interface .NET can bind). Every call starts a request there and reads its JSON answer by polling, so no
/// native code calls back into .NET. StoreKit verifies Apple's signature itself and answers on the device: nothing
/// is sent to a Vernuko server.
/// </summary>
public sealed class StoreKitPurchases : IStorePurchases
{
    private static readonly TimeSpan ProductsTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan SubscriptionTimeout = TimeSpan.FromSeconds(20);

    /// <summary>Apple's own sheets are open meanwhile (payment, Apple Account password): the user sets the pace.</summary>
    private static readonly TimeSpan SheetTimeout = TimeSpan.FromMinutes(30);

    private readonly NSTimer _watch;
    private int _seenChanges;

    /// <summary>Created on the main thread at app start, so nothing the App Store reports from then on is missed.</summary>
    public StoreKitPurchases()
    {
        vernuko_store_start();
        _seenChanges = vernuko_store_changes();
        // On the main run loop: Changed is raised on the UI thread.
        _watch = NSTimer.CreateRepeatingScheduledTimer(TimeSpan.FromSeconds(2), _ => CheckChanges());
    }

    public event EventHandler? Changed;

    public bool CanPurchase => vernuko_store_can_pay() != 0;

    public async Task<IReadOnlyList<StoreProduct>> LoadProductsAsync(IReadOnlyCollection<string> productIds, CancellationToken ct = default)
    {
        try
        {
            using var answer = await AnswerAsync(vernuko_store_products(Utf8(string.Join(',', productIds))), ProductsTimeout, ct);
            var root = answer.RootElement;
            if (!Flag(root, "ok") || !root.TryGetProperty("products", out var products) || products.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var list = new List<StoreProduct>();
            foreach (var p in products.EnumerateArray())
            {
                if (Text(p, "id") is not { Length: > 0 } id || Text(p, "price") is not { Length: > 0 } price)
                {
                    continue;
                }

                list.Add(new StoreProduct(id, Text(p, "title") is { Length: > 0 } title ? title : id, Text(p, "description") ?? string.Empty, price, FreeTrial(p)));
            }

            return list;
        }
        catch (StoreUnavailableException)
        {
            // The screen says the App Store could not be reached.
            return [];
        }
    }

    public async Task<StorePurchaseResult> PurchaseAsync(string productId, CancellationToken ct = default)
    {
        try
        {
            using var answer = await AnswerAsync(vernuko_store_purchase(Utf8(productId)), SheetTimeout, ct);
            var root = answer.RootElement;
            return Text(root, "state") switch
            {
                "purchased" => new StorePurchaseResult(StorePurchaseState.Purchased),
                "pending" => new StorePurchaseResult(StorePurchaseState.Pending),
                "cancelled" => new StorePurchaseResult(StorePurchaseState.Cancelled),
                _ => new StorePurchaseResult(StorePurchaseState.Failed, Text(root, "error") switch
                {
                    "product" => "Ürün App Store'dan alınamadı.",
                    "unknown" or null => null,
                    var error => error,
                }),
            };
        }
        catch (StoreUnavailableException ex)
        {
            return new StorePurchaseResult(StorePurchaseState.Failed, ex.Message);
        }
    }

    public async Task<StoreSyncResult> SyncAsync(CancellationToken ct = default)
    {
        try
        {
            using var answer = await AnswerAsync(vernuko_store_sync(), SheetTimeout, ct);
            var root = answer.RootElement;
            return Flag(root, "ok") ? new StoreSyncResult()
                : Flag(root, "cancelled") ? new StoreSyncResult(Cancelled: true)
                : new StoreSyncResult(Text(root, "error") ?? "App Store yanıt vermedi.");
        }
        catch (StoreUnavailableException ex)
        {
            return new StoreSyncResult(ex.Message);
        }
    }

    public async Task<StoreSubscription?> GetSubscriptionAsync(string productId, CancellationToken ct = default)
    {
        using var answer = await AnswerAsync(vernuko_store_subscription(Utf8(productId)), SubscriptionTimeout, ct);
        var root = answer.RootElement;
        if (!Flag(root, "ok"))
        {
            throw new StoreUnavailableException(Text(root, "error") ?? "App Store yanıt vermedi.");
        }

        if (Flag(root, "unverified"))
        {
            // Not "no subscription": what was last known stays, and runs out by its own dates.
            throw new StoreUnavailableException("App Store kaydı doğrulanamadı.");
        }

        if (!root.TryGetProperty("subscription", out var s) || s.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // A purchase without an end date is not one of Vernuko's subscriptions.
        if (Text(s, "productId") is not { } storeProduct || AppStoreProducts.ProgramOf(storeProduct) is not { } program
            || Text(s, "transactionId") is not { Length: > 0 } transaction || Time(s, "purchased") is not { } purchased || Time(s, "expires") is not { } expires)
        {
            return null;
        }

        return new StoreSubscription
        {
            Product = program,
            StoreProductId = storeProduct,
            TransactionId = transaction,
            OriginalTransactionId = Text(s, "originalId"),
            PurchasedAtUtc = purchased,
            ExpiresUtc = expires,
            RevokedAtUtc = Time(s, "revoked"),
            Entitled = Flag(s, "entitled"),
            IsTrial = Flag(s, "trial"),
            State = Text(s, "state") switch
            {
                "subscribed" => StoreRenewalState.Subscribed,
                "inGracePeriod" => StoreRenewalState.InGracePeriod,
                "inBillingRetryPeriod" => StoreRenewalState.InBillingRetry,
                "revoked" => StoreRenewalState.Revoked,
                // "moved": the subscription continues with another program's product; for this one it is over.
                "expired" or "moved" => StoreRenewalState.Expired,
                _ => StoreRenewalState.Unknown,
            },
            WillAutoRenew = s.TryGetProperty("willAutoRenew", out var renews) && renews.ValueKind is JsonValueKind.True or JsonValueKind.False ? renews.GetBoolean() : null,
            GraceUntilUtc = Time(s, "graceUntil"),
            SignedAtUtc = Time(s, "signed"),
        };
    }

    /// <summary>Waits for the answer of a request started in the Swift library.</summary>
    private static async Task<JsonDocument> AnswerAsync(int request, TimeSpan timeout, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var buffer = new byte[4096];
        var delay = 40;
        while (true)
        {
            var length = vernuko_store_poll(request, buffer, buffer.Length);
            if (length > buffer.Length)
            {
                // Not copied yet: asked again with room for all of it.
                buffer = new byte[length];
                continue;
            }

            if (length >= 0)
            {
                try
                {
                    return JsonDocument.Parse(buffer.AsMemory(0, length));
                }
                catch (JsonException)
                {
                    throw new StoreUnavailableException("App Store yanıtı okunamadı.");
                }
            }

            if (length != -1 || watch.Elapsed > timeout)
            {
                throw new StoreUnavailableException("App Store yanıt vermedi.");
            }

            await Task.Delay(delay, ct);
            delay = Math.Min(delay * 2, 250);
        }
    }

    private void CheckChanges()
    {
        var changes = vernuko_store_changes();
        if (changes != _seenChanges)
        {
            _seenChanges = changes;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The introductory free trial as text ("İlk 7 gün ücretsiz"); null when this Apple Account cannot get one.</summary>
    private static string? FreeTrial(JsonElement product)
    {
        if (!product.TryGetProperty("trialValue", out var value) || !value.TryGetInt32(out var n) || n <= 0)
        {
            return null;
        }

        var length = Text(product, "trialUnit") switch
        {
            "day" => $"{n} gün",
            "week" => $"{n * 7} gün",
            "month" => $"{n} ay",
            "year" => $"{n} yıl",
            _ => null,
        };
        return length is null ? null : $"İlk {length} ücretsiz";
    }

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text + "\0");

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Flag(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    /// <summary>Milliseconds since 1970 as UTC.</summary>
    private static DateTime? Time(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var ms)
            ? DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime
            : null;

#pragma warning disable SA1300, IDE1006 // the C names of the Swift library's functions
    [DllImport("__Internal")]
    private static extern int vernuko_store_can_pay();

    [DllImport("__Internal")]
    private static extern void vernuko_store_start();

    [DllImport("__Internal")]
    private static extern int vernuko_store_changes();

    [DllImport("__Internal")]
    private static extern int vernuko_store_poll(int request, byte[] buffer, int capacity);

    [DllImport("__Internal")]
    private static extern int vernuko_store_products(byte[] ids);

    [DllImport("__Internal")]
    private static extern int vernuko_store_purchase(byte[] id);

    [DllImport("__Internal")]
    private static extern int vernuko_store_subscription(byte[] id);

    [DllImport("__Internal")]
    private static extern int vernuko_store_sync();
#pragma warning restore SA1300, IDE1006
}
