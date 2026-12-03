using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vernuko.BusinessProfiles;
using Vernuko.Mobile.Views.Pages;
using Vernuko.Presentation;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Tests;

/// <summary>
/// Ayarlar on an iPhone and an iPad in the three programs: every section opens from the list (tapped like a finger
/// would), nothing runs off the screen, no binding errors, no missing screen; the backup flow end to end: turn
/// backups on (recovery key), confirm the key, "Şimdi yedekle" writes an encrypted .vbk into the app's Documents
/// folder, "Yedeği paylaş" hands that file to the share sheet, "Doğrula" test-opens it.
/// </summary>
public class SettingsScreenTests
{
    public static TheoryData<string, string> Programs()
    {
        var data = new TheoryData<string, string>();
        foreach (var mode in new[] { "Randevu", "Stok", "TeknikServis" })
        {
            foreach (var device in new[] { "iphone", "ipad" })
            {
                data.Add(mode, device);
            }
        }

        // iPad portrait: side menu, but the page is too narrow for two columns, so list and section take turns.
        data.Add("Randevu", "ipad-dikey");
        return data;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Programs))]
    public async Task Every_settings_section_opens(string program, string deviceName)
    {
        var mode = Enum.Parse<BusinessMode>(program);
        var device = deviceName switch { "ipad" => Device.IPad, "ipad-dikey" => Device.IPadPortrait, _ => Device.IPhone };
        var label = "ayarlar-" + mode switch { BusinessMode.Stok => "stok", BusinessMode.TeknikServis => "servis", _ => "randevu" };
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(device, mode, label);
        await phone.LoginDemoAsync(mode);
        await phone.GoAsync("settings");
        var view = SettingsOnScreen(phone);
        Assert.Equal(device == Device.IPad, view.IsWide);
        Assert.Equal(device != Device.IPhone, phone.ShellView!.IsWide);

        if (view.IsWide)
        {
            // iPad landscape: the list and the first section side by side.
            Assert.NotNull(view.Section);
            Assert.True(Named<Control>(view, "ListPane").IsEffectivelyVisible);
            Assert.True(Named<Control>(view, "DetailPane").IsEffectivelyVisible);
        }
        else
        {
            Assert.Null(view.Section);
            Assert.False(Named<Control>(view, "DetailPane").IsVisible);
        }

        await ShotPagesAsync(phone, Named<ScrollViewer>(view, "ListScroller"), "00-liste");
        Expect.NoBindingErrors($"{label} {device.Name} liste");
        Assert.Empty(phone.MissingScreens());
        AssertFitsOnScreen(phone, view, "liste");

        var sections = view.Sections.Where(s => s.IsShown).ToList();
        var expected = new List<string> { "business", "hours", "users", "account", "backup", "privacy", "audit", "license", "about" };
        if (mode == BusinessMode.Randevu)
        {
            expected.AddRange(["commission", "messaging", "consent"]);
        }

        var shown = sections.Select(s => s.Key).ToHashSet();
        Assert.Superset(expected.ToHashSet(), shown);
        if (mode != BusinessMode.Randevu)
        {
            // Commission rules work on appointments and packages: Vernuko Randevu only.
            Assert.DoesNotContain("commission", shown);
        }

        Assert.DoesNotContain(view.Sections, s => s.Key.Contains("computer", StringComparison.Ordinal));

        var n = 1;
        foreach (var section in sections)
        {
            await TapAsync(phone, view.GetVisualDescendants().OfType<Button>().First(b => b.DataContext == section && b.Classes.Contains("setting")));
            Assert.Equal(section.Key, view.Section);
            Assert.Equal(section.Title, view.SectionTitle);
            Assert.True(Named<Control>(view, "DetailPane").IsEffectivelyVisible);
            Assert.Equal(view.IsWide, Named<Control>(view, "ListPane").IsEffectivelyVisible);
            await ShotPagesAsync(phone, Named<ScrollViewer>(view, "DetailScroller"), $"{n++:00}-{section.Key}");
            Expect.NoBindingErrors($"{label} {device.Name} {section.Key}");
            Assert.Empty(phone.MissingScreens());
            AssertFitsOnScreen(phone, view, section.Key);

            if (!view.IsWide)
            {
                // Back to the list with the button at the top.
                await TapAsync(phone, view.GetVisualDescendants().OfType<Button>().First(b => b.Parent is Border { Name: "BackBar" }));
                Assert.Null(view.Section);
                Assert.True(Named<Control>(view, "ListPane").IsEffectivelyVisible);
            }
        }

        // No license file, no folder choice, no multi-computer on iPhone/iPad. (The license section offers the App Store
        // subscription and, as App Store rule 3.1.3(b) allows next to it, a key bought elsewhere: AppStoreLicensingTests.)
        foreach (var text in new[] { "Lisans dosyası yükle…", "Gözat…", "Klasörü aç", "Bulut kopyasını aç", "Çoklu bilgisayar" })
        {
            Assert.DoesNotContain(view.GetVisualDescendants().OfType<Button>(), b => b.Content as string == text);
        }
    }

    [AvaloniaTheory]
    [InlineData("iphone")]
    [InlineData("ipad")]
    public async Task Backup_is_taken_shared_and_verified(string deviceName)
    {
        var device = deviceName == "ipad" ? Device.IPad : Device.IPhone;
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(device, BusinessMode.Randevu, "ayarlar-yedek");
        await phone.LoginDemoAsync(BusinessMode.Randevu);
        await phone.GoAsync("settings");
        var view = SettingsOnScreen(phone);
        var vm = Assert.IsType<SettingsViewModel>(view.DataContext);

        await TapAsync(phone, view.GetVisualDescendants().OfType<Button>().First(b => b.DataContext is SettingsSection { Key: "backup" }));
        Assert.Equal("backup", view.Section);
        Assert.False(view.Backup.KeyConfigured);
        Assert.False(Named<Button>(view, "BackupNowButton").IsEffectivelyEnabled);
        Assert.False(Named<Button>(view, "ShareLatestButton").IsEffectivelyEnabled);
        phone.Shot("01-kapali");
        Expect.NoBindingErrors($"{device.Name} yedekleme kapalı");

        // Turn backups on as in Windows: a recovery key is created and shown once.
        await TapAsync(phone, Named<Button>(view, "EnableBackupButton"));
        await UntilAsync(phone, () => vm.ShownRecoveryKey is not null && view.Backup.KeyConfigured);
        var key = vm.ShownRecoveryKey!;
        phone.Shot("02-kurtarma-anahtari");
        AssertFitsOnScreen(phone, view, "kurtarma anahtarı");

        // "Yazdım, doğrula": the key is typed back in the app's own dialog.
        await TapAsync(phone, Named<Button>(view, "ConfirmShownKeyButton"));
        var prompt = await UntilAsync(phone, () => phone.Host.Dialogs.Current is { IsPrompt: true } p ? p : null);
        phone.Shot("03-anahtar-dogrulama");
        prompt.Text = key;
        prompt.ConfirmCommand.Execute(null);
        await UntilAsync(phone, () => vm.ShownRecoveryKey is null && view.Backup.RecoveryKeyConfirmed);
        Assert.Equal("Doğrulandı", view.Backup.RecoveryKeyText);

        // "Şimdi yedekle": an encrypted .vbk in the app's Documents folder (Files › Vernuko).
        var folder = vm.BackupStatus!.Folder;
        Assert.StartsWith(Path.GetFullPath(phone.Platform.DocumentsRoot), Path.GetFullPath(folder), StringComparison.Ordinal);
        await TapAsync(phone, Named<Button>(view, "BackupNowButton"));
        await UntilAsync(phone, () => !vm.IsBusy && vm.Backups.Count > 0 && view.Backup.CanShare);
        var files = Directory.GetFiles(folder, "*.vbk");
        var file = Assert.Single(files);
        Assert.Contains(Path.GetFileName(file), vm.InfoMessage, StringComparison.Ordinal);
        Assert.Equal(file, view.LatestBackupPath());
        Assert.Contains("Vernuko", view.Backup.Location, StringComparison.Ordinal);
        phone.Shot("04-yedek-alindi");
        Expect.NoBindingErrors($"{device.Name} yedek alındı");
        AssertFitsOnScreen(phone, view, "yedek alındı");

        // "Yedeği paylaş": the share sheet gets the newest backup.
        Assert.Empty(phone.Platform.SharedFiles);
        await TapAsync(phone, Named<Button>(view, "ShareLatestButton"));
        Assert.Equal(new[] { file }, phone.Platform.SharedFiles);
        Assert.False(vm.HasError, vm.ErrorMessage);

        // A backup in the list: share it again or test-open it ("Doğrula").
        vm.SelectedBackup = vm.Backups[0];
        await phone.SettleAsync();
        await TapAsync(phone, Named<Button>(view, "ShareSelectedButton"));
        Assert.Equal(new[] { file, file }, phone.Platform.SharedFiles);
        await TapAsync(phone, Named<Button>(view, "VerifyBackupButton"));
        await UntilAsync(phone, () => vm.InfoMessage?.StartsWith("Yedek sağlam", StringComparison.Ordinal) == true);
        Assert.Equal(vm.InfoMessage, view.StatusText);
        await ShotPagesAsync(phone, Named<ScrollViewer>(view, "DetailScroller"), "05-dogrulandi");
        Expect.NoBindingErrors($"{device.Name} yedek doğrulandı");
        Assert.Empty(phone.MissingScreens());

        // The list row tells the backup's state at a glance.
        var row = view.Sections.First(s => s.Key == "backup");
        Assert.False(row.Warn);
        Assert.StartsWith("Son yedek:", row.Detail, StringComparison.Ordinal);

        // Restore from the selected backup: a destructive confirmation, then the data comes back and the user signs in again.
        await TapAsync(phone, Named<Button>(view, "RestoreSelectedButton"));
        var confirm = await UntilAsync(phone, () => phone.Host.Dialogs.Current is { Destructive: true } d ? d : null);
        Assert.Equal("Yedekten geri yükle", confirm.Title);
        phone.Shot("07-geri-yukleme-onayi");
        confirm.ConfirmCommand.Execute(null);
        var done = await UntilAsync(phone, () => phone.Host.Dialogs.Current is { Title: "Geri yükleme tamamlandı" } d ? d : null);
        phone.Shot("08-geri-yuklendi");
        done.ConfirmCommand.Execute(null);
        await UntilAsync(phone, () => phone.Vm.Screen is LoginViewModel);
        await phone.LoginDemoAsync(BusinessMode.Randevu);
        Expect.NoBindingErrors($"{device.Name} geri yükleme");
    }

    [AvaloniaFact]
    public async Task The_about_page_names_the_app_store_terms_and_shows_the_component_notices()
    {
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "ayarlar-hakkinda");
        await phone.LoginDemoAsync(BusinessMode.Randevu);
        await phone.GoAsync("settings");
        var view = SettingsOnScreen(phone);
        await OpenAsync(phone, view, "about");

        // The source is AGPL; the app from the App Store is under Apple's terms. (Was: "AGPL koşullarıyla dağıtılır".)
        var texts = view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty).ToList();
        Assert.Contains(texts, t => t.Contains("kaynak kodu açıktır", StringComparison.Ordinal) && t.Contains("AGPL-3.0", StringComparison.Ordinal));
        Assert.Contains(texts, t => t.Contains("Apple'ın standart kullanım koşullarına", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, t => t.Contains("koşullarıyla dağıtılır", StringComparison.Ordinal));

        // The notices of the components inside the app can be read in the app. (Was: only a file name in the source code.)
        var box = Named<Border>(view, "NoticesBox");
        Assert.False(box.IsVisible);
        await TapAsync(phone, ButtonWithText(view, "Bileşen bildirimlerini göster"));
        Assert.True(box.IsEffectivelyVisible);
        var notices = Named<SelectableTextBlock>(view, "NoticesText").Text ?? string.Empty;
        foreach (var expected in new[] { "Avalonia 12", "SkiaSharp", "CommunityToolkit.Mvvm", "MIT License", "Apache License", "SIL Open Font License", "HarfBuzz", "Copyright (c) 2011 Google" })
        {
            Assert.Contains(expected, notices, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("|---", notices, StringComparison.Ordinal); // tables are lines on a phone
        Assert.DoesNotContain("```", notices, StringComparison.Ordinal);
        phone.Shot("01-bildirimler");
        await TapAsync(phone, ButtonWithText(view, "Bileşen bildirimlerini gizle"));
        Assert.False(box.IsVisible);
        Expect.NoBindingErrors("hakkında");
    }

    [AvaloniaFact]
    public async Task Section_actions_work_on_the_phone()
    {
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(Device.IPhone, BusinessMode.Randevu, "ayarlar-islemler");
        await phone.LoginDemoAsync(BusinessMode.Randevu);
        await phone.GoAsync("settings");
        var view = SettingsOnScreen(phone);
        var vm = Assert.IsType<SettingsViewModel>(view.DataContext);

        // Working hours: open on Sunday too, save.
        await OpenAsync(phone, view, "hours");
        var sunday = vm.Hours.Single(h => h.Day == DayOfWeek.Sunday);
        await TapAsync(phone, view.GetVisualDescendants().OfType<ToggleSwitch>().First(t => t.DataContext == sunday));
        Assert.True(sunday.IsWorking);
        sunday.Start = "10:00";
        sunday.End = "16:00";
        await TapAsync(phone, ButtonWithText(view, "Kaydet"));
        // The demo business has a lunch break on its working days: saving the hours says they were kept.
        const string saved = "İşletme ayarları kaydedildi. Gün içindeki aralar (ör. öğle arası) korundu.";
        await UntilAsync(phone, () => vm.InfoMessage == saved);

        // The "Kaydet" button is at the bottom: the result shows in the fixed header, not off-screen at the top.
        Assert.True(Named<Control>(view, "StatusBar").IsEffectivelyVisible);
        Assert.Equal(saved, view.StatusText);
        Assert.False(view.StatusIsError);
        phone.Shot("01-saatler-kaydedildi");
        Assert.Equal("Haftada 7 gün · 09:00–19:00", view.Sections.First(s => s.Key == "hours").Detail);
        await TapAsync(phone, Named<Control>(view, "StatusBar").GetVisualDescendants().OfType<Button>().First());
        Assert.False(view.HasStatus);
        Assert.False(vm.HasInfo);

        // A wrong time is reported in the header too.
        sunday.End = "9";
        await TapAsync(phone, ButtonWithText(view, "Kaydet"));
        await UntilAsync(phone, () => view.StatusIsError);
        Assert.Contains("Pazar", view.StatusText, StringComparison.Ordinal);
        sunday.End = "16:00";
        await BackAsync(phone, view);
        Assert.False(view.HasStatus);

        // Users: add a secretary, tap her, make her inactive, change her role.
        await OpenAsync(phone, view, "users");
        vm.NewUserDisplayName = "Ayşe Kaya";
        vm.NewUsername = "ayse";
        vm.NewUserPassword = "Gizli-Parola-42";
        await TapAsync(phone, ButtonWithText(view, "Kullanıcı ekle"));
        await UntilAsync(phone, () => vm.Users.Count == 2);
        var list = Named<ListBox>(view, "UserList");
        await TapAsync(phone, list.ContainerFromIndex(vm.Users.IndexOf(vm.Users.Single(u => u.Username == "ayse")))!);
        Assert.Equal("ayse", vm.SelectedUser?.Username);
        await TapAsync(phone, ButtonWithText(view, "Pasifleştir"));
        await UntilAsync(phone, () => vm.SelectedUser is { Username: "ayse", IsActive: false });
        var role = view.GetVisualDescendants().OfType<ComboBox>().First(c => c.DataContext is Vernuko.Application.UserSummary u && u.Username == "ayse");
        role.SelectedItem = vm.Roles.First(r => r.Value == Vernuko.Security.SystemRole.Manager);
        await UntilAsync(phone, () => vm.SelectedUser is { Username: "ayse", Role: Vernuko.Security.SystemRole.Manager });
        await ShotPagesAsync(phone, Named<ScrollViewer>(view, "DetailScroller"), "02-kullanici");
        Expect.NoBindingErrors("kullanıcılar");
        await BackAsync(phone, view);

        // Commission rule: 12,5 % for every service.
        await OpenAsync(phone, view, "commission");
        vm.CommissionRules.Value = "12,5";
        await TapAsync(phone, ButtonWithText(view, "Kaydet"));
        await UntilAsync(phone, () => vm.CommissionRules.Rules.Count == 1);
        Assert.Equal("1 kural", view.Sections.First(s => s.Key == "commission").Detail);
        Assert.StartsWith("Prim kuralı kaydedildi", view.StatusText, StringComparison.Ordinal);
        await ShotPagesAsync(phone, Named<ScrollViewer>(view, "DetailScroller"), "03-prim");
        Expect.NoBindingErrors("prim kuralları");
        await BackAsync(phone, view);

        // Consent form.
        await OpenAsync(phone, view, "consent");
        vm.ConsentTemplates.TemplateTitle = "Lazer epilasyon onam formu";
        vm.ConsentTemplates.Body = "İşlemin riskleri bana anlatıldı. Kişisel verilerimin işlenmesine onay veriyorum.";
        await TapAsync(phone, ButtonWithText(view, "Kaydet"));
        await UntilAsync(phone, () => vm.ConsentTemplates.Templates.Count == 1);
        await ShotPagesAsync(phone, Named<ScrollViewer>(view, "DetailScroller"), "04-onam");
        Expect.NoBindingErrors("onam formları");
        await BackAsync(phone, view);

        // Audit log: the chain is intact.
        await OpenAsync(phone, view, "audit");
        await TapAsync(phone, ButtonWithText(view, "Bütünlüğü doğrula"));
        await UntilAsync(phone, () => vm.AuditVerification.StartsWith("Denetim kaydı bütün", StringComparison.Ordinal));
        phone.Shot("05-denetim");

        // KVKK: the shortcut to the customers is there only when the user has that page (not registered in this build).
        await BackAsync(phone, view);
        await OpenAsync(phone, view, "privacy");
        Assert.Equal(phone.Shell.HasPage("customers"), view.CanOpenCustomers);
        Expect.NoBindingErrors("işlemler");
        Assert.Empty(phone.MissingScreens());
    }

    private static async Task OpenAsync(Phone phone, SettingsView view, string key)
    {
        await TapAsync(phone, view.GetVisualDescendants().OfType<Button>().First(b => b.DataContext is SettingsSection s && s.Key == key && b.Classes.Contains("setting")));
        Assert.Equal(key, view.Section);
    }

    private static Task BackAsync(Phone phone, SettingsView view) =>
        TapAsync(phone, view.GetVisualDescendants().OfType<Button>().First(b => b.Parent is Border { Name: "BackBar" }));

    /// <summary>The visible button with this text in the open section.</summary>
    private static Button ButtonWithText(SettingsView view, string text) =>
        view.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyVisible && b.Content as string == text)
        ?? throw new InvalidOperationException($"No visible \"{text}\" button.");

    private static SettingsView SettingsOnScreen(Phone phone) =>
        phone.Root.GetVisualDescendants().OfType<SettingsView>().FirstOrDefault() ?? throw new InvalidOperationException("Ayarlar is not on screen.");

    private static T Named<T>(SettingsView view, string name)
        where T : Control =>
        view.FindControl<T>(name) ?? throw new InvalidOperationException($"No {name} on the settings page.");

    /// <summary>Screenshots of a whole scrolling page, a screen at a time ("05-backup", "05-backup-2"…), for review.</summary>
    private static async Task ShotPagesAsync(Phone phone, ScrollViewer scroller, string name)
    {
        scroller.Offset = default;
        await phone.SettleAsync();
        phone.Shot(name);
        for (var page = 2; page <= 10 && scroller.Offset.Y + scroller.Viewport.Height < scroller.Extent.Height - 1; page++)
        {
            var next = Math.Min(scroller.Offset.Y + scroller.Viewport.Height - 80, scroller.Extent.Height - scroller.Viewport.Height);
            scroller.Offset = new Vector(0, next);
            await phone.SettleAsync();
            phone.Shot($"{name}-{page}");
        }

        scroller.Offset = default;
        await phone.SettleAsync();
    }

    /// <summary>A finger tap: the control is scrolled into view, then pressed and released at its centre.</summary>
    private static async Task TapAsync(Phone phone, Control control)
    {
        control.BringIntoView();
        await phone.SettleAsync();
        Assert.True(control.IsEffectivelyVisible, $"{control} is not visible.");
        var centre = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), phone.Window)
                     ?? throw new InvalidOperationException($"{control} is not on screen.");
        Assert.InRange(centre.Y, 0, phone.Window.Height);
        phone.Window.MouseDown(centre, MouseButton.Left);
        phone.Window.MouseUp(centre, MouseButton.Left);
        await phone.SettleAsync();
    }

    private static async Task UntilAsync(Phone phone, Func<bool> condition) => await UntilAsync(phone, () => condition() ? "ok" : null);

    /// <summary>Waits (pumping the UI thread) until the screen reaches a state: async commands such as a backup take real time.</summary>
    private static async Task<T> UntilAsync<T>(Phone phone, Func<T?> value)
        where T : class
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < until)
        {
            Dispatcher.UIThread.RunJobs();
            if (value() is { } found)
            {
                await phone.SettleAsync();
                return found;
            }

            await Task.Delay(25);
        }

        throw new TimeoutException("The screen did not reach the expected state.");
    }

    /// <summary>Nothing visible on the page reaches past the right edge of the screen (no horizontal overflow).</summary>
    private static void AssertFitsOnScreen(Phone phone, SettingsView view, string where)
    {
        var width = phone.Window.Width;
        var tooWide = view.GetVisualDescendants().OfType<Control>()
            .Where(c => c.IsEffectivelyVisible && c is TextBlock or Button or TextBox or ComboBox or Border)
            .Select(c => (Control: c, Box: c.TransformToVisual(phone.Window) is { } t ? new Rect(c.Bounds.Size).TransformToAABB(t) : default))
            .Where(x => x.Box.Width > 0 && x.Box.Right > width + 0.5)
            .Select(x => $"{x.Control.GetType().Name} {(x.Control as TextBlock)?.Text} right={x.Box.Right:0}")
            .ToList();
        Assert.True(tooWide.Count == 0, $"{where}: past the right edge ({width}):\n" + string.Join("\n", tooWide.Take(10)));
    }
}
