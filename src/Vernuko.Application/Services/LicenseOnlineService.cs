using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Vernuko.Application.Common;
using Vernuko.Core;
using Vernuko.Licensing;
using Vernuko.Security;

namespace Vernuko.Application.Services;

/// <summary>
/// Talks to the Vernuko license server: activation with a license key, periodic refresh (about weekly), freeing
/// the seat when moving to a new computer, and the server-side trial record. Only the license key, the hashed
/// device id and the activation id are sent — never business or customer data. Network problems never lock the
/// app: the signed document keeps working for its offline grace period.
/// </summary>
/// <summary>Online licensing as the screens see it (on a connected computer: "managed on the main computer").</summary>
public interface ILicenseOnlineService
{
    string? UnavailableReason { get; }

    bool IsAvailable { get; }

    Task<Result<LicenseStatus>> ActivateAsync(string licenseKey, CancellationToken ct = default);

    /// <summary>
    /// iPhone/iPad: the license of an App Store purchase. The server checks the transaction with Apple and answers
    /// with the same signed document as <see cref="ActivateAsync"/>; only the transaction id is sent.
    /// <paramref name="arrivedByItself"/>: a renewal (or an approved or interrupted purchase) the App Store handed
    /// over on its own. Nobody is choosing anything, so it does not wait for a user who may manage the license —
    /// otherwise a paid subscription would lapse on a device only staff sign in to.
    /// </summary>
    Task<Result<LicenseStatus>> ActivateAppStoreAsync(string transactionId, bool arrivedByItself = false, CancellationToken ct = default);

    Task<Result<LicenseStatus>> RefreshAsync(CancellationToken ct = default);

    Task AutoRefreshAsync(CancellationToken ct = default);

    Task<Result<LicenseStatus>> DeactivateAsync(CancellationToken ct = default);

    Task<Result<LicenseStatus>> SyncTrialAsync(CancellationToken ct = default);
}

/// <summary>On a connected computer the license belongs to the main computer.</summary>
public sealed class HostManagedLicenseOnline : ILicenseOnlineService
{
    private static readonly Error OnHost = new("license.on_host", "Lisans ana bilgisayarda yönetilir.");

    public string? UnavailableReason => "Bu bilgisayar ana bilgisayara bağlı; lisans ana bilgisayarda etkinleştirilir ve yönetilir.";

    public bool IsAvailable => false;

