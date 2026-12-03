using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vernuko.Application.Services;
using Vernuko.BusinessProfiles;
using Vernuko.Mobile.Services;
using Vernuko.Mobile.Views;
using Vernuko.Presentation;

namespace Vernuko.Mobile.Tests;

/// <summary>A device to draw on: size in points and the notch / home-indicator insets.</summary>
public sealed record Device(string Name, string Word, double Width, double Height, Thickness SafeArea)
{
    public static readonly Device IPhone = new("iphone", "iPhone", 393, 852, new Thickness(0, 59, 0, 34));

    public static readonly Device IPad = new("ipad", "iPad", 1180, 820, new Thickness(0, 24, 0, 20));

    public static readonly Device IPadPortrait = new("ipad-dikey", "iPad", 820, 1180, new Thickness(0, 24, 0, 20));
}

/// <summary>Weekday morning in Istanbul, so the demos have appointments "today" and screenshots are stable.</summary>
public sealed class FixedClock(DateTimeOffset utcNow) : TimeProvider
{
    public static FixedClock BusinessMorning() => new(new DateTimeOffset(2026, 12, 2, 7, 30, 0, TimeSpan.Zero));

    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
}

/// <summary>A clock the test moves forward.</summary>
public sealed class MutableClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>The app on a simulated phone or tablet (headless window), started like the iOS app starts it.</summary>
public sealed class Phone : IAsyncDisposable
{
    private readonly string _folder;

    private Phone(Device device, string label, Window window, RootView root, MobileHost host, string folder)
    {
        Device = device;
        Label = label;
        Window = window;
        Root = root;
        Host = host;
        _folder = folder;
    }

    public Device Device { get; }

    public string Label { get; }

    public Window Window { get; }

    public RootView Root { get; }

    public MobileHost Host { get; }

    public PreviewPlatform Platform => (PreviewPlatform)Host.Platform;

    public RootViewModel Vm => Host.Root;

    public ShellViewModel Shell => Vm.Shell ?? throw new InvalidOperationException("Not signed in.");

    public static string ScreenshotFolder { get; } = Environment.GetEnvironmentVariable("VERNUKO_MOBILE_SCREENS")
        ?? Path.Combine(AppContext.BaseDirectory, "mobile-screens");

    public static async Task<Phone> StartAsync(Device device, BusinessMode? demo, string label,
        Action<PreviewPlatform>? platformSetup = null, Action<Microsoft.Extensions.DependencyInjection.IServiceCollection>? services = null,
        TimeProvider? clock = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), "vernuko-mobile-test", Guid.NewGuid().ToString("N"));
        RootView.SimulatedSafeArea = device.SafeArea;
        var root = new RootView();
        var window = new Window { Width = device.Width, Height = device.Height, Content = root };
        window.Show();
        var platform = new PreviewPlatform(folder, device.Word);
        platformSetup?.Invoke(platform);
        var host = await MobileHost.StartAsync(platform, new MobileStartOptions(demo, clock ?? FixedClock.BusinessMorning()) { ConfigureServices = services });
        root.Attach(host);
        var phone = new Phone(device, label, window, root, host, folder);
        await phone.SettleAsync();
        return phone;
    }

    /// <summary>Lets bindings, layout and pending async work finish.</summary>
    public async Task SettleAsync()
    {
        for (var i = 0; i < 6; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(15);
            await Vm.LastScreenChange;
        }

        Dispatcher.UIThread.RunJobs();
    }

    public async Task LoginDemoAsync(BusinessMode mode)
    {
        var login = Assert.IsType<LoginViewModel>(Vm.Screen);
        login.Username = DemoDataSeeder.DemoUsername;
        login.Password = DemoDataSeeder.DemoPasswordFor(mode);
        await login.LoginCommand.ExecuteAsync(null);
        await SettleAsync();
        Assert.IsType<ShellViewModel>(Vm.Screen);
    }

    public async Task GoAsync(string key, object? parameter = null)
    {
        await Shell.NavigateAsync(key, parameter);
        await SettleAsync();
    }

    public ShellView? ShellView => Root.GetVisualDescendants().OfType<ShellView>().FirstOrDefault();

    /// <summary>Saves what is on screen as a PNG (device points, 2× for review) and returns its path.</summary>
    public string Shot(string name)
    {
        Directory.CreateDirectory(ScreenshotFolder);
        var path = Path.Combine(ScreenshotFolder, $"{Label}-{Device.Name}-{name}.png");
        Dispatcher.UIThread.RunJobs();
        var frame = Window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Nothing rendered.");
        frame.Save(path, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        return path;
    }

    /// <summary>Texts on screen that say a page is missing on the phone.</summary>
    public IReadOnlyList<string> MissingScreens() =>
        Root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text == ViewLocator.MissingText).Select(t => t.Text!).ToList();

    public async ValueTask DisposeAsync()
    {
        Window.Close();
        await Host.DisposeAsync();
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
