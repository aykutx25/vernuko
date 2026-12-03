using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vernuko.Application;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.Appointments;
using Vernuko.Backups;
using Vernuko.BusinessProfiles;
using Vernuko.Customers;
using Vernuko.Licensing;
using Vernuko.Packages;
using Vernuko.Persistence;
using Vernuko.Payments;
using Vernuko.ServiceDesk;
using Vernuko.Tests.Support;

namespace Vernuko.Tests.Integration;

/// <summary>Regression tests for the December 2026 general audit: services.</summary>
public class AuditRound3Tests
{
    private static byte[] Photo()
    {
        var photo = Enumerable.Range(0, 5000).Select(i => (byte)(i % 251)).ToArray();
        photo[0] = 0xFF;
        photo[1] = 0xD8; // looks like a JPEG
        return photo;
    }

    private static string NewRoot() => Path.Combine(Path.GetTempPath(), "vernuko-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void A_failed_attachment_copy_puts_the_previous_attachments_back()
    {
        var root = NewRoot();
        var attachments = Path.Combine(root, "attachments");
        var safety = Path.Combine(root, "safety", "prerestore-attachments");
        Directory.CreateDirectory(attachments);
        Directory.CreateDirectory(Path.Combine(root, "safety"));
        Directory.CreateDirectory(Path.Combine(root, "extracted"));
        File.WriteAllText(Path.Combine(attachments, "eski-dosya"), "önceki");
        var good = Path.Combine(root, "extracted", "att_yeni");
        File.WriteAllText(good, "yedekten");

        // The second file cannot be copied (stands in for a full disk).
        Assert.ThrowsAny<IOException>(() => BackupService.ReplaceAttachments(attachments, safety, [(good, "yeni"), (Path.Combine(root, "extracted", "att_yok"), "yok")]));

        Assert.Equal("önceki", File.ReadAllText(Path.Combine(attachments, "eski-dosya"))); // was: left behind in the safety folder
        Assert.False(File.Exists(Path.Combine(attachments, "yeni")));
        Assert.False(Directory.Exists(safety));

        // The normal case still keeps the previous files as a safety copy.
        Assert.Equal(safety, BackupService.ReplaceAttachments(attachments, safety, [(good, "yeni")]));
        Assert.Equal("yedekten", File.ReadAllText(Path.Combine(attachments, "yeni")));
        Assert.Equal("önceki", File.ReadAllText(Path.Combine(safety, "eski-dosya")));
        Directory.Delete(root, true);
    }

    [Fact]
    public async Task A_backup_says_how_many_customer_files_are_missing_on_disk()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var customer = await app.AddCustomerAsync();
        var records = app.Get<CustomerRecordsService>();
        await records.AddFileAsync(customer, CustomerFileKind.Photo, "bir.jpg", Photo(), null);
        await records.AddFileAsync(customer, CustomerFileKind.Photo, "iki.jpg", Photo(), null);
        Assert.Equal(0, (await app.Get<BackupService>().CreateBackupAsync(BackupTrigger.Manual)).Value.MissingAttachments);

        File.Delete(Directory.GetFiles(Path.Combine(app.Root, "attachments"))[0]);
        app.Time.Advance(TimeSpan.FromMinutes(1));
        var backup = await app.Get<BackupService>().CreateBackupAsync(BackupTrigger.Manual);
        Assert.True(backup.IsSuccess);
        Assert.Equal(1, backup.Value.MissingAttachments); // was: skipped without a word
        await using var db = await app.DbAsync();
        Assert.Contains(await db.AuditEntries.Select(a => a.Summary).ToListAsync(), s => s.Contains("1 müşteri dosyası diskte bulunamadı", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_recovery_key_reopens_backups_and_files_when_the_account_can_no_longer_open_the_stored_keys()
    {
        var root = NewRoot();
        string key;
        Guid fileId;
        await using (var app = await TestApp.CreateAsync(root))
        {
            key = (await app.SetupBeautyAsync()).RecoveryKey!;
            fileId = (await app.Get<CustomerRecordsService>().AddFileAsync(await app.AddCustomerAsync(), CustomerFileKind.Photo, "once.jpg", Photo(), null)).Value;
        }

        // Same data folder, but the OS can no longer open what it protected (account password reset by an administrator).
        await using var moved = await TestApp.CreateAsync(root, protector: new TestSecretProtector());
        Assert.True((await moved.Get<AuthService>().LoginAsync(TestApp.AdminUser, TestApp.AdminPassword)).IsSuccess);
        var backups = moved.Get<BackupService>();
        Assert.Equal(BackupErrors.KeyUnreadable, (await backups.CreateBackupAsync(BackupTrigger.Manual)).Error); // was: "enable backups in Settings"
        Assert.Equal("file.key", (await moved.Get<CustomerRecordsService>().ReadFileAsync(fileId)).Error.Code);
        Assert.Equal(BackupErrors.WrongKey, (await backups.ConfirmRecoveryKeyAsync(RecoveryKey.Generate().ToString())).Error);

        Assert.True((await backups.ConfirmRecoveryKeyAsync(key)).Value);
        Assert.True((await backups.CreateBackupAsync(BackupTrigger.Manual)).IsSuccess);
        Assert.Equal(Photo(), (await moved.Get<CustomerRecordsService>().ReadFileAsync(fileId)).Value);
        moved.DeleteFiles();
    }

    [Fact]
    public async Task A_new_recovery_key_created_while_the_files_are_locked_does_not_lock_them_for_good()
    {
        var root = NewRoot();
        string oldKey;
        Guid fileId;
        await using (var app = await TestApp.CreateAsync(root))
        {
            oldKey = (await app.SetupBeautyAsync()).RecoveryKey!;
            fileId = (await app.Get<CustomerRecordsService>().AddFileAsync(await app.AddCustomerAsync(), CustomerFileKind.Photo, "once.jpg", Photo(), null)).Value;
        }

        string newKey;
        string backupFile;
        await using (var moved = await TestApp.CreateAsync(root, protector: new TestSecretProtector()))
        {
            Assert.True((await moved.Get<AuthService>().LoginAsync(TestApp.AdminUser, TestApp.AdminPassword)).IsSuccess);
            var backups = moved.Get<BackupService>();
            // The owner follows the old advice and creates a new key instead of typing the existing one.
            newKey = (await backups.CreateRecoveryKeyAsync()).Value;
            Assert.True((await backups.ConfirmRecoveryKeyAsync(newKey)).Value);
            Assert.True((await moved.Get<CustomerRecordsService>().ReadFileAsync(fileId)).IsFailure); // still locked: only the earlier key wraps it
            backupFile = (await backups.CreateBackupAsync(BackupTrigger.Manual)).Value.FileName;
        }

        // Restored on a new computer with the new key: the earlier key still opens the files (was: unreadable for good).
        await using var newPc = await TestApp.CreateAsync(protector: new TestSecretProtector());
        var restored = await newPc.Get<BackupService>().RestoreIntoNewInstallationAsync(Path.Combine(root, "backups", backupFile), newKey);
        Assert.True(restored.IsSuccess, restored.IsFailure ? restored.Error.Message : null);
        Assert.True((await newPc.Get<AuthService>().LoginAsync(TestApp.AdminUser, TestApp.AdminPassword)).IsSuccess);
        var records = newPc.Get<CustomerRecordsService>();
        Assert.True((await records.ReadFileAsync(fileId)).IsFailure);
        var earlier = await newPc.Get<BackupService>().ConfirmRecoveryKeyAsync(oldKey);
        Assert.True(earlier.IsSuccess, earlier.IsFailure ? earlier.Error.Message : null);
        Assert.False(earlier.Value); // an earlier key: files reopened, the current key is not "confirmed" by it
        Assert.Equal(Photo(), (await records.ReadFileAsync(fileId)).Value);

        // From now on the files travel with the current key again.
        newPc.Time.Advance(TimeSpan.FromMinutes(5));
        var second = (await newPc.Get<BackupService>().CreateBackupAsync(BackupTrigger.Manual)).Value.FileName;
        await using var third = await TestApp.CreateAsync(protector: new TestSecretProtector());
        Assert.True((await third.Get<BackupService>().RestoreIntoNewInstallationAsync(Path.Combine(root, "backups", second), newKey)).IsSuccess);
        Assert.True((await third.Get<AuthService>().LoginAsync(TestApp.AdminUser, TestApp.AdminPassword)).IsSuccess);
        Assert.Equal(Photo(), (await third.Get<CustomerRecordsService>().ReadFileAsync(fileId)).Value);
    }

    [Fact]
    public async Task On_a_phone_backups_go_to_its_own_folder_whatever_path_came_with_a_restored_backup()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var backups = app.Get<BackupService>();

        // What a restored backup brings along: the other phone's app container (or C:\… of a Windows computer), and
        // that computer's cloud sync folder. Neither can be created here.
        var blocker = Path.Combine(app.Root, "baska-cihaz");
        await File.WriteAllTextAsync(blocker, "bir klasör değil");
        await using (var db = await app.DbAsync())
        {
            await SettingsStore.SetAsync(db, SettingKeys.BackupFolder, Path.Combine(blocker, "Documents", "Yedekler"), app.Time.GetUtcNow().UtcDateTime, CancellationToken.None);
            await SettingsStore.SetAsync(db, SettingKeys.BackupCloudFolder, Path.Combine(blocker, "OneDrive"), app.Time.GetUtcNow().UtcDateTime, CancellationToken.None);
            await db.SaveChangesAsync();
        }

        // A Windows computer uses the stored folder (and its owner can choose another one in Ayarlar).
        Assert.True((await backups.CreateBackupAsync(BackupTrigger.Manual)).IsFailure);

        // iPhone/iPad: no folder picker exists, so every backup failed from then on, for good.
        app.Env.BackupFolderIsFixed = true;
        app.Time.Advance(TimeSpan.FromMinutes(1));
        var backup = await backups.CreateBackupAsync(BackupTrigger.Manual);
        Assert.True(backup.IsSuccess, backup.IsFailure ? backup.Error.Message : null);
        Assert.Null(backup.Value.CloudNote);
        Assert.True(File.Exists(Path.Combine(app.Env.DefaultBackupDirectory, backup.Value.FileName)));
        var status = await backups.GetStatusAsync();
        Assert.Equal(app.Env.DefaultBackupDirectory, status.Folder);
        Assert.False(status.CloudEnabled);
    }

    // ------------------------------------------------------------------ Teknik Servis

    private static TicketIntakeRequest Device(Guid customer, string brand = "Samsung", string model = "İkon A5", string serial = "35-209900-176148-1") =>
        new(customer, DeviceKind.Phone, brand, model, serial, "Ekran kırık", null, null, "Ayşe Kara", false, null, null, null);

    private static async Task<(TestApp App, ServiceDeskService Desk, Guid Customer, Guid Screen)> RepairShopAsync()
    {
        var app = await TestApp.CreateAsync();
        await app.SetupModeAsync(BusinessProfileId.PhoneRepair);
        var customer = await app.AddCustomerAsync();
        var screen = (await app.Get<InventoryService>().SaveProductAsync(new ProductDto(Guid.Empty, "A5 ekran", "EKR-A5", "adet", 250_000, 120_000, 1, true, 0))).Value;
        await app.Get<InventoryService>().ReceiveAsync(screen, 3, 120_000, "İlk stok");
        return (app, app.Get<ServiceDeskService>(), customer, screen);
    }

    [Fact]
    public async Task A_deposit_given_back_no_longer_counts_on_the_ticket()
    {
        var (app, desk, customer, _) = await RepairShopAsync();
        await using var __ = app;
        var t = (await desk.OpenTicketAsync(new OpenTicketRequest(Device(customer), null, "t-1"))).Value;
        t = (await desk.TakeDepositAsync(t.Summary.Id, 100_000, PaymentMethod.Cash, "d-1")).Value;
        t = (await desk.TakeDepositAsync(t.Summary.Id, 50_000, PaymentMethod.Card, "d-2")).Value;
        Assert.Equal(150_000, t.DepositsMinor);

        var payments = app.Get<PaymentService>();
        var cash = (await payments.GetCustomerTransactionsAsync(customer)).Value.Single(x => x.AmountMinor == 100_000);
        Assert.True((await payments.ReverseAsync(cash.Id, "Müşteri vazgeçti, kapora iade edildi")).IsSuccess);
        Assert.Equal(50_000, (await desk.GetTicketAsync(t.Summary.Id)).Value.DepositsMinor); // was: still 150.000
    }

    [Fact]
    public async Task Parts_on_a_ticket_delivered_unrepaired_go_back_into_stock()
    {
        var (app, desk, customer, screen) = await RepairShopAsync();
        await using var __ = app;
        var inventory = app.Get<InventoryService>();
        var t = (await desk.OpenTicketAsync(new OpenTicketRequest(Device(customer), null, "t-1"))).Value;
        await desk.AddPartAsync(t.Summary.Id, screen, 2, null);
        await desk.AddLaborAsync(t.Summary.Id, "Ekran değişimi denemesi", 50_000, null);
        Assert.Equal(1, (await inventory.GetProductsAsync()).Value.Single().Stock);

        Assert.True((await desk.ChangeStatusAsync(t.Summary.Id, TicketStatus.Unrepairable, "Anakart arızalı, ekran değişimi çözmedi", false)).IsSuccess);
        var delivered = await desk.DeliverAsync(new DeliverTicketRequest(t.Summary.Id, "Ayşe Kara", 0, 0, 0, "dl-1"));
        Assert.True(delivered.IsSuccess, delivered.IsFailure ? delivered.Error.ToString() : null);
        Assert.False(delivered.Value.Repaired);
        Assert.Equal(0, delivered.Value.TotalChargedMinor);
        Assert.Equal(3, (await inventory.GetProductsAsync()).Value.Single().Stock); // was: 1 — two screens gone, nobody charged
        Assert.DoesNotContain(delivered.Value.Lines, l => l.Kind == TicketLineKind.Part);
        Assert.Contains(delivered.Value.History, e => e.Kind == TicketEventKind.Delivered && e.Text.Contains("2 parça stoğa geri alındı", StringComparison.Ordinal));

        // A repaired device keeps its parts out of stock.
        var second = (await desk.OpenTicketAsync(new OpenTicketRequest(Device(customer, serial: "X2"), null, "t-2"))).Value;
        await desk.AddPartAsync(second.Summary.Id, screen, 1, null);
        await desk.ChangeStatusAsync(second.Summary.Id, TicketStatus.Ready, null, false);
        Assert.True((await desk.DeliverAsync(new DeliverTicketRequest(second.Summary.Id, "Ayşe Kara", 250_000, 0, 0, "dl-2"))).Value.Repaired);
        Assert.Equal(2, (await inventory.GetProductsAsync()).Value.Single().Stock);
    }

    [Fact]
    public async Task Tickets_are_found_by_brand_model_and_number_whatever_the_letter_case()
    {
        var (app, desk, customer, _) = await RepairShopAsync();
        await using var __ = app;
        var other = await app.AddCustomerAsync("Mehmet", "Öz", "0533 111 22 33");
        await desk.OpenTicketAsync(new OpenTicketRequest(Device(customer), null, "t-1"));
        await desk.OpenTicketAsync(new OpenTicketRequest(Device(other, "IŞIK", "Çelik 9", "Z9"), null, "t-2"));

        async Task<string[]> FindAsync(string text) => (await desk.GetTicketsAsync(true, text)).Value.Select(x => x.Number).Order().ToArray();
        Assert.Equal(["SF-2026-000001"], await FindAsync("samsung")); // was: nothing (SQLite compares case-sensitively)
        Assert.Equal(["SF-2026-000001"], await FindAsync("ikon"));
        Assert.Equal(["SF-2026-000002"], await FindAsync("ışık"));
        Assert.Equal(["SF-2026-000002"], await FindAsync("celik"));
        Assert.Equal(["SF-2026-000001", "SF-2026-000002"], await FindAsync("sf-2026"));
        Assert.Equal(["SF-2026-000002"], await FindAsync("z9"));
        Assert.Equal(["SF-2026-000002"], await FindAsync("mehmet"));
        Assert.Empty(await FindAsync("nokia"));
    }

    // ------------------------------------------------------------------ ters kayıt

    [Fact]
    public async Task Reversing_a_product_sale_brings_the_goods_back_and_takes_the_commission_back()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var customer = await app.AddCustomerAsync();
        var inventory = app.Get<InventoryService>();
        var staff = (await app.CatalogAsync()).Selin.Id;
        var cream = (await inventory.SaveProductAsync(new ProductDto(Guid.Empty, "Bakım kremi", "KRM-1", "adet", 40_000, 15_000, 1, true, 0))).Value;
        await inventory.ReceiveAsync(cream, 5, 15_000, "İlk stok");
        Assert.True((await app.Get<CommissionService>().SaveRuleAsync(new CommissionRuleDto(Guid.Empty, CommissionBasis.ProductSold, null, string.Empty, null, string.Empty, CommissionRateKind.Percent, 1000, 0, true))).IsSuccess);
        var sale = await inventory.SellAsync(new SellProductRequest(customer, cream, 2, 40_000, staff, PaymentMethod.Cash, "ps-1"));
        Assert.True(sale.IsSuccess, sale.IsFailure ? sale.Error.ToString() : null);
        Assert.Equal(3, (await inventory.GetProductsAsync()).Value.Single().Stock);

        var payments = app.Get<PaymentService>();
        Assert.True((await payments.ReverseAsync(sale.Value, "Yanlış müşteriye yazıldı")).IsSuccess);
        Assert.Equal(5, (await inventory.GetProductsAsync()).Value.Single().Stock); // was: 3 — money back, goods still "sold"
        await using var db = await app.DbAsync();
        Assert.Equal(0, await db.CommissionEntries.SumAsync(e => e.AmountMinor));
        Assert.Equal("validation.transaction.already_reversed", (await payments.ReverseAsync(sale.Value, "bir daha")).Error.Code);
    }

    [Fact]
    public async Task Reversing_a_gift_card_sale_voids_the_card_and_is_refused_once_the_card_was_used()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var buyer = await app.AddCustomerAsync();
        var cards = app.Get<GiftCardService>();
        var payments = app.Get<PaymentService>();
        async Task<Guid> ChargeOfAsync(string code) =>
            (await payments.GetCustomerTransactionsAsync(buyer)).Value.Single(x => x.Kind == TransactionKind.Charge && x.Description == $"Hediye kartı {code}").Id;

        var unused = (await cards.SellAsync(new SellGiftCardRequest(buyer, 100_000, PaymentMethod.Cash, null, 365, "gc-1"))).Value;
        Assert.True((await payments.ReverseAsync(await ChargeOfAsync(unused.Code), "Yanlış tutar")).IsSuccess);
        var voided = (await cards.GetAsync(unused.Code)).Value;
        Assert.True(voided.IsVoided); // was: money taken back, card still worth 1.000 TL
        Assert.Equal(0, voided.BalanceMinor);

        var used = (await cards.SellAsync(new SellGiftCardRequest(buyer, 100_000, PaymentMethod.Cash, null, 365, "gc-2"))).Value;
        await payments.RecordAsync(new RecordTransactionRequest(buyer, TransactionKind.Charge, 30_000, null, false, null, null, "Bakım", "c-1"));
        Assert.True((await cards.RedeemAsync(new RedeemGiftCardRequest(used.Code, buyer, 30_000, null, "r-1"))).IsSuccess);
        Assert.Equal("validation.transaction.giftcard_used", (await payments.ReverseAsync(await ChargeOfAsync(used.Code), "Yanlış tutar")).Error.Code);
        Assert.Equal(70_000, (await cards.GetAsync(used.Code)).Value.BalanceMinor);
    }

