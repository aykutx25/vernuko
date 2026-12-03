using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Vernuko.Application;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.Core;
using Vernuko.Presentation;
using Vernuko.Presentation.Pages;
using Vernuko.Tests.Support;

namespace Vernuko.Tests.Presentation;

/// <summary>Regression tests for the December 2026 general audit: screens (no WPF/Avalonia).</summary>
public class AuditRound3ViewModelTests
{
    private static async Task<(RootViewModel Root, ShellViewModel Shell)> SignedInAsync(TestApp app)
    {
        await app.SetupBeautyAsync();
        app.Get<IAuthService>().Logout();
        var root = app.Get<RootViewModel>();
        await root.StartAsync();
        var login = Assert.IsType<LoginViewModel>(root.Screen);
        login.Username = TestApp.AdminUser;
        login.Password = TestApp.AdminPassword;
        await login.LoginCommand.ExecuteAsync(null);
        await root.LastScreenChange;
        return (root, Assert.IsType<ShellViewModel>(root.Screen));
    }

    [Fact]
    public async Task Too_many_wrong_passwords_on_the_lock_screen_end_on_the_login_screen_not_on_the_open_page()
    {
        await using var app = await TestApp.CreateAsync();
        var (root, _) = await SignedInAsync(app);
        app.Get<IAuthService>().Lock();
        Assert.NotNull(root.LockScreen);

        for (var i = 0; i < 10 && root.LockScreen is { } screen; i++)
        {
            screen.Password = "yanlis-parola";
            await screen.UnlockCommand.ExecuteAsync(null);
        }

        await root.LastScreenChange;
        Assert.False(app.Get<UserSession>().IsAuthenticated);
        Assert.Null(root.LockScreen);
        var login = Assert.IsType<LoginViewModel>(root.Screen); // was: the lock went away and the customer list stayed on screen
        Assert.Equal("Oturumunuz kapatıldı. Lütfen yeniden giriş yapın.", login.InfoMessage);
    }

    [Fact]
    public async Task Signing_out_and_switching_user_both_show_the_login_screen_once_without_a_notice()
    {
        await using var app = await TestApp.CreateAsync();
        var (root, shell) = await SignedInAsync(app);
        shell.LogoutCommand.Execute(null);
        await root.LastScreenChange;
        var login = Assert.IsType<LoginViewModel>(root.Screen);
        Assert.Null(login.InfoMessage);

        login.Username = TestApp.AdminUser;
        login.Password = TestApp.AdminPassword;
        await login.LoginCommand.ExecuteAsync(null);
        await root.LastScreenChange;
        Assert.IsType<ShellViewModel>(root.Screen);
        app.Get<IAuthService>().Lock();
        root.LockScreen!.SwitchUserCommand.Execute(null);
        await root.LastScreenChange;
        Assert.Null(root.LockScreen);
        Assert.Null(Assert.IsType<LoginViewModel>(root.Screen).InfoMessage);
    }

    // ------------------------------------------------------------------ "Kaydet" must update, not copy

