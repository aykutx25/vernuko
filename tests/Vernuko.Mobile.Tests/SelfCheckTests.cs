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
        Assert.Equal(9, report.Steps.Count);
        Assert.Contains(platform.ExcludedFromBackup, p => p.Contains("SelfCheckA", StringComparison.Ordinal));
        Directory.Delete(root, recursive: true);
    }

    /// <summary>On the device the check also asks the App Store (StoreKit); a store that does not answer fails it.</summary>
    [AvaloniaFact]
    public async Task The_self_check_asks_the_store_and_fails_when_it_does_not_answer()
    {
        var root = Path.Combine(Path.GetTempPath(), "vernuko-selfcheck", Guid.NewGuid().ToString("N"));
        var store = new FakeStore();
        var report = await MobileSelfCheck.RunAsync(new PreviewPlatform(root) { Store = store });
        Assert.True(report.Ok, report.ToJson());
        Assert.Equal(9, report.Steps.Count);
        Assert.True(store.Asked > 0);
        Directory.Delete(root, recursive: true);

        root = Path.Combine(Path.GetTempPath(), "vernuko-selfcheck", Guid.NewGuid().ToString("N"));
        var silent = await MobileSelfCheck.RunAsync(new PreviewPlatform(root) { Store = new FakeStore { Unavailable = "App Store yanıt vermedi." } });
        Assert.False(silent.Ok);
        var failed = Assert.Single(silent.Steps, s => !s.Ok);
        Assert.Contains("StoreKit", failed.Name, StringComparison.Ordinal);
        Assert.Contains("App Store yanıt vermedi.", failed.Error, StringComparison.Ordinal);
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
