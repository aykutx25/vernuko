using Vernuko.Application.Common;

namespace Vernuko.Mobile.Services;

/// <summary>
/// What only the phone or tablet can do. Implemented by the iOS app (Vernuko.Mobile.iOS); the screen tests use
/// <see cref="PreviewPlatform"/>.
/// </summary>
public interface IMobilePlatform
{
    /// <summary>App data: database, encrypted attachments, logs. Not visible to the user (Library/Application Support on iOS).</summary>
    string DataRoot { get; }

    /// <summary>Visible in the Files app under "On My iPhone/iPad › Vernuko": encrypted backups and exported files.</summary>
    string DocumentsRoot { get; }

    /// <summary>"iPhone", "iPad" — used in on-screen wording.</summary>
    string DeviceWord { get; }

    /// <summary>With the Turkish locative suffix as it is pronounced: "iPhone'da" (ayfon), "iPad'de" (ayped).</summary>
    string DeviceLocative => DeviceWord == "iPad" ? "iPad'de" : DeviceWord + "'da";

    /// <summary>Keys that must survive app restarts (backup key, provider API keys): the iOS Keychain.</summary>
    ISecretProtector CreateSecretProtector(string dataDirectory);

    IDeviceIdentity CreateDeviceIdentity();

    /// <summary>
    /// The unencrypted database and attachments stay out of the device's iCloud backup; only Vernuko's own encrypted
    /// backups (in <see cref="DocumentsRoot"/>) may leave the device.
    /// </summary>
    void ExcludeFromDeviceBackup(string path);

    /// <summary>Opens the share sheet for a file: save to iCloud Drive or Google Drive (Files), AirDrop, mail… False: not shown.</summary>
    Task<bool> ShareFileAsync(string path, string title);

    void OpenUri(Uri uri);

    /// <summary>App Store in-app purchases (StoreKit); null where there is no store (tests, previews).</summary>
    Store.IStorePurchases? Store => null;
}

/// <summary>Used by the screen tests and when the screens run outside a phone: plain folders, development key file.</summary>
public sealed class PreviewPlatform(string root, string deviceWord = "iPhone") : IMobilePlatform
{
    public string DataRoot { get; } = Path.Combine(root, "Library");

    public string DocumentsRoot { get; } = Path.Combine(root, "Documents");

    public string DeviceWord { get; } = deviceWord;

    public List<string> SharedFiles { get; } = [];

    public List<string> ExcludedFromBackup { get; } = [];

    /// <summary>A fake App Store for tests; null: no store.</summary>
    public Store.IStorePurchases? Store { get; set; }

    public ISecretProtector CreateSecretProtector(string dataDirectory) =>
        new Infrastructure.DevelopmentSecretProtector(Path.Combine(dataDirectory, "dev-secret.key"));

    public IDeviceIdentity CreateDeviceIdentity() => new Infrastructure.DeviceIdentity();

    public void ExcludeFromDeviceBackup(string path) => ExcludedFromBackup.Add(path);

    public Task<bool> ShareFileAsync(string path, string title)
    {
        SharedFiles.Add(path);
        return Task.FromResult(true);
    }

    public void OpenUri(Uri uri)
    {
    }
}
