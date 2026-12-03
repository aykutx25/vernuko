using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vernuko.Application.Common;
using Vernuko.Presentation.Common;

namespace Vernuko.Mobile.Services;

/// <summary>One question or message on screen (a card over a dimmed background).</summary>
public sealed partial class DialogRequest : ObservableObject
{
    private readonly TaskCompletionSource<bool> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    private string _text = string.Empty;

    public required string Title { get; init; }

    public required string Message { get; init; }

    public string ConfirmText { get; init; } = "Tamam";

    /// <summary>Null: a message with a single button.</summary>
    public string? CancelText { get; init; }

    public bool Destructive { get; init; }

    public bool IsPrompt { get; init; }

    public bool Required { get; init; }

    public bool HasCancel => CancelText is not null;

    public bool CanConfirm => !IsPrompt || !Required || !string.IsNullOrWhiteSpace(Text);

    public Task<bool> Completion => _done.Task;

    [RelayCommand]
    private void Confirm()
    {
        if (CanConfirm)
        {
            _done.TrySetResult(true);
        }
    }

    [RelayCommand]
    private void Cancel() => _done.TrySetResult(false);
}

/// <summary>
/// Dialogs inside the app's single view (iOS has no windows). One at a time, in order. Files: the iOS document
/// picker (iCloud Drive, Google Drive and others appear there when their apps are installed).
/// </summary>
public sealed partial class MobileDialogService(IMobilePlatform platform, IAppEnvironment env) : ObservableObject, IDialogService
{
    private readonly SemaphoreSlim _one = new(1, 1);

    [ObservableProperty]
    private DialogRequest? _current;

    /// <summary>Set by the root view once it is on screen (the document picker needs it).</summary>
    public Func<TopLevel?> TopLevel { get; set; } = () => null;

