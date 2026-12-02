using Avalonia.Input.Platform;
using Vernuko.Application;
using Vernuko.Presentation.Common;

namespace Vernuko.Mobile.Services;

/// <summary>The view models' platform calls on iPhone/iPad.</summary>
public sealed class MobilePlatformServices(IMobilePlatform platform, MobileDialogService dialogs) : IPlatformServices
{
    public void OpenUri(Uri uri) => platform.OpenUri(uri);

    public void OpenFolder(string path) =>
        _ = dialogs.ShowMessageAsync("Dosyalar", $"Bu klasör Dosyalar uygulamasında: \"Bu {platform.DeviceLocative} › Vernuko\".");

    public void CopyToClipboard(string text)
    {
        var clipboard = dialogs.TopLevel()?.Clipboard;
        if (clipboard is not null)
        {
            _ = clipboard.SetTextAsync(text);
        }
    }

    public async Task WriteTextFileAsync(string path, string content)
    {
        await File.WriteAllTextAsync(path, content);
        await ShareIfExportAsync(path);
    }

    public Task<string> ReadTextFileAsync(string path) => File.ReadAllTextAsync(path);

    public Task<byte[]> ReadFileBytesAsync(string path) => File.ReadAllBytesAsync(path);

    public async Task WriteFileBytesAsync(string path, byte[] content)
    {
        await File.WriteAllBytesAsync(path, content);
        await ShareIfExportAsync(path);
    }

    /// <summary>iOS apps cannot restart themselves.</summary>
    public void RestartApplication() =>
        _ = dialogs.ShowMessageAsync("Yeniden başlatın", "Değişikliğin geçerli olması için Vernuko'yu kapatıp yeniden açın.");

    /// <summary>Printing (AirPrint) is not in the iPhone/iPad version yet.</summary>
    public bool PrintServiceSlip(ServiceSlipDto slip)
    {
        _ = dialogs.ShowMessageAsync("Yazdırma", "Telefondan ve tabletten yazdırma bu sürümde yok. Servis belgesini Windows'taki Vernuko'dan yazdırabilirsiniz.");
        return false;
    }

    private async Task ShareIfExportAsync(string path)
    {
        if (dialogs.IsExport(path))
        {
            await platform.ShareFileAsync(path, Path.GetFileName(path));
        }
    }
}

/// <summary>On iPhone/iPad updates come from the App Store; Vernuko does not update itself.</summary>
public sealed class AppStoreUpdateService(string version) : IUpdateService
{
    public string CurrentVersion { get; } = version;

    public string? UnavailableReason => "Güncellemeler App Store üzerinden gelir.";

    public Task<UpdateCheck> CheckAsync(CancellationToken ct = default) => Task.FromResult(new UpdateCheck(false, null, UnavailableReason!));

    public Task<bool> DownloadAsync(IProgress<int>? progress, CancellationToken ct = default) => Task.FromResult(false);

    public void ApplyAndRestart()
    {
    }
}
