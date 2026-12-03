using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vernuko.Application.Common;
using Vernuko.Backups;
using Vernuko.Core;
using Vernuko.Persistence;
using Vernuko.Security;

namespace Vernuko.Application.Services;

public enum BackupSchedule
{
    Off,
    Daily,
    Weekly,
    Monthly,
}

public sealed record BackupStatus(
    bool KeyConfigured,
    string? KeyId,
    bool RecoveryKeyConfirmed,
    string Folder,
    BackupSchedule Schedule,
    bool OnExit,
    RetentionPolicy Retention,
    DateTime? LastSuccessUtc,
    string? LastFile,
    string? LastError,
    string? CloudFolder = null,
    CloudProvider? CloudProvider = null,
    DateTime? CloudLastSuccessUtc = null,
    string? CloudLastError = null)
{
    public bool CloudEnabled => CloudFolder is not null;

    public string CloudText => CloudFolder is null
        ? "Kapalı"
        : $"{CloudFolderLocator.ProviderName(CloudProvider ?? Services.CloudProvider.Other)}{(string.IsNullOrEmpty(CloudLastError) ? string.Empty : " (son kopya başarısız)")}";
}

public sealed record BackupListItem(string FileName, DateTime? CreatedAtUtc, BackupTrigger? Trigger, long SizeBytes, string? AppVersion, string? SchemaVersion, bool KeyMatches, string? Problem);

/// <param name="MissingAttachments">Customer files listed in the database but not found on disk (so not in this backup).</param>
public sealed record BackupRunResult(string FileName, long SizeBytes, TimeSpan Duration, int DeletedOldBackups, string? CloudNote = null, int MissingAttachments = 0);

/// <summary>A failed attachment restore could not put the previous files back; they are in <see cref="SafetyPath"/>.</summary>
public sealed class AttachmentsLeftInSafetyException(string safetyPath, Exception inner)
    : IOException("The previous attachments could not be moved back from the safety folder.", inner)
{
    public string SafetyPath => safetyPath;
}

public sealed record BackupVerifyResult(Guid BackupId, DateTime CreatedAtUtc, string AppVersion, string SchemaVersion, long DatabaseBytes, bool AttachmentsIncluded);

public sealed record RestoreResult(string RestoredFrom, DateTime BackupCreatedAtUtc, string SafetyCopyPath, string? SafetyBackupFile);

