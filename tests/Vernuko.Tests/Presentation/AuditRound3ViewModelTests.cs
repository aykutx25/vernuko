using Vernuko.Application;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.Presentation;
using Vernuko.Presentation.Pages;
using Vernuko.Tests.Support;

namespace Vernuko.Tests.Presentation;

/// <summary>Regression tests for the December 2026 general audit: screens (no WPF/Avalonia).</summary>
public class AuditRound3ViewModelTests
{
    private static async Task<(RootViewModel Root, ShellViewModel Shell)> SignedInAsync(TestApp app)
    {
        await app.SetupBeautyAsync();
        app.Get<IAuthService>().Logout();
        var root = app.Get<RootViewModel>();
        await root.StartAsync();
        var login = Assert.IsType<LoginViewModel>(root.Screen);
        login.Username = TestApp.AdminUser;
        login.Password = TestApp.AdminPassword;
        await login.LoginCommand.ExecuteAsync(null);
        await root.LastScreenChange;
        return (root, Assert.IsType<ShellViewModel>(root.Screen));
    }

    [Fact]
    public async Task Too_many_wrong_passwords_on_the_lock_screen_end_on_the_login_screen_not_on_the_open_page()
    {
        await using var app = await TestApp.CreateAsync();
        var (root, _) = await SignedInAsync(app);
        app.Get<IAuthService>().Lock();
        Assert.NotNull(root.LockScreen);

        for (var i = 0; i < 10 && root.LockScreen is { } screen; i++)
        {
            screen.Password = "yanlis-parola";
            await screen.UnlockCommand.ExecuteAsync(null);
        }

        await root.LastScreenChange;
        Assert.False(app.Get<UserSession>().IsAuthenticated);
        Assert.Null(root.LockScreen);
        var login = Assert.IsType<LoginViewModel>(root.Screen); // was: the lock went away and the customer list stayed on screen
        Assert.Equal("Oturumunuz kapatıldı. Lütfen yeniden giriş yapın.", login.InfoMessage);
    }

    [Fact]
    public async Task Signing_out_and_switching_user_both_show_the_login_screen_once_without_a_notice()
    {
        await using var app = await TestApp.CreateAsync();
        var (root, shell) = await SignedInAsync(app);
        shell.LogoutCommand.Execute(null);
        await root.LastScreenChange;
        var login = Assert.IsType<LoginViewModel>(root.Screen);
        Assert.Null(login.InfoMessage);

        login.Username = TestApp.AdminUser;
        login.Password = TestApp.AdminPassword;
        await login.LoginCommand.ExecuteAsync(null);
        await root.LastScreenChange;
        Assert.IsType<ShellViewModel>(root.Screen);
        app.Get<IAuthService>().Lock();
        root.LockScreen!.SwitchUserCommand.Execute(null);
        await root.LastScreenChange;
        Assert.Null(root.LockScreen);
        Assert.Null(Assert.IsType<LoginViewModel>(root.Screen).InfoMessage);
    }
}
