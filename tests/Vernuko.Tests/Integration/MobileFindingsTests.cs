using Vernuko.Application.Services;
using Vernuko.Backups;
using Vernuko.Tests.Support;

namespace Vernuko.Tests.Integration;

/// <summary>Problems found while building the iPhone/iPad app (they affect Windows too).</summary>
public class MobileFindingsTests
{
    [Fact]
    public async Task A_backup_taken_in_the_same_second_as_the_previous_one_is_kept()
    {
        // Found on the phone: the daily backup runs right after setup, then "Şimdi yedekle" in the same second. Both
        // names carry the same time, so retention ("keep the newest of the day") could delete the backup just written.
        await using var app = await TestApp.CreateAsync();
        await app.SetupBeautyAsync();
        var backups = app.Get<BackupService>();
        var scheduled = (await backups.CreateBackupAsync(BackupTrigger.Scheduled)).Value;
        var manual = (await backups.CreateBackupAsync(BackupTrigger.Manual)).Value;

        Assert.True(File.Exists(Path.Combine(app.Root, "backups", manual.FileName)), "the backup just made must exist");
        Assert.Equal(manual.FileName, (await backups.GetStatusAsync()).LastFile);
        _ = scheduled;
    }
}
