using Avalonia.Headless.XUnit;
using Vernuko.BusinessProfiles;
using Vernuko.Mobile.Views;

namespace Vernuko.Mobile.Tests;

/// <summary>
/// Every page in the menu of the three programs on an iPhone and an iPad, signed in to the demo: no binding errors,
/// no missing screen, a screenshot of each for review.
/// </summary>
public class ScreenTests
{
    public static TheoryData<string, string> Programs()
    {
        var data = new TheoryData<string, string>();
        foreach (var mode in new[] { "Randevu", "Stok", "TeknikServis" })
        {
            foreach (var device in new[] { "iphone", "ipad" })
            {
                data.Add(mode, device);
            }
        }

        return data;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Programs))]
    public async Task Every_page_of_the_demo_opens(string program, string deviceName)
    {
        var mode = Enum.Parse<BusinessMode>(program);
        var device = deviceName == "ipad" ? Device.IPad : Device.IPhone;
        var label = mode switch { BusinessMode.Stok => "stok", BusinessMode.TeknikServis => "servis", _ => "randevu" };
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(device, mode, label);
        phone.Shot("00-giris");
        Expect.NoBindingErrors($"{label} {device.Name} giriş");

        await phone.LoginDemoAsync(mode);
        var shell = phone.ShellView ?? throw new InvalidOperationException("No shell on screen.");
        Assert.Equal(device == Device.IPad, shell.IsWide);
        var pages = shell.MenuItems.ToList();
        Assert.NotEmpty(pages);
        var n = 1;
        foreach (var page in pages)
        {
            await phone.GoAsync(page.Key);
            phone.Shot($"{n++:00}-{page.Key}");
            Expect.NoBindingErrors($"{label} {device.Name} {page.Key}");
            Assert.Empty(phone.MissingScreens());
        }

        if (!shell.IsWide)
        {
            shell.IsMoreOpen = true;
            await phone.SettleAsync();
            phone.Shot($"{n:00}-diger");
            Expect.NoBindingErrors($"{label} {device.Name} diğer");
        }
    }
}
