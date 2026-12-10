using Microsoft.EntityFrameworkCore;
using Vernuko.Application.Services;
using Vernuko.Licensing;
using Vernuko.Tests.Support;

namespace Vernuko.Tests.Integration;

/// <summary>
/// iPhone/iPad: the App Store subscription of the Apple Account is the license. StoreKit's answer is evaluated on the
/// device; no license server is asked.
/// </summary>
public class StoreSubscriptionTests
{
    private static readonly DateTime Now = TestApp.DefaultNow.UtcDateTime;

    private static StoreSubscription Subscription(DateTime expires, bool entitled = true, bool trial = false, StoreRenewalState state = StoreRenewalState.Subscribed,
        bool? renews = true, DateTime? revoked = null, DateTime? grace = null, string product = LicenseProducts.Randevu, string transaction = "2000000001", DateTime? signed = null) => new()
        {
            Product = product,
            StoreProductId = product == LicenseProducts.Stok ? "vernuko.stok.yillik" : "vernuko.randevu.yillik",
            TransactionId = transaction,
            OriginalTransactionId = "2000000001",
            PurchasedAtUtc = expires.AddYears(-1),
            ExpiresUtc = expires,
            RevokedAtUtc = revoked,
            Entitled = entitled,
            IsTrial = trial,
            State = state,
            WillAutoRenew = renews,
            GraceUntilUtc = grace,
            SignedAtUtc = signed,
        };

    private static LicenseStatus Evaluate(StoreSubscription subscription, DateTime? now = null, DateTime? highWater = null) =>
        StoreSubscriptionEvaluator.Evaluate(subscription, highWater ?? Now, now ?? Now);

