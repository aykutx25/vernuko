using Avalonia.Headless.XUnit;
using Vernuko.Mobile.Services;

namespace Vernuko.Mobile.Tests;

public class SelfCheckTests
{
    /// <summary>The on-device check (setup, Keychain, backup, restore) passes on plain folders; the iOS CI runs it on the simulator.</summary>
    [AvaloniaFact]
    public async Task The_self_check_passes_with_the_preview_platform()
    {
        var root = Path.Combine(Path.GetTempPath(), "vernuko-selfcheck", Guid.NewGuid().ToString("N"));
        var platform = new PreviewPlatform(root);
        var report = await MobileSelfCheck.RunAsync(platform);
        Assert.True(report.Ok, report.ToJson());
        Assert.Equal(8, report.Steps.Count);
        Assert.Contains(platform.ExcludedFromBackup, p => p.Contains("SelfCheckA", StringComparison.Ordinal));
        Directory.Delete(root, recursive: true);
    }
}
