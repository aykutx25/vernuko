using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Vernuko.Licensing;

/// <summary>What the App Store says about the renewal of a subscription (StoreKit's renewal state).</summary>
public enum StoreRenewalState
{
    /// <summary>StoreKit gave no status (not asked yet, or it had none).</summary>
    Unknown,
    Subscribed,
    Expired,

    /// <summary>Apple could not charge and keeps trying; no access unless Apple also grants a grace period.</summary>
    InBillingRetry,

    /// <summary>Apple could not charge but keeps the subscription open until <see cref="StoreSubscription.GraceUntilUtc"/>.</summary>
    InGracePeriod,
    Revoked,
}

/// <summary>
/// iPhone/iPad: the App Store subscription of this Apple Account to one Vernuko program, as StoreKit reported it on
/// this device. StoreKit verifies Apple's signature itself, so no Vernuko server is asked. Kept in the database only
/// so the status is known at the next start before StoreKit has answered; StoreKit is asked again at every start.
/// </summary>
public sealed record StoreSubscription
{
    /// <summary>The Vernuko program (<see cref="LicenseProducts"/>) this subscription is for.</summary>
    public required string Product { get; init; }

    /// <summary>The App Store product ("vernuko.stok.yillik").</summary>
    public required string StoreProductId { get; init; }

    /// <summary>The latest transaction of the subscription (one per paid period).</summary>
    public required string TransactionId { get; init; }

    public string? OriginalTransactionId { get; init; }

    public required DateTime PurchasedAtUtc { get; init; }

    /// <summary>End of the period this transaction pays for (or of the free trial).</summary>
    public required DateTime ExpiresUtc { get; init; }

    /// <summary>Set when Apple refunded or revoked the purchase.</summary>
    public DateTime? RevokedAtUtc { get; init; }

    /// <summary>
    /// Apple's own decision: StoreKit lists the subscription among the current entitlements (subscribed, or in
    /// Apple's billing grace period).
    /// </summary>
    public bool Entitled { get; init; }

    /// <summary>The period is the introductory free trial set in App Store Connect.</summary>
    public bool IsTrial { get; init; }

    public StoreRenewalState State { get; init; }

    /// <summary>Null: StoreKit gave no renewal information.</summary>
    public bool? WillAutoRenew { get; init; }

    /// <summary>End of Apple's billing grace period (only in <see cref="StoreRenewalState.InGracePeriod"/>).</summary>
    public DateTime? GraceUntilUtc { get; init; }

    /// <summary>When Apple signed what StoreKit returned: a time this device's clock cannot influence.</summary>
    public DateTime? SignedAtUtc { get; init; }

    public string ToJson()
    {
        using var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteNumber("v", 1);
            w.WriteString("prd", Product);
            w.WriteString("sku", StoreProductId);
            w.WriteString("tx", TransactionId);
            WriteOptional(w, "otx", OriginalTransactionId);
            w.WriteString("bought", Iso(PurchasedAtUtc));
            w.WriteString("exp", Iso(ExpiresUtc));
            WriteOptional(w, "revoked", RevokedAtUtc is { } revoked ? Iso(revoked) : null);
            w.WriteBoolean("entitled", Entitled);
            w.WriteBoolean("trial", IsTrial);
            w.WriteString("state", State.ToString());
            if (WillAutoRenew is { } renews)
            {
                w.WriteBoolean("renews", renews);
            }

            WriteOptional(w, "grace", GraceUntilUtc is { } grace ? Iso(grace) : null);
            WriteOptional(w, "signed", SignedAtUtc is { } signed ? Iso(signed) : null);
            w.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>Null for a missing or unreadable record: the App Store is simply asked again.</summary>
    public static StoreSubscription? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Text(root, "prd") is not { Length: > 0 } product || Text(root, "sku") is not { Length: > 0 } sku
                || Text(root, "tx") is not { Length: > 0 } transaction || Time(root, "bought") is not { } bought || Time(root, "exp") is not { } expires)
            {
                return null;
            }

