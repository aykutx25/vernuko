using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vernuko.Application.Common;
using Vernuko.BusinessProfiles;
using Vernuko.Core;
using Vernuko.Licensing;
using Vernuko.Persistence;
using Vernuko.Security;

namespace Vernuko.Application.Services;

public sealed class LicensingOptions
{
    /// <summary>Trusted license-signing public keys (key id → SubjectPublicKeyInfo DER). Never private keys.</summary>
    public IReadOnlyDictionary<string, byte[]> PublicKeys { get; init; } = new Dictionary<string, byte[]>();

    /// <summary>
    /// License server (HTTPS; plain HTTP only for a loopback test server). Null: online activation is off and
    /// licenses are loaded from a file.
    /// </summary>
    public Uri? ServerUrl { get; init; }

    /// <summary>
    /// Which Vernuko program this is; sent to the license server and checked in every license document. Null (the
    /// normal case): the business's mode decides (Randevu, Stok or Teknik Servis, chosen at setup).
    /// </summary>
    public string? Product { get; init; }

    /// <summary>Length of the trial that starts at setup: 30 days on Windows, 7 on iPhone/iPad.</summary>
    public int TrialDays { get; init; } = LicenseEvaluator.TrialDays;

    /// <summary>
    /// From the build's metadata (release pipeline): the license server (HTTPS only) and the trusted public keys as
    /// "kid:base64-SPKI|kid2:…". Malformed keys are skipped; a missing or non-HTTPS server, or no usable key at all,
    /// leaves online licensing off.
    /// </summary>
    public static LicensingOptions FromBuild(string? serverUrl, string? publicKeys)
    {
        var keys = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var entry in (publicKeys ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var colon = entry.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                continue;
            }

            try
            {
                keys[entry[..colon]] = Convert.FromBase64String(entry[(colon + 1)..]);
            }
            catch (FormatException)
            {
            }
        }

        return new LicensingOptions
        {
            PublicKeys = keys,
            // No trusted key, no online licensing either: the program could not verify what the server signs, so an
            // activation (or an App Store purchase, which is charged first) could never turn into a license.
            ServerUrl = keys.Count > 0 && Uri.TryCreate(serverUrl, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps ? u : null,
        };
    }
}

/// <summary>The license product of each mode: a mode is sold with its own license.</summary>
public static class ModeLicensing
{
    public static string ProductFor(BusinessMode mode) => mode switch
    {
        BusinessMode.Stok => LicenseProducts.Stok,
        BusinessMode.TeknikServis => LicenseProducts.TeknikServis,
        _ => LicenseProducts.Randevu,
    };
}

/// <summary>
/// iPhone/iPad: the license comes from the App Store subscription of the Apple Account (StoreKit on the device); no
/// license server is asked. Only on the device that runs the store, so not part of the remotable
/// <see cref="ILicenseService"/> contract.
/// </summary>
public interface IStoreLicense
{
    /// <summary>The App Store subscription alone, as of the last evaluation; null: none is known on this device.</summary>
    LicenseStatus? Subscription { get; }

    /// <summary>The program (<see cref="LicenseProducts"/>) this installation was set up for; null before setup.</summary>
    Task<string?> GetProductAsync(CancellationToken ct = default);

    /// <summary>
    /// What StoreKit just answered for this installation's program; null: this Apple Account never bought it.
    /// No permission check: nobody chooses anything here, and a renewal must also reach a receptionist's session.
    /// </summary>
    Task<LicenseStatus> ApplyAsync(StoreSubscription? subscription, CancellationToken ct = default);
}

/// <summary>
/// Evaluates the license locally (no network needed). Expiry switches the app to read-only mode;
/// it never deletes or locks customer data.
/// </summary>
public sealed class LicenseService(IDbContextFactory<VernukoDbContext> factory, TimeProvider time, IDeviceIdentity device, LicensingOptions options, UserSession session, AuditWriter audit) : ILicenseGate, ILicenseService, IStoreLicense
{
    private string? _product = options.Product;
    private LicenseStatus? _subscription;

    LicenseStatus? IStoreLicense.Subscription => _subscription;

