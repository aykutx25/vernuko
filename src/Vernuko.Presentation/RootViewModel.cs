using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vernuko.Application.Common;
using Vernuko.Application.Services;
using Vernuko.Backups;
using Vernuko.Presentation.Common;

namespace Vernuko.Presentation;

/// <summary>Top-level state machine: setup wizard → login → main shell, with the lock screen as an overlay.</summary>
public sealed partial class RootViewModel : ViewModelBase
{
    private readonly IServiceProvider _services;
    private readonly IMultiComputer _computer;
    private readonly UserSession _session;
    private readonly IBackupService _backups;

    [ObservableProperty]
    private ViewModelBase? _screen;

    [ObservableProperty]
    private LockViewModel? _lockScreen;

    public RootViewModel(IServiceProvider services, IMultiComputer computer, UserSession session, IBackupService backups)
    {
        _services = services;
        _computer = computer;
        _session = session;
        _backups = backups;
        _computer.SessionEnded += (_, _) => EndSession("Ana bilgisayardaki oturumunuz sona erdi. Lütfen yeniden giriş yapın.");
        _session.Changed += (_, _) => OnSessionChanged();
    }

    private string? _signedOutInfo;

    /// <summary>
    /// The session can end without the shell asking for it: too many wrong passwords on the lock screen, an account
    /// switched off meanwhile, the main computer ending it. The lock goes away with the session, so the signed-in
    /// pages must leave the screen in the same step.
    /// </summary>
    private void OnSessionChanged()
    {
        var endedOnLockScreen = LockScreen is { SwitchingUser: false };
        LockScreen = _session.IsAuthenticated && _session.IsLocked ? CreateLock() : null;
        if (!_session.IsAuthenticated && Screen is ShellViewModel)
        {
            var info = _signedOutInfo ?? (endedOnLockScreen ? "Oturumunuz kapatıldı. Lütfen yeniden giriş yapın." : null);
            RunSafely(() => ShowLoginAsync(info));
        }
    }

    private void EndSession(string info)
    {
        _signedOutInfo = info;
        try
        {
            _session.SignOut();
        }
        finally
        {
            _signedOutInfo = null;
        }

        if (Screen is not LoginViewModel)
        {
            RunSafely(() => ShowLoginAsync(info));
        }
    }

    public ShellViewModel? Shell => Screen as ShellViewModel;

    /// <summary>The window and taskbar name: the program in use (Vernuko Randevu, Vernuko Stok, Vernuko Teknik Servis).</summary>
    public string WindowTitle => Screen switch
    {
        ShellViewModel s => s.ProgramFullName,
        LoginViewModel { ProgramName.Length: > 0 } l => "Vernuko " + l.ProgramName,
        SetupWizardViewModel { ProgramName.Length: > 0 } w => "Vernuko " + w.ProgramName,
        _ => "Vernuko",
    };

    partial void OnScreenChanged(ViewModelBase? oldValue, ViewModelBase? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnScreenPropertyChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += OnScreenPropertyChanged;
        }

