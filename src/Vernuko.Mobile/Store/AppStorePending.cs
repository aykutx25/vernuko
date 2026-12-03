using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.Core;
using Vernuko.Licensing;
using Vernuko.Mobile.Services;

namespace Vernuko.Mobile.Store;

/// <summary>
/// App Store purchases that arrive by themselves — a renewal, an approved Ask to Buy, one interrupted earlier — come
/// at app start, before anyone has signed in. They become the license right away, whoever is signed in or nobody:
/// nobody is choosing anything, and the license server checks every purchase with Apple. What cannot be delivered
/// now (no network) waits here — the App Store keeps it unfinished too — for the next sign-in, the next start and a
/// retry every half hour while the app is open.
/// </summary>
public sealed class AppStorePending
{
    /// <summary>How often the open app asks again for purchases that are still waiting.</summary>
    public static readonly TimeSpan RetryEvery = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Answers of the license server that will never change for this purchase: an ended period, a refund, another
    /// program's or another app's purchase. Asking again at every start would only pile such purchases up.
    /// </summary>
    private static readonly HashSet<string> FinalRefusals = new(StringComparer.Ordinal)
    {
        "appstore.expired", "appstore.revoked", "appstore.upgraded", "appstore.bundle", "appstore.type", "appstore.product",
        "appstore.transaction", "license.appstore_transaction", "license.wrong_product",
        // The license of this subscription was ended on the server (Apple refunded it, or it moved to another program).
        "license.ended",
    };

    private readonly IStorePurchases? _store;
    private readonly ILicenseOnlineService _online;
    private readonly TimeProvider _time;
    private readonly List<StoreTransaction> _waiting = [];
    private readonly SemaphoreSlim _one = new(1, 1);
    private DateTimeOffset? _lastTimedRetry;

    public AppStorePending(IMobilePlatform platform, ILicenseOnlineService online, UserSession session, TimeProvider time)
    {
        _store = platform.Store;
        _online = online;
        _time = time;
        if (_store is not null)
        {
            _store.TransactionArrived += (_, t) => Queue(t);
            session.Changed += (_, _) => _ = DeliverWaitingAsync();
        }
    }

    public IReadOnlyList<StoreTransaction> Waiting
    {
        get
        {
            lock (_waiting)
            {
                return _waiting.ToList();
            }
        }
    }

    /// <summary>Raised after a purchase became the license on this device.</summary>
    public event EventHandler? Delivered;

    /// <summary>True when the server's answer is its last word on this purchase (see <see cref="FinalRefusals"/>).</summary>
    public static bool IsFinal(Error error) => FinalRefusals.Contains(error.Code);

    /// <summary>A purchase the App Store handed over on its own: delivered now if possible.</summary>
    public void Queue(StoreTransaction transaction)
    {
        Keep(transaction);
        _ = DeliverWaitingAsync();
    }

    /// <summary>A purchase that just failed to become a license waits for the next sign-in, start or timed retry (no request now).</summary>
    public void Keep(StoreTransaction transaction)
    {
        lock (_waiting)
        {
            if (_waiting.All(w => w.TransactionId != transaction.TransactionId))
            {
                _waiting.Add(transaction);
            }
        }
    }

    /// <summary>
    /// Asks the license server for the license of this purchase. The purchase is finished in the App Store when the
    /// license is here, and also when the server's refusal is final; anything else leaves it open for a later try.
    /// </summary>
    public Task<Result<LicenseStatus>> DeliverAsync(StoreTransaction transaction, CancellationToken ct = default) =>
        DeliverAsync(transaction, arrivedByItself: false, onlyIfWaiting: false, ct)!;

    /// <summary>
    /// Never throws: what cannot be delivered now keeps waiting. <paramref name="timed"/>: called by the app's
    /// five-minute timer — asks at most every <see cref="RetryEvery"/>, so a refusal only the user can clear (both
    /// devices of the subscription in use) is not repeated all day.
    /// </summary>
    public async Task DeliverWaitingAsync(bool timed = false)
    {
        if (!_online.IsAvailable)
        {
            return;
        }

        var waiting = Waiting;
        if (timed)
        {
            var now = _time.GetUtcNow();
            if (waiting.Count == 0 || now - _lastTimedRetry < RetryEvery)
            {
                return;
            }

            _lastTimedRetry = now;
        }

        foreach (var transaction in waiting)
        {
            try
            {
                await DeliverAsync(transaction, arrivedByItself: true, onlyIfWaiting: true, CancellationToken.None);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Stays waiting.
            }
        }
    }

    private async Task<Result<LicenseStatus>?> DeliverAsync(StoreTransaction transaction, bool arrivedByItself, bool onlyIfWaiting, CancellationToken ct)
    {
        await _one.WaitAsync(ct);
        try
        {
            if (onlyIfWaiting && !IsWaiting(transaction))
            {
                // Another pass (sign-in and timer at the same moment) dealt with it meanwhile.
                return null;
            }

            var result = await _online.ActivateAppStoreAsync(transaction.TransactionId, arrivedByItself, ct);
            if (result.IsSuccess || IsFinal(result.Error))
            {
                _store?.Finish(transaction);
                lock (_waiting)
                {
                    _waiting.RemoveAll(w => w.TransactionId == transaction.TransactionId);
                }
            }

            if (result.IsSuccess)
            {
                Delivered?.Invoke(this, EventArgs.Empty);
            }

            return result;
        }
        finally
        {
            _one.Release();
        }
    }

    private bool IsWaiting(StoreTransaction transaction)
    {
        lock (_waiting)
        {
            return _waiting.Any(w => w.TransactionId == transaction.TransactionId);
        }
    }
}