    public LicenseStatus Current { get; private set; } =
        new(LicenseState.Trial, AccessMode.Full, null, options.TrialDays, false, "Deneme sürümü.");

    public bool CanWrite => Current.CanWrite;

    public event EventHandler? Changed;

    public async Task<LicenseStatus> RefreshAsync(CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var trialStart = await SettingsStore.GetUtcAsync(db, SettingKeys.LicenseTrialStartedUtc, ct);
        if (trialStart is null)
        {
            var setupCompleted = await db.BusinessSettings.AsNoTracking().Where(s => s.SetupCompletedAtUtc != null).Select(s => s.SetupCompletedAtUtc).FirstOrDefaultAsync(ct);
            if (setupCompleted is null)
            {
                // Setup not completed yet: nothing to evaluate, the app is fully usable for setup.
                Current = new LicenseStatus(LicenseState.Trial, AccessMode.Full, now.AddDays(options.TrialDays), options.TrialDays, false, "Deneme sürümü.");
                return Current;
            }

            // Setup writes the trial start. A set-up installation without it (the row removed from the database file)
            // must not count as "before setup", which is full access without an end: the setup date stands in.
            trialStart = setupCompleted;
            await SettingsStore.SetUtcAsync(db, SettingKeys.LicenseTrialStartedUtc, setupCompleted.Value, now, ct);
            await db.SaveChangesAsync(ct);
        }

        var highWater = await SettingsStore.GetUtcAsync(db, SettingKeys.LicenseHighWaterMarkUtc, ct) ?? trialStart.Value;
        var signed = await SettingsStore.GetAsync(db, SettingKeys.LicenseSigned, ct);
        var local = new LicenseLocalState(trialStart.Value, highWater, signed);

        LicenseDocument? doc = null;
        var valid = true;
        if (signed is not null)
        {
            var verified = new LicenseVerifier(options.PublicKeys, await ProductAsync(db, ct)).Verify(signed);
            valid = verified.IsSuccess;
            doc = verified.IsSuccess ? verified.Value : null;
        }

        var current = LicenseEvaluator.Evaluate(local, doc, device.DeviceHash, now, valid, options.TrialDays);
        // iPhone/iPad: the App Store subscription StoreKit last reported, if it is for this installation's program.
        var store = StoreSubscription.Parse(await SettingsStore.GetAsync(db, SettingKeys.LicenseStoreSubscription, ct));
        if (store is not null && store.Product == await ProductAsync(db, ct))
        {
            _subscription = StoreSubscriptionEvaluator.Evaluate(store, highWater, now);
            current = StoreSubscriptionEvaluator.Combine(current, _subscription, hasSignedLicense: signed is not null);
        }
        else
        {
            _subscription = null;
        }

        Current = current;
        var advanced = LicenseEvaluator.AdvanceHighWaterMark(local, now);
        if (advanced.HighWaterMarkUtc != highWater)
        {
            await SettingsStore.SetUtcAsync(db, SettingKeys.LicenseHighWaterMarkUtc, advanced.HighWaterMarkUtc, now, ct);
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        Changed?.Invoke(this, EventArgs.Empty);
        return Current;
    }

    /// <summary>Imports a signed license file (offline activation). Requires the LicenseManage permission.</summary>
    public async Task<Result<LicenseStatus>> ImportAsync(string signedLicenseJson, CancellationToken ct = default)
    {
        if (!session.Has(Permission.LicenseManage))
        {
            return Error.Forbidden;
        }

        return await StoreAsync(signedLicenseJson, "license.imported", "yüklendi", fromServer: false, ct);
    }

    /// <summary>
    /// Saves a license document received from the license server (activation or periodic refresh). No permission
    /// check: the signature and device are verified, and a refresh must also work for a receptionist's session.
    /// </summary>
    public Task<Result<LicenseStatus>> StoreFromServerAsync(string signedLicenseJson, bool activation, CancellationToken ct = default) =>
        StoreAsync(signedLicenseJson, activation ? "license.activated" : "license.refreshed", activation ? "etkinleştirildi" : "yenilendi", fromServer: true, ct);

    /// <summary>The verified license document on this computer, if any.</summary>
    public async Task<LicenseDocument?> GetDocumentAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var signed = await SettingsStore.GetAsync(db, SettingKeys.LicenseSigned, ct);
        return signed is not null && new LicenseVerifier(options.PublicKeys, await ProductAsync(db, ct)).Verify(signed) is { IsSuccess: true } v ? v.Value : null;
    }

