using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Vernuko.Core;
using Vernuko.Mobile.Views;

namespace Vernuko.Mobile;

public partial class App : Avalonia.Application
{
    /// <summary>Set by the iOS app (or a test) before Avalonia starts: the started services, or null to show the start error.</summary>
    public static Func<Task<MobileHost>>? HostFactory { get; set; }

    public override void Initialize()
    {
        UseTurkishCulture();
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            var root = new RootView();
            single.MainView = root;
            KeepRunning(root);
            if (HostFactory is { } factory)
            {
                _ = root.StartAsync(factory);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// iOS closes an app on any exception nobody caught, in the middle of whatever the user was doing. The screens
    /// catch their own errors; this is the last resort for the ones that slip through (a button's command, a timer):
    /// log it, say so, stay open. Coming back from the background also checks the idle lock at once.
    /// </summary>
    private void KeepRunning(RootView root)
    {
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            e.Handled = true;
            root.ReportUnexpected(e.Exception);
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            e.SetObserved();
            root.LogUnexpected(e.Exception);
        };
        if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activation)
        {
            activation.Activated += (_, _) => root.LockIfIdle();
        }
    }

    /// <summary>Turkish dates, numbers and sorting whatever the device language is (the screens are Turkish only).</summary>
    public static void UseTurkishCulture()
    {
        var culture = TurkishText.Culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