    [Fact]
    public void A_running_subscription_allows_writing_and_says_when_it_renews_or_ends()
    {
        var active = Evaluate(Subscription(Now.AddDays(200)));
        Assert.Equal(LicenseState.Active, active.State);
        Assert.True(active.CanWrite);
        Assert.Equal(200, active.DaysLeft);
        Assert.Contains("tarihinde yenilenir", active.Message, StringComparison.Ordinal);

        var cancelled = Evaluate(Subscription(Now.AddDays(200), renews: false));
        Assert.True(cancelled.CanWrite);
        Assert.Contains("sona erer (yenileme kapalı)", cancelled.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_free_trial_is_apples_and_counts_its_days()
    {
        var trial = Evaluate(Subscription(Now.AddDays(7), trial: true));
        Assert.Equal(LicenseState.Active, trial.State);
        Assert.True(trial.CanWrite);
        Assert.Equal("Ücretsiz deneme: 7 gün kaldı. Deneme bitince yıllık abonelik başlar.", trial.Message);

        var cancelled = Evaluate(Subscription(Now.AddDays(2.5), trial: true, renews: false));
        Assert.True(cancelled.CanWrite);
        Assert.Equal("Ücretsiz deneme: 3 gün kaldı. Abonelik iptal edildi; deneme bitince kayıt ekleme kapanır.", cancelled.Message);

        // A cancelled trial ends at its date: Apple no longer lists it, and nothing is waited for.
        var over = Evaluate(Subscription(Now.AddHours(-1), entitled: false, trial: true, state: StoreRenewalState.Expired, renews: false));
        Assert.Equal(LicenseState.Expired, over.State);
        Assert.False(over.CanWrite);
    }

    [Fact]
    public void Apple_decides_who_is_subscribed_not_the_dates()
    {
        // The period has not ended by this device's clock, but Apple does not list the subscription (it moved to
        // another program, or the clock is behind): no access.
        var notListed = Evaluate(Subscription(Now.AddDays(100), entitled: false, state: StoreRenewalState.Expired, renews: false));
        Assert.Equal(AccessMode.ReadOnly, notListed.Mode);
        Assert.Contains("etkin bir abonelik görünmüyor", notListed.Message, StringComparison.Ordinal);

        var refunded = Evaluate(Subscription(Now.AddDays(100), entitled: false, state: StoreRenewalState.Revoked, revoked: Now.AddDays(-1)));
        Assert.Equal(AccessMode.ReadOnly, refunded.Mode);
        Assert.Contains("iade etti veya iptal etti", refunded.Message, StringComparison.Ordinal);
        Assert.Contains("Verileriniz silinmedi", refunded.Message, StringComparison.Ordinal);

        // Even if a refunded purchase were still listed, the refund wins.
        Assert.False(Evaluate(Subscription(Now.AddDays(100), revoked: Now.AddDays(-1))).CanWrite);
    }

    [Fact]
    public void A_renewal_the_device_has_not_heard_of_keeps_writing_open_for_three_days()
    {
        // Offline when the period ended: Apple's last word was "subscribed, renews by itself".
        var stale = Subscription(Now.AddDays(-1));
        var waiting = Evaluate(stale);
        Assert.Equal(LicenseState.OfflineGrace, waiting.State);
        Assert.True(waiting.CanWrite);
        Assert.Equal(2, waiting.DaysLeft);
        Assert.Contains("2 gün içinde internete bağlanın", waiting.Message, StringComparison.Ordinal);

        // The same when StoreKit itself stopped listing it at the date but its status still says "subscribed".
        Assert.True(Evaluate(Subscription(Now.AddDays(-1), entitled: false)).CanWrite);

        // After the three days the App Store has to be reached.
        var tooLong = Evaluate(Subscription(Now.AddDays(-4)));
        Assert.Equal(LicenseState.Expired, tooLong.State);
        Assert.False(tooLong.CanWrite);
        Assert.Contains("İnternete bağlanın", tooLong.Message, StringComparison.Ordinal);

        // No waiting when Apple said the subscription ended, was cancelled, or its payment failed.
        Assert.False(Evaluate(Subscription(Now.AddDays(-1), entitled: false, state: StoreRenewalState.Expired, renews: false)).CanWrite);
        Assert.False(Evaluate(Subscription(Now.AddDays(-1), entitled: false, renews: false)).CanWrite);
        var retry = Evaluate(Subscription(Now.AddDays(-1), entitled: false, state: StoreRenewalState.InBillingRetry));
        Assert.False(retry.CanWrite);
        Assert.Contains("ödeme yöntemini güncelleyin", retry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Apples_billing_grace_period_keeps_the_subscription_open()
    {
        var grace = Evaluate(Subscription(Now.AddDays(-5), state: StoreRenewalState.InGracePeriod, grace: Now.AddDays(11)));
        Assert.Equal(LicenseState.OfflineGrace, grace.State);
        Assert.True(grace.CanWrite);
        Assert.Equal(Now.AddDays(11), grace.ValidUntilUtc);
        Assert.Contains("Apple abonelik ücretini alamadı", grace.Message, StringComparison.Ordinal);

        Assert.False(Evaluate(Subscription(Now.AddDays(-20), state: StoreRenewalState.InGracePeriod, grace: Now.AddDays(-4))).CanWrite);
    }

    [Fact]
    public void Turning_the_clock_back_does_not_bring_an_ended_period_back()
    {
        // The device was last seen ten days after the period's end; the clock now says a month before it.
        var status = Evaluate(Subscription(Now), now: Now.AddDays(-30), highWater: Now.AddDays(10));
        Assert.False(status.CanWrite);
        Assert.True(status.ClockRollbackSuspected);
    }

    [Fact]
    public void The_record_survives_being_stored_and_an_unreadable_one_is_ignored()
    {
        var full = Subscription(Now.AddDays(30).AddMilliseconds(123), trial: true, state: StoreRenewalState.InGracePeriod, renews: false,
            revoked: Now.AddHours(-3), grace: Now.AddDays(3), product: LicenseProducts.Stok, signed: Now.AddMinutes(-2));
        Assert.Equal(full, StoreSubscription.Parse(full.ToJson()));

        var minimal = Subscription(Now.AddDays(30), renews: null) with { OriginalTransactionId = null };
        Assert.Equal(minimal, StoreSubscription.Parse(minimal.ToJson()));

        Assert.Null(StoreSubscription.Parse(null));
        Assert.Null(StoreSubscription.Parse(" "));
        Assert.Null(StoreSubscription.Parse("{not json"));
        Assert.Null(StoreSubscription.Parse("[]"));
        Assert.Null(StoreSubscription.Parse("""{"prd":"vernuko-desktop","sku":"vernuko.randevu.yillik","tx":"1","bought":"2026-01-01T00:00:00Z"}"""));
    }

    [Fact]
    public void A_subscription_and_a_license_key_give_whichever_allows_writing()
    {
        var subscribed = Evaluate(Subscription(Now.AddDays(100)));
        var ended = Evaluate(Subscription(Now.AddDays(-30), entitled: false, state: StoreRenewalState.Expired, renews: false));
        var noLicense = new LicenseStatus(LicenseState.TrialExpired, AccessMode.ReadOnly, null, 0, false, "abonelik gerekir");
        var trial = new LicenseStatus(LicenseState.Trial, AccessMode.Full, Now.AddDays(300), 300, false, "deneme");
        var key = new LicenseStatus(LicenseState.Active, AccessMode.Full, Now.AddDays(300), 300, false, "anahtar");
        var expiredKey = new LicenseStatus(LicenseState.Expired, AccessMode.ReadOnly, Now.AddDays(-1), 0, false, "anahtar doldu");

        Assert.Same(subscribed, StoreSubscriptionEvaluator.Combine(noLicense, subscribed, hasSignedLicense: false));
        // The app's own trial never hides a running subscription; a license key that lasts longer is shown.
        Assert.Same(subscribed, StoreSubscriptionEvaluator.Combine(trial, subscribed, hasSignedLicense: false));
        Assert.Same(key, StoreSubscriptionEvaluator.Combine(key, subscribed, hasSignedLicense: true));
        Assert.Same(key, StoreSubscriptionEvaluator.Combine(key, ended, hasSignedLicense: true));
        // Neither allows writing: the subscription's own message, unless a license key is on the device.
        Assert.Same(ended, StoreSubscriptionEvaluator.Combine(noLicense, ended, hasSignedLicense: false));
        Assert.Same(expiredKey, StoreSubscriptionEvaluator.Combine(expiredKey, ended, hasSignedLicense: true));
    }

    /// <summary>As the iPhone/iPad app: no trial of its own, no license server.</summary>
    private static Task<TestApp> PhoneAsync() => TestApp.CreateAsync(licensing: new LicensingOptions { TrialDays = 0 });

    [Fact]
    public async Task The_app_store_subscription_becomes_the_license_without_a_server()
    {
        await using var app = await PhoneAsync();
        var store = app.Get<IStoreLicense>();
        var license = app.Get<LicenseService>();

        // Before setup there is no program to ask the App Store about.
        Assert.Null(await store.GetProductAsync());
        await app.SetupBeautyAsync();
        Assert.Equal(LicenseProducts.Randevu, await store.GetProductAsync());

        // No subscription: read-only, and writing is refused.
        Assert.False((await license.RefreshAsync()).CanWrite);
        Assert.Null(store.Subscription);
        Assert.True((await app.Get<CustomerService>().CreateAsync(new Vernuko.Customers.CustomerDetails("Ayşe", "Kara", "0532 456 78 90"), allowDuplicates: true)).IsFailure);

        // StoreKit reports the free trial: writing opens at once.
        var trial = await store.ApplyAsync(Subscription(Now.AddDays(7), trial: true, signed: Now));
        Assert.True(trial.CanWrite);
        Assert.Equal(LicenseState.Active, trial.State);
        Assert.StartsWith("Ücretsiz deneme: 7 gün kaldı.", trial.Message, StringComparison.Ordinal);
        Assert.True(license.CanWrite);
        Assert.True(store.Subscription!.CanWrite);
        Assert.True((await app.Get<CustomerService>().CreateAsync(new Vernuko.Customers.CustomerDetails("Ayşe", "Kara", "0532 456 78 90"), allowDuplicates: true)).IsSuccess);

        // The same answer read again writes nothing new; the paid period is recorded once.
        await store.ApplyAsync(Subscription(Now.AddDays(7), trial: true, signed: Now));
        app.Time.Advance(TimeSpan.FromDays(7));
        var paid = await store.ApplyAsync(Subscription(Now.AddDays(372), transaction: "2000000002", signed: Now.AddDays(7)));
        Assert.True(paid.CanWrite);
        Assert.Contains("tarihinde yenilenir", paid.Message, StringComparison.Ordinal);
        await using (var db = await app.DbAsync())
        {
            var entries = await db.AuditEntries.Where(a => a.Action == "license.appstore").OrderBy(a => a.Sequence).Select(a => a.Summary).ToListAsync();
            Assert.Equal(2, entries.Count);
            Assert.Contains("ücretsiz deneme", entries[0], StringComparison.Ordinal);
            Assert.Contains("vernuko.randevu.yillik", entries[1], StringComparison.Ordinal);
            Assert.Contains("etkin", entries[1], StringComparison.Ordinal);
        }

        // The App Store no longer knows the purchase (another Apple Account signed in): read-only, data untouched.
        var gone = await store.ApplyAsync(null);
        Assert.False(gone.CanWrite);
        Assert.Null(store.Subscription);
        Assert.Equal(LicenseState.TrialExpired, gone.State);
        Assert.NotEmpty((await app.Get<CustomerService>().SearchAsync("Ayşe")).Value);
    }

    [Fact]
    public async Task The_status_follows_the_dates_between_two_answers_of_the_app_store()
    {
        await using var app = await PhoneAsync();
        await app.SetupBeautyAsync();
        var store = app.Get<IStoreLicense>();
        var license = app.Get<LicenseService>();
        await store.ApplyAsync(Subscription(Now.AddDays(10)));

        // The period ends while the device is offline: three days of writing, then read-only until the App Store is reached.
        app.Time.Advance(TimeSpan.FromDays(11));
        var waiting = await license.RefreshAsync();
        Assert.Equal(LicenseState.OfflineGrace, waiting.State);
        Assert.True(waiting.CanWrite);
        app.Time.Advance(TimeSpan.FromDays(3));
        Assert.False((await license.RefreshAsync()).CanWrite);

        // Back online, StoreKit reports the renewal.
        var renewed = await store.ApplyAsync(Subscription(Now.AddDays(375), transaction: "2000000002"));
        Assert.True(renewed.CanWrite);
        Assert.Equal(LicenseState.Active, renewed.State);
    }

    [Fact]
    public async Task Another_programs_subscription_does_not_unlock_this_one()
    {
        await using var app = await PhoneAsync();
        await app.SetupBeautyAsync();
        var status = await app.Get<IStoreLicense>().ApplyAsync(Subscription(Now.AddDays(100), product: LicenseProducts.Stok));
        Assert.False(status.CanWrite);
        Assert.Null(app.Get<IStoreLicense>().Subscription);
    }

    [Fact]
    public async Task A_clock_once_set_far_ahead_does_not_keep_a_paid_subscription_read_only()
    {
        await using var app = await PhoneAsync();
        await app.SetupBeautyAsync();
        var store = app.Get<IStoreLicense>();
        var license = app.Get<LicenseService>();
        await store.ApplyAsync(Subscription(Now.AddDays(300), signed: Now));

        // The clock is set two years ahead by mistake and the app is opened: that time is remembered.
        app.Time.Advance(TimeSpan.FromDays(730));
        Assert.False((await license.RefreshAsync()).CanWrite);
        app.Time.Now = TestApp.DefaultNow.AddDays(1);
        var stuck = await license.RefreshAsync();
        Assert.False(stuck.CanWrite);
        Assert.True(stuck.ClockRollbackSuspected);

        // The answer already held, shown again, carries no newer signature of Apple: nothing is corrected.
        Assert.False((await store.ApplyAsync(Subscription(Now.AddDays(300), signed: Now) with { WillAutoRenew = false })).CanWrite);

        // A fresh answer signed by Apple at a time this device's clock agrees with: the remembered time is brought back.
        var corrected = await store.ApplyAsync(Subscription(Now.AddDays(300), signed: Now.AddDays(1)));
        Assert.True(corrected.CanWrite);
        Assert.False(corrected.ClockRollbackSuspected);
        await using var db = await app.DbAsync();
        Assert.Single(await db.AuditEntries.Where(a => a.Action == "license.clock_corrected").ToListAsync());
    }

    [Fact]
    public async Task Turning_the_clock_back_to_an_old_answer_does_not_undo_the_protection()
    {
        await using var app = await PhoneAsync();
        await app.SetupBeautyAsync();
        var store = app.Get<IStoreLicense>();
        await store.ApplyAsync(Subscription(Now.AddDays(10), signed: Now));

        // The subscription ran out long ago; the device is offline, so StoreKit repeats its old answer.
        app.Time.Advance(TimeSpan.FromDays(60));
        Assert.False((await app.Get<LicenseService>().RefreshAsync()).CanWrite);

        // The clock is set back to the day of that answer: its signature is not newer than the one held.
        app.Time.Now = TestApp.DefaultNow.AddHours(1);
        var status = await store.ApplyAsync(Subscription(Now.AddDays(10), signed: Now) with { OriginalTransactionId = "again" });
        Assert.False(status.CanWrite);
        Assert.True(status.ClockRollbackSuspected);
        await using var db = await app.DbAsync();
        Assert.Empty(await db.AuditEntries.Where(a => a.Action == "license.clock_corrected").ToListAsync());
    }

    [Fact]
    public async Task On_windows_nothing_changes_without_an_app_store_record()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var status = await app.Get<LicenseService>().RefreshAsync();
        Assert.Equal(LicenseState.Trial, status.State);
        Assert.Equal(30, status.DaysLeft);
        Assert.Null(app.Get<IStoreLicense>().Subscription);
    }
}
