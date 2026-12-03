namespace Vernuko.Backups;

public sealed record RemoteBackupFile(string Name, long Size, DateTime ModifiedUtc);

public sealed record StorageQuota(long? TotalBytes, long? UsedBytes)
{
    public long? FreeBytes => TotalBytes is { } t && UsedBytes is { } u ? t - u : null;
}

/// <summary>
/// A place where encrypted .vbk files are stored. Implementations: local/USB folder (Phase 1);
/// Google Drive, OneDrive, Dropbox adapters are planned (Phase 4) and are NOT implemented yet.
/// Targets only ever receive already-encrypted files.
/// </summary>
public interface IBackupTarget
{
    string Kind { get; }

    string DisplayName { get; }

    Task<IReadOnlyList<RemoteBackupFile>> ListAsync(CancellationToken ct);

    Task UploadAsync(string localFile, string name, IProgress<long>? progress, CancellationToken ct);

    Task DownloadAsync(string name, string localDestination, CancellationToken ct);

    Task DeleteAsync(string name, CancellationToken ct);

    Task<StorageQuota?> GetQuotaAsync(CancellationToken ct);
}

/// <summary>Local disk, second disk or USB drive folder.</summary>
public sealed class LocalFolderBackupTarget : IBackupTarget
{
    public const string Extension = ".vbk";
    private const string PartialSuffix = ".partial";

    public LocalFolderBackupTarget(string folder)
    {
        Folder = Path.GetFullPath(folder);
    }

    public string Folder { get; }

    public string Kind => "local";

    public string DisplayName => Folder;

    public Task<IReadOnlyList<RemoteBackupFile>> ListAsync(CancellationToken ct)
    {
        if (!Directory.Exists(Folder))
        {
            return Task.FromResult<IReadOnlyList<RemoteBackupFile>>([]);
        }

        IReadOnlyList<RemoteBackupFile> files = new DirectoryInfo(Folder)
            .EnumerateFiles("*" + Extension)
            .Select(f => new RemoteBackupFile(f.Name, f.Length, f.LastWriteTimeUtc))
            .OrderByDescending(f => f.Name, StringComparer.Ordinal)
            .ToList();
        return Task.FromResult(files);
    }

    public async Task UploadAsync(string localFile, string name, IProgress<long>? progress, CancellationToken ct)
    {
        var target = SafePath(name);
        Directory.CreateDirectory(Folder);
        var partial = target + PartialSuffix;
        try
        {
            await using (var src = File.OpenRead(localFile))
            await using (var dst = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 81920, FileOptions.WriteThrough))
            {
                var buffer = new byte[81920];
                long total = 0;
                int n;
                while ((n = await src.ReadAsync(buffer, ct)) > 0)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                    total += n;
                    progress?.Report(total);
                }

                await dst.FlushAsync(ct);
            }

            File.Move(partial, target, overwrite: false);
        }
        finally
        {
            if (File.Exists(partial))
            {
                File.Delete(partial);
            }
        }
    }

    public async Task DownloadAsync(string name, string localDestination, CancellationToken ct)
    {
        await using var src = File.OpenRead(SafePath(name));
        await using var dst = new FileStream(localDestination, FileMode.Create, FileAccess.Write, FileShare.None);
        await src.CopyToAsync(dst, ct);
    }

    public Task DeleteAsync(string name, CancellationToken ct)
    {
        var path = SafePath(name);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public Task<StorageQuota?> GetQuotaAsync(CancellationToken ct)
    {
        try
        {
            var root = Path.GetPathRoot(Folder);
            if (root is null)
            {
                return Task.FromResult<StorageQuota?>(null);
            }

            var drive = new DriveInfo(root);
            return Task.FromResult<StorageQuota?>(new StorageQuota(drive.TotalSize, drive.TotalSize - drive.AvailableFreeSpace));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Task.FromResult<StorageQuota?>(null);
        }
    }

    /// <summary>
    /// Removes leftovers of this installation's interrupted writes. Another installation's file is left alone: in a
    /// folder two branches share (one OneDrive account, a NAS) it may be a backup that is being written right now.
    /// </summary>
    public int CleanupPartialFiles(Guid installationId)
    {
        if (!Directory.Exists(Folder))
        {
            return 0;
        }

        var count = 0;
        foreach (var f in Directory.EnumerateFiles(Folder, "*" + Extension + PartialSuffix))
        {
            if (!BackupNaming.BelongsTo(Path.GetFileName(f)[..^PartialSuffix.Length], installationId))
            {
                continue;
            }

            File.Delete(f);
            count++;
        }

        return count;
    }

    private string SafePath(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains("..", StringComparison.Ordinal)
            || !name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Invalid backup file name.", nameof(name));
        }

        return Path.Combine(Folder, name);
    }
}

public static class BackupNaming
{
    /// <summary>
    /// "vernuko-20261112-091530-manual-1a2b3c4d-9f8e7d6c.vbk" — sortable, no personal data. The fourth part is the
    /// random tail of the (version 7) backup id (its leading characters are a timestamp and would collide within the
    /// same minute); the last part tags the installation, so that clean-up in a folder shared by two branches (one
    /// OneDrive account, a NAS) only ever deletes this installation's own backups.
    /// </summary>
    public static string FileName(DateTime createdAtUtc, BackupTrigger trigger, Guid backupId, Guid installationId) =>
        $"vernuko-{createdAtUtc:yyyyMMdd-HHmmss}-{trigger.ToString().ToLowerInvariant()}-{backupId.ToString("N")[^8..]}-{InstallationTag(installationId)}{LocalFolderBackupTarget.Extension}";

    public static string InstallationTag(Guid installationId) => installationId.ToString("N")[^8..];

    /// <summary>
    /// True only for files tagged with this installation. Untagged files (made before version 0.13) are never
    /// deleted automatically: in a shared folder they may well belong to another branch.
    /// </summary>
    public static bool BelongsTo(string fileName, Guid installationId)
    {
        var parts = Path.GetFileNameWithoutExtension(fileName).Split('-');
        return parts.Length >= 6 && string.Equals(parts[5], InstallationTag(installationId), StringComparison.OrdinalIgnoreCase);
    }

    public static BackupTrigger? TryParseTrigger(string fileName)
    {
        var parts = Path.GetFileNameWithoutExtension(fileName).Split('-');
        return parts.Length >= 5 && Enum.TryParse<BackupTrigger>(parts[3], ignoreCase: true, out var t) ? t : null;
    }

    public static DateTime? TryParseCreatedAt(string fileName)
    {
        var parts = Path.GetFileNameWithoutExtension(fileName).Split('-');
        return parts.Length >= 5 && DateTime.TryParseExact(parts[1] + parts[2], "yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var dt)
            ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
            : null;
    }
}