    [Fact]
    public async Task The_charge_of_a_running_package_or_of_a_sale_document_cannot_be_reversed_on_its_own()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var customer = await app.AddCustomerAsync();
        var payments = app.Get<PaymentService>();
        var packages = app.Get<PackageService>();
        var package = (await packages.SellAsync(new SellPackageRequest(customer, (await app.CatalogAsync()).Laser.Id, null, "6 seans lazer", null, 6, 600_000, 365, 0, null, "pk-1"))).Value;
        var charge = (await payments.GetCustomerTransactionsAsync(customer)).Value.Single(x => x.Kind == TransactionKind.Charge).Id;
        Assert.Equal("validation.transaction.package_active", (await payments.ReverseAsync(charge, "Vazgeçti")).Error.Code); // was: charge gone, six sessions left
        Assert.True((await packages.CancelAsync(package, "Müşteri vazgeçti")).IsSuccess);
        Assert.True((await payments.ReverseAsync(charge, "Vazgeçti")).IsSuccess);
        Assert.Equal(0, (await payments.GetBalanceAsync(customer)).Value);
    }

    [Fact]
    public async Task Stock_sale_and_return_rows_point_to_the_return_flow_instead_of_being_reversed()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupModeAsync(BusinessProfileId.HardwareStore);
        var customer = await app.AddCustomerAsync();
        var inventory = app.Get<InventoryService>();
        var commerce = app.Get<CommerceService>();
        var payments = app.Get<PaymentService>();
        var drill = (await inventory.SaveProductAsync(new ProductDto(Guid.Empty, "Matkap ucu seti", "M-13", "adet", 45_000, 0, 5, true, 0, "8690000000017", 20, "El aletleri", "A-03", null))).Value;
        await inventory.ReceiveAsync(drill, 10, 20_000, "İlk stok");
        var sale = (await commerce.CreateSaleAsync(new CreateSaleRequest(customer, [new SaleLineRequest(drill, 2, 45_000)], 0, 0, 0, 0, null, "s-1"))).Value;
        var rows = (await payments.GetCustomerTransactionsAsync(customer)).Value;
        Assert.Equal("validation.transaction.sale_document", (await payments.ReverseAsync(rows.Single(x => x.Kind == TransactionKind.Charge).Id, "Yanlış")).Error.Code); // was: debt gone, stock still 8
        Assert.Equal(8, (await inventory.GetProductsAsync()).Value.Single().Stock);

        Assert.True((await commerce.CreateReturnAsync(new CreateReturnRequest(sale.Id, [new ReturnLineRequest(sale.Lines[0].Id, 1)], 0, 0, 0, null, "r-1"))).IsSuccess);
        var returned = (await payments.GetCustomerTransactionsAsync(customer)).Value.Single(x => x.Kind == TransactionKind.Return);
        Assert.Equal("validation.transaction.return_document", (await payments.ReverseAsync(returned.Id, "Yanlış")).Error.Code);
        Assert.Equal(45_000, (await payments.GetBalanceAsync(customer)).Value);
    }

    // ------------------------------------------------------------------ randevu

    [Fact]
    public async Task An_appointment_in_progress_can_be_cancelled()
    {
        Assert.True(AppointmentStatusRules.CanTransition(AppointmentStatus.InProgress, AppointmentStatus.Cancelled));
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var c = await app.CatalogAsync();
        var customer = await app.AddCustomerAsync();
        var svc = app.Get<AppointmentService>();
        var start = TestApp.Local(10);
        var id = (await svc.CreateAsync(new CreateAppointmentRequest(customer, c.Laser.Id, c.Selin.Id, [c.Room1.Id, c.LaserDevice.Id], start, null, null, null, null), false)).Value.AppointmentId!.Value;
        Assert.True((await svc.ChangeStatusAsync(id, AppointmentStatus.InProgress, null)).IsSuccess);

        // Started by mistake / the customer left: was a dead end (only "Tamamla", which charges and uses a session).
        var cancelled = await svc.ChangeStatusAsync(id, AppointmentStatus.Cancelled, "Yanlışlıkla başlatıldı");
        Assert.True(cancelled.IsSuccess, cancelled.IsFailure ? cancelled.Error.ToString() : null);
        Assert.Equal(0, (await app.Get<PaymentService>().GetBalanceAsync(customer)).Value);
        Assert.True((await svc.CreateAsync(new CreateAppointmentRequest(customer, c.Laser.Id, c.Selin.Id, [c.Room1.Id, c.LaserDevice.Id], start, null, null, null, null), false)).IsSuccess); // the slot is free again
    }

    [Fact]
    public async Task A_device_unlock_code_survives_a_restore_on_another_computer_and_can_be_read_in_read_only_mode()
    {
        var root = NewRoot();
        string key;
        string backupFile;
        Guid ticket;
        await using (var app = await TestApp.CreateAsync(root))
        {
            await app.SetupModeAsync(BusinessProfileId.PhoneRepair);
            var opened = await app.Get<ServiceDeskService>().OpenTicketAsync(new OpenTicketRequest(Device(await app.AddCustomerAsync()), "1-4-7-8", "ac-1"));
            Assert.True(opened.IsSuccess, opened.IsFailure ? opened.Error.Message : null);
            ticket = opened.Value.Summary.Id;
            key = (await app.Get<BackupService>().CreateRecoveryKeyAsync()).Value; // backups switched on after the first ticket
            Assert.True((await app.Get<BackupService>().ConfirmRecoveryKeyAsync(key)).Value);
            backupFile = (await app.Get<BackupService>().CreateBackupAsync(BackupTrigger.Manual)).Value.FileName;
        }

        // A new computer: nothing the old Windows account protected can be opened here, only the recovery key travels.
        await using var newPc = await TestApp.CreateAsync(protector: new TestSecretProtector());
        var restored = await newPc.Get<BackupService>().RestoreIntoNewInstallationAsync(Path.Combine(root, "backups", backupFile), key);
        Assert.True(restored.IsSuccess, restored.IsFailure ? restored.Error.Message : null);
        Assert.True((await newPc.Get<AuthService>().LoginAsync(TestApp.AdminUser, TestApp.AdminPassword)).IsSuccess);
        var desk = newPc.Get<ServiceDeskService>();
        Assert.Equal("1-4-7-8", (await desk.RevealUnlockCodeAsync(ticket)).Value); // was: every stored code lost (CryptographicException)

        // The trial has ended: nothing new can be recorded, but the devices on the bench still have to be finished.
        newPc.Time.Advance(TimeSpan.FromDays(LicenseEvaluator.TrialDays + 5));
        Assert.False((await newPc.Get<LicenseService>().RefreshAsync()).CanWrite);
        Assert.Equal("1-4-7-8", (await desk.RevealUnlockCodeAsync(ticket)).Value); // was: refused as "read-only"
    }

    [Fact]
    public async Task An_unlock_code_saved_for_another_windows_account_gives_a_clear_message_instead_of_a_crash()
    {
        var (app, desk, customer, _) = await RepairShopAsync();
        await using var _app = app;
        var ticket = (await desk.OpenTicketAsync(new OpenTicketRequest(Device(customer), null, "ac-2"))).Value.Summary.Id;
        await using (var db = await app.DbAsync())
        {
            // As an earlier version stored it: protected for the account of the computer it was typed on.
            var row = await db.ServiceTickets.FirstAsync(t => t.Id == ticket);
            row.SetUnlockCode(new TestSecretProtector().Protect("2580"u8.ToArray()));
            await db.SaveChangesAsync();
        }

        var shown = await desk.RevealUnlockCodeAsync(ticket);
        Assert.Equal("ticket.code_unreadable", shown.Error.Code); // was: an unhandled exception ("Beklenmeyen bir hata")

        // A code an earlier version saved on this computer is still shown.
        await using (var db = await app.DbAsync())
        {
            var row = await db.ServiceTickets.FirstAsync(t => t.Id == ticket);
            row.SetUnlockCode(app.Get<ISecretProtector>().Protect("2580"u8.ToArray()));
            await db.SaveChangesAsync();
        }

        Assert.Equal("2580", (await desk.RevealUnlockCodeAsync(ticket)).Value);
    }

    // ------------------------------------------------------------------ lisans

    [Fact]
    public async Task Removing_the_trial_start_from_the_database_does_not_give_an_endless_trial()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var license = app.Get<LicenseService>();
        app.Time.Advance(TimeSpan.FromDays(LicenseEvaluator.TrialDays + 5));
        Assert.Equal(LicenseState.TrialExpired, (await license.RefreshAsync()).State);

        await using (var db = await app.DbAsync())
        {
            await SettingsStore.RemoveAsync(db, SettingKeys.LicenseTrialStartedUtc, CancellationToken.None);
            await db.SaveChangesAsync();
        }

        var status = await license.RefreshAsync();
        Assert.Equal(LicenseState.TrialExpired, status.State); // was: Trial with full access, with no end
        Assert.False(status.CanWrite);
        await using var check = await app.DbAsync();
        Assert.Equal(TestApp.DefaultNow.UtcDateTime, await SettingsStore.GetUtcAsync(check, SettingKeys.LicenseTrialStartedUtc, CancellationToken.None));
    }

    [Fact]
    public async Task An_app_left_open_notices_that_the_trial_has_ended()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var root = app.Get<Vernuko.Presentation.RootViewModel>();
        await root.ShowShellAsync();
        var shell = Assert.IsType<Vernuko.Presentation.ShellViewModel>(root.Screen);
        Assert.False(shell.LicenseReadOnly);

        app.Time.Advance(TimeSpan.FromDays(LicenseEvaluator.TrialDays + 1));
        Assert.True(app.Get<LicenseService>().CanWrite); // nothing has looked at the clock yet
        await root.RunLicenseCheckInAsync(); // the 5-minute tick
        Assert.False(app.Get<LicenseService>().CanWrite); // was: full access until the next restart
        Assert.True(shell.LicenseReadOnly);
    }

    [Fact]
    public async Task An_old_license_file_imported_with_the_clock_set_back_does_not_undo_the_roll_back_protection()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var options = new LicensingOptions { PublicKeys = new Dictionary<string, byte[]> { ["k1"] = key.ExportSubjectPublicKeyInfo() } };
        await using var app = await TestApp.CreateAsync(licensing: options);
        await app.SetupBeautyAsync();
        var issued = TestApp.DefaultNow.UtcDateTime;
        var file = LicenseVerifier.Sign(new LicenseDocument
        {
            LicenseId = "lic_1", Product = LicenseProducts.Randevu, Edition = "Standart", ActivationId = "act_1", DeviceHash = app.Device.DeviceHash,
            IssuedAtUtc = issued, ValidUntilUtc = issued.AddDays(30), RefreshAfterUtc = issued.AddDays(400),
        }, key, "k1");
        var license = app.Get<LicenseService>();
        Assert.Equal(LicenseState.Active, (await license.ImportAsync(file)).Value.State);

        app.Time.Advance(TimeSpan.FromDays(60)); // the subscription ended a month ago
        Assert.False((await license.RefreshAsync()).CanWrite);

        app.Time.Now = TestApp.DefaultNow.AddHours(1); // clock set back to the day the file was issued
        var again = await license.ImportAsync(file);
        Assert.True(again.IsSuccess);
        Assert.False(again.Value.CanWrite); // was: Active again — the "clock corrected" rule also ran for imported files
        await using var db = await app.DbAsync();
        Assert.DoesNotContain(await db.AuditEntries.Select(a => a.Action).ToListAsync(), a => a == "license.clock_corrected");
    }

    [Fact]
    public async Task A_license_server_answering_200_with_an_empty_object_changes_nothing()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        await using var server = builder.Build();
        server.Urls.Add("http://127.0.0.1:0");
        server.MapPost("/{**path}", () => Results.Json(new { })); // a cache or firewall page standing in for the server
        await server.StartAsync();
        var url = new Uri(server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/");

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var options = new LicensingOptions { PublicKeys = new Dictionary<string, byte[]> { ["k1"] = key.ExportSubjectPublicKeyInfo() }, ServerUrl = url };
        await using var app = await TestApp.CreateAsync(licensing: options);
        await app.SetupBeautyAsync();
        var online = app.Get<ILicenseOnlineService>();

        Assert.Equal("license.server", (await online.SyncTrialAsync()).Error.Code); // was: trial start became year 1, the trial ended for good
        Assert.Equal(LicenseState.Trial, (await app.Get<LicenseService>().RefreshAsync()).State);
        Assert.Equal("license.server", (await online.ActivateAsync("VRNK-AAAA-BBBB-CCCC-DDDD")).Error.Code); // was: ArgumentNullException
    }

    // ------------------------------------------------------------------ küçük bulgular

    [Fact]
    public async Task Sales_are_found_by_number_whatever_the_letter_case()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupModeAsync(BusinessProfileId.HardwareStore);
        var inventory = app.Get<InventoryService>();
        var commerce = app.Get<CommerceService>();
        var drill = (await inventory.SaveProductAsync(new ProductDto(Guid.Empty, "Matkap ucu seti", "M-13", "adet", 45_000, 0, 5, true, 0, "8690000000017", 20, "El aletleri", "A-03", null))).Value;
        await inventory.ReceiveAsync(drill, 10, 20_000, "İlk stok");
        var sale = (await commerce.CreateSaleAsync(new CreateSaleRequest(null, [new SaleLineRequest(drill, 2, 45_000)], 0, 90_000, 0, 0, null, "s-1"))).Value;
        Assert.True((await commerce.CreateReturnAsync(new CreateReturnRequest(sale.Id, [new ReturnLineRequest(sale.Lines[0].Id, 1)], 45_000, 0, 0, null, "r-1"))).IsSuccess);

        var day = new DateOnly(2026, 11, 12);
        async Task<string[]> FindAsync(string text) => (await commerce.GetSalesAsync(day, day, text)).Value.Select(x => x.Number).Order().ToArray();
        Assert.Equal(["S-2026-000001"], await FindAsync("s-2026")); // was: nothing (SQLite compares case-sensitively)
        Assert.Equal(["SI-2026-000001"], await FindAsync("si-2026"));
        Assert.Equal(["S-2026-000001", "SI-2026-000001"], await FindAsync("000001"));
        Assert.Empty(await FindAsync("s-2025"));
    }

    [Fact]
    public async Task Customers_products_and_suppliers_are_listed_in_Turkish_alphabetical_order()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupModeAsync(BusinessProfileId.HardwareStore);
        foreach (var (first, phone) in new[] { ("Zeynep", "0532 000 00 01"), ("Çiğdem", "0532 000 00 02"), ("Ali", "0532 000 00 03"), ("Şule", "0532 000 00 04"), ("Ömer", "0532 000 00 05"), ("Mehmet", "0532 000 00 06") })
        {
            await app.AddCustomerAsync(first, "Kaya", phone);
        }

        var customers = app.Get<CustomerService>();
        Assert.Equal(["Ali Kaya", "Çiğdem Kaya", "Mehmet Kaya", "Ömer Kaya", "Şule Kaya", "Zeynep Kaya"], (await customers.SearchAsync(null)).Value.Select(c => c.FullName).ToArray()); // was: Çiğdem, Ömer and Şule after Zeynep

        // Only the first page: Çiğdem is on it (was: never listed once there were more customers than the page holds).
        Assert.Equal(["Ali Kaya", "Çiğdem Kaya", "Mehmet Kaya"], (await customers.SearchAsync(null, take: 3)).Value.Select(c => c.FullName).ToArray());

        var inventory = app.Get<InventoryService>();
        foreach (var name in new[] { "Zımba", "Çekiç", "anahtar", "İp", "Şerit metre" })
        {
            Assert.True((await inventory.SaveProductAsync(new ProductDto(Guid.Empty, name, null, "adet", 10_000, 0, 0, true, 0))).IsSuccess);
        }

        Assert.Equal(["anahtar", "Çekiç", "İp", "Şerit metre", "Zımba"], (await inventory.GetProductsAsync()).Value.Select(p => p.Name).ToArray());

        var commerce = app.Get<CommerceService>();
        foreach (var name in new[] { "Zirve Hırdavat", "Çelik Ticaret", "Akın Boya", "Öztürk Nalbur" })
        {
            Assert.True((await commerce.SaveSupplierAsync(new SupplierDto(Guid.Empty, name, null, null, null, null, null, null, null, true, 0))).IsSuccess);
        }

        Assert.Equal(["Akın Boya", "Çelik Ticaret", "Öztürk Nalbur", "Zirve Hırdavat"], (await commerce.GetSuppliersAsync()).Value.Select(x => x.Name).ToArray());
    }

    [Fact]
    public async Task The_open_balance_on_the_report_is_what_customers_owe_not_less_by_another_customers_credit()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var owes = await app.AddCustomerAsync();
        var paidAhead = await app.AddCustomerAsync("Mehmet", "Öz", "0533 111 22 33");
        var payments = app.Get<PaymentService>();
        Assert.True((await payments.RecordAsync(new RecordTransactionRequest(owes, TransactionKind.Charge, 30_000, null, false, null, null, "Bakım", "c-1"))).IsSuccess);
        Assert.True((await payments.RecordAsync(new RecordTransactionRequest(paidAhead, TransactionKind.Payment, 20_000, PaymentMethod.Cash, true, null, null, "Kapora", "p-1"))).IsSuccess);

        var day = new DateOnly(2026, 11, 12);
        var report = (await app.Get<ReportService>().GetPeriodReportAsync(day, day)).Value;
        Assert.Equal(30_000, report.OutstandingMinor); // was: 10.000 — the other customer's kapora taken off this customer's debt
        Assert.Equal(report.OutstandingMinor, (await payments.GetDebtorsAsync()).Value.Sum(d => d.BalanceMinor));
    }

    [Fact]
    public async Task A_device_made_ready_a_second_time_tells_the_customer_again()
    {
        var (app, desk, customer, _) = await RepairShopAsync();
        await using var __ = app;
        Assert.True((await app.Get<AutoMessagingService>().SaveSettingsAsync(new MessagingSettingsUpdate(true, Vernuko.Messaging.MessageChannel.Sms, 24, "21:00", "09:00", 10, 30, "SINYAL", "KEY", "HASH", null, null, null, "tr", null))).IsSuccess);
        var t = (await desk.OpenTicketAsync(new OpenTicketRequest(Device(customer), null, "t-1"))).Value;
        Assert.True((await desk.ChangeStatusAsync(t.Summary.Id, TicketStatus.Ready, null, notifyCustomer: true)).IsSuccess);

        // The customer came, the fault showed again on the counter: back to the bench, then ready once more.
        Assert.True((await desk.ChangeStatusAsync(t.Summary.Id, TicketStatus.Repairing, null, false)).IsSuccess);
        var again = await desk.ChangeStatusAsync(t.Summary.Id, TicketStatus.Ready, null, notifyCustomer: true);
        Assert.True(again.IsSuccess, again.IsFailure ? again.Error.ToString() : null);

        await using var db = await app.DbAsync();
        Assert.Equal(2, await db.Outbox.AsNoTracking().CountAsync()); // was: 1 — the second message dropped, yet logged as queued
        Assert.Equal(2, again.Value.History.Count(e => e.Kind == TicketEventKind.MessageQueued));
    }

    [Fact]
    public async Task At_delivery_more_than_the_remaining_amount_is_refused_instead_of_becoming_a_hidden_credit()
    {
        var (app, desk, customer, screen) = await RepairShopAsync();
        await using var __ = app;
        var t = (await desk.OpenTicketAsync(new OpenTicketRequest(Device(customer), null, "t-1"))).Value;
        await desk.AddPartAsync(t.Summary.Id, screen, 1, null);
        Assert.True((await desk.TakeDepositAsync(t.Summary.Id, 100_000, PaymentMethod.Cash, "d-1")).IsSuccess);
        Assert.True((await desk.ChangeStatusAsync(t.Summary.Id, TicketStatus.Ready, null, false)).IsSuccess);

        // The full price typed, the kapora forgotten.
        var tooMuch = await desk.DeliverAsync(new DeliverTicketRequest(t.Summary.Id, "Ayşe Kara", 250_000, 0, 0, "dl-1"));
        Assert.Equal("validation.ticket.overpaid", tooMuch.Error.Code); // was: delivered, 1.000 TL left as credit nobody noticed
        Assert.Contains("kapora", tooMuch.Error.Message, StringComparison.Ordinal);
        Assert.Equal(TicketStatus.Ready, (await desk.GetTicketAsync(t.Summary.Id)).Value.Summary.Status);

        var delivered = await desk.DeliverAsync(new DeliverTicketRequest(t.Summary.Id, "Ayşe Kara", 100_000, 50_000, 0, "dl-1"));
        Assert.True(delivered.IsSuccess, delivered.IsFailure ? delivered.Error.ToString() : null);
        Assert.Equal(0, (await app.Get<PaymentService>().GetBalanceAsync(customer)).Value);

        // Paying less stays possible: the rest is the customer's debt (veresiye).
        var second = (await desk.OpenTicketAsync(new OpenTicketRequest(Device(customer, serial: "X2"), null, "t-2"))).Value;
        await desk.AddLaborAsync(second.Summary.Id, "Yazılım yükleme", 40_000, null);
        await desk.ChangeStatusAsync(second.Summary.Id, TicketStatus.Ready, null, false);
        Assert.True((await desk.DeliverAsync(new DeliverTicketRequest(second.Summary.Id, "Ayşe Kara", 10_000, 0, 0, "dl-2"))).IsSuccess);
        Assert.Equal(30_000, (await app.Get<PaymentService>().GetBalanceAsync(customer)).Value);
    }

    [Fact]
    public void An_amount_far_too_large_is_refused_with_a_message()
    {
        // A barcode scanned into a price field: was an OverflowException out of Money.Parse.
        Assert.Equal("validation.money.too_large", Vernuko.Core.Money.Parse("869000000001786900000000179").Error.Code);
        Assert.Equal("validation.money.too_large", Vernuko.Core.Money.Parse("92233720368547758,08").Error.Code);
        Assert.Equal(9_223_372_036_854_775_807, Vernuko.Core.Money.Parse("92233720368547758,07").Value.Minor);
    }

    private static async Task<string> DamageHeaderAsync(string backupPath, string property)
    {
        var bytes = await File.ReadAllBytesAsync(backupPath);
        var magic = BackupHeader.Magic.Length;
        var length = BitConverter.ToInt32(bytes, magic);
        var header = System.Text.Json.Nodes.JsonNode.Parse(bytes.AsSpan(magic + 4, length))!;
        header[property] = "bu*base64*değil";
        var changed = System.Text.Encoding.UTF8.GetBytes(header.ToJsonString());
        var damaged = Path.Combine(Path.GetDirectoryName(backupPath)!, $"hasarli-{property}.vbk");
        await File.WriteAllBytesAsync(damaged, [.. bytes.AsSpan(0, magic), .. BitConverter.GetBytes(changed.Length), .. changed, .. bytes.AsSpan(magic + 4 + length)]);
        return damaged;
    }

    [Fact]
    public async Task A_backup_with_a_damaged_header_is_called_damaged_instead_of_crashing_the_restore()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var backups = app.Get<BackupService>();
        var key = (await backups.CreateRecoveryKeyAsync()).Value;
        Assert.True((await backups.ConfirmRecoveryKeyAsync(key)).Value);
        var file = Path.Combine(app.Root, "backups", (await backups.CreateBackupAsync(BackupTrigger.Manual)).Value.FileName);

        // The key salt is unreadable: whatever recovery key is typed, the file is damaged. (Was: FormatException.)
        Assert.Equal(BackupErrors.Corrupted, (await backups.VerifyAsync(await DamageHeaderAsync(file, "kdfSalt"), key)).Error);

        // The key still opens, the nonce prefix is unreadable. (Was: FormatException.)
        Assert.Equal(BackupErrors.Corrupted, (await backups.VerifyAsync(await DamageHeaderAsync(file, "noncePrefix"), null)).Error);
        Assert.True((await backups.VerifyAsync(file, null)).IsSuccess);
    }

    [Fact]
    public void Clean_up_in_a_shared_backup_folder_leaves_another_installations_unfinished_backup()
    {
        var folder = NewRoot();
        Directory.CreateDirectory(folder);
        var mine = Guid.NewGuid();
        var other = Guid.NewGuid();
        var at = new DateTime(2026, 11, 12, 9, 0, 0, DateTimeKind.Utc);
        var myPartial = Path.Combine(folder, BackupNaming.FileName(at, BackupTrigger.Manual, Guid.NewGuid(), mine) + ".partial");
        var theirPartial = Path.Combine(folder, BackupNaming.FileName(at, BackupTrigger.Scheduled, Guid.NewGuid(), other) + ".partial");
        File.WriteAllText(myPartial, "yarım");
        File.WriteAllText(theirPartial, "öteki şubenin şu anda yazdığı yedek");

        Assert.Equal(1, new LocalFolderBackupTarget(folder).CleanupPartialFiles(mine));
        Assert.False(File.Exists(myPartial));
        Assert.True(File.Exists(theirPartial)); // was: deleted while the other branch was still writing it
        Directory.Delete(folder, true);
    }

    [Fact]
    public async Task A_private_note_cannot_be_erased_in_read_only_license_mode()
    {
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        Assert.True((await app.Get<UserAdminService>().CreateAsync("psikolog1", "Dr. Ada", "Uzman-Parola-2026", Vernuko.Security.SystemRole.Specialist)).IsSuccess);
        var customer = await app.AddCustomerAsync("Danışan", "Bir", "0532 444 44 44");
        var auth = app.Get<AuthService>();
        var notes = app.Get<PrivateNotesService>();
        auth.Logout();
        Assert.True((await auth.LoginAsync("psikolog1", "Uzman-Parola-2026")).IsSuccess);
        var note = (await notes.AddAsync(customer, "Seans notu")).Value;

        app.Time.Advance(TimeSpan.FromDays(LicenseEvaluator.TrialDays + 5));
        Assert.False((await app.Get<LicenseService>().RefreshAsync()).CanWrite);
        Assert.Equal(Vernuko.Core.Error.ReadOnlyMode, (await notes.DeleteAsync(note)).Error); // was: erased for good while "records stay as they are"
        Assert.Equal("Seans notu", Assert.Single((await notes.GetAsync(customer)).Value.Mine).Text);
    }
}