    /// <summary>After the seat was freed on the server: forget the local license (data stays; app becomes read-only).</summary>
    public async Task<LicenseStatus> RemoveLocalAsync(string reason, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await SettingsStore.RemoveAsync(db, SettingKeys.LicenseSigned, ct);
            await audit.AppendAsync(db, "license.removed", "License", null, reason, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        return await RefreshAsync(ct);
    }

    /// <summary>
    /// The server remembers the first trial start of this computer; an earlier date there wins, so reinstalling
    /// cannot restart the trial. A later server date is ignored (never shortens a running trial unfairly).
    /// </summary>
    public async Task<LicenseStatus> AdoptServerTrialStartAsync(DateTime serverStartUtc, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            var local = await SettingsStore.GetUtcAsync(db, SettingKeys.LicenseTrialStartedUtc, ct);
            if (local is { } l && serverStartUtc < l && serverStartUtc <= now)
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await SettingsStore.SetUtcAsync(db, SettingKeys.LicenseTrialStartedUtc, serverStartUtc, now, ct);
                await audit.AppendAsync(db, "license.trial_synced", "License", null, $"Deneme başlangıcı sunucudaki kayda göre {serverStartUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}", ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
        }

        return await RefreshAsync(ct);
    }

    async Task<string?> IStoreLicense.GetProductAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.BusinessSettings.AsNoTracking().AnyAsync(s => s.SetupCompletedAtUtc != null, ct) ? await ProductAsync(db, ct) : null;
    }

    async Task<LicenseStatus> IStoreLicense.ApplyAsync(StoreSubscription? subscription, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var previousJson = await SettingsStore.GetAsync(db, SettingKeys.LicenseStoreSubscription, ct);
            var previous = StoreSubscription.Parse(previousJson);
            var json = subscription?.ToJson();
            if (json != previousJson)
            {
                if (subscription is null)
                {
                    await SettingsStore.RemoveAsync(db, SettingKeys.LicenseStoreSubscription, ct);
                    await audit.AppendAsync(db, "license.appstore", "License", null, "App Store aboneliği bu Apple Hesabında artık görünmüyor", ct);
                }
                else
                {
                    await SettingsStore.SetAsync(db, SettingKeys.LicenseStoreSubscription, json!, now, ct);

                    // What Apple signed carries trusted time. When this device's clock agrees with it, a "highest time
                    // seen" far ahead of both can only come from a clock that was once set wrong; it would keep a paid
                    // subscription read-only, so it is brought back. Only for a signature newer than the one held:
                    // an old answer shown again with the clock set back to its date must not undo the protection.
                    var highWater = await SettingsStore.GetUtcAsync(db, SettingKeys.LicenseHighWaterMarkUtc, ct);
                    if (subscription.SignedAtUtc is { } signed && (previous?.SignedAtUtc is not { } before || signed > before) && highWater is { } hw)
                    {
                        var trusted = now > signed ? now : signed;
                        if ((now - signed).Duration() <= LicenseEvaluator.RollbackTolerance && hw > trusted + LicenseEvaluator.RollbackTolerance)
                        {
                            await SettingsStore.SetUtcAsync(db, SettingKeys.LicenseHighWaterMarkUtc, trusted, now, ct);
                            await audit.AppendAsync(db, "license.clock_corrected", "License", null, $"Saat ileri alınmış görünüyordu ({hw.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}); App Store saatine göre düzeltildi", ct);
                        }
                    }

                    // A new period, a refund or an ending is recorded; an unchanged subscription read again is not.
                    if (previous is null || previous.TransactionId != subscription.TransactionId || previous.Entitled != subscription.Entitled
                        || previous.RevokedAtUtc != subscription.RevokedAtUtc || previous.State != subscription.State)
                    {
                        var what = subscription.RevokedAtUtc is not null ? "iade edildi"
                            : !subscription.Entitled ? "etkin değil"
                            : subscription.IsTrial ? "ücretsiz deneme" : "etkin";
                        await audit.AppendAsync(db, "license.appstore", "License", null,
                            $"App Store aboneliği ({subscription.StoreProductId}) {what}, dönem sonu {subscription.ExpiresUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}", ct);
                    }
                }

                await db.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);
        }

