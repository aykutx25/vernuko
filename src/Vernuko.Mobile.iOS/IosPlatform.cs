using System.Security.Cryptography;
using System.Text;
using CoreGraphics;
using Foundation;
using Security;
using UIKit;
using Vernuko.Application.Common;
using Vernuko.Mobile.Services;

namespace Vernuko.Mobile.iOS;

/// <summary>iPhone/iPad: app folders, Keychain, share sheet, links, and keeping the database out of iCloud device backups.</summary>
public sealed class IosPlatform : IMobilePlatform
{
    /// <summary>Created at app start (main thread) so what the App Store reports right after launch is not missed.</summary>
    public Vernuko.Mobile.Store.IStorePurchases? Store { get; } = new StoreKitPurchases();

    public string DataRoot { get; } = Folder(NSSearchPathDirectory.ApplicationSupportDirectory);

    public string DocumentsRoot { get; } = Folder(NSSearchPathDirectory.DocumentDirectory);

    public string DeviceWord => UIDevice.CurrentDevice.UserInterfaceIdiom == UIUserInterfaceIdiom.Pad ? "iPad" : "iPhone";

    public ISecretProtector CreateSecretProtector(string dataDirectory) => new KeychainSecretProtector();

    public IDeviceIdentity CreateDeviceIdentity() => new KeychainDeviceIdentity();

    public void ExcludeFromDeviceBackup(string path)
    {
        using var url = NSUrl.FromFilename(path);
        if (!url.SetResource(NSUrl.IsExcludedFromBackupKey, NSNumber.FromBoolean(true), out var error))
        {
            throw new IOException("Could not exclude the data folder from the device backup: " + error?.LocalizedDescription);
        }
    }

    public Task<bool> ShareFileAsync(string path, string title)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        UIApplication.SharedApplication.InvokeOnMainThread(() =>
        {
            var top = TopController();
            if (top?.View is null)
            {
                done.TrySetResult(false);
                return;
            }

            var sheet = new UIActivityViewController([NSUrl.FromFilename(path)], null);
            // Shown is what counts: closing the sheet without choosing anything is the user's choice, not a failure.
            sheet.CompletionWithItemsHandler = (_, completed, _, error) => done.TrySetResult(completed || error is null);
            if (sheet.PopoverPresentationController is { } popover)
            {
                // iPad: the sheet is a popover in the middle of the screen.
                var bounds = top.View.Bounds;
                popover.SourceView = top.View;
                popover.SourceRect = new CGRect(bounds.GetMidX(), bounds.GetMidY(), 1, 1);
                popover.PermittedArrowDirections = 0;
            }

            top.PresentViewController(sheet, true, null);
        });
        return done.Task;
    }

    public void OpenUri(Uri uri) =>
        UIApplication.SharedApplication.InvokeOnMainThread(() =>
            UIApplication.SharedApplication.OpenUrl(new NSUrl(uri.AbsoluteUri), new UIApplicationOpenUrlOptions(), null));

    private static string Folder(NSSearchPathDirectory kind)
    {
        var url = NSFileManager.DefaultManager.GetUrls(kind, NSSearchPathDomain.User)[0];
        var path = url.Path ?? throw new InvalidOperationException("No app folder.");
        Directory.CreateDirectory(path);
        return path;
    }

    private static UIViewController? TopController()
    {
        var window = UIApplication.SharedApplication.ConnectedScenes.ToArray()
            .OfType<UIWindowScene>()
            .SelectMany(scene => scene.Windows)
            .OrderByDescending(w => w.IsKeyWindow)
            .FirstOrDefault();
        var controller = window?.RootViewController;
        while (controller?.PresentedViewController is { } presented)
        {
            controller = presented;
        }

        return controller;
    }
}

/// <summary>A random generic-password item in the Keychain (this device only, readable after the first unlock).</summary>
internal static class Keychain
{
    private const string Service = "com.vernuko.app";

    public static byte[] GetOrCreate(string account, int length)
    {
        var query = new SecRecord(SecKind.GenericPassword) { Service = Service, Account = account };
        var found = SecKeyChain.QueryAsRecord(query, out var status);
        if (status == SecStatusCode.Success && found?.ValueData is { } data)
        {
            return data.ToArray();
        }

        if (status != SecStatusCode.ItemNotFound)
        {
            throw new CryptographicException($"Keychain read failed: {status}.");
        }

        var value = RandomNumberGenerator.GetBytes(length);
        var added = SecKeyChain.Add(new SecRecord(SecKind.GenericPassword)
        {
            Service = Service,
            Account = account,
            ValueData = NSData.FromArray(value),
            Accessible = SecAccessible.AfterFirstUnlockThisDeviceOnly,
        });
        if (added != SecStatusCode.Success)
        {
            throw new CryptographicException($"Keychain write failed: {added}.");
        }

        return value;
    }
}

/// <summary>AES-GCM with a 256-bit key kept in the Keychain (the Windows app uses DPAPI for the same job).</summary>
public sealed class KeychainSecretProtector : ISecretProtector
{
    private readonly Lazy<byte[]> _key = new(() => Keychain.GetOrCreate("secret-key-v1", 32));

    public byte[] Protect(byte[] plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var cipher = new byte[plaintext.Length];
        var tag = new byte[16];
        using var gcm = new AesGcm(_key.Value, 16);
        gcm.Encrypt(nonce, plaintext, cipher, tag);
        return [.. nonce, .. tag, .. cipher];
    }

    public byte[] Unprotect(byte[] protectedData)
    {
        var plain = new byte[protectedData.Length - 28];
        using var gcm = new AesGcm(_key.Value, 16);
        gcm.Decrypt(protectedData.AsSpan(0, 12), protectedData.AsSpan(28), protectedData.AsSpan(12, 16), plain);
        return plain;
    }
}

/// <summary>A random id kept in the Keychain (survives reinstalling the app); only its salted hash is used.</summary>
public sealed class KeychainDeviceIdentity : IDeviceIdentity
{
    private readonly Lazy<string> _hash = new(() =>
        Convert.ToHexStringLower(SHA256.HashData([.. Encoding.UTF8.GetBytes("vernuko/device/v1:"), .. Keychain.GetOrCreate("device-id-v1", 16)]))[..32]);

    public string DeviceHash => _hash.Value;
}
