using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.BusinessProfiles;
using Vernuko.Presentation.Common;

namespace Vernuko.Presentation;

public sealed partial class LoginViewModel(IAuthService auth, ISettingsService settings, IAppEnvironment env) : ViewModelBase
{
    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _businessName = "Vernuko";

    [ObservableProperty]
    private string _programName = string.Empty;

    public bool IsDemo => env.IsDemo;

    /// <summary>Shown under the login form so the user can see which version is running after an update.</summary>
    public string VersionText => $"Sürüm {env.AppVersion}";

    private BusinessMode _mode = BusinessMode.Randevu;

    public string? DemoHint => env.IsDemo ? $"Demo modu — kullanıcı adı: {DemoDataSeeder.DemoUsername}, parola: {DemoDataSeeder.DemoPasswordFor(_mode)}" : null;

    public event EventHandler? LoggedIn;

    public async Task LoadAsync()
    {
        try
        {
            var info = await settings.GetBusinessInfoAsync();
            BusinessName = info?.BusinessName ?? "Vernuko";
            ProgramName = info is null ? string.Empty : BusinessProfileDefinition.ModeShortName(info.Mode);
            _mode = info?.Mode ?? BusinessMode.Randevu;
            OnPropertyChanged(nameof(DemoHint));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A connected computer whose main computer is off or no longer knows it: the login form must still
            // appear (signing in then explains what is wrong).
            BusinessName = "Vernuko";
        }
    }

    [RelayCommand]
    private Task LoginAsync() => RunAsync(async () =>
    {
        var result = await auth.LoginAsync(Username, Password);
        Password = string.Empty;
        if (Check(result))
        {
            LoggedIn?.Invoke(this, EventArgs.Empty);
        }
    });
}

public sealed partial class LockViewModel(IAuthService auth, UserSession session) : ViewModelBase
{
    [ObservableProperty]
    private string _password = string.Empty;

    public string UserName => session.DisplayName ?? string.Empty;

    /// <summary>The user chose "sign in as someone else": the login screen then needs no explanation.</summary>
    public bool SwitchingUser { get; private set; }

    public void Refresh() => OnPropertyChanged(nameof(UserName));

    [RelayCommand]
    private Task UnlockAsync() => RunAsync(async () =>
    {
        var result = await auth.UnlockAsync(Password);
        Password = string.Empty;
        Check(result);
    });

    [RelayCommand]
    private void SwitchUser()
    {
        SwitchingUser = true;
        auth.Logout();
    }
}