    /// <summary>What a ListBox or DataGrid does: when its items are cleared, the selection bound to it becomes null.</summary>
    private static void LikeAListControl<T>(ObservableCollection<T> items, Action clearSelection) =>
        items.CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                clearSelection();
            }
        };

    [Fact]
    public async Task Saving_a_commission_rule_again_corrects_it_instead_of_adding_a_second_rule()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var rules = app.Get<CommissionRulesViewModel>();
        LikeAListControl(rules.Rules, () => rules.Selected = null);
        await rules.LoadAsync();
        rules.Value = "5";
        await rules.SaveCommand.ExecuteAsync(null);
        rules.Value = "7,5"; // corrected right after saving
        await rules.SaveCommand.ExecuteAsync(null);
        Assert.Null(rules.ErrorMessage);
        Assert.Equal(750, Assert.Single(rules.Rules).PercentBasisPoints); // was: two rules

        rules.IsActive = false;
        await rules.SaveCommand.ExecuteAsync(null);
        Assert.False(Assert.Single(rules.Rules).IsActive); // was: a new inactive rule; the first one kept paying commission

        rules.NewCommand.Execute(null); // "Yeni" still starts another rule
        rules.Value = "3";
        await rules.SaveCommand.ExecuteAsync(null);
        Assert.Equal(2, rules.Rules.Count);
    }

    [Fact]
    public async Task Adding_a_room_does_not_turn_the_service_open_on_the_other_tab_into_a_new_one()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var page = app.Get<CatalogViewModel>();
        LikeAListControl(page.Services, () => page.SelectedService = null);
        LikeAListControl(page.Resources, () => page.SelectedResource = null);
        LikeAListControl(page.Templates, () => page.SelectedTemplate = null);
        await page.OnNavigatedToAsync(null);

        page.SelectedService = page.Services.Single(s => s.Name == "Lazer Epilasyon");
        page.ServiceResourceChoices.Single(c => c.Resource.Name == "Lazer Odası 1").IsSelected = true;
        page.ServicePrice = "1.250";

        page.NewResourceCommand.Execute(null);
        page.ResourceName = "Lazer Odası 3";
        await page.SaveResourceCommand.ExecuteAsync(null);
        Assert.Null(page.ErrorMessage);
        Assert.Equal("1.250", page.ServicePrice); // what was typed for the service is still there
        Assert.True(page.ServiceResourceChoices.Single(c => c.Resource.Name == "Lazer Odası 1").IsSelected); // was: every box unticked
        Assert.Equal("Lazer Epilasyon", page.SelectedService?.Name);

        await page.SaveServiceCommand.ExecuteAsync(null);
        Assert.Null(page.ErrorMessage);
        var laser = Assert.Single(page.Services, s => s.Name == "Lazer Epilasyon"); // was: a second "Lazer Epilasyon"
        Assert.Equal(125_000, laser.PriceMinor);
        Assert.Equal([page.Resources.Single(r => r.Name == "Lazer Odası 1").Id], laser.AllowedResourceIds);

        // The room saved a moment ago is corrected by a second "Kaydet", not copied.
        page.ResourceName = "Lazer Odası 3 (üst kat)";
        await page.SaveResourceCommand.ExecuteAsync(null);
        Assert.DoesNotContain(page.Resources, r => r.Name == "Lazer Odası 3");
        Assert.Single(page.Resources, r => r.Name == "Lazer Odası 3 (üst kat)");
    }

    [Fact]
    public async Task A_product_that_leaves_the_critical_stock_list_is_still_the_one_that_is_saved()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var page = app.Get<InventoryViewModel>();
        LikeAListControl(page.Products, () => page.Selected = null);
        await page.OnNavigatedToAsync(null);
        page.NewCommand.Execute(null);
        page.Name = "Yatıştırıcı jel";
        page.SalePrice = "150";
        page.Cost = "60";
        page.MinimumStock = "3";
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Null(page.ErrorMessage);

        page.LowOnly = true;
        await Task.Delay(200);
        Assert.Equal("Yatıştırıcı jel", page.Selected?.Name); // nothing in stock: critical, still open

        var dialogs = app.Get<FakeDialogs>();
        dialogs.PromptAnswers.Enqueue("10");
        dialogs.PromptAnswers.Enqueue("Fatura 1");
        await page.ReceiveCommand.ExecuteAsync(null); // 10 in stock: no longer critical
        Assert.Null(page.ErrorMessage);
        Assert.Equal("Yatıştırıcı jel", page.Selected?.Name); // was: selection gone, the form kept the values
        page.SalePrice = "175";
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Null(page.ErrorMessage);

        var all = (await app.Get<IInventoryService>().GetProductsAsync(includeInactive: true)).Value;
        Assert.Equal(17_500, Assert.Single(all).SalePriceMinor); // was: a second "Yatıştırıcı jel"

        // Switching the filter on again: the product is not critical, so it leaves the list and the form is emptied.
        page.LowOnly = false;
        await Task.Delay(200);
        page.LowOnly = true;
        await Task.Delay(200);
        Assert.Empty(page.Products);
        Assert.Null(page.Selected);
        Assert.Equal(string.Empty, page.Name);
    }

    // ------------------------------------------------------------------ Servis fişi

    [Fact]
    public async Task What_was_typed_on_a_ticket_survives_the_other_buttons_and_a_part_is_found_by_its_exact_name()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupModeAsync(Vernuko.BusinessProfiles.BusinessProfileId.PhoneRepair);
        await app.AddCustomerAsync();
        var inventory = app.Get<IInventoryService>();
        foreach (var name in new[] { "Ekran", "Ekran koruyucu" }) // neither has a barcode or a code
        {
            var id = (await inventory.SaveProductAsync(new ProductDto(Guid.Empty, name, null, "adet", 150_000, 90_000, 1, true, 0))).Value;
            await inventory.ReceiveAsync(id, 3, 90_000, null);
        }

        var page = app.Get<ServiceTicketsViewModel>();
        await page.OnNavigatedToAsync(null);
        page.NewTicketCommand.Execute(null);
        page.PickCustomerCommand.Execute((await app.Get<ICustomerService>().SearchAsync("Ayşe")).Value.Single());
        page.Brand = "Telsa";
        page.Complaint = "Ekran kırık";
        await page.SaveIntakeCommand.ExecuteAsync(null);
        Assert.Null(page.ErrorMessage);
        Assert.Equal("Ayşe Kara", page.DeliveredTo);

        page.Diagnosis = "Ekran kırık, kasa sağlam";
        page.WorkDone = "Ekran değiştirildi";
        page.DeliveredTo = "Mehmet Kara"; // her husband collects it
        page.Estimate = "2000";
        await page.SetEstimateCommand.ExecuteAsync(null); // not the "Kaydet" next to the text boxes
        Assert.Null(page.ErrorMessage);
        Assert.Equal("Ekran kırık, kasa sağlam", page.Diagnosis); // was: back to the stored (empty) text
        Assert.Equal("Ekran değiştirildi", page.WorkDone);
        Assert.Equal("Mehmet Kara", page.DeliveredTo); // was: back to "Ayşe Kara", and the delivery was recorded to her

        page.ApprovedBy = "Ayşe Kara";
        await page.ApproveCommand.ExecuteAsync(null);
        page.PartCode = "ekran"; // as typed, or as the tapped suggestion puts it
        await page.AddPartCommand.ExecuteAsync(null);
        Assert.Null(page.ErrorMessage); // was: "bulamadım (birden fazla eşleşme olabilir)" — no way to add "Ekran"
        Assert.Equal("Ekran", Assert.Single(page.Ticket!.Lines).Description);
        Assert.Equal("Mehmet Kara", page.DeliveredTo);

        await page.SaveDiagnosisCommand.ExecuteAsync(null);
        Assert.Equal("Ekran değiştirildi", page.Ticket!.WorkDone);

        // Another ticket shows its own texts, not what was typed for this one.
        page.NewTicketCommand.Execute(null);
        page.PickCustomerCommand.Execute((await app.Get<ICustomerService>().SearchAsync("Ayşe")).Value.Single());
        page.Brand = "Nokta";
        page.Complaint = "Açılmıyor";
        await page.SaveIntakeCommand.ExecuteAsync(null);
        Assert.Null(page.ErrorMessage);
        Assert.True(string.IsNullOrEmpty(page.Diagnosis));
        Assert.Equal("Ayşe Kara", page.DeliveredTo);
    }

    // ------------------------------------------------------------------ Randevu

    [Fact]
    public async Task A_note_added_while_moving_an_appointment_is_saved_with_the_move()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var c = await app.CatalogAsync();
        var customer = await app.AddCustomerAsync();
        var service = app.Get<IAppointmentService>();
        var start = TestApp.Local(10);
        Assert.True((await service.CreateAsync(new CreateAppointmentRequest(customer, c.Laser.Id, c.Selin.Id, [c.Room1.Id, c.LaserDevice.Id], start, null, "Hassas cilt", null, null), false)).IsSuccess);
        var day = DateOnly.FromDateTime(start);
        var item = (await service.GetRangeAsync(day, day, new AppointmentFilter())).Value.Single();

        var editor = app.Get<AppointmentEditorViewModel>();
        await editor.InitializeForRescheduleAsync(item);
        Assert.Equal("Hassas cilt", editor.Notes);
        editor.Notes = "Hassas cilt. 15 dk gecikecek";
        editor.Time = "11:00";
        editor.DurationMinutes = "yarım saat";
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Süreyi dakika olarak tam sayı girin (ör. 45).", editor.ErrorMessage); // was: silently the service's usual length

        editor.DurationMinutes = "30";
        var closed = false;
        editor.Closed += (_, saved) => closed = saved;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Null(editor.ErrorMessage);
        Assert.True(closed);

        var moved = (await service.GetRangeAsync(day, day, new AppointmentFilter())).Value.Single();
        Assert.Equal(11, moved.StartLocal.Hour);
        Assert.Equal("Hassas cilt. 15 dk gecikecek", moved.Notes); // was: reported as saved, the note unchanged
    }

    [Fact]
    public async Task Changing_the_closing_time_keeps_the_lunch_break()
    {
        await using var app = await TestApp.CreateAsync();
        var (root, shell) = await SignedInAsync(app);
        await shell.NavigateAsync("settings");
        var page = Assert.IsType<SettingsViewModel>(shell.CurrentPage);
        var monday = page.Hours.Single(h => h.Day == DayOfWeek.Monday);
        Assert.Equal("19:00", monday.End);
        monday.End = "20:00";
        var tuesday = page.Hours.Single(h => h.Day == DayOfWeek.Tuesday);
        tuesday.Start = "13:00"; // opens after the old break began: that break no longer fits
        await page.SaveBusinessCommand.ExecuteAsync(null);
        Assert.Null(page.ErrorMessage);

        var hours = (await app.Get<ISettingsService>().GetBusinessInfoAsync())!.BusinessHours;
        Assert.Equal(
            [new TimeInterval(new TimeOnly(9, 0), new TimeOnly(12, 30)), new TimeInterval(new TimeOnly(13, 30), new TimeOnly(20, 0))],
            hours.For(DayOfWeek.Monday)); // was: one block 09:00–20:00, appointments offered at 12:30
        Assert.Equal([new TimeInterval(new TimeOnly(13, 0), new TimeOnly(19, 0))], hours.For(DayOfWeek.Tuesday));
        Assert.Equal(2, hours.For(DayOfWeek.Wednesday).Count);
        Assert.NotNull(root.Shell);
    }

    // ------------------------------------------------------------------ Stok

    [Fact]
    public async Task Stok_screens_refuse_what_they_cannot_read_and_a_return_is_not_recorded_twice()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupModeAsync(Vernuko.BusinessProfiles.BusinessProfileId.HardwareStore);
        await app.AddCustomerAsync();
        var inventory = app.Get<IInventoryService>();
        var drill = (await inventory.SaveProductAsync(new ProductDto(Guid.Empty, "Matkap ucu seti", "M-13", "adet", 45_000, 0, 5, true, 0, "8690000000017"))).Value;
        await inventory.ReceiveAsync(drill, 10, 25_000, null);
        async Task<int> StockAsync() => (await inventory.GetProductsAsync()).Value.Single(p => p.Id == drill).Stock;

        // Satış: three pieces to a registered customer.
        var sales = app.Get<SalesViewModel>();
        await sales.OnNavigatedToAsync(null);
        for (var i = 0; i < 3; i++)
        {
            sales.Code = "8690000000017";
            await sales.AddCodeCommand.ExecuteAsync(null);
        }

        sales.PickCustomerCommand.Execute((await app.Get<ICustomerService>().SearchAsync("Ayşe")).Value.Single());
        sales.Cash = "135o"; // a slip of the finger
        await sales.CompleteCommand.ExecuteAsync(null);
        Assert.Contains("Nakit okunamadı", sales.ErrorMessage, StringComparison.Ordinal); // was: saved as unpaid, 1.350 ₺ on the customer's account
        Assert.Empty(sales.TodaySales);
        sales.Cash = "1350";
        await sales.CompleteCommand.ExecuteAsync(null);
        Assert.Null(sales.ErrorMessage);

        // İade: one piece back.
        sales.SelectedSale = Assert.Single(sales.TodaySales);
        for (var i = 0; i < 100 && sales.ReturnRows.Count != 1; i++)
        {
            await Task.Delay(20);
        }

        sales.ReturnRows[0].Quantity = "1 adet";
        await sales.ReturnCommand.ExecuteAsync(null);
        Assert.Contains("iade miktarı okunamadı", sales.ErrorMessage, StringComparison.Ordinal);
        sales.ReturnRows[0].Quantity = "1";
        sales.RefundCash = "45o";
        await sales.ReturnCommand.ExecuteAsync(null);
        Assert.Contains("Nakit iade okunamadı", sales.ErrorMessage, StringComparison.Ordinal); // was: no refund, the amount credited to the account
        Assert.Equal(7, await StockAsync());
        sales.RefundCash = "450";
        await sales.ReturnCommand.ExecuteAsync(null);
        Assert.Null(sales.ErrorMessage);
        Assert.Equal(8, await StockAsync());

        // The sale is shown as it stands now; a second tap finds nothing typed. (Was: a second return, stock 9.)
        var row = Assert.Single(sales.ReturnRows);
        Assert.Equal("0", row.Quantity);
        Assert.Equal(2, row.Line.ReturnableQuantity);
        await sales.ReturnCommand.ExecuteAsync(null);
        Assert.Equal("İade edilecek miktarı girin.", sales.ErrorMessage);
        Assert.Equal(8, await StockAsync());

        // Alış: "şimdi ödenen" that cannot be read.
        var purchases = app.Get<PurchasesViewModel>();
        await purchases.OnNavigatedToAsync(null);
        purchases.SupplierName = "Demir Toptan";
        await purchases.SaveSupplierCommand.ExecuteAsync(null);
        purchases.Code = "8690000000017";
        await purchases.AddCodeCommand.ExecuteAsync(null);
        Assert.Single(purchases.Lines).UnitCost = "250";
        purchases.PayNow = "1.ooo";
        await purchases.SaveReceiptCommand.ExecuteAsync(null);
        Assert.Contains("Şimdi ödenen okunamadı", purchases.ErrorMessage, StringComparison.Ordinal); // was: saved with no payment, all of it supplier debt
        Assert.Empty(purchases.RecentReceipts);

        // Sayım.
        var tools = app.Get<StockToolsViewModel>();
        await tools.OnNavigatedToAsync(null);
        var count = Assert.Single(tools.Rows);
        count.Counted = "1.200";
        Assert.Equal(1200, count.CountedValue); // thousands dots are read
        count.Counted = "7 adet";
        await tools.ApplyCountCommand.ExecuteAsync(null);
        Assert.Contains("okunamadı", tools.ErrorMessage, StringComparison.Ordinal); // was: skipped as "not counted"
        Assert.Equal(8, await StockAsync());

        count.Counted = "7";
        await tools.OnNavigatedToAsync(null); // away to serve a customer and back, or the tab tapped again
        Assert.Equal("7", Assert.Single(tools.Rows).Counted); // was: every typed count gone
        await tools.ApplyCountCommand.ExecuteAsync(null);
        Assert.Null(tools.ErrorMessage);
        Assert.Equal(7, await StockAsync());
        Assert.Equal(string.Empty, Assert.Single(tools.Rows).Counted); // posted: the sheet is empty again
    }

    [Fact]
    public async Task A_picked_file_is_given_back_whether_it_was_saved_or_refused()
    {
        // On the phone the picked file is a private, unencrypted copy of the customer's document: the screen must hand
        // it back for deletion in every outcome. (Was: it stayed in the temp folder until the app was started again.)
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var customerId = await app.AddCustomerAsync();
        var dialogs = app.Get<FakeDialogs>();
        var records = app.Get<CustomerRecordsViewModel>();
        await records.LoadAsync(customerId);

        var scan = Path.Combine(app.Root, "onam.png");
        await File.WriteAllBytesAsync(scan, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3]);
        dialogs.OpenFileAnswers.Enqueue(scan);
        dialogs.PromptAnswers.Enqueue("İmzalı onam");
        await records.AddFileCommand.ExecuteAsync(null);
        Assert.Null(records.ErrorMessage);
        Assert.Single(records.Files);
        Assert.Equal([scan], dialogs.ReleasedFiles);

        var huge = Path.Combine(app.Root, "video.mov");
        await using (var file = File.Create(huge))
        {
            file.SetLength(16 * 1024 * 1024);
        }

        dialogs.OpenFileAnswers.Enqueue(huge);
        await records.AddFileCommand.ExecuteAsync(null);
        Assert.Equal("Dosya 15 MB'tan büyük olamaz.", records.ErrorMessage);
        Assert.Single(records.Files);
        Assert.Equal([scan, huge], dialogs.ReleasedFiles);
    }

    [Fact]
    public async Task The_report_page_says_which_quick_period_its_dates_are()
    {
        // The phone marks one of "Bugün / Bu hafta / Bu ay / Geçen ay". The page keeps its dates while the app is open,
        // so the mark comes from the dates. (Was: always "Bu ay" on coming back, whatever period was shown.)
        await using var app = await TestApp.CreateAsync();
        await SignedInAsync(app);
        var reports = app.Get<ReportsViewModel>();
        await reports.OnNavigatedToAsync(null);
        Assert.Equal("month", reports.QuickRange);

        await reports.RangeCommand.ExecuteAsync("lastMonth");
        Assert.Equal("lastMonth", reports.QuickRange);

        reports.From = reports.From.AddDays(3);
        Assert.Equal(string.Empty, reports.QuickRange);
    }
}