    /// <summary>Where exported files go (visible in the Files app); writing there opens the share sheet.</summary>
    public string ExportDirectory => Path.Combine(platform.DocumentsRoot, "Dışa aktarılanlar");

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText = "Evet", string cancelText = "Vazgeç", bool destructive = false) =>
        await ShowAsync(new DialogRequest { Title = title, Message = message, ConfirmText = confirmText, CancelText = cancelText, Destructive = destructive });

    public Task ShowMessageAsync(string title, string message) => ShowAsync(new DialogRequest { Title = title, Message = message });

    public async Task<string?> PromptAsync(string title, string message, string? initialValue = null, bool required = true)
    {
        var request = new DialogRequest { Title = title, Message = message, ConfirmText = "Tamam", CancelText = "Vazgeç", IsPrompt = true, Required = required, Text = initialValue ?? string.Empty };
        return await ShowAsync(request) ? request.Text.Trim() : null;
    }

    /// <summary>Backups stay in the app's own folder on the phone; there is no folder to choose.</summary>
    public async Task<string?> PickFolderAsync(string title, string? initialFolder)
    {
        await ShowMessageAsync(title, $"Yedekler bu {platform.DeviceLocative}, Dosyalar uygulamasında \"Vernuko\" klasöründe tutulur. Bir kopyasını iCloud Drive'a veya Google Drive'a göndermek için Ayarlar › Yedekleme › \"Yedeği paylaş\" düğmesini kullanın.");
        return null;
    }

    public async Task<string?> PickOpenFileAsync(string title, string filter, long? maxBytes = null)
    {
        var storage = TopLevel()?.StorageProvider;
        if (storage is null || !storage.CanOpen)
        {
            await ShowMessageAsync(title, "Dosya seçici açılamadı.");
            return null;
        }

        IReadOnlyList<IStorageFile> files;
        try
        {
            files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, AllowMultiple = false });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A file provider (iCloud Drive, another app) can fail in ways only it knows; never a reason to close the app.
            await ShowMessageAsync(title, "Dosya seçici açılamadı. Yeniden deneyin.");
            return null;
        }

        if (files.Count == 0)
        {
            return null;
        }

        try
        {
            var file = files[0];
            ulong? size = null;
            try
            {
                size = (await file.GetBasicPropertiesAsync()).Size;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Not every provider tells the size: the copy below stops at the limit anyway.
            }

            return await ImportAsync(title, file.Name, size, file.OpenReadAsync, maxBytes);
        }
        finally
        {
            foreach (var picked in files)
            {
                picked.Dispose();
            }
        }
    }

    /// <summary>
    /// The picked file may live in iCloud Drive or another app's storage: the app works on a private copy. The copy
    /// is not encrypted, so only one is kept at a time and the screen that asked for it gives it back with
    /// <see cref="ReleasePickedFile"/>. A file that cannot be read or is too large ends with a message, not a crash.
    /// </summary>
    public async Task<string?> ImportAsync(string title, string name, ulong? size, Func<Task<Stream>> open, long? maxBytes)
    {
        ClearImports();
        if (maxBytes is { } limit && size > (ulong)limit)
        {
            await ShowMessageAsync(title, TooLarge(limit));
            return null;
        }

        var folder = Path.Combine(env.TempDirectory, "import-" + Guid.NewGuid().ToString("N"));
        var tooLarge = false;
        try
        {
            Directory.CreateDirectory(folder);
            var target = Path.Combine(folder, SafeFileName(name));
            await using (var source = await open())
            await using (var copy = File.Create(target))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        tooLarge = true;
                        break;
                    }

                    await copy.WriteAsync(buffer.AsMemory(0, read));
                }
            }

            if (!tooLarge)
            {
                return target;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            DeleteFolder(folder);
            await ShowMessageAsync(title, $"Dosya okunamadı. iCloud Drive'daki bir dosyaysa önce indirildiğinden, bu {platform.DeviceLocative} yeterli boş yer olduğundan emin olup yeniden deneyin.");
            return null;
        }

        DeleteFolder(folder);
        await ShowMessageAsync(title, TooLarge(maxBytes ?? 0));
        return null;
    }

    /// <summary>Deletes the private copy of a picked file (see <see cref="ImportAsync"/>); other paths are left alone.</summary>
    public void ReleasePickedFile(string? path)
    {
        if (path is null || Path.GetDirectoryName(Path.GetFullPath(path)) is not { } folder)
        {
            return;
        }

        if (Path.GetFileName(folder).StartsWith("import-", StringComparison.Ordinal)
            && string.Equals(Path.GetDirectoryName(folder), Path.GetFullPath(env.TempDirectory).TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal))
        {
            DeleteFolder(folder);
        }
    }

    /// <summary>Removes every private copy of a picked file: before the next pick, and when the app is locked or left.</summary>
    public void ClearImports()
    {
        try
        {
            if (!Directory.Exists(env.TempDirectory))
            {
                return;
            }

            foreach (var folder in Directory.EnumerateDirectories(env.TempDirectory, "import-*").ToList())
            {
                DeleteFolder(folder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Tried again at the next pick and at the next start.
        }
    }

    private static string TooLarge(long limit) =>
        $"Seçilen dosya çok büyük: en çok {Math.Max(1, limit / (1024 * 1024))} MB olabilir. Hiçbir şey kaydedilmedi.";

    private static void DeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Removed at the next pick or the next start.
        }
    }

    /// <summary>
    /// Saved into the Files app's Vernuko folder; the share sheet then offers iCloud Drive, Google Drive, mail…
    /// Exports are not encrypted (a customer list, a customer's photo): the folder stays out of the device's iCloud
    /// backup, so such a file leaves the device only where the user sends it.
    /// </summary>
    public Task<string?> PickSaveFileAsync(string title, string defaultFileName, string filter)
    {
        Directory.CreateDirectory(ExportDirectory);
        try
        {
            platform.ExcludeFromDeviceBackup(ExportDirectory);
        }
        catch (IOException)
        {
            // The export itself is what the user asked for; it goes on.
        }

        var name = SafeFileName(defaultFileName);
        var path = Path.Combine(ExportDirectory, name);
        for (var i = 2; File.Exists(path); i++)
        {
            path = Path.Combine(ExportDirectory, $"{Path.GetFileNameWithoutExtension(name)} ({i}){Path.GetExtension(name)}");
        }

        return Task.FromResult<string?>(path);
    }

    public bool IsExport(string path) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(ExportDirectory) + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    private async Task<bool> ShowAsync(DialogRequest request)
    {
        await _one.WaitAsync();
        try
        {
            Current = request;
            return await request.Completion;
        }
        finally
        {
            Current = null;
            _one.Release();
        }
    }

    private static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return clean.Length == 0 ? "dosya" : clean;
    }
}
