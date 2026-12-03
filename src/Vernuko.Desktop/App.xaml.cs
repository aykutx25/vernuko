using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vernuko.Application.Services;
using Vernuko.BusinessProfiles;
using Vernuko.Desktop.Services;
using Vernuko.Infrastructure;
using Vernuko.Persistence;
using Vernuko.Presentation;
using Vernuko.Presentation.Common;
using Vernuko.Remote;
using Vernuko.Application.Common;
using Vernuko.Core;

namespace Vernuko.Desktop;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _services;
    private Mutex? _singleInstance;

    public static IServiceProvider Services => ((App)Current)._services ?? throw new InvalidOperationException("Not started.");

    protected override async void OnStartup(StartupEventArgs e)
    {
        UseTurkishCulture();
        base.OnStartup(e);
        // --demo: Vernuko Randevu; --demo-stok / --demo-servis: the other programs, each in its own demo database.
        BusinessMode? demoMode = e.Args.Contains("--demo-stok", StringComparer.OrdinalIgnoreCase) ? BusinessMode.Stok
            : e.Args.Contains("--demo-servis", StringComparer.OrdinalIgnoreCase) ? BusinessMode.TeknikServis
            : e.Args.Contains("--demo", StringComparer.OrdinalIgnoreCase) ? BusinessMode.Randevu
            : null;
        var demo = demoMode is not null;
        var smokeIndex = Array.FindIndex(e.Args, a => a.Equals("--smoke-test", StringComparison.OrdinalIgnoreCase));
        var smoke = smokeIndex >= 0;

        if (!smoke)
        {
            _singleInstance = new Mutex(true, demoMode switch
            {
                BusinessMode.Stok => "Vernuko.Desktop.DemoStok",
                BusinessMode.TeknikServis => "Vernuko.Desktop.DemoServis",
                BusinessMode.Randevu => "Vernuko.Desktop.Demo",
                _ => "Vernuko.Desktop",
            }, out var created);
            if (!created)
            {
                MessageBox.Show("Vernuko zaten açık.", "Vernuko", MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown(0);
                return;
            }
        }

        var env = smoke ? SmokeEnvironment()
            : demoMode == BusinessMode.Stok ? AppEnvironment.CreateDemo("DemoStok")
            : demoMode == BusinessMode.TeknikServis ? AppEnvironment.CreateDemo("DemoServis")
            : AppEnvironment.CreateDefault(demo);
        env.CleanTemp();

        // Faz 7: paired with a main computer → no local data, every call goes to the main computer.
        var endpoint = smoke || demo ? null : RemoteClientStore.Load(env, SecretProtectors.ForCurrentUser(env));
        var isClient = endpoint is not null;
        var pairingUnreadable = !smoke && !demo && endpoint is null && RemoteClientStore.Exists(env);
        _services = BuildServices(env, smoke, demo, endpoint);
        var logger = _services.GetRequiredService<ILogger<App>>();
        ViewModelBase.UseLogger(logger);
        DispatcherUnhandledException += (_, args) =>
        {
            logger.LogError(args.Exception, "Unhandled UI exception");
            if (smoke)
            {
                // The smoke test must report, not block on a dialog nobody can click.
                SmokeTest.RecordUnhandled(args.Exception);
                args.Handled = true;
                return;
            }

            MessageBox.Show("Beklenmeyen bir hata oluştu. Verileriniz kaydedildiği son halde korunuyor; ayrıntılar günlük dosyasına yazıldı.", "Vernuko", MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };

        RootViewModel root;
        try
        {
            if (!isClient)
            {
                try
                {
                    await _services.GetRequiredService<DatabaseInitializer>().InitializeAsync(env.DatabasePath, env.SafetyDirectory, CancellationToken.None);
                }
                catch (Exception ex) when (ex is DatabaseTooNewException or DatabaseMigrationFailedException)
                {
                    logger.LogError(ex, "Database initialisation failed");
                    MessageBox.Show(ex.Message, "Vernuko", MessageBoxButton.OK, MessageBoxImage.Error);
                    Shutdown(1);
                    return;
                }
            }

            if (demo || smoke)
            {
                var seeded = demoMode is BusinessMode.Stok or BusinessMode.TeknikServis
                    ? await _services.GetRequiredService<ModeDemoSeeder>().SeedAsync(demoMode.Value)
                    : await _services.GetRequiredService<DemoDataSeeder>().SeedAsync();
                if (seeded.IsFailure)
                {
                    logger.LogError("Demo seeding failed: {Code}", seeded.Error.Code);
                }

                _services.GetRequiredService<IAuthService>().Logout();
            }

            await _services.GetRequiredService<ILicenseService>().RefreshAsync();
            if (!isClient && !smoke && !demo)
            {
                await _services.GetRequiredService<IMultiComputer>().StartIfEnabledAsync();
            }

            if (smoke)
            {
                var output = smokeIndex + 1 < e.Args.Length ? e.Args[smokeIndex + 1] : Path.Combine(Environment.CurrentDirectory, "smoke-output");
                var code = await SmokeTest.RunAsync(_services, output, CreateSmokeProgramAsync);
                Shutdown(code);
                return;
            }

            root = _services.GetRequiredService<RootViewModel>();
            var window = new MainWindow(root);
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
        }
        catch (Exception ex)
        {
            // Anything else that fails before a window exists: the database file damaged or held by another program,
            // the disk full while the pre-update copy is written… Left to the handler above, the user saw a generic
            // message and then nothing — a process with no window that kept the single-instance lock, so every later
            // start only said "Vernuko zaten açık." until it was ended in Task Manager.
            logger.LogError(ex, "Startup failed");
            if (smoke)
            {
                SmokeTest.RecordUnhandled(ex);
            }
            else
            {
                MessageBox.Show(
                    "Vernuko başlatılamadı.\n\n" + ex.Message + "\n\n"
                    + "Veritabanı dosyası başka bir programca kullanılıyor ya da zarar görmüş olabilir; disk de dolmuş olabilir. Bilgisayarı yeniden başlatıp tekrar deneyin. "
                    + "Sorun sürerse verilerinize dokunmadan destek alın; son çare olarak en son yedeğinizden geri yükleyebilirsiniz.\n\n"
                    + "Veri klasörü: " + env.DataDirectory + "\nGünlük dosyaları: " + env.LogDirectory,
                    "Vernuko", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            Shutdown(1);
            return;
        }

        await root.StartAsync();
        if (pairingUnreadable)
        {
            // Was: straight to "first setup", where staff could create a second business whose records never
            // reach the main computer.
            MessageBox.Show(MainWindow!,
                "Bu bilgisayar bir ana bilgisayara bağlıydı, ancak bağlantı bilgisi okunamadı (Windows hesabının parolası sıfırlanmış ya da veri klasörü başka bir hesaptan kopyalanmış olabilir).\n\n"
                + "Kurulum ekranındaki \"Ana bilgisayara bağlan…\" düğmesiyle yeniden eşleştirin. Burada yeni bir işletme kurarsanız kayıtlar ana bilgisayara ulaşmaz.",
                "Vernuko", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static AppEnvironment SmokeEnvironment() =>
        new(Path.Combine(Path.GetTempPath(), "vernuko-smoke", Guid.NewGuid().ToString("N")), isDemo: true);

    private static ServiceProvider BuildServices(AppEnvironment env, bool smoke, bool demo, RemoteEndpoint? endpoint)
    {
        var services = new ServiceCollection();
        if (smoke)
        {
            // Deterministic check run: business-day morning clock and auto-answered dialogs (nobody is at the keyboard).
            services.AddSingleton<TimeProvider>(SmokeTest.CreateClock());
            services.AddSingleton<IDialogService, SmokeTest.AutoDialogService>();
        }
        else
        {
            services.AddSingleton<IDialogService, WpfDialogService>();
        }

        // Smoke/demo runs never contact the license server.
        services.AddSingleton(smoke || demo ? new LicensingOptions { PublicKeys = BuildSettings.LicenseKeys() } : BuildSettings.Licensing());

        if (endpoint is not null)
        {
            var connection = new RemoteConnection(endpoint);
            services.AddVernukoPlatform(env);
            services.AddVernukoRemoteClient(connection);
            services.AddSingleton<IMultiComputer>(sp => new MultiComputerService(sp, connection, sp.GetRequiredService<ILogger<MultiComputerService>>()));
            services.AddSingleton<ILicenseOnlineService, HostManagedLicenseOnline>();
            services.AddSingleton<CloudFolderLocator>();
        }
        else
        {
            services.AddSingleton<IMultiComputer>(sp => new MultiComputerService(sp, sp.GetRequiredService<ILogger<MultiComputerService>>()));
            services.AddVernuko(env);
        }

        services.AddVernukoPresentation();
        services.AddSingleton<IPlatformServices, WpfPlatformServices>();
        services.AddSingleton<IUpdateService, VelopackUpdateService>();
        return services.BuildServiceProvider();
    }

    /// <summary>The smoke test opens Vernuko Stok and Vernuko Teknik Servis as themselves: own demo database, own shell.</summary>
    private static async Task<ServiceProvider> CreateSmokeProgramAsync(BusinessMode mode)
    {
        var env = SmokeEnvironment();
        var services = BuildServices(env, smoke: true, demo: true, endpoint: null);
        await services.GetRequiredService<DatabaseInitializer>().InitializeAsync(env.DatabasePath, env.SafetyDirectory, CancellationToken.None);
        var seeded = await services.GetRequiredService<ModeDemoSeeder>().SeedAsync(mode);
        if (seeded.IsFailure)
        {
            throw new InvalidOperationException($"{mode} demo data: {seeded.Error}");
        }

        services.GetRequiredService<IAuthService>().Logout();
        await services.GetRequiredService<ILicenseService>().RefreshAsync();
        return services;
    }

    /// <summary>
    /// The interface is Turkish only, so dates, numbers and sorting must be Turkish even on an English Windows:
    /// otherwise the date picker shows and parses "11/25/2026" and bound numbers use "1,234.50". WPF does not follow
    /// the system culture on its own (bindings default to en-US), hence both the thread culture and the default
    /// <see cref="FrameworkElement.Language"/>.
    /// </summary>
    private static void UseTurkishCulture()
    {
        var culture = TurkishText.Culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        var language = XmlLanguage.GetLanguage(culture.IetfLanguageTag);
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(language));
        FrameworkContentElement.LanguageProperty.OverrideMetadata(typeof(System.Windows.Documents.TextElement), new FrameworkPropertyMetadata(language));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Shutdown must never end with an error dialog: data is already committed (WAL, synchronous=FULL).
        try
        {
            _services?.Dispose();
            SqliteSetup.ReleaseFileHandles();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ObjectDisposedException)
        {
        }

        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