    public Task<Result<LicenseStatus>> ActivateAsync(string licenseKey, CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(OnHost);

    public Task<Result<LicenseStatus>> ActivateAppStoreAsync(string transactionId, bool arrivedByItself = false, CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(OnHost);

    public Task<Result<LicenseStatus>> RefreshAsync(CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(OnHost);

    public Task AutoRefreshAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task<Result<LicenseStatus>> DeactivateAsync(CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(OnHost);

    public Task<Result<LicenseStatus>> SyncTrialAsync(CancellationToken ct = default) => Task.FromResult<Result<LicenseStatus>>(OnHost);
}

public sealed class LicenseOnlineService(LicenseService license, LicensingOptions options, IDeviceIdentity device, UserSession session, TimeProvider time) : ILicenseOnlineService, IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Lazy<HttpClient> _http = new(() => new HttpClient
    {
        BaseAddress = options.ServerUrl is { } u && !u.AbsoluteUri.EndsWith('/') ? new Uri(u.AbsoluteUri + "/") : options.ServerUrl,
        Timeout = TimeSpan.FromSeconds(20),
    });
    private DateTime _lastAutoAttemptUtc = DateTime.MinValue;

    /// <summary>Null when online licensing can be used; otherwise why not.</summary>
    public string? UnavailableReason => options.ServerUrl switch
    {
        null => "Bu sürümde lisans sunucusu tanımlı değil. Lisans dosyasıyla etkinleştirebilirsiniz.",
        { Scheme: "https" } => null,
        { IsLoopback: true, Scheme: "http" } => null,
        _ => "Lisans sunucusu adresi geçersiz (yalnızca HTTPS).",
    };

    public bool IsAvailable => UnavailableReason is null;

    public async Task<Result<LicenseStatus>> ActivateAsync(string licenseKey, CancellationToken ct = default)
    {
        if (!session.Has(Permission.LicenseManage))
        {
            return Error.Forbidden;
        }

        if (UnavailableReason is { } reason)
        {
            return new Error("license.offline", reason);
        }

        var response = await PostAsync<LicenseReply>("v1/activate", new { licenseKey, deviceHash = device.DeviceHash, product = await license.ProductAsync(null, ct) }, ct);
        return await StoreReplyAsync(response, activation: true, ct);
    }

    public async Task<Result<LicenseStatus>> ActivateAppStoreAsync(string transactionId, bool arrivedByItself = false, CancellationToken ct = default)
    {
        if (!arrivedByItself && !session.Has(Permission.LicenseManage))
        {
            return Error.Forbidden;
        }

        if (UnavailableReason is { } reason)
        {
            return new Error("license.offline", reason);
        }

        if (string.IsNullOrWhiteSpace(transactionId) || transactionId.Length > 64 || !transactionId.All(char.IsAsciiLetterOrDigit))
        {
            return new Error("license.appstore_transaction", "App Store satın alma numarası geçersiz.");
        }

        var response = await PostAsync<LicenseReply>("v1/appstore", new { transactionId, deviceHash = device.DeviceHash, product = await license.ProductAsync(null, ct) }, ct);
        return await StoreReplyAsync(response, activation: true, ct);
    }

    /// <summary>Gets a fresh document for the current activation. Not needed (success, no call) without one.</summary>
    public async Task<Result<LicenseStatus>> RefreshAsync(CancellationToken ct = default)
    {
        if (UnavailableReason is { } reason)
        {
            return new Error("license.offline", reason);
        }

        var doc = await license.GetDocumentAsync(ct);
        if (doc is null)
        {
            return license.Current;
        }

        var response = await PostAsync<LicenseReply>("v1/refresh", new { activationId = doc.ActivationId, deviceHash = device.DeviceHash, product = await license.ProductAsync(null, ct) }, ct);
        return await StoreReplyAsync(response, activation: false, ct);
    }

    /// <summary>
    /// Background check-in: at most every 6 hours, and only when the document is at least a day old (or the
    /// refresh time is near). Failures are silent here; the status message shows the offline grace days.
    /// </summary>
    public async Task AutoRefreshAsync(CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        if (!IsAvailable || now - _lastAutoAttemptUtc < TimeSpan.FromHours(6))
        {
            return;
        }

        _lastAutoAttemptUtc = now;
        var doc = await license.GetDocumentAsync(ct);
        if (doc is null)
        {
            // No trial of the app's own (iPhone/iPad): nothing to sync, nothing is sent.
            if (options.TrialDays > 0 && license.Current.State is LicenseState.Trial or LicenseState.TrialExpired)
            {
                await SyncTrialAsync(ct);
            }

            return;
        }

        if (now - doc.IssuedAtUtc >= TimeSpan.FromDays(1) || now >= doc.RefreshAfterUtc.AddDays(-2))
        {
            _ = await RefreshAsync(ct);
        }
    }

    /// <summary>Frees this computer's seat on the server, then removes the local license (data is kept).</summary>
    public async Task<Result<LicenseStatus>> DeactivateAsync(CancellationToken ct = default)
    {
        if (!session.Has(Permission.LicenseManage))
        {
            return Error.Forbidden;
        }

        if (UnavailableReason is { } reason)
        {
            return new Error("license.offline", reason);
        }

        var doc = await license.GetDocumentAsync(ct);
        if (doc is null)
        {
            return new Error("license.none", "Bu bilgisayarda etkin bir lisans yok.");
        }

        var response = await PostAsync<MessageReply>("v1/deactivate", new { activationId = doc.ActivationId, deviceHash = device.DeviceHash }, ct);
        if (response.IsFailure && response.Error.Code != "activation.removed")
        {
            return response.Error;
        }

        return await license.RemoveLocalAsync($"Lisans {doc.LicenseId} bu bilgisayardan kaldırıldı (yeni bilgisayara taşıma)", ct);
    }

    public async Task<Result<LicenseStatus>> SyncTrialAsync(CancellationToken ct = default)
    {
        if (UnavailableReason is { } reason)
        {
            return new Error("license.offline", reason);
        }

        var response = await PostAsync<TrialReply>("v1/trial", new { deviceHash = device.DeviceHash, product = await license.ProductAsync(null, ct) }, ct);
        if (response.IsFailure)
        {
            return response.Error;
        }

        // A reply without the date ("{}" from a cache or firewall page answering 200) reads as year 1: adopted as the
        // "earlier" start it would end the trial for good.
        return response.Value.StartedAtUtc < EarliestTrialStart ? IncompleteReply : await license.AdoptServerTrialStartAsync(response.Value.StartedAtUtc, ct);
    }

    private static readonly DateTime EarliestTrialStart = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Error IncompleteReply = new("license.server", "Lisans sunucusunun yanıtı eksik. Daha sonra tekrar denenecek.");

    private async Task<Result<LicenseStatus>> StoreReplyAsync(Result<LicenseReply> response, bool activation, CancellationToken ct)
    {
        if (response.IsFailure)
        {
            return response.Error;
        }

        return string.IsNullOrWhiteSpace(response.Value.License) ? IncompleteReply : await license.StoreFromServerAsync(response.Value.License, activation, ct);
    }

    public void Dispose()
    {
        if (_http.IsValueCreated)
        {
            _http.Value.Dispose();
        }
    }

    private async Task<Result<T>> PostAsync<T>(string path, object body, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.Value.PostAsJsonAsync(path, body, Json, ct);
        }
        catch (HttpRequestException)
        {
            return new Error("license.offline", "Lisans sunucusuna ulaşılamadı. İnternet bağlantınızı kontrol edin; lisansınız çevrimdışı süre boyunca çalışmaya devam eder.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return new Error("license.offline", "Lisans sunucusu zamanında yanıt vermedi. Daha sonra tekrar denenecek.");
        }

        using (response)
        {
            try
            {
                if (response.IsSuccessStatusCode)
                {
                    var value = await response.Content.ReadFromJsonAsync<T>(Json, ct);
                    return value is null ? new Error("license.server", "Lisans sunucusu boş yanıt verdi.") : value;
                }

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    return new Error("license.rate_limited", "Çok fazla deneme yapıldı. Bir dakika sonra tekrar deneyin.");
                }

                var error = await response.Content.ReadFromJsonAsync<ErrorReply>(Json, ct);
                return error is { Code: { } code, Message: { } message }
                    ? new Error(code, message)
                    : new Error("license.server", $"Lisans sunucusu hata verdi (HTTP {(int)response.StatusCode}).");
            }
            catch (JsonException)
            {
                return new Error("license.server", $"Lisans sunucusunun yanıtı okunamadı (HTTP {(int)response.StatusCode}).");
            }
        }
    }

    private sealed record LicenseReply(string? License, string? ActivationId);

    private sealed record MessageReply(string? Message);

    private sealed record TrialReply(DateTime StartedAtUtc, int TrialDays);

    private sealed record ErrorReply(string? Code, string? Message);
}
