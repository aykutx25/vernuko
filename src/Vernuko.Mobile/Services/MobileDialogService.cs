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

    public async Task<string?> PickOpenFileAsync(string title, string filter)
    {
        var storage = TopLevel()?.StorageProvider;
        if (storage is null || !storage.CanOpen)
        {
            await ShowMessageAsync(title, "Dosya seçici açılamadı.");
            return null;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, AllowMultiple = false });
        if (files.Count == 0)
        {
            return null;
        }

        // The picked file may live in iCloud Drive or another app's storage: work on a private copy.
        var file = files[0];
        var folder = Path.Combine(env.TempDirectory, "import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, SafeFileName(file.Name));
        await using (var source = await file.OpenReadAsync())
        await using (var copy = File.Create(target))
        {
            await source.CopyToAsync(copy);
        }

        return target;
    }

    /// <summary>Saved into the Files app's Vernuko folder; the share sheet then offers iCloud Drive, Google Drive, mail…</summary>
    public Task<string?> PickSaveFileAsync(string title, string defaultFileName, string filter)
    {
        Directory.CreateDirectory(ExportDirectory);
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