        OnPropertyChanged(nameof(WindowTitle));
    }

    private void OnScreenPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ShellViewModel.ProgramFullName) or nameof(LoginViewModel.ProgramName) or null)
        {
            OnPropertyChanged(nameof(WindowTitle));
        }
    }

    /// <summary>The latest event-driven screen change (incl. a scheduled backup it started). Never faults.</summary>
    public Task LastScreenChange { get; private set; } = Task.CompletedTask;

    public async Task StartAsync()
    {
        // A connected computer has no local data: straight to the main computer's login.
        if (_computer.Role != ComputerRole.Client && !await _services.GetRequiredService<SetupService>().IsCompletedAsync())
        {
            var wizard = _services.GetRequiredService<SetupWizardViewModel>();
            wizard.Completed += (_, _) => RunSafely(ShowShellAsync);
            wizard.RestoredFromBackup += (_, _) => RunSafely(() => ShowLoginAsync("Yedek bu bilgisayara yüklendi. Eski bilgisayardaki kullanıcı adı ve parolanızla giriş yapın."));
            Screen = wizard;
            return;
        }

        await ShowLoginAsync();
    }

    public Task ShowLoginAsync() => ShowLoginAsync(null);

    public async Task ShowLoginAsync(string? info)
    {
        var login = _services.GetRequiredService<LoginViewModel>();
        login.LoggedIn += (_, _) => RunSafely(ShowShellAsync);
        login.InfoMessage = info;
        if (Screen is ShellViewModel)
        {
            // Never leave the signed-out pages on screen while the login screen loads (a network call on a connected computer).
            Screen = login;
        }

        await login.LoadAsync();
        login.InfoMessage = info;
        Screen = login;
    }

    public async Task ShowShellAsync()
    {
        var shell = _services.GetRequiredService<ShellViewModel>();
        Screen = shell; // signing out is seen through the session (OnSessionChanged)
        await shell.InitializeAsync();
        await RunScheduledBackupIfDueAsync();
    }

    /// <summary>Automatic reminders (Phase 5): plan and send due messages. Never throws.</summary>
    public async Task RunMessagingAsync()
    {
        if (_computer.Role == ComputerRole.Client)
        {
            return; // the main computer sends reminders
        }

        try
        {
            var messaging = _services.GetRequiredService<IAutoMessagingService>();
            await messaging.PlanRemindersAsync();
            await messaging.DispatchDueAsync();
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "Automatic messaging run failed");
        }
    }

    /// <summary>
    /// With several computers, the calendar on screen is refreshed regularly so bookings made on another computer
    /// appear without navigating (not while an appointment is being edited). Never throws.
    /// </summary>
    public async Task RefreshSharedViewsAsync()
    {
        if (_computer.Role == ComputerRole.Standalone || Shell?.CurrentPage is not Pages.AppointmentsViewModel { IsEditorOpen: false } page || _session.IsLocked)
        {
            return;
        }

        try
        {
            await page.RefreshAsync();
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "Calendar refresh failed");
        }
    }

    /// <summary>
    /// License check-in with the license server (at most every 6 hours; offline is fine), then the license is evaluated
    /// against the clock again: an app left open for days must still notice that the trial, the subscription or the
    /// offline period has ended.
    /// </summary>
    public async Task RunLicenseCheckInAsync()
    {
        try
        {
            await _services.GetRequiredService<ILicenseOnlineService>().AutoRefreshAsync();
            if (Shell is { } shell && _session.IsAuthenticated)
            {
                await shell.RefreshStatusAsync(); // evaluates the license and updates the status bar and the read-only notice
            }
            else
            {
                await _services.GetRequiredService<ILicenseService>().RefreshAsync();
            }
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "License check-in failed");
        }
    }

    /// <summary>Scheduled backups run only while the app is open — Vernuko never pretends to back up a switched-off PC.</summary>
    public async Task RunScheduledBackupIfDueAsync()
    {
        if (_computer.Role == ComputerRole.Client)
        {
            return; // backups run on the main computer
        }

        try
        {
            if (await _backups.IsScheduledBackupDueAsync())
            {
                await _backups.CreateBackupAsync(BackupTrigger.Scheduled);
                if (Shell is { } shell)
                {
                    await shell.RefreshStatusAsync();
                }
            }
        }
        catch (ObjectDisposedException)
        {
            // The app is shutting down while the backup was running; nothing to report.
        }
        catch (Exception ex)
        {
            // A background backup must never take the app down. The failure is stored in the backup status
            // (shown in the status bar) and logged.
            Logger?.LogError(ex, "Scheduled backup failed");
            ErrorMessage = "Zamanlanmış yedekleme yapılamadı.";
        }
    }

    /// <summary>
    /// Runs screen changes started from events (login, logout, setup finished). Event handlers are async void, so an
    /// exception would otherwise crash the process — found when the Windows test run disposed the app mid-way.
    /// </summary>
    private void RunSafely(Func<Task> work) => LastScreenChange = RunSafelyCoreAsync(work);

    private async Task RunSafelyCoreAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (ObjectDisposedException)
        {
            // Shutting down.
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "Screen change failed");
            ErrorMessage = "Beklenmeyen bir hata oluştu. Verileriniz korunuyor; programı yeniden başlatmanız gerekebilir.";
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void DismissError() => ErrorMessage = null;

    public async Task<bool> BackupOnExitAsync()
    {
        if (_computer.Role == ComputerRole.Client)
        {
            return false; // backups run on the main computer; closing a connected PC must not trigger one there
        }

        var status = await _backups.GetStatusAsync();
        if (!status.KeyConfigured || !status.OnExit || !_session.IsAuthenticated)
        {
            return false;
        }

        var r = await _backups.CreateBackupAsync(BackupTrigger.OnExit);
        return r.IsSuccess;
    }

    private LockViewModel CreateLock()
    {
        var vm = _services.GetRequiredService<LockViewModel>();
        vm.Refresh();
        return vm;
    }
}
