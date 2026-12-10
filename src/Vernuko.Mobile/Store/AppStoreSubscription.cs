using Microsoft.Extensions.Logging;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.Licensing;
using Vernuko.Mobile.Services;

namespace Vernuko.Mobile.Store;

/// <summary>
/// Keeps the license in step with the App Store: asks StoreKit for this installation's subscription and hands the
/// answer to the license service. Asked at app start, at every sign-in, every few minutes while the app is open,
/// and whenever the App Store reports a change by itself (a renewal, an approved Ask to Buy, a refund) — whoever
/// is signed in, or nobody: nobody is choosing anything, and a counter iPad that only staff use must not go
/// read-only because the owner has not signed in.
/// </summary>
public sealed class AppStoreSubscription
{
    private readonly IStorePurchases? _store;
    private readonly IStoreLicense _license;
    private readonly ILogger<AppStoreSubscription> _log;
    private readonly SemaphoreSlim _one = new(1, 1);

    public AppStoreSubscription(IMobilePlatform platform, IStoreLicense license, UserSession session, ILogger<AppStoreSubscription> log)
    {
        _store = platform.Store;
        _license = license;
        _log = log;
        if (_store is not null)
        {
            _store.Changed += (_, _) => RefreshLater();
            // Also right after setup: the first sign-in is the moment the installation gets its program.
            session.Changed += (_, _) => RefreshLater();
        }
    }

    /// <summary>Raised after the App Store's answer became the license status.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Asks the App Store and updates the license. Null: nothing was asked (no store here, or the app is not set up
    /// yet) or StoreKit did not answer — what was last known stays in force.
    /// </summary>
    public async Task<LicenseStatus?> RefreshAsync(CancellationToken ct = default)
    {
        if (_store is null)
        {
            return null;
        }

        LicenseStatus status;
        await _one.WaitAsync(ct);
        try
        {
            if (await _license.GetProductAsync(ct) is not { } program)
            {
                return null;
            }

            StoreSubscription? subscription;
            try
            {
                subscription = await _store.GetSubscriptionAsync(AppStoreProducts.ForProgram(program), ct);
            }
            catch (StoreUnavailableException ex)
            {
                _log.LogWarning("The App Store did not answer: {Reason}", ex.Message);
                return null;
            }

            // Another program's subscription (StoreKit answered for a different product) never unlocks this one.
            status = await _license.ApplyAsync(subscription is not null && subscription.Product == program ? subscription : null, ct);
        }
        finally
        {
            _one.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return status;
    }

    /// <summary>
    /// Asks once whoever raised the event has finished. A sign-in is reported while its own database transaction is
    /// still open, and writing the license from inside it would wait for that very transaction; StoreKit's notices
    /// can come on any thread. So the question goes to the UI thread's queue, like the rest of the app's work.
    /// </summary>
    private void RefreshLater() => Avalonia.Threading.Dispatcher.UIThread.Post(() => _ = RefreshQuietlyAsync());

    /// <summary>Never throws: used where nobody waits for the answer (app start, timers, StoreKit's own notices).</summary>
    public async Task RefreshQuietlyAsync()
    {
        try
        {
            await RefreshAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.LogWarning(ex, "The App Store subscription could not be read");
        }
    }
}
