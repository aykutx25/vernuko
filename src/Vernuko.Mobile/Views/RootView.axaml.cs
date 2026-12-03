using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.Mobile.Services;
using Vernuko.Security;

namespace Vernuko.Mobile.Views;

/// <summary>The app's single view (iOS has no windows): the current screen, the lock screen, dialogs and safe areas.</summary>
public partial class RootView : UserControl
{
    private DispatcherTimer? _work;
    private DispatcherTimer? _idleTimer;
    private IdleLockPolicy? _idle;
    private bool _reportingError;

    public RootView()
    {
        InitializeComponent();
    }

    /// <summary>Screen tests: the notch and home-indicator insets of the simulated device.</summary>
    public static Thickness? SimulatedSafeArea { get; set; }

    public MobileHost? Host { get; private set; }

    public async Task StartAsync(Func<Task<MobileHost>> factory)
    {
        try
        {
            Attach(await factory());
        }
        catch (Exception ex)
        {
            SplashText.Text = "Vernuko açılamadı. Uygulamayı kapatıp yeniden açın; sorun sürerse destek ile iletişime geçin.\n\n" + ex.GetType().Name;
        }
    }

    /// <summary>Shows a started app (tests call this directly).</summary>
    public void Attach(MobileHost host)
    {
        Host = host;
        DataContext = host.Root;
        DialogLayer.DataContext = host.Dialogs;
        host.Dialogs.TopLevel = () => TopLevel.GetTopLevel(this);
        Splash.IsVisible = false;

        // Reminders and the daily backup run while the app is open (iOS stops apps in the background).
        _work = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
        _work.Tick += async (_, _) =>
        {
            try
            {
                await host.RunPeriodicWorkAsync();
            }
            catch (Exception ex)
            {
                host.Services.GetService<ILogger<RootView>>()?.LogError(ex, "Periodic work failed");
            }
        };
        _work.Start();

        // "Otomatik kilit" of the business settings: a phone left on the counter locks itself, as the Windows app does.
        _idle = new IdleLockPolicy(host.Options.Clock ?? TimeProvider.System, TimeSpan.FromMinutes(10));
        AddHandler(PointerPressedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(TextInputEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _idleTimer.Tick += (_, _) => LockIfIdle();
        _idleTimer.Start();
    }

    /// <summary>
    /// Locks the signed-in session when nobody touched the screen for the time set in Ayarlar › İşletme. Runs every
    /// half minute and when the app comes back to the foreground (iOS stops timers while the app is in the background).
    /// </summary>
    public void LockIfIdle()
    {
        if (Host is not { } host || _idle is null)
        {
            return;
        }

        try
        {
            if (host.Root.Shell?.Business is { } business)
            {
                _idle.IdleTimeout = TimeSpan.FromMinutes(business.AutoLockMinutes);
            }

            var session = host.Services.GetRequiredService<UserSession>();
            if (session.IsAuthenticated && !session.IsLocked && _idle.ShouldLock())
            {
                host.Services.GetRequiredService<IAuthService>().Lock();
            }
        }
        catch (ObjectDisposedException)
        {
            // The app is closing.
        }
    }

    /// <summary>
    /// An error no screen caught (called by the app's last-resort handler): logged and told to the user. The app stays
    /// open: what was saved is safe in the database, and closing would lose what is being typed.
    /// </summary>
    public void ReportUnexpected(Exception exception)
    {
        if (Host is not { } host)
        {
            SplashText.Text = "Vernuko açılamadı. Uygulamayı kapatıp yeniden açın; sorun sürerse destek ile iletişime geçin.\n\n" + exception.GetType().Name;
            return;
        }

        try
        {
            host.Services.GetService<ILogger<RootView>>()?.LogError(exception, "Unhandled UI exception");
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        if (_reportingError)
        {
            return;
        }

        // One message at a time: a failing screen can raise the same error on every frame.
        _reportingError = true;
        _ = ShowAsync();

        async Task ShowAsync()
        {
            try
            {
                await host.Dialogs.ShowMessageAsync("Vernuko", "Beklenmeyen bir hata oluştu. Verileriniz kaydedildiği son halde korunuyor; ayrıntılar günlük dosyasına yazıldı.");
            }
            finally
            {
                _reportingError = false;
            }
        }
    }

    /// <summary>A background task failed and nobody waited for it: the log is all that can be done.</summary>
    public void LogUnexpected(Exception exception)
    {
        try
        {
            Host?.Services.GetService<ILogger<RootView>>()?.LogError(exception, "Unobserved background exception");
        }
        catch (ObjectDisposedException)
        {
            // The app is closing.
        }
    }

    private void OnActivity(object? sender, RoutedEventArgs e) => _idle?.RegisterActivity();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        var insets = TopLevel.GetTopLevel(this)?.InsetsManager;
        if (insets is not null)
        {
            insets.SafeAreaChanged += (_, args) => ApplySafeArea(args.SafeAreaPadding);
            ApplySafeArea(insets.SafeAreaPadding);
        }
        else
        {
            ApplySafeArea(SimulatedSafeArea ?? default);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _work?.Stop();
        _idleTimer?.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void ApplySafeArea(Thickness padding)
    {
        if (SimulatedSafeArea is { } simulated)
        {
            padding = simulated;
        }

        Resources["SafeTopHeight"] = padding.Top;
        Resources["SafeBottomHeight"] = padding.Bottom;
        Padding = new Thickness(padding.Left, 0, padding.Right, 0);
    }
}
