using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            if (HostFactory is { } factory)
            {
                _ = root.StartAsync(factory);
            }
        }

        base.OnFrameworkInitializationCompleted();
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
