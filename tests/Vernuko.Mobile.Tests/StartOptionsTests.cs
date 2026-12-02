using Vernuko.BusinessProfiles;

namespace Vernuko.Mobile.Tests;

public class StartOptionsTests
{
    [Fact]
    public void Launch_arguments_choose_the_demo_and_auto_login_only_works_with_a_demo()
    {
        var stok = MobileStartOptions.FromArguments(["/app/Vernuko", "--demo-stok", "--auto-login", "--page=sales"]);
        Assert.Equal(BusinessMode.Stok, stok.Demo);
        Assert.True(stok.AutoLogin);
        Assert.Equal("sales", stok.StartPage);

        // Real data never signs in by itself.
        var real = MobileStartOptions.FromArguments(["/app/Vernuko", "--auto-login", "--page=customers"]);
        Assert.Null(real.Demo);
        Assert.False(real.AutoLogin);
        Assert.Null(real.StartPage);

        Assert.Equal(BusinessMode.TeknikServis, MobileStartOptions.FromArguments(["--demo-servis"]).Demo);
        Assert.Equal(BusinessMode.Randevu, MobileStartOptions.FromArguments(["--demo"]).Demo);
    }
}
