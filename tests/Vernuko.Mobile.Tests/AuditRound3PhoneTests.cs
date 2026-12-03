using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Microsoft.Extensions.DependencyInjection;
using Vernuko.Application.Common;
using Vernuko.BusinessProfiles;
using Vernuko.Presentation;

namespace Vernuko.Mobile.Tests;

/// <summary>
/// Third audit round, phone side: a picked file that cannot be read ends with a message instead of closing the app
/// and never leaves an unencrypted copy behind; the phone locks itself after the idle time of the business settings;
/// an error no screen caught is told to the user and the app stays open.
/// </summary>
public class AuditRound3PhoneTests
{
    [AvaloniaFact]
    public async Task A_picked_file_that_cannot_be_read_is_a_message_and_leaves_no_copy()
    {
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "denetim-dosya");
        var dialogs = phone.Host.Dialogs;
        var temp = phone.Host.Environment.TempDirectory;

        // iCloud item that is not downloaded, provider error, disk full: the stream fails while it is read.
        var failed = dialogs.ImportAsync("Yedek dosyası seçin", "yedek.vbk", 2048, () => Task.FromResult<Stream>(new FailingStream()), null);
        var message = await UntilAsync(phone, () => dialogs.Current);
        Assert.Contains("okunamadı", message.Message, StringComparison.Ordinal);
        message.ConfirmCommand.Execute(null);
        Assert.Null(await failed);
        Assert.Empty(Imports(temp));

        // Larger than the screen accepts, and the provider says so: refused before a single byte is copied.
        var opened = false;
        var tooLarge = dialogs.ImportAsync("Dosya ekle", "video.mov", 2_000_000_000, () =>
        {
            opened = true;
            return Task.FromResult<Stream>(new MemoryStream());
        }, 15 * 1024 * 1024);
        message = await UntilAsync(phone, () => dialogs.Current);
        Assert.Contains("en çok 15 MB", message.Message, StringComparison.Ordinal);
        message.ConfirmCommand.Execute(null);
        Assert.Null(await tooLarge);
        Assert.False(opened);
        Assert.Empty(Imports(temp));

        // The provider does not tell the size: the copy stops at the limit and is removed.
        var unknown = dialogs.ImportAsync("Dosya ekle", "tarama.pdf", null, () => Task.FromResult<Stream>(new MemoryStream(new byte[300_000])), 100_000);
        message = await UntilAsync(phone, () => dialogs.Current);
        Assert.Contains("çok büyük", message.Message, StringComparison.Ordinal);
        message.ConfirmCommand.Execute(null);
        Assert.Null(await unknown);
        Assert.Empty(Imports(temp));

