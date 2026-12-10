using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vernuko.Application;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.BusinessProfiles;
using Vernuko.Infrastructure;
using Vernuko.Licensing;
using Vernuko.Mobile.Services;
using Vernuko.Persistence;
using Vernuko.Presentation;
using Vernuko.Presentation.Common;

namespace Vernuko.Mobile;

/// <summary>How the app starts: real data, or one of the three demos (its own database, like the Windows app's --demo).</summary>
public sealed record MobileStartOptions(BusinessMode? Demo = null, TimeProvider? Clock = null, string? DataFolder = null)
{
    public bool IsDemo => Demo is not null;

    /// <summary>
    /// A license server and its keys. The App Store build has none: there the App Store subscription is the license
    /// and no server is asked. Tests and a build made for license keys set it.
    /// </summary>
    public LicensingOptions? Licensing { get; init; }

    /// <summary>The privacy policy linked next to the subscription (required by the App Store); from the build.</summary>
    public Uri? PrivacyPolicyUrl { get; init; }

    /// <summary>
    /// Days of the app's own trial. Null (real use): none — on iPhone/iPad the free trial is the App Store's
    /// introductory offer of the subscription. Demos (launch arguments only) and the self-check run without limits.
    /// </summary>
    public int? AppTrialDays { get; init; }

    /// <summary>Tests: replace services after the app's own (a fake license server, for example).</summary>
    public Action<IServiceCollection>? ConfigureServices { get; init; }

    /// <summary>Demos only (CI screenshots on the simulator): sign in with the demo account and open <see cref="StartPage"/>.</summary>
    public bool AutoLogin { get; init; }

    /// <summary>Menu key of the page to open after <see cref="AutoLogin"/> ("sales", "servicetickets"…).</summary>
    public string? StartPage { get; init; }

    /// <summary>
    /// Launch arguments of the iOS app (Xcode scheme or "simctl launch"): --demo, --demo-stok, --demo-servis;
    /// with a demo also --auto-login and --page=KEY.
    /// </summary>
    public static MobileStartOptions FromArguments(IReadOnlyCollection<string> args)
    {
        BusinessMode? demo = args.Contains("--demo-stok", StringComparer.OrdinalIgnoreCase) ? BusinessMode.Stok
            : args.Contains("--demo-servis", StringComparer.OrdinalIgnoreCase) ? BusinessMode.TeknikServis
            : args.Contains("--demo", StringComparer.OrdinalIgnoreCase) ? BusinessMode.Randevu
            : null;
        var page = args.FirstOrDefault(a => a.StartsWith("--page=", StringComparison.OrdinalIgnoreCase))?["--page=".Length..];
        return new MobileStartOptions(demo)
        {
            AutoLogin = demo is not null && args.Contains("--auto-login", StringComparer.OrdinalIgnoreCase),
            StartPage = demo is null ? null : page,
        };
    }
}

/// <summary>
/// The iPhone/iPad app's services: the same application and view models as the Windows app, on this device's own
/// database (offline, nothing on a Vernuko server), with the phone's dialogs, files and Keychain.
/// </summary>
public sealed class MobileHost : IAsyncDisposable
{
    /// <summary>The free trial of the App Store subscription (an introductory offer set in App Store Connect).</summary>
    public const int AppStoreFreeTrialDays = 7;

    private MobileHost(ServiceProvider services, AppEnvironment environment, IMobilePlatform platform, MobileStartOptions options)
    {
        Services = services;
        Environment = environment;
        Platform = platform;
        Options = options;
    }

    public ServiceProvider Services { get; }

    public AppEnvironment Environment { get; }

    public IMobilePlatform Platform { get; }

    public MobileStartOptions Options { get; }

    public RootViewModel Root => Services.GetRequiredService<RootViewModel>();

    public MobileDialogService Dialogs => Services.GetRequiredService<MobileDialogService>();

    public static AppEnvironment CreateEnvironment(IMobilePlatform platform, MobileStartOptions options)
    {
        var folder = options.DataFolder ?? options.Demo switch
        {
            BusinessMode.Stok => "DemoStok",
            BusinessMode.TeknikServis => "DemoServis",
            BusinessMode.Randevu => "Demo",
            _ => "Data",
        };
        var backups = Path.Combine(platform.DocumentsRoot, options.DataFolder is not null ? options.DataFolder + " yedekleri" : options.IsDemo ? "Demo yedekleri" : "Yedekler");
        return new AppEnvironment(Path.Combine(platform.DataRoot, AppIdentity.DataFolderName, folder), options.IsDemo, backups) { BackupFolderIsFixed = true };
    }

