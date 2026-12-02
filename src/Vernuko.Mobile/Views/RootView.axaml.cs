using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vernuko.Mobile.Services;

namespace Vernuko.Mobile.Views;

/// <summary>The app's single view (iOS has no windows): the current screen, the lock screen, dialogs and safe areas.</summary>
public partial class RootView : UserControl
{
    private DispatcherTimer? _work;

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
    }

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