            return new StoreSubscription
            {
                Product = product,
                StoreProductId = sku,
                TransactionId = transaction,
                OriginalTransactionId = Text(root, "otx"),
                PurchasedAtUtc = bought,
                ExpiresUtc = expires,
                RevokedAtUtc = Time(root, "revoked"),
                Entitled = Flag(root, "entitled") ?? false,
                IsTrial = Flag(root, "trial") ?? false,
                State = Enum.TryParse<StoreRenewalState>(Text(root, "state"), out var state) && Enum.IsDefined(state) ? state : StoreRenewalState.Unknown,
                WillAutoRenew = Flag(root, "renews"),
                GraceUntilUtc = Time(root, "grace"),
                SignedAtUtc = Time(root, "signed"),
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Iso(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    private static void WriteOptional(Utf8JsonWriter w, string name, string? value)
    {
        if (value is not null)
        {
            w.WriteString(name, value);
        }
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool? Flag(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;

    private static DateTime? Time(JsonElement root, string name) =>
        Text(root, name) is { } text && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)
            ? DateTime.SpecifyKind(value.ToUniversalTime(), DateTimeKind.Utc)
            : null;
}

/// <summary>
/// Turns an App Store subscription into the app's license status. Apple decides who is subscribed
/// (<see cref="StoreSubscription.Entitled"/>); the dates only say until when, and bound the time a device may stay
/// away from the App Store. The same clock-rollback protection as <see cref="LicenseEvaluator"/>.
/// </summary>
public static class StoreSubscriptionEvaluator
{
    /// <summary>
    /// A renewal the device has not heard of yet (it was offline when the period ended): writing stays open this
    /// long after the period's end, as long as Apple's last word was "subscribed, renews by itself".
    /// </summary>
    public const int UnconfirmedRenewalDays = 3;

    private const string DataIsSafe = " Verileriniz silinmedi; yeniden abone olduğunuzda kaldığınız yerden devam edebilirsiniz.";

    public static LicenseStatus Evaluate(StoreSubscription subscription, DateTime highWaterMarkUtc, DateTime systemNowUtc)
    {
        var rollback = systemNowUtc < highWaterMarkUtc - LicenseEvaluator.RollbackTolerance;
        var now = systemNowUtc > highWaterMarkUtc ? systemNowUtc : highWaterMarkUtc;
        var expires = subscription.ExpiresUtc;

        if (subscription.RevokedAtUtc is not null || subscription.State == StoreRenewalState.Revoked)
        {
            return new LicenseStatus(LicenseState.Expired, AccessMode.ReadOnly, expires, 0, rollback,
                "App Store bu aboneliği iade etti veya iptal etti." + DataIsSafe);
        }

        if (subscription.Entitled && now < expires)
        {
            var days = DaysUntil(expires, now);
            var cancelled = subscription.WillAutoRenew == false;
            var message = subscription.IsTrial
                ? $"Ücretsiz deneme: {days} gün kaldı. " + (cancelled ? "Abonelik iptal edildi; deneme bitince kayıt ekleme kapanır." : "Deneme bitince yıllık abonelik başlar.")
                : cancelled ? $"Abonelik etkin; {Day(expires)} tarihinde sona erer (yenileme kapalı)." : $"Abonelik etkin; {Day(expires)} tarihinde yenilenir.";
            return new LicenseStatus(LicenseState.Active, AccessMode.Full, expires, days, rollback, message);
        }

        if (subscription is { Entitled: true, State: StoreRenewalState.InGracePeriod, GraceUntilUtc: { } grace } && now < grace)
        {
            return new LicenseStatus(LicenseState.OfflineGrace, AccessMode.Full, grace, DaysUntil(grace, now), rollback,
                $"Apple abonelik ücretini alamadı. Kayıt ekleme {Day(grace)} tarihine kadar açık; Apple Hesabınızdaki ödeme yöntemini güncelleyin.");
        }

        // The period ended and no renewal is known here. If Apple's last word was "subscribed" the device has most
        // likely been offline: a few days of writing, then the App Store has to be reached.
        var renewalExpected = subscription.Entitled || subscription is { State: StoreRenewalState.Subscribed, WillAutoRenew: true };
        var unconfirmedEnd = expires.AddDays(UnconfirmedRenewalDays);
        if (renewalExpected && now >= expires && now < unconfirmedEnd)
        {
            var days = DaysUntil(unconfirmedEnd, now);
            return new LicenseStatus(LicenseState.OfflineGrace, AccessMode.Full, unconfirmedEnd, days, rollback,
                $"Abonelik yenilemesi App Store'dan doğrulanamadı. Kayıt eklemeye devam etmek için {days} gün içinde internete bağlanın.");
        }

        if (renewalExpected && now >= expires)
        {
            return new LicenseStatus(LicenseState.Expired, AccessMode.ReadOnly, expires, 0, rollback,
                "Abonelik uzun süredir App Store'dan doğrulanamadı. İnternete bağlanın; abonelik sürüyorsa kayıt ekleme kendiliğinden açılır. Verileriniz silinmedi.");
        }

        if (now < expires)
        {
            // Apple does not list it although its period has not ended here: moved to another program, or the clock is behind.
            return new LicenseStatus(LicenseState.Expired, AccessMode.ReadOnly, expires, 0, rollback,
                "App Store'da bu program için etkin bir abonelik görünmüyor." + DataIsSafe);
        }

        return new LicenseStatus(LicenseState.Expired, AccessMode.ReadOnly, expires, 0, rollback,
            subscription.State == StoreRenewalState.InBillingRetry
                ? "Apple abonelik ücretini alamadı ve abonelik durdu. Apple Hesabınızdaki ödeme yöntemini güncelleyin. Verileriniz silinmedi."
                : "Abonelik süresi doldu." + DataIsSafe);
    }

    /// <summary>
    /// The status the app works with when both a signed license (a key) and an App Store subscription may exist:
    /// whichever allows writing; with both, the one that lasts longer. With neither, the subscription's own
    /// message unless a license is on the device (then that one's).
    /// </summary>
    public static LicenseStatus Combine(LicenseStatus license, LicenseStatus subscription, bool hasSignedLicense)
    {
        if (subscription.CanWrite != license.CanWrite)
        {
            return subscription.CanWrite ? subscription : license;
        }

        if (subscription.CanWrite)
        {
            // The app's own trial never hides a subscription that is running.
            return license.State == LicenseState.Trial || (subscription.ValidUntilUtc ?? DateTime.MinValue) >= (license.ValidUntilUtc ?? DateTime.MinValue) ? subscription : license;
        }

        return hasSignedLicense ? license : subscription;
    }

    private static int DaysUntil(DateTime end, DateTime now) => Math.Max(1, (int)Math.Ceiling((end - now).TotalDays));

    /// <summary>The day as the user's clock shows it.</summary>
    private static string Day(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
