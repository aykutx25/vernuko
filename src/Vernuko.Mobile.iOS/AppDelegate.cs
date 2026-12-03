using System.Reflection;
using Avalonia;
using Avalonia.iOS;
using Foundation;
using Vernuko.Application.Services;

namespace Vernuko.Mobile.iOS;

/// <summary>
/// Starts Vernuko on iPhone/iPad. Launch arguments (Xcode scheme or "xcrun simctl launch … --demo-stok"): --demo,
/// --demo-stok, --demo-servis open a demo; --self-check first runs <see cref="MobileSelfCheck"/> and writes its report
/// to Documents/vernuko-self-check.json (used by CI on the simulator).
/// </summary>
[Register("AppDelegate")]
public partial class AppDelegate : AvaloniaAppDelegate<App>
{
    /// <summary>Written to Documents after a demo signed in with --auto-login (tools/ios-sim-check.sh, tools/ios-store-screens.sh).</summary>
    public const string ReadyFileName = "vernuko-ready.txt";

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        var args = NSProcessInfo.ProcessInfo.Arguments;
        var platform = new IosPlatform();
        var options = MobileStartOptions.FromArguments(args) with
        {
            Licensing = LicensingOptions.FromBuild(Metadata("VernukoLicenseServerUrl"), Metadata("VernukoLicenseKeys")),
            PrivacyPolicyUrl = Uri.TryCreate(Metadata("VernukoPrivacyPolicyUrl"), UriKind.Absolute, out var privacy) && privacy.Scheme == Uri.UriSchemeHttps ? privacy : null,
        };
        var selfCheck = args.Contains("--self-check", StringComparer.OrdinalIgnoreCase);
        App.HostFactory = async () =>
        {
            if (selfCheck)
            {
                var report = await MobileSelfCheck.RunAsync(platform);
                Directory.CreateDirectory(platform.DocumentsRoot);
                await File.WriteAllTextAsync(Path.Combine(platform.DocumentsRoot, MobileSelfCheck.ReportFileName), report.ToJson());
            }

            var host = await MobileHost.StartAsync(platform, options);
            if (options.AutoLogin)
            {
                // Demos only: the signed-in page is open. The screenshot scripts wait for this file instead of a fixed delay.
                Directory.CreateDirectory(platform.DocumentsRoot);
                await File.WriteAllTextAsync(Path.Combine(platform.DocumentsRoot, ReadyFileName), options.StartPage ?? "");
            }

            return host;
        };
        return base.CustomizeAppBuilder(builder).WithInterFont();
    }

    /// <summary>Set by the release build (-p:VernukoLicenseServerUrl=… etc.), as in the Windows app.</summary>
    private static string? Metadata(string key) =>
        typeof(AppDelegate).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;
}
