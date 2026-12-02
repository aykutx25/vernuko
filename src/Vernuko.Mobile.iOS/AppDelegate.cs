using Avalonia;
using Avalonia.iOS;
using Foundation;

namespace Vernuko.Mobile.iOS;

/// <summary>
/// Starts Vernuko on iPhone/iPad. Launch arguments (Xcode scheme or "xcrun simctl launch … --demo-stok"): --demo,
/// --demo-stok, --demo-servis open a demo; --self-check first runs <see cref="MobileSelfCheck"/> and writes its report
/// to Documents/vernuko-self-check.json (used by CI on the simulator).
/// </summary>
[Register("AppDelegate")]
public partial class AppDelegate : AvaloniaAppDelegate<App>
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        var args = NSProcessInfo.ProcessInfo.Arguments;
        var platform = new IosPlatform();
        var options = MobileStartOptions.FromArguments(args);
        var selfCheck = args.Contains("--self-check", StringComparer.OrdinalIgnoreCase);
        App.HostFactory = async () =>
        {
            if (selfCheck)
            {
                var report = await MobileSelfCheck.RunAsync(platform);
                Directory.CreateDirectory(platform.DocumentsRoot);
                await File.WriteAllTextAsync(Path.Combine(platform.DocumentsRoot, MobileSelfCheck.ReportFileName), report.ToJson());
            }

            return await MobileHost.StartAsync(platform, options);
        };
        return base.CustomizeAppBuilder(builder).WithInterFont();
    }
}