        return await RefreshAsync(ct);
    }

    /// <summary>
    /// The license product this installation needs: its mode's (fixed at setup). Before setup there is no mode yet:
    /// Randevu, not remembered, so the mode chosen at setup applies from then on.
    /// </summary>
    internal async Task<string> ProductAsync(VernukoDbContext? db, CancellationToken ct)
    {
        if (_product is not null)
        {
            return _product;
        }

        VernukoDbContext? own = null;
        try
        {
            db ??= own = await factory.CreateDbContextAsync(ct);
            var profile = await db.BusinessSettings.AsNoTracking().Where(s => s.SetupCompletedAtUtc != null).Select(s => (BusinessProfileId?)s.ProfileId).FirstOrDefaultAsync(ct);
            if (profile is null)
            {
                return LicenseProducts.Randevu;
            }

            return _product = ModeLicensing.ProductFor(BusinessProfileDefinition.ModeOf(profile.Value));
        }
        finally
        {
            if (own is not null)
            {
                await own.DisposeAsync();
            }
        }
    }

    private async Task<Result<LicenseStatus>> StoreAsync(string signedLicenseJson, string action, string verb, bool fromServer, CancellationToken ct)
    {
        var verified = new LicenseVerifier(options.PublicKeys, await ProductAsync(null, ct)).Verify(signedLicenseJson);
        if (verified.IsFailure)
        {
            return verified.Error;
        }

        if (verified.Value.DeviceHash != device.DeviceHash)
        {
            return new Error("license.device", "Bu lisans dosyası başka bir bilgisayar için oluşturulmuş.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var previous = await SettingsStore.GetAsync(db, SettingKeys.LicenseSigned, ct);
            var previousIssued = previous is not null && new LicenseVerifier(options.PublicKeys, await ProductAsync(db, ct)).Verify(previous) is { IsSuccess: true } p ? p.Value.IssuedAtUtc : (DateTime?)null;
            await SettingsStore.SetAsync(db, SettingKeys.LicenseSigned, signedLicenseJson, now, ct);

            // A license just signed by the server carries trusted time. When this computer's clock agrees with it, a
            // "highest time seen" far ahead of both can only come from a clock that was once set wrong (a year ahead,
            // then fixed) — it would keep a paid license read-only for that year, so it is brought back. A rolled-back
            // clock never qualifies: it cannot agree with a fresh server time. Only for a document that came from the
            // server now and is newer than the one held: an old file imported again with the clock set back to its
            // date would otherwise pass as "fresh" and undo the roll-back protection.
            var issued = verified.Value.IssuedAtUtc;
            var highWater = await SettingsStore.GetUtcAsync(db, SettingKeys.LicenseHighWaterMarkUtc, ct);
            var trusted = now > issued ? now : issued;
            var fresh = fromServer && (previousIssued is null || issued > previousIssued);
            if (fresh && highWater is { } hw && (now - issued).Duration() <= LicenseEvaluator.RollbackTolerance && hw > trusted + LicenseEvaluator.RollbackTolerance)
            {
                await SettingsStore.SetUtcAsync(db, SettingKeys.LicenseHighWaterMarkUtc, trusted, now, ct);
                await audit.AppendAsync(db, "license.clock_corrected", "License", null, $"Saat ileri alınmış görünüyordu ({hw.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}); sunucu saatine göre düzeltildi", ct);
            }

            await audit.AppendAsync(db, action, "License", null, $"Lisans {verified.Value.LicenseId} ({verified.Value.Edition}) {verb}, geçerlilik {verified.Value.ValidUntilUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}", ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        return await RefreshAsync(ct);
    }
}