        // A good file: one private copy, replaced by the next pick, deleted when the screen is done with it.
        var first = await dialogs.ImportAsync("Dosya ekle", "onam.pdf", 3, () => Task.FromResult<Stream>(new MemoryStream([1, 2, 3])), 100_000);
        Assert.NotNull(first);
        Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(first));
        var second = await dialogs.ImportAsync("Dosya ekle", "foto.jpg", null, () => Task.FromResult<Stream>(new MemoryStream([9])), 100_000);
        Assert.NotNull(second);
        Assert.False(File.Exists(first));
        Assert.Single(Imports(temp));
        dialogs.ReleasePickedFile(second);
        Assert.Empty(Imports(temp));

        // Only the app's own copies are deleted: a path anywhere else is left alone.
        var elsewhere = Path.Combine(phone.Platform.DocumentsRoot, "import-kalsin", "belge.pdf");
        Directory.CreateDirectory(Path.GetDirectoryName(elsewhere)!);
        await File.WriteAllBytesAsync(elsewhere, [7]);
        dialogs.ReleasePickedFile(elsewhere);
        Assert.True(File.Exists(elsewhere));
    }

    [AvaloniaFact]
    public async Task The_phone_locks_itself_after_the_idle_time_and_a_touch_counts_as_use()
    {
        var clock = new MutableClock(new DateTimeOffset(2026, 12, 2, 7, 30, 0, TimeSpan.Zero));
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "denetim-kilit", clock: clock);
        await phone.LoginDemoAsync(BusinessMode.Randevu);
        var session = phone.Host.Services.GetRequiredService<UserSession>();
        var minutes = phone.Shell.Business!.AutoLockMinutes;
        Assert.InRange(minutes, 1, 240);

        clock.Advance(TimeSpan.FromMinutes(minutes - 1));
        phone.Root.LockIfIdle();
        Assert.False(session.IsLocked);

        // Someone touches the screen: the idle time starts again.
        var point = new Point(phone.Device.Width / 2, phone.Device.Height / 2);
        var finger = phone.Window.TouchBegin(point, RawInputModifiers.None);
        phone.Window.TouchEnd(finger, point, RawInputModifiers.None);
        await phone.SettleAsync();
        clock.Advance(TimeSpan.FromMinutes(minutes - 1));
        phone.Root.LockIfIdle();
        Assert.False(session.IsLocked);

        clock.Advance(TimeSpan.FromMinutes(2));
        phone.Root.LockIfIdle();
        await phone.SettleAsync();
        Assert.True(session.IsLocked);
        Assert.NotNull(phone.Vm.LockScreen);
    }

    [AvaloniaFact]
    public async Task An_error_no_screen_caught_is_told_once_and_the_app_stays_open()
    {
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "denetim-hata");
        await phone.LoginDemoAsync(BusinessMode.Randevu);

        phone.Root.ReportUnexpected(new InvalidOperationException("a"));
        phone.Root.ReportUnexpected(new InvalidOperationException("b"));
        var message = await UntilAsync(phone, () => phone.Host.Dialogs.Current);
        Assert.Contains("Beklenmeyen bir hata", message.Message, StringComparison.Ordinal);
        message.ConfirmCommand.Execute(null);
        await phone.SettleAsync();

        // The second error did not queue a second message, and the signed-in screen is still there.
        Assert.Null(phone.Host.Dialogs.Current);
        Assert.IsType<ShellViewModel>(phone.Vm.Screen);
        await phone.GoAsync("customers");
        Assert.Empty(phone.MissingScreens());
    }

    [AvaloniaFact]
    public async Task The_product_list_is_filtered_once_per_reload_and_exports_stay_out_of_the_device_backup()
    {
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Stok, "denetim-stok");
        await phone.LoginDemoAsync(BusinessMode.Stok);
        await phone.GoAsync("inventory");
        var vm = Assert.IsType<Presentation.Pages.InventoryViewModel>(phone.Shell.CurrentPage);
        var view = Screen.Page<Views.Pages.InventoryView>(phone);
        Assert.True(vm.Products.Count >= 5);
        Assert.Equal(vm.Products.Count, view.VisibleProducts.Count);

        // A reload adds the products one by one. (Was: the visible list was emptied and rebuilt after each of them —
        // n·(n+1)/2 rows for n products, a frozen screen after every save in a shop with a few thousand.)
        var changes = 0;
        view.VisibleProducts.CollectionChanged += (_, _) => changes++;
        await vm.OnNavigatedToAsync(null);
        await phone.SettleAsync();
        Assert.Equal(vm.Products.Count, view.VisibleProducts.Count);
        Assert.InRange(changes, 0, vm.Products.Count + 1);

        // An export is a plain file in the Files app's Vernuko folder: that folder is kept out of the iCloud device backup.
        var path = await phone.Host.Dialogs.PickSaveFileAsync("Dışa aktar", "urunler.csv", "CSV dosyası|*.csv");
        Assert.NotNull(path);
        Assert.Contains(phone.Host.Dialogs.ExportDirectory, phone.Platform.ExcludedFromBackup);
    }

    private static List<string> Imports(string temp) =>
        Directory.Exists(temp) ? Directory.EnumerateDirectories(temp, "import-*").ToList() : [];

    private static async Task<T> UntilAsync<T>(Phone phone, Func<T?> probe)
        where T : class
    {
        for (var i = 0; i < 200; i++)
        {
            if (probe() is { } found)
            {
                return found;
            }

            await phone.SettleAsync();
        }

        throw new TimeoutException("Nothing appeared on screen.");
    }

    /// <summary>A file whose provider fails in the middle of the read.</summary>
    private sealed class FailingStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("The file provider is not reachable.");
    }
}
