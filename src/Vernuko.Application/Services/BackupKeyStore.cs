using System.Security.Cryptography;
using Vernuko.Application.Common;
using Vernuko.Backups;
using Vernuko.Persistence;

namespace Vernuko.Application.Services;

/// <summary>
/// Stores the backup key-encryption key (derived from the recovery key) protected by the OS secret store.
/// The recovery key itself is never stored.
/// </summary>
public sealed class BackupKeyStore(ISecretProtector protector, AttachmentKeyStore attachmentKeys)
{
    public async Task<string> InitializeAsync(VernukoDbContext db, DateTime nowUtc, CancellationToken ct)
    {
        var recovery = RecoveryKey.Generate();
        var salt = RandomNumberGenerator.GetBytes(16);
        var kek = recovery.DeriveKek(salt);
        // Before the salt is replaced: the attachment key may still be wrapped for the previous recovery key.
        await attachmentKeys.RewrapAsync(db, kek, await SettingsStore.GetAsync(db, SettingKeys.BackupKdfSalt, ct), nowUtc, ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupKdfSalt, Convert.ToBase64String(salt), nowUtc, ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupProtectedKek, Convert.ToBase64String(protector.Protect(kek)), nowUtc, ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupKeyId, KeyDerivation.KeyId(kek), nowUtc, ct);
        await SettingsStore.SetAsync(db, SettingKeys.BackupRecoveryKeyConfirmed, "false", nowUtc, ct);
        CryptographicOperations.ZeroMemory(kek);
        return recovery.ToString();
    }

    /// <summary>True when a backup key was created (whether or not this account can open it).</summary>
    public static async Task<bool> ExistsAsync(VernukoDbContext db, CancellationToken ct) =>
        await SettingsStore.GetAsync(db, SettingKeys.BackupKdfSalt, ct) is not null && await SettingsStore.GetAsync(db, SettingKeys.BackupProtectedKek, ct) is not null;

    /// <summary>
    /// The OS-protected copy cannot be opened (account password reset, data moved to another account or device) and
    /// the user typed the recovery key: when it is the current one, the key is protected for this account again.
    /// </summary>
    /// <returns>The key-encryption key, or null when the typed key is not the current recovery key.</returns>
    public async Task<byte[]?> ReopenAsync(VernukoDbContext db, RecoveryKey typed, DateTime nowUtc, CancellationToken ct)
    {
        var salt = await SettingsStore.GetAsync(db, SettingKeys.BackupKdfSalt, ct);
        var keyId = await SettingsStore.GetAsync(db, SettingKeys.BackupKeyId, ct);
        if (salt is null || keyId is null)
        {
            return null;
        }

        var kek = typed.DeriveKek(Convert.FromBase64String(salt));
        if (!CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(KeyDerivation.KeyId(kek)), System.Text.Encoding.ASCII.GetBytes(keyId)))
        {
            CryptographicOperations.ZeroMemory(kek);
            return null;
        }

        await SettingsStore.SetAsync(db, SettingKeys.BackupProtectedKek, Convert.ToBase64String(protector.Protect(kek)), nowUtc, ct);
        return kek;
    }

    public async Task<(byte[] Kek, byte[] Salt)?> LoadAsync(VernukoDbContext db, CancellationToken ct)
    {
        var salt = await SettingsStore.GetAsync(db, SettingKeys.BackupKdfSalt, ct);
        var protectedKek = await SettingsStore.GetAsync(db, SettingKeys.BackupProtectedKek, ct);
        if (salt is null || protectedKek is null)
        {
            return null;
        }

        try
        {
            return (protector.Unprotect(Convert.FromBase64String(protectedKek)), Convert.FromBase64String(salt));
        }
        catch (CryptographicException)
        {
            // e.g. database restored on another Windows account/PC: DPAPI cannot unprotect; the recovery key is needed.
            return null;
        }
    }
}
