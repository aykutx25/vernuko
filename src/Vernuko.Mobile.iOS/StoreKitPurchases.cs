using Foundation;
using StoreKit;
using Vernuko.Mobile.Store;

namespace Vernuko.Mobile.iOS;

/// <summary>
/// App Store purchases with StoreKit (the Objective-C API that .NET for iOS binds). The observer is added at app
/// start, so renewals and purchases interrupted earlier are delivered then. A transaction is finished only after
/// the license server issued the license (<see cref="Finish"/>); until then the App Store delivers it again.
/// </summary>
public sealed class StoreKitPurchases : SKPaymentTransactionObserver, IStorePurchases
{
    private readonly Dictionary<string, SKProduct> _products = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SKPaymentTransaction> _open = new(StringComparer.Ordinal);
    private readonly List<StoreTransaction> _restored = [];
    private readonly List<NSObject> _requests = [];
    private TaskCompletionSource<StorePurchaseResult>? _purchase;
    private string? _purchaseProductId;
    private TaskCompletionSource<StoreRestoreResult>? _restore;

    public StoreKitPurchases()
    {
        SKPaymentQueue.DefaultQueue.AddTransactionObserver(this);
    }

    public bool CanPurchase => SKPaymentQueue.CanMakePayments;

    public event EventHandler<StoreTransaction>? TransactionArrived;

    public Task<IReadOnlyList<StoreProduct>> LoadProductsAsync(IReadOnlyCollection<string> productIds, CancellationToken ct = default)
    {
        var done = new TaskCompletionSource<IReadOnlyList<StoreProduct>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = new SKProductsRequest(new NSSet<NSString>(productIds.Select(id => new NSString(id)).ToArray()));
        var handler = new ProductsHandler(this, done);
        request.Delegate = handler;
        _requests.Add(request);
        _requests.Add(handler);
        ct.Register(() => done.TrySetCanceled(ct));
        request.Start();
        return done.Task;
    }

    public Task<StorePurchaseResult> PurchaseAsync(string productId, CancellationToken ct = default)
    {
        if (!_products.TryGetValue(productId, out var product))
        {
            return Task.FromResult(new StorePurchaseResult(StorePurchaseState.Failed, null, "Ürün App Store'dan alınamadı."));
        }

        _purchase?.TrySetResult(new StorePurchaseResult(StorePurchaseState.Cancelled, null));
        _purchase = new TaskCompletionSource<StorePurchaseResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _purchaseProductId = productId;
        SKPaymentQueue.DefaultQueue.AddPayment(SKPayment.CreateFrom(product));
        return _purchase.Task;
    }

    public Task<StoreRestoreResult> RestoreAsync(CancellationToken ct = default)
    {
        _restored.Clear();
        _restore = new TaskCompletionSource<StoreRestoreResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        SKPaymentQueue.DefaultQueue.RestoreCompletedTransactions();
        return _restore.Task;
    }

    public void Finish(StoreTransaction transaction)
    {
        if (_open.Remove(transaction.TransactionId, out var open))
        {
            SKPaymentQueue.DefaultQueue.FinishTransaction(open);
        }
    }

    public override void UpdatedTransactions(SKPaymentQueue queue, SKPaymentTransaction[] transactions)
    {
        foreach (var t in transactions)
        {
            switch (t.TransactionState)
            {
                case SKPaymentTransactionState.Purchased:
                case SKPaymentTransactionState.Restored:
                    Completed(t);
                    break;
                case SKPaymentTransactionState.Failed:
                    var cancelled = t.Error is { } error && error.Code == (nint)(long)SKError.PaymentCancelled;
                    queue.FinishTransaction(t);
                    if (t.Payment?.ProductIdentifier == _purchaseProductId)
                    {
                        _purchase?.TrySetResult(new StorePurchaseResult(cancelled ? StorePurchaseState.Cancelled : StorePurchaseState.Failed, null, t.Error?.LocalizedDescription));
                        _purchase = null;
                    }

                    break;
                case SKPaymentTransactionState.Deferred:
                    if (t.Payment?.ProductIdentifier == _purchaseProductId)
                    {
                        _purchase?.TrySetResult(new StorePurchaseResult(StorePurchaseState.Pending, null));
                        _purchase = null;
                    }

                    break;
            }
        }
    }

    public override void RestoreCompletedTransactionsFinished(SKPaymentQueue queue) =>
        _restore?.TrySetResult(new StoreRestoreResult(_restored.ToList()));

    /// <summary>No network, or the Apple Account sign-in failed or was closed: said as such, not as "nothing was bought".</summary>
    public override void RestoreCompletedTransactionsFailedWithError(SKPaymentQueue queue, NSError error)
    {
        var cancelled = error is not null && error.Code == (nint)(long)SKError.PaymentCancelled;
        _restore?.TrySetResult(new StoreRestoreResult(_restored.ToList(), error?.LocalizedDescription ?? "App Store yanıt vermedi.", cancelled));
    }

    private void Completed(SKPaymentTransaction t)
    {
        var id = t.TransactionIdentifier;
        var productId = t.Payment?.ProductIdentifier;
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(productId))
        {
            return;
        }

        var restored = t.TransactionState == SKPaymentTransactionState.Restored;
        DateTime? purchasedAt = t.TransactionDate is { } date ? (DateTime)date : null;
        var transaction = new StoreTransaction(productId, id, t.OriginalTransaction?.TransactionIdentifier ?? id, restored, purchasedAt);
        _open[id] = t;
        if (restored && _restore is { Task.IsCompleted: false })
        {
            _restored.Add(transaction);
        }
        else if (_purchase is not null && productId == _purchaseProductId)
        {
            _purchase.TrySetResult(new StorePurchaseResult(StorePurchaseState.Purchased, transaction));
            _purchase = null;
        }
        else
        {
            TransactionArrived?.Invoke(this, transaction);
        }
    }

    private sealed class ProductsHandler(StoreKitPurchases owner, TaskCompletionSource<IReadOnlyList<StoreProduct>> done) : SKProductsRequestDelegate
    {
        public override void ReceivedResponse(SKProductsRequest request, SKProductsResponse response)
        {
            var list = new List<StoreProduct>();
            foreach (var p in response.Products ?? [])
            {
                owner._products[p.ProductIdentifier] = p;
                using var format = new NSNumberFormatter { NumberStyle = NSNumberFormatterStyle.Currency, Locale = p.PriceLocale };
                list.Add(new StoreProduct(p.ProductIdentifier, p.LocalizedTitle ?? p.ProductIdentifier, p.LocalizedDescription ?? string.Empty,
                    format.StringFromNumber(p.Price) ?? string.Empty, FreeTrial(p)));
            }

            done.TrySetResult(list);
        }

        public override void RequestFailed(SKRequest request, NSError error) => done.TrySetResult([]);

        /// <summary>The introductory free trial set in App Store Connect ("İlk 7 gün ücretsiz"), or null.</summary>
        private static string? FreeTrial(SKProduct product)
        {
            if (product.IntroductoryPrice is not { PaymentMode: SKProductDiscountPaymentMode.FreeTrial, SubscriptionPeriod: { } period })
            {
                return null;
            }

            var n = (int)period.NumberOfUnits;
            var length = period.Unit switch
            {
                SKProductPeriodUnit.Day => $"{n} gün",
                SKProductPeriodUnit.Week => $"{n * 7} gün",
                SKProductPeriodUnit.Month => $"{n} ay",
                _ => $"{n} yıl",
            };
            return $"İlk {length} ücretsiz";
        }
    }
}