    public static ServiceProvider BuildServices(IMobilePlatform platform, AppEnvironment env, MobileStartOptions options)
    {
        var services = new ServiceCollection();
        if (options.Clock is not null)
        {
            services.AddSingleton(options.Clock);
        }

        // Demos never contact a license server. No trial of the app's own: the App Store's free trial instead.
        var licensing = options.Licensing;
        services.AddSingleton(new LicensingOptions
        {
            PublicKeys = licensing?.PublicKeys ?? new Dictionary<string, byte[]>(),
            // Off unless the build was given a server and trusts a key of it (the App Store build is given neither).
            ServerUrl = options.IsDemo || licensing is not { PublicKeys.Count: > 0 } ? null : licensing.ServerUrl,
            Product = licensing?.Product,
            TrialDays = options.AppTrialDays ?? (options.IsDemo ? LicenseEvaluator.TrialDays : 0),
        });
        services.AddSingleton(options);
        services.AddVernuko(env);
        // The phone's own key storage and id replace the Windows ones registered above.
        services.AddSingleton(platform.CreateSecretProtector(env.DataDirectory));
        services.AddSingleton(platform.CreateDeviceIdentity());
        services.AddSingleton(platform);
        services.AddSingleton<MobileDialogService>();
        services.AddSingleton<IDialogService>(sp => sp.GetRequiredService<MobileDialogService>());
        services.AddSingleton<IPlatformServices, MobilePlatformServices>();
        services.AddSingleton<IUpdateService>(new AppStoreUpdateService(env.AppVersion));
        services.AddVernukoPresentation();
        services.AddTransient<Store.AppStoreLicensing>();
        services.AddSingleton<Store.AppStoreSubscription>();
        options.ConfigureServices?.Invoke(services);
        return services.BuildServiceProvider();
    }

    /// <summary>Opens (or creates) the database, fills a demo and leaves the app at the setup wizard or the login.</summary>
    public static async Task<MobileHost> StartAsync(IMobilePlatform platform, MobileStartOptions options, CancellationToken ct = default)
    {
        var env = CreateEnvironment(platform, options);
        env.CleanTemp();
        var services = BuildServices(platform, env, options);
        var host = new MobileHost(services, env, platform, options);
        ViewModelBase.UseLogger(services.GetRequiredService<ILogger<MobileHost>>());

        await services.GetRequiredService<DatabaseInitializer>().InitializeAsync(env.DatabasePath, env.SafetyDirectory, ct);
        try
        {
            platform.ExcludeFromDeviceBackup(env.DataDirectory);
        }
        catch (IOException ex)
        {
            services.GetRequiredService<ILogger<MobileHost>>().LogWarning(ex, "Data folder could not be excluded from the device backup");
        }

        if (options.Demo is { } demo)
        {
            var seeded = demo == BusinessMode.Randevu
                ? await services.GetRequiredService<DemoDataSeeder>().SeedAsync(ct)
                : await services.GetRequiredService<ModeDemoSeeder>().SeedAsync(demo, ct);
            if (seeded.IsFailure)
            {
                services.GetRequiredService<ILogger<MobileHost>>().LogError("Demo seeding failed: {Code}", seeded.Error.Code);
            }

            services.GetRequiredService<IAuthService>().Logout();
        }

        await services.GetRequiredService<ILicenseService>().RefreshAsync(ct);
        // The App Store is asked from the start, without holding the first screen back: until it answers, what it
        // said last time is in force. It listens from now on, so a renewal that arrives right after launch counts.
        var subscription = services.GetRequiredService<Store.AppStoreSubscription>();
        subscription.Changed += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => _ = host.ShowLicenseStatusAsync());
        _ = subscription.RefreshQuietlyAsync();
        await host.Root.StartAsync();
        if (options is { Demo: { } mode, AutoLogin: true } && host.Root.Screen is LoginViewModel login)
        {
            login.Username = DemoDataSeeder.DemoUsername;
            login.Password = DemoDataSeeder.DemoPasswordFor(mode);
            await login.LoginCommand.ExecuteAsync(null);
            await host.Root.LastScreenChange;
            if (options.StartPage is { } page && host.Root.Shell is { } shell)
            {
                await shell.NavigateAsync(page);
            }
        }

        return host;
    }

    /// <summary>While the app is open: due reminders and the scheduled backup (iOS does not run apps in the background).</summary>
    public async Task RunPeriodicWorkAsync()
    {
        await Root.RunMessagingAsync();
        await Root.RunScheduledBackupIfDueAsync();
        await Root.RunLicenseCheckInAsync();
        // A period that ended, or a renewal StoreKit did not announce: the App Store is asked again while the app is open.
        await Services.GetRequiredService<Store.AppStoreSubscription>().RefreshQuietlyAsync();
    }

    /// <summary>The read-only notice and the status lines follow what the App Store just said.</summary>
    private async Task ShowLicenseStatusAsync()
    {
        try
        {
            if (Root.Shell is { } shell)
            {
                await shell.RefreshStatusAsync();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The app is closing (its services are gone), or the status could not be read: the next check shows it.
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        SqliteSetup.ReleaseFileHandles();
    }
}
