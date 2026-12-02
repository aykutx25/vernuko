using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.Core;
using Vernuko.Licensing;
using Vernuko.Mobile.Services;
using Vernuko.Security;

namespace Vernuko.Mobile.Store;

/// <summary>
/// App Store purchases that arrive by themselves — a renewal, an approved Ask to Buy, one interrupted earlier — come
/// at app start, before anyone has signed in. They wait here (the App Store keeps them unfinished too) and become
/// the license as soon as a user who may manage the license is signed in.
/// </summary>
public sealed class AppStorePending
{
    private readonly IStorePurchases? _store;
    private readonly ILicenseOnlineService _online;
    private readonly UserSession _session;
    private readonly List<StoreTransaction> _waiting = [];
    private readonly SemaphoreSlim _one = new(1, 1);

    public AppStorePending(IMobilePlatform platform, ILicenseOnlineService online, UserSession session)
    {
        _store = platform.Store;
        _online = online;
        _session = session;
        if (_store is not null)
        {
            _store.TransactionArrived += (_, t) => Queue(t);
            _session.Changed += (_, _) => _ = DeliverWaitingAsync();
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

    public void Queue(StoreTransaction transaction)
    {
        lock (_waiting)
        {
            if (_waiting.All(w => w.TransactionId != transaction.TransactionId))
            {
                _waiting.Add(transaction);
            }
        }

        _ = DeliverWaitingAsync();
    }

    /// <summary>Asks the license server for the license of this purchase; finishes it in the App Store on success.</summary>
    public async Task<Result<LicenseStatus>> DeliverAsync(StoreTransaction transaction, CancellationToken ct = default)
    {
        await _one.WaitAsync(ct);
        try
        {
            var result = await _online.ActivateAppStoreAsync(transaction.TransactionId, ct);
            if (result.IsSuccess)
            {
                _store?.Finish(transaction);
                lock (_waiting)
                {
                    _waiting.RemoveAll(w => w.TransactionId == transaction.TransactionId);
                }

                Delivered?.Invoke(this, EventArgs.Empty);
            }

            return result;
        }
        finally
        {
            _one.Release();
        }
    }

    /// <summary>Never throws: what cannot be delivered now waits for the next sign-in or start.</summary>
    public async Task DeliverWaitingAsync()
    {
        if (!_session.Has(Permission.LicenseManage) || !_online.IsAvailable)
        {
            return;
        }

        foreach (var transaction in Waiting)
        {
            try
            {
                await DeliverAsync(transaction);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Stays waiting.
            }
        }
    }
}