/// <summary>
/// Local encrypted backups (Phase 1). Cloud targets (Google Drive / OneDrive / Dropbox) plug in as
/// <see cref="IBackupTarget"/> implementations in Phase 4 and are not available yet.
/// </summary>
public sealed class BackupService(
    IDbContextFactory<VernukoDbContext> factory,
    IAppEnvironment env,
    BackupKeyStore keys,
    ISecretProtector protector,
    UserSession session,
    AuditWriter audit,
    TimeProvider time,
    DatabaseInitializer initializer,
    AttachmentKeyStore attachmentKeys,
    ILogger<BackupService> logger) : IBackupService
{
    private const string AttachmentEntryPrefix = "att_";

    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>
    /// For the status bar and settings. Folder paths (local and cloud) are shown only to users who manage or take
    /// backups: a connected computer's user without that right sees whether backups run, not where they are.
    /// </summary>
    public async Task<BackupStatus> GetStatusAsync(CancellationToken ct = default)
    {
        var status = await ReadStatusAsync(ct);
        return session.Has(Permission.BackupsManage) || session.Has(Permission.BackupsCreate)
            ? status
            : status with { Folder = string.Empty, LastFile = null, CloudFolder = null };
    }

    /// <summary>Where backups are written: the chosen folder, or always the app's own one (<see cref="IAppEnvironment.BackupFolderIsFixed"/>).</summary>
    private async Task<string> BackupFolderAsync(VernukoDbContext db, CancellationToken ct) =>
        env.BackupFolderIsFixed
            ? env.DefaultBackupDirectory
            : await SettingsStore.GetAsync(db, SettingKeys.BackupFolder, ct) ?? env.DefaultBackupDirectory;

    private async Task<BackupStatus> ReadStatusAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var retention = await SettingsStore.GetAsync(db, SettingKeys.BackupRetention, ct);
        return new BackupStatus(
            await SettingsStore.GetAsync(db, SettingKeys.BackupProtectedKek, ct) is not null,
            await SettingsStore.GetAsync(db, SettingKeys.BackupKeyId, ct),
            await SettingsStore.GetAsync(db, SettingKeys.BackupRecoveryKeyConfirmed, ct) == "true",
            await BackupFolderAsync(db, ct),
            Enum.TryParse<BackupSchedule>(await SettingsStore.GetAsync(db, SettingKeys.BackupSchedule, ct), out var s) ? s : BackupSchedule.Off,
            await SettingsStore.GetAsync(db, SettingKeys.BackupOnExit, ct) == "true",
            retention is null ? RetentionPolicy.Default : JsonSerializer.Deserialize<RetentionPolicy>(retention) ?? RetentionPolicy.Default,
            await SettingsStore.GetUtcAsync(db, SettingKeys.BackupLastSuccessUtc, ct),
            await SettingsStore.GetAsync(db, SettingKeys.BackupLastFile, ct),
            await SettingsStore.GetAsync(db, SettingKeys.BackupLastError, ct),
            env.BackupFolderIsFixed ? null : NullIfEmpty(await SettingsStore.GetAsync(db, SettingKeys.BackupCloudFolder, ct)),
            Enum.TryParse<CloudProvider>(await SettingsStore.GetAsync(db, SettingKeys.BackupCloudProvider, ct), out var cp) ? cp : null,
            await SettingsStore.GetUtcAsync(db, SettingKeys.BackupCloudLastSuccessUtc, ct),
            NullIfEmpty(await SettingsStore.GetAsync(db, SettingKeys.BackupCloudLastError, ct)));
    }

    /// <summary>Name of the sub-folder Vernuko creates inside the user's cloud sync folder.</summary>
    public const string CloudSubFolder = "Vernuko Yedekler";

    /// <summary>
    /// Turns on the cloud copy: every regular backup (manual, scheduled, on exit, before update) is also copied —
    /// already encrypted — into "&lt;sync folder&gt;\Vernuko Yedekler". The provider's own client uploads it to the
    /// customer's account. Requires explicit acknowledgement because the file leaves the computer (KVKK: the
    /// provider's servers may be abroad).
    /// </summary>
    public async Task<Result<bool>> EnableCloudCopyAsync(string syncFolder, CloudProvider provider, bool consentGiven, CancellationToken ct = default)
    {
        if (!session.Has(Permission.BackupsManage))
        {
            return Error.Forbidden;
        }

        if (!consentGiven)
        {
            return Error.Validation("backup.cloud_consent", "Bulut kopyasını açmak için bilgilendirmeyi okuyup onaylamanız gerekir.");
        }

        if (string.IsNullOrWhiteSpace(syncFolder) || !Directory.Exists(syncFolder))
        {
            return Error.Validation("backup.cloud_folder", "Bulut eşitleme klasörü bulunamadı. Bulut uygulamasının (OneDrive, Google Drive, Dropbox) bu bilgisayarda kurulu ve oturumunun açık olduğundan emin olun.");
        }

        var root = Path.GetFullPath(syncFolder.Trim());
        var target = Path.Combine(root, CloudSubFolder);
        try
        {
            Directory.CreateDirectory(target);
            var probe = Path.Combine(target, ".vernuko-yazma-denemesi-" + Guid.NewGuid().ToString("N"));
            await File.WriteAllBytesAsync(probe, [1], ct);
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Error.Validation("backup.cloud_write", "Bulut klasörüne yazılamadı. Klasör izinlerini ve bulut uygulamasının çalıştığını kontrol edin.");
        }

        var localFolder = Path.GetFullPath((await ReadStatusAsync(ct)).Folder);
        if (string.Equals(localFolder.TrimEnd(Path.DirectorySeparatorChar), target.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation("backup.cloud_same", "Bulut kopyası, yerel yedek klasörüyle aynı olamaz.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupCloudFolder, root, now, ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupCloudProvider, provider.ToString(), now, ct);
        await SettingsStore.SetUtcAsync(db, SettingKeys.BackupCloudConsentUtc, now, now, ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupCloudLastError, string.Empty, now, ct);
        await audit.AppendAsync(db, "backup.cloud_enabled", "Backup", null, $"Bulut kopyası açıldı ({CloudFolderLocator.ProviderName(provider)}); yurt dışı aktarım bilgilendirmesi onaylandı", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    /// <summary>Stops copying to the cloud. Copies already in the cloud folder are left untouched.</summary>
    public async Task<Result<bool>> DisableCloudCopyAsync(CancellationToken ct = default)
    {
        if (!session.Has(Permission.BackupsManage))
        {
            return Error.Forbidden;
        }

        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupCloudFolder, string.Empty, now, ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupCloudLastError, string.Empty, now, ct);
        await audit.AppendAsync(db, "backup.cloud_disabled", "Backup", null, "Bulut kopyası kapatıldı", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    /// <summary>
    /// Copies the encrypted backup into the cloud sync folder and applies the same retention there. A cloud problem
    /// never fails the backup itself: the local copy is already safe; the error is recorded and shown.
    /// </summary>
    private async Task<string?> CopyToCloudAsync(string encryptedFile, string fileName, BackupTrigger trigger, RetentionPolicy retention, TimeZoneInfo zone, Guid installationId, CancellationToken ct)
    {
        string? cloudRoot;
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            // A sync-folder path that came with a restored Windows backup means nothing on a phone.
            cloudRoot = env.BackupFolderIsFixed ? null : NullIfEmpty(await SettingsStore.GetAsync(db, SettingKeys.BackupCloudFolder, ct));
        }

        if (cloudRoot is null || trigger is BackupTrigger.PreRestore or BackupTrigger.PreMigration)
        {
            return null;
        }

        string? error = null;
        try
        {
            if (!Directory.Exists(cloudRoot))
            {
                throw new DirectoryNotFoundException("cloud folder missing");
            }

            var cloud = new LocalFolderBackupTarget(Path.Combine(cloudRoot, CloudSubFolder));
            cloud.CleanupPartialFiles(installationId);
            await cloud.UploadAsync(encryptedFile, fileName, null, ct);
            var copied = new FileInfo(Path.Combine(cloud.Folder, fileName));
            if (!copied.Exists || copied.Length != new FileInfo(encryptedFile).Length)
            {
                throw new IOException("cloud copy size mismatch");
            }

            if (trigger is BackupTrigger.Manual or BackupTrigger.Scheduled or BackupTrigger.OnExit)
            {
                var records = (await cloud.ListAsync(ct))
                    .Select(f => (f.Name, Created: BackupNaming.TryParseCreatedAt(f.Name), Trigger: BackupNaming.TryParseTrigger(f.Name)))
                    .Where(x => x.Created is not null && x.Trigger is not null && BackupNaming.BelongsTo(x.Name, installationId))
                    .Select(x => new BackupRecord(x.Name, x.Created!.Value, x.Trigger!.Value))
                    .ToList();
                foreach (var old in BackupRetention.SelectForDeletion(records, retention, zone).Where(r => r.Name != fileName))
                {
                    await cloud.DeleteAsync(old.Name, ct);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Cloud copy failed");
            error = ex is UnauthorizedAccessException ? "bulut klasörüne yazma izni yok" : "bulut klasörüne erişilemiyor (bulut uygulaması kapalı veya klasör taşınmış olabilir)";
        }

        var now = time.GetUtcNow().UtcDateTime;
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            if (error is null)
            {
                await SettingsStore.SetUtcAsync(db, SettingKeys.BackupCloudLastSuccessUtc, now, now, ct);
                await SettingsStore.SetAsync(db, SettingKeys.BackupCloudLastError, string.Empty, now, ct);
            }
            else
            {
                await SettingsStore.SetAsync(db, SettingKeys.BackupCloudLastError, error, now, ct);
            }

            await db.SaveChangesAsync(ct);
        }

        return error is null ? "bulut klasörüne de kopyalandı" : $"bulut kopyası yapılamadı: {error}";
    }

    public async Task<Result<bool>> ConfigureAsync(string folder, BackupSchedule schedule, bool onExit, RetentionPolicy retention, CancellationToken ct = default)
    {
        if (!session.Has(Permission.BackupsManage))
        {
            return Error.Forbidden;
        }

        if (string.IsNullOrWhiteSpace(folder))
        {
            return Error.Validation("backup.folder", "Yedek klasörü seçilmelidir.");
        }

        if (retention.Daily is < 0 or > 365 || retention.Weekly is < 0 or > 104 || retention.Monthly is < 0 or > 120 || retention.Daily + retention.Weekly + retention.Monthly == 0)
        {
            return Error.Validation("backup.retention", "Saklama ayarları geçersiz.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!env.BackupFolderIsFixed)
        {
            await SettingsStore.SetAsync(db, SettingKeys.BackupFolder, Path.GetFullPath(folder.Trim()), now, ct);
        }

        await SettingsStore.SetAsync(db, SettingKeys.BackupSchedule, schedule.ToString(), now, ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupOnExit, onExit ? "true" : "false", now, ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupRetention, JsonSerializer.Serialize(retention), now, ct);
        await audit.AppendAsync(db, "backup.configured", "Backup", null, $"Yedekleme: {schedule}, kapanışta {onExit}, saklama {retention.Daily}/{retention.Weekly}/{retention.Monthly}", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    /// <summary>Creates a new recovery key. Backups made with the previous key still need the previous key.</summary>
    public async Task<Result<string>> CreateRecoveryKeyAsync(CancellationToken ct = default)
    {
        if (!session.Has(Permission.BackupsManage))
        {
            return Error.Forbidden;
        }

        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var key = await keys.InitializeAsync(db, now, ct);
        await audit.AppendAsync(db, "backup.recovery_key_created", "Backup", null, "Yeni kurtarma anahtarı oluşturuldu", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return key;
    }

    /// <summary>
    /// The user types a recovery key. Normally this proves the current key was written down correctly. It is also the
    /// way back when this account can no longer open the stored keys (account password reset, data moved): the
    /// current recovery key re-opens backups, files and private notes; an earlier one re-opens files and notes that
    /// are still wrapped for it.
    /// </summary>
    /// <returns>True: the current recovery key. False: an earlier recovery key that re-opened the files and notes.</returns>
    public async Task<Result<bool>> ConfirmRecoveryKeyAsync(string typedKey, CancellationToken ct = default)
    {
        var parsed = RecoveryKey.Parse(typedKey);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await BackupKeyStore.ExistsAsync(db, ct))
        {
            return BackupErrors.NoKeyConfigured;
        }

        var filesLocked = await attachmentKeys.IsLockedAsync(db, ct);
        var material = await keys.LoadAsync(db, ct);
        byte[]? kek;
        if (material is not null)
        {
            kek = parsed.Value.DeriveKek(material.Value.Salt);
            if (!CryptographicOperations.FixedTimeEquals(kek, material.Value.Kek))
            {
                CryptographicOperations.ZeroMemory(kek);
                kek = null;
            }

            CryptographicOperations.ZeroMemory(material.Value.Kek);
        }
        else
        {
            kek = session.Has(Permission.BackupsManage) ? await keys.ReopenAsync(db, parsed.Value, now, ct) : null;
            if (kek is not null)
            {
                await audit.AppendAsync(db, "backup.key_reopened", "Backup", null, "Yedekleme anahtarı kurtarma anahtarıyla bu hesap için yeniden açıldı", ct);
            }
        }

        if (kek is null)
        {
            if (filesLocked && session.Has(Permission.BackupsManage) && await attachmentKeys.RecoverWithEarlierKeyAsync(db, parsed.Value, now, ct))
            {
                await audit.AppendAsync(db, "backup.files_reopened", "Backup", null, "Dosya ve not şifreleme anahtarı önceki kurtarma anahtarıyla yeniden açıldı", ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return false;
            }

            return BackupErrors.WrongKey;
        }

        if (filesLocked && session.Has(Permission.BackupsManage))
        {
            await attachmentKeys.RecoverWithKekAsync(db, kek, now, ct);
        }

        await attachmentKeys.EnsureWrappedAsync(db, kek, now, ct);
        CryptographicOperations.ZeroMemory(kek);
        await SettingsStore.SetAsync(db, SettingKeys.BackupRecoveryKeyConfirmed, "true", now, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public static bool IsDue(BackupSchedule schedule, DateTime? lastSuccessUtc, DateTime nowUtc, TimeZoneInfo zone)
    {
        if (schedule == BackupSchedule.Off)
        {
            return false;
        }

        if (lastSuccessUtc is null)
        {
            return true;
        }

        var last = TimeZones.LocalDate(lastSuccessUtc.Value, zone);
        var today = TimeZones.LocalDate(nowUtc, zone);
        return schedule switch
        {
            BackupSchedule.Daily => today > last,
            BackupSchedule.Weekly => today.DayNumber - last.DayNumber >= 7,
            BackupSchedule.Monthly => today >= last.AddMonths(1),
            _ => false,
        };
    }

    public async Task<bool> IsScheduledBackupDueAsync(CancellationToken ct = default)
    {
        var status = await ReadStatusAsync(ct);
        if (!status.KeyConfigured)
        {
            return false;
        }

        await using var db = await factory.CreateDbContextAsync(ct);
        if (!await db.BusinessSettings.AnyAsync(ct))
        {
            return false;
        }

        var (_, zone) = await BusinessContext.LoadAsync(db, ct);
        return IsDue(status.Schedule, status.LastSuccessUtc, time.GetUtcNow().UtcDateTime, zone);
    }

    public async Task<Result<BackupRunResult>> CreateBackupAsync(BackupTrigger trigger, CancellationToken ct = default)
    {
        // Safety backups before a restore are taken internally only; a caller asking for one (e.g. from a connected
        // computer) could fill the disk, as those are never cleaned up automatically.
        if (trigger == BackupTrigger.PreRestore)
        {
            return Error.Validation("backup.trigger", "Bu yedek türü yalnızca geri yükleme sırasında otomatik alınır.");
        }

        if (trigger is BackupTrigger.Manual or BackupTrigger.PreUpdate && !session.Has(Permission.BackupsCreate))
        {
            return Error.Forbidden;
        }

        if (!await Gate.WaitAsync(TimeSpan.FromMinutes(5), ct))
        {
            return new Error("backup.busy", "Başka bir yedekleme işlemi sürüyor.");
        }

        try
        {
            return await CreateBackupCoreAsync(trigger, ct);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<IReadOnlyList<BackupListItem>> ListBackupsAsync(CancellationToken ct = default)
    {
        if (!session.Has(Permission.BackupsManage) && !session.Has(Permission.BackupsCreate))
        {
            return [];
        }

        var status = await ReadStatusAsync(ct);
        var target = new LocalFolderBackupTarget(status.Folder);
        var result = new List<BackupListItem>();
        foreach (var file in await target.ListAsync(ct))
        {
            result.Add(await DescribeAsync(Path.Combine(target.Folder, file.Name), status.KeyId, ct));
        }

        return result;
    }

    public static async Task<BackupListItem> DescribeAsync(string path, string? currentKeyId, CancellationToken ct)
    {
        var info = new FileInfo(path);
        await using var fs = File.OpenRead(path);
        var header = await BackupCrypto.ReadHeaderAsync(fs, ct);
        return header.IsSuccess
            ? new BackupListItem(info.Name, header.Value.CreatedAtUtc, Enum.TryParse<BackupTrigger>(header.Value.Trigger, out var t) ? t : null, info.Length,
                header.Value.AppVersion, header.Value.SchemaVersion, header.Value.KeyId == currentKeyId, null)
            : new BackupListItem(info.Name, BackupNaming.TryParseCreatedAt(info.Name), BackupNaming.TryParseTrigger(info.Name), info.Length, null, null, false, header.Error.Message);
    }

    /// <summary>Full test restore into a temporary folder: decrypt, authenticate, check manifest hashes and SQLite integrity.</summary>
    public async Task<Result<BackupVerifyResult>> VerifyAsync(string backupPath, string? recoveryKey, CancellationToken ct = default)
    {
        var work = Path.Combine(env.TempDirectory, "verify-" + Guid.NewGuid().ToString("N"));
        try
        {
            var opened = await OpenAsync(backupPath, recoveryKey, work, ct);
            return opened.IsFailure ? opened.Error : opened.Value.Result;
        }
        finally
        {
            TryDeleteDirectory(work);
        }
    }

    /// <summary>
    /// Replaces the live database with a verified backup. A safety copy of the current database is always taken first
    /// (plain local snapshot + encrypted pre-restore backup when keys are configured). The caller must sign out
    /// afterwards, because users and settings come from the restored data.
    /// </summary>
    public async Task<Result<RestoreResult>> RestoreAsync(string backupPath, string? recoveryKey, CancellationToken ct = default)
    {
        if (!session.Has(Permission.BackupsRestore))
        {
            return Error.Forbidden;
        }

        return await RestoreCoreAsync(backupPath, recoveryKey, ct);
    }

    /// <summary>
    /// "Bilgisayar değiştiriyorum": restores a backup on a NEW installation, from the setup wizard, before any user
    /// exists. Allowed only while this PC has no completed setup and no users (there is nothing to protect yet);
    /// afterwards only the permission-checked <see cref="RestoreAsync"/> can replace data.
    /// </summary>
    public async Task<Result<RestoreResult>> RestoreIntoNewInstallationAsync(string backupPath, string recoveryKey, CancellationToken ct = default)
    {
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            if (await db.BusinessSettings.AnyAsync(s => s.SetupCompletedAtUtc != null, ct) || await db.Users.AnyAsync(ct))
            {
                return new Error("backup.not_new_installation", "Bu bilgisayarda Vernuko zaten kurulmuş. Geri yüklemeyi giriş yaptıktan sonra Ayarlar › Yedekleme'den yapın.");
            }
        }

        if (string.IsNullOrWhiteSpace(recoveryKey))
        {
            return Error.Validation("backup.recovery_key", "Yeni bilgisayarda geri yükleme için kurtarma anahtarı gerekir.");
        }

        return await RestoreCoreAsync(backupPath, recoveryKey, ct);
    }

    private async Task<Result<RestoreResult>> RestoreCoreAsync(string backupPath, string? recoveryKey, CancellationToken ct)
    {
        if (!await Gate.WaitAsync(TimeSpan.FromMinutes(5), ct))
        {
            return new Error("backup.busy", "Başka bir yedekleme işlemi sürüyor.");
        }

        var work = Path.Combine(env.TempDirectory, "restore-" + Guid.NewGuid().ToString("N"));
        try
        {
            var opened = await OpenAsync(backupPath, recoveryKey, work, ct);
            if (opened.IsFailure)
            {
                return opened.Error;
            }

            var (verified, extractedDb, kek) = opened.Value;
            await using (var probe = await factory.CreateDbContextAsync(ct))
            {
                var known = probe.Database.GetMigrations().ToHashSet(StringComparer.Ordinal);
                var inBackup = await SqliteSetup.ReadAppliedMigrationsAsync(extractedDb, ct);
                if (inBackup.Any(m => !known.Contains(m)))
                {
                    return BackupErrors.UnsupportedVersion;
                }
            }

            // 1) Safety copies of the current data.
            Directory.CreateDirectory(env.SafetyDirectory);
            var safetyCopy = Path.Combine(env.SafetyDirectory, $"prerestore-{time.GetUtcNow().UtcDateTime:yyyyMMdd-HHmmss}.db");
            await SqliteSetup.SnapshotAsync(env.DatabasePath, safetyCopy, ct);
            string? safetyBackup = null;
            var pre = await CreateBackupCoreAsync(BackupTrigger.PreRestore, ct);
            if (pre.IsSuccess)
            {
                safetyBackup = pre.Value.FileName;
            }

            // 2) Swap files.
            SqliteSetup.ReleaseFileHandles();
            try
            {
                SqliteSetup.DeleteDatabaseFiles(env.DatabasePath);
                File.Copy(extractedDb, env.DatabasePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogError(ex, "Restore swap failed; putting the previous database back.");
                return PutPreviousDataBack(safetyCopy, null, new Error("backup.restore_io", "Veritabanı dosyası değiştirilemedi; mevcut verileriniz geri yüklendi. Uygulamayı yeniden başlatıp tekrar deneyin."));
            }

            // 2b) Attachments (current folder kept as a safety copy) and 3) an older backup brought up to the current
            // schema. If either fails the previous data goes back: never leave a half-restored, un-migrated database.
            string? attachmentsSafety = null;
            try
            {
                attachmentsSafety = RestoreAttachments(Path.GetDirectoryName(extractedDb)!);
                await initializer.InitializeAsync(env.DatabasePath, env.SafetyDirectory, ct);
            }
            catch (AttachmentsLeftInSafetyException ex)
            {
                logger.LogError(ex, "Restore failed while copying attachments and the previous ones could not be moved back.");
                return PutPreviousDataBack(safetyCopy, null, new Error("backup.restore_attachments_manual",
                    $"Yedek geri yüklenemedi. Veritabanınız eski hâline getirildi; ancak müşteri dosyalarınız (fotoğraf, onam) şu klasörde kaldı: {ex.SafetyPath}. Klasörü silmeyin; uygulamayı kapatıp destek ile iletişime geçin."));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DatabaseMigrationFailedException or DatabaseTooNewException
                                           or Microsoft.Data.Sqlite.SqliteException or OperationCanceledException)
            {
                logger.LogError(ex, "Restore could not be completed; putting the previous data back.");
                return PutPreviousDataBack(safetyCopy, attachmentsSafety, new Error("backup.restore_failed", "Yedek geri yüklenemedi; mevcut verileriniz olduğu gibi geri konuldu. Ayrıntılar günlük dosyasında."));
            }

            // 4) Re-protect the backup key for this Windows account and record the restore in the restored log.
            var now = time.GetUtcNow().UtcDateTime;
            await using (var db = await factory.CreateDbContextAsync(ct))
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                if (kek is not null && await SettingsStore.GetAsync(db, SettingKeys.BackupKeyId, ct) == KeyDerivation.KeyId(kek))
                {
                    await SettingsStore.SetAsync(db, SettingKeys.BackupProtectedKek, Convert.ToBase64String(protector.Protect(kek)), now, ct);
                    await attachmentKeys.RecoverWithKekAsync(db, kek, now, ct);
                }

                await audit.AppendAsync(db, "backup.restored", "Backup", verified.BackupId,
                    $"Yedekten geri yüklendi: {Path.GetFileName(backupPath)} (oluşturma {verified.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC)", ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }

            if (kek is not null)
            {
                CryptographicOperations.ZeroMemory(kek);
            }

            return new RestoreResult(backupPath, verified.CreatedAtUtc, safetyCopy, safetyBackup);
        }
        finally
        {
            TryDeleteDirectory(work);
            Gate.Release();
        }
    }

    /// <returns>Where the current attachments were moved (null when there were none).</returns>
    private string? RestoreAttachments(string extractDirectory) => ReplaceAttachments(
        env.AttachmentsDirectory,
        Path.Combine(env.SafetyDirectory, $"prerestore-attachments-{time.GetUtcNow().UtcDateTime:yyyyMMdd-HHmmss}"),
        Directory.EnumerateFiles(extractDirectory, AttachmentEntryPrefix + "*").Select(f => (f, Path.GetFileName(f)[AttachmentEntryPrefix.Length..])).ToList());

    /// <summary>
    /// Replaces the attachments folder with the given files; the current folder is kept at <paramref name="safetyPath"/>.
    /// When a copy fails (disk full) the previous folder is put back before the exception leaves: the caller learns the
    /// safety path only on success, so it could not do that itself.
    /// </summary>
    /// <returns>Where the current attachments were moved (null when there were none).</returns>
    internal static string? ReplaceAttachments(string attachmentsDirectory, string safetyPath, IReadOnlyList<(string Source, string Name)> files)
    {
        string? safety = null;
        if (Directory.Exists(attachmentsDirectory) && Directory.EnumerateFileSystemEntries(attachmentsDirectory).Any())
        {
            Directory.Move(attachmentsDirectory, safetyPath);
            safety = safetyPath;
        }

        try
        {
            Directory.CreateDirectory(attachmentsDirectory);
            foreach (var (source, name) in files)
            {
                File.Copy(source, Path.Combine(attachmentsDirectory, name), overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                if (Directory.Exists(attachmentsDirectory))
                {
                    Directory.Delete(attachmentsDirectory, recursive: true);
                }

                if (safety is not null)
                {
                    Directory.Move(safety, attachmentsDirectory);
                }
            }
            catch (Exception undo) when (safety is not null && undo is IOException or UnauthorizedAccessException)
            {
                throw new AttachmentsLeftInSafetyException(safety!, ex);
            }

            throw;
        }

        return safety;
    }

    /// <summary>A restore went wrong after the files were swapped: the data from before the restore goes back.</summary>
    private Error PutPreviousDataBack(string safetyCopy, string? attachmentsSafety, Error reported)
    {
        try
        {
            SqliteSetup.ReleaseFileHandles();
            SqliteSetup.DeleteDatabaseFiles(env.DatabasePath);
            File.Copy(safetyCopy, env.DatabasePath);
            if (attachmentsSafety is not null)
            {
                if (Directory.Exists(env.AttachmentsDirectory))
                {
                    Directory.Delete(env.AttachmentsDirectory, recursive: true);
                }

                Directory.Move(attachmentsSafety, env.AttachmentsDirectory);
            }

            return reported;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Putting the previous data back after a failed restore failed too");
            return new Error("backup.restore_manual",
                $"Geri yükleme yarıda kaldı ve önceki veriler otomatik geri konulamadı. Verileriniz şu dosyada güvende: {safetyCopy}. Uygulamayı kapatıp destek ile iletişime geçin; dosyayı silmeyin.");
        }
    }

    private async Task<Result<BackupRunResult>> CreateBackupCoreAsync(BackupTrigger trigger, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var now = time.GetUtcNow().UtcDateTime;
        var backupId = Ids.New();
        var work = Path.Combine(env.TempDirectory, "backup-" + backupId.ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            byte[] kek;
            byte[] salt;
            string folder;
            string? businessName;
            Guid installationId;
            string schema;
            RetentionPolicy retention;
            await using (var db = await factory.CreateDbContextAsync(ct))
            {
                var material = await keys.LoadAsync(db, ct);
                if (material is null)
                {
                    return await BackupKeyStore.ExistsAsync(db, ct) ? BackupErrors.KeyUnreadable : BackupErrors.NoKeyConfigured;
                }

                (kek, salt) = material.Value;
                folder = await BackupFolderAsync(db, ct);
                businessName = await db.BusinessSettings.AsNoTracking().Select(s => s.BusinessName).FirstOrDefaultAsync(ct);
                installationId = Guid.TryParse(await SettingsStore.GetAsync(db, SettingKeys.InstallationId, ct), out var iid) ? iid : Guid.Empty;
                schema = (await db.Database.GetAppliedMigrationsAsync(ct)).LastOrDefault() ?? "none";
                var r = await SettingsStore.GetAsync(db, SettingKeys.BackupRetention, ct);
                retention = r is null ? RetentionPolicy.Default : JsonSerializer.Deserialize<RetentionPolicy>(r) ?? RetentionPolicy.Default;
            }

            var snapshot = Path.Combine(work, BackupArchive.DatabaseEntryName);
            await SqliteSetup.SnapshotAsync(env.DatabasePath, snapshot, ct);
            var missingAttachments = 0;

            // Encrypted attachments (photos, consent scans) travel with the database snapshot.
            var entries = new List<(string EntryName, string SourcePath)> { (BackupArchive.DatabaseEntryName, snapshot) };
            await using (var db = await factory.CreateDbContextAsync(ct))
            {
                var stored = await db.CustomerFiles.AsNoTracking().Where(f => f.DeletedAtUtc == null).Select(f => f.StoredName).ToListAsync(ct);
                var present = stored
                    .Select(name => (AttachmentEntryPrefix + name, Path.Combine(env.AttachmentsDirectory, name)))
                    .Where(x => File.Exists(x.Item2))
                    .ToList();
                entries.AddRange(present);
                missingAttachments = stored.Count - present.Count;
            }

            if (missingAttachments > 0)
            {
                // The backup is still worth having, but it must not look complete: reported to the user and in the log.
                logger.LogWarning("Backup ({Trigger}): {Count} customer file(s) listed in the database are missing on disk.", trigger, missingAttachments);
            }

            var zip = Path.Combine(work, "inner.zip");
            await BackupArchive.WriteAsync(zip, new BackupManifestSeed(backupId, now, env.AppVersion, schema, businessName), entries, ct);

            var fileName = BackupNaming.FileName(now, trigger, backupId, installationId);
            var encrypted = Path.Combine(work, fileName);
            await using (var input = File.OpenRead(zip))
            await using (var output = new FileStream(encrypted, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await BackupCrypto.EncryptAsync(input, output, new BackupHeaderSeed(backupId, now, env.AppVersion, schema, installationId, trigger, salt), kek, ct);
            }

            CryptographicOperations.ZeroMemory(kek);
            var target = new LocalFolderBackupTarget(folder);
            target.CleanupPartialFiles(installationId);
            await target.UploadAsync(encrypted, fileName, null, ct);
            var size = new FileInfo(encrypted).Length;

            var deleted = 0;
            TimeZoneInfo zone;
            await using (var zdb = await factory.CreateDbContextAsync(ct))
            {
                zone = (await zdb.BusinessSettings.AnyAsync(ct)) ? (await BusinessContext.LoadAsync(zdb, ct)).Zone : TimeZoneInfo.Utc;
            }

            if (trigger is BackupTrigger.Manual or BackupTrigger.Scheduled or BackupTrigger.OnExit)
            {
                var records = (await target.ListAsync(ct))
                    .Select(f => (f.Name, Created: BackupNaming.TryParseCreatedAt(f.Name), Trigger: BackupNaming.TryParseTrigger(f.Name)))
                    .Where(x => x.Created is not null && x.Trigger is not null && BackupNaming.BelongsTo(x.Name, installationId))
                    .Select(x => new BackupRecord(x.Name, x.Created!.Value, x.Trigger!.Value))
                    .ToList();
                // The backup just written is never deleted, even when an older one carries the same second.
                foreach (var old in BackupRetention.SelectForDeletion(records, retention, zone).Where(r => r.Name != fileName))
                {
                    await target.DeleteAsync(old.Name, ct);
                    deleted++;
                }
            }

            var cloudNote = await CopyToCloudAsync(encrypted, fileName, trigger, retention, zone, installationId, ct);

            await using (var db = await factory.CreateDbContextAsync(ct))
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await SettingsStore.SetUtcAsync(db, SettingKeys.BackupLastSuccessUtc, now, now, ct);
                await SettingsStore.SetAsync(db, SettingKeys.BackupLastFile, fileName, now, ct);
                await SettingsStore.SetAsync(db, SettingKeys.BackupLastError, string.Empty, now, ct);
                await audit.AppendAsync(db, "backup.created", "Backup", backupId, $"Şifreli yedek oluşturuldu ({trigger}, {size / 1024} KB, {deleted} eski yedek silindi{(missingAttachments > 0 ? $", {missingAttachments} müşteri dosyası diskte bulunamadı" : string.Empty)})", ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }

            return new BackupRunResult(fileName, size, sw.Elapsed, deleted, cloudNote, missingAttachments);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or Microsoft.Data.Sqlite.SqliteException)
        {
            logger.LogError(ex, "Backup failed ({Trigger}).", trigger);
            try
            {
                await using var db = await factory.CreateDbContextAsync(ct);
                await SettingsStore.SetAsync(db, SettingKeys.BackupLastError, $"{time.GetUtcNow().UtcDateTime:O} {ex.GetType().Name}", time.GetUtcNow().UtcDateTime, ct);
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // ignore: reporting the failure must not hide the original error
            }

            return new Error("backup.failed", $"Yedek oluşturulamadı: {(ex is UnauthorizedAccessException ? "klasöre yazma izni yok" : ex is IOException ? "disk veya klasöre erişilemiyor" : "beklenmeyen hata")}.");
        }
        finally
        {
            TryDeleteDirectory(work);
        }
    }

    private async Task<Result<(BackupVerifyResult Result, string ExtractedDb, byte[]? Kek)>> OpenAsync(string backupPath, string? recoveryKey, string work, CancellationToken ct)
    {
        if (!File.Exists(backupPath))
        {
            return Error.NotFound("Yedek dosyası");
        }

        Directory.CreateDirectory(work);
        RecoveryKey? parsedKey = null;
        if (!string.IsNullOrWhiteSpace(recoveryKey))
        {
            var p = RecoveryKey.Parse(recoveryKey);
            if (p.IsFailure)
            {
                return p.Error;
            }

            parsedKey = p.Value;
        }

        (byte[] Kek, byte[] Salt)? stored;
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            stored = await keys.LoadAsync(db, ct);
        }

        byte[]? usedKek = null;
        var damagedHeader = false;
        var zip = Path.Combine(work, "inner.zip");
        Result<BackupHeader> decrypted;
        await using (var input = File.OpenRead(backupPath))
        await using (var output = new FileStream(zip, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            decrypted = await BackupCrypto.DecryptAsync(input, output, header =>
            {
                if (parsedKey is not null)
                {
                    try
                    {
                        usedKek = parsedKey.DeriveKek(Convert.FromBase64String(header.KdfSalt));
                    }
                    catch (Exception ex) when (ex is FormatException or ArgumentException)
                    {
                        // The salt in the header is not readable: the file is damaged, whatever key is typed.
                        damagedHeader = true;
                    }
                }
                else if (stored is { } s && header.KeyId == KeyDerivation.KeyId(s.Kek))
                {
                    usedKek = s.Kek;
                }

                return usedKek;
            }, ct);
        }

        if (damagedHeader)
        {
            return BackupErrors.Corrupted;
        }

        if (decrypted.IsFailure)
        {
            return parsedKey is null && decrypted.Error == BackupErrors.WrongKey
                ? new Error("backup.need_recovery_key", "Bu yedek farklı bir kurtarma anahtarıyla oluşturulmuş. Yedeği açmak için kurtarma anahtarını girin.")
                : decrypted.Error;
        }

        var extractDir = Path.Combine(work, "extracted");
        var manifest = await BackupArchive.ExtractAndVerifyAsync(zip, extractDir, ct);
        if (manifest.IsFailure)
        {
            return manifest.Error;
        }

        var dbFile = Path.Combine(extractDir, BackupArchive.DatabaseEntryName);
        if (!File.Exists(dbFile) || !await SqliteSetup.IntegrityCheckAsync(dbFile, ct))
        {
            return BackupErrors.Corrupted;
        }

        SqliteSetup.ReleaseFileHandles();
        var m = manifest.Value;
        return (new BackupVerifyResult(m.BackupId, m.CreatedAtUtc, m.AppVersion, m.SchemaVersion, new FileInfo(dbFile).Length, m.AttachmentsIncluded), dbFile, usedKek is null ? null : (byte[])usedKek.Clone());
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                SqliteSetup.ReleaseFileHandles();
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Temp leftovers are cleaned up at next start.
        }
    }
}
