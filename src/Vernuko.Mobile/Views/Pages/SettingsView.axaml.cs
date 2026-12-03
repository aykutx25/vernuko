using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.ComponentModel;
using Vernuko.Application;
using Vernuko.Application.Services;
using Vernuko.Backups;
using Vernuko.Messaging;
using Vernuko.Mobile.Services;
using Vernuko.Presentation.Common;
using Vernuko.Presentation.Pages;
using Vernuko.Security;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Ayarlar on iPhone/iPad, iOS Settings style: grouped sections; on a phone a tapped section replaces the list (with a
/// back button), on an iPad in landscape the list stays on the left and the open section is on the right. The view
/// model is the Windows app's; what only the phone does (sharing a backup, wording, which sections exist) is here.
/// </summary>
public partial class SettingsView : MobilePage
{
    /// <summary>The list next to the open section on an iPad in landscape.</summary>
    public const double ListWidth = 320;

    public static readonly StyledProperty<string?> SectionProperty = AvaloniaProperty.Register<SettingsView, string?>(nameof(Section));

    public static readonly StyledProperty<string> SectionTitleProperty = AvaloniaProperty.Register<SettingsView, string>(nameof(SectionTitle), string.Empty);

    public static readonly StyledProperty<BackupSummary> BackupProperty = AvaloniaProperty.Register<SettingsView, BackupSummary>(nameof(Backup), BackupSummary.Empty);

    public static readonly StyledProperty<DeviceWords> DeviceProperty = AvaloniaProperty.Register<SettingsView, DeviceWords>(nameof(Device), DeviceWords.IPhone);

    public static readonly StyledProperty<bool> CanOpenCustomersProperty = AvaloniaProperty.Register<SettingsView, bool>(nameof(CanOpenCustomers));

    public static readonly StyledProperty<string?> StatusTextProperty = AvaloniaProperty.Register<SettingsView, string?>(nameof(StatusText));

    public static readonly StyledProperty<bool> StatusIsErrorProperty = AvaloniaProperty.Register<SettingsView, bool>(nameof(StatusIsError));

    public static readonly StyledProperty<bool> HasStatusProperty = AvaloniaProperty.Register<SettingsView, bool>(nameof(HasStatus));

    private SettingsViewModel? _vm;
    private ViewModelBase? _speaker;
    private bool _attached;
    private bool? _layoutWide;

    public SettingsView()
    {
        Groups =
        [
            new SettingsGroup("İŞLETME",
            [
                new SettingsSection("business", "İşletme bilgileri", "IconHome"),
                new SettingsSection("hours", "Çalışma saatleri", "IconClock"),
                new SettingsSection("commission", "Prim kuralları", "IconTag"),
            ]),
            new SettingsGroup("MÜŞTERİ İLETİŞİMİ",
            [
                new SettingsSection("messaging", "Hatırlatma ve mesajlar", "IconChat"),
                new SettingsSection("consent", "Onam formları", "IconClipboard"),
            ]),
            new SettingsGroup("KULLANICILAR",
            [
                new SettingsSection("users", "Kullanıcılar ve roller", "IconUsers"),
                new SettingsSection("account", "Hesabım", "IconUser"),
            ]),
            new SettingsGroup("VERİLER",
            [
                new SettingsSection("backup", "Yedekleme", "IconCloud"),
                new SettingsSection("privacy", "Veriler ve KVKK", "IconShield"),
                new SettingsSection("audit", "Denetim kaydı", "IconSearch"),
            ]),
            new SettingsGroup("HAKKINDA",
            [
                new SettingsSection("license", "Lisans", "IconCrown"),
                new SettingsSection("about", "Uygulama hakkında", "IconHelp"),
            ]),
        ];
        InitializeComponent();
        UpdatePanes();
    }

    public IReadOnlyList<SettingsGroup> Groups { get; }

    public IEnumerable<SettingsSection> Sections => Groups.SelectMany(g => g.Items);

    /// <summary>Integrations and costs as they apply on the phone (no USB disk, no cloud sync folder).</summary>
    public ObservableCollection<IntegrationRow> Integrations { get; } = [];

    /// <summary>The open section's key ("backup"…); null on a phone shows the list.</summary>
    public string? Section
    {
        get => GetValue(SectionProperty);
        set => SetValue(SectionProperty, value);
    }

    public string SectionTitle
    {
        get => GetValue(SectionTitleProperty);
        private set => SetValue(SectionTitleProperty, value);
    }

    public BackupSummary Backup
    {
        get => GetValue(BackupProperty);
        private set => SetValue(BackupProperty, value);
    }

    public DeviceWords Device
    {
        get => GetValue(DeviceProperty);
        private set => SetValue(DeviceProperty, value);
    }

    /// <summary>KVKK requests are handled on the customer card: a shortcut there when the user has the page.</summary>
    public bool CanOpenCustomers
    {
        get => GetValue(CanOpenCustomersProperty);
        private set => SetValue(CanOpenCustomersProperty, value);
    }

    /// <summary>The result of the last action in the open section (the settings view model's or a child's), shown in the fixed header.</summary>
    public string? StatusText
    {
        get => GetValue(StatusTextProperty);
        private set => SetValue(StatusTextProperty, value);
    }

    public bool StatusIsError
    {
        get => GetValue(StatusIsErrorProperty);
        private set => SetValue(StatusIsErrorProperty, value);
    }

    public bool HasStatus
    {
        get => GetValue(HasStatusProperty);
        private set => SetValue(HasStatusProperty, value);
    }

    private IMobilePlatform? Platform => this.FindAncestorOfType<RootView>()?.Host?.Platform;

    /// <summary>The view models whose messages the header shows: the page's and those of the sections with their own view.</summary>
    private IEnumerable<ViewModelBase> Speakers => _vm is { } vm ? [vm, vm.Messaging, vm.CommissionRules, vm.ConsentTemplates, vm.Updates] : [];

    /// <summary>Opens a section as a tap on its row does.</summary>
    public void Open(string key)
    {
        ClearMessages();
        Section = key;
    }

    /// <summary>The newest backup file in the backup folder (the one "Yedeği paylaş" sends), or null.</summary>
    public string? LatestBackupPath()
    {
        var status = _vm?.BackupStatus;
        if (status is null || string.IsNullOrEmpty(status.Folder) || !Directory.Exists(status.Folder))
        {
            return null;
        }

        if (status.LastFile is { Length: > 0 } last && File.Exists(Path.Combine(status.Folder, last)))
        {
            return Path.Combine(status.Folder, last);
        }

        return new DirectoryInfo(status.Folder).EnumerateFiles("*" + LocalFolderBackupTarget.Extension)
            .OrderByDescending(f => BackupNaming.TryParseCreatedAt(f.Name) ?? f.LastWriteTimeUtc)
            .Select(f => f.FullName)
            .FirstOrDefault();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsWideProperty || change.Property == SectionProperty)
        {
            UpdatePanes();
        }

        if (change.Property == SectionProperty)
        {
            DetailScroller.Offset = default;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        if (Platform is { } platform)
        {
            Device = platform.DeviceWord == "iPad" ? DeviceWords.IPad : DeviceWords.IPhone;
        }

        Subscribe(DataContext as SettingsViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        Subscribe(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_attached)
        {
            Subscribe(DataContext as SettingsViewModel);
        }
    }

    /// <summary>The page view model outlives this view (the shell keeps it): listen only while on screen.</summary>
    private void Subscribe(SettingsViewModel? vm)
    {
        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnVmChanged;
            _vm.Messaging.PropertyChanged -= OnVmChanged;
            foreach (var speaker in Speakers)
            {
                speaker.PropertyChanged -= OnMessageChanged;
            }

            _vm.Users.CollectionChanged -= OnListChanged;
            _vm.Backups.CollectionChanged -= OnListChanged;
            _vm.AuditEntries.CollectionChanged -= OnListChanged;
            _vm.CommissionRules.Rules.CollectionChanged -= OnListChanged;
            _vm.ConsentTemplates.Templates.CollectionChanged -= OnListChanged;
            foreach (var day in _vm.Hours)
            {
                day.PropertyChanged -= OnDayChanged;
            }
        }

        _vm = vm;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnVmChanged;
            _vm.Messaging.PropertyChanged += OnVmChanged;
            foreach (var speaker in Speakers)
            {
                speaker.PropertyChanged += OnMessageChanged;
            }

            _vm.Users.CollectionChanged += OnListChanged;
            _vm.Backups.CollectionChanged += OnListChanged;
            _vm.AuditEntries.CollectionChanged += OnListChanged;
            _vm.CommissionRules.Rules.CollectionChanged += OnListChanged;
            _vm.ConsentTemplates.Templates.CollectionChanged += OnListChanged;
            foreach (var day in _vm.Hours)
            {
                day.PropertyChanged += OnDayChanged;
            }

            Refresh();
        }

        _speaker = null;
        UpdateStatus();
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.ShownRecoveryKey) && _vm?.ShownRecoveryKey is not null)
        {
            // A new recovery key is shown at the top of the backup section: bring it into sight.
            DetailScroller.Offset = default;
        }

        // Typing in a field changes one text property; the list's summaries do not depend on most of them.
        if (e.PropertyName is nameof(SettingsViewModel.ErrorMessage) or nameof(SettingsViewModel.InfoMessage) or nameof(SettingsViewModel.HasError)
            or nameof(SettingsViewModel.HasInfo) or nameof(SettingsViewModel.IsBusy) or nameof(SettingsViewModel.CurrentPassword) or nameof(SettingsViewModel.NewPassword)
            or nameof(SettingsViewModel.NewUsername) or nameof(SettingsViewModel.NewUserDisplayName) or nameof(SettingsViewModel.NewUserPassword))
        {
            return;
        }

        Refresh();
    }

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e) => Refresh();

    private void OnMessageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(ViewModelBase.ErrorMessage) or nameof(ViewModelBase.InfoMessage)))
        {
            return;
        }

        if (sender is ViewModelBase speaker && (speaker.HasError || speaker.HasInfo))
        {
            _speaker = speaker;
        }

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var speaker = _speaker is not null && (_speaker.HasError || _speaker.HasInfo) ? _speaker : Speakers.FirstOrDefault(s => s.HasError || s.HasInfo);
        StatusIsError = speaker?.HasError == true;
        StatusText = speaker is null ? null : speaker.HasError ? speaker.ErrorMessage : speaker.InfoMessage;
        HasStatus = speaker is not null;
    }

    private void ClearMessages()
    {
        foreach (var speaker in Speakers)
        {
            speaker.ErrorMessage = null;
            speaker.InfoMessage = null;
        }

        _speaker = null;
        UpdateStatus();
    }

    private void OnDismissStatus(object? sender, RoutedEventArgs e) => ClearMessages();

    private void OnDayChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_vm is not null)
        {
            Sections.First(s => s.Key == "hours").Detail = HoursDetail(_vm.Hours);
        }
    }

    private void Refresh()
    {
        if (_vm is not { } vm)
        {
            return;
        }

        var appointment = vm.Shell?.IsAppointmentMode ?? true;
        var backupDetail = BackupDetail(vm.BackupStatus);
        Set("business", vm.CanManageSettings, vm.BusinessName);
        Set("hours", vm.CanManageSettings, HoursDetail(vm.Hours));
        Set("commission", vm.ShowCommissionRules, CountText(vm.CommissionRules.Rules.Count, "kural", "Kural yok"));
        Set("messaging", vm.ShowMessagingTab, MessagingDetail(vm.Messaging, appointment), appointment ? "Hatırlatma ve mesajlar" : "Mesajlaşma");
        Set("consent", vm.ShowConsentTemplates, CountText(vm.ConsentTemplates.Templates.Count, "form", "Form yok"));
        Set("users", vm.CanManageUsers, CountText(vm.Users.Count, "kullanıcı", string.Empty));
        Set("account", true, vm.Shell?.UserDisplayName);
        Set("backup", vm.IsNotClient, backupDetail.Text, warn: backupDetail.Warn);
        Set("privacy", true, $"Kayıtlar {Device.OnThis}");
        Set("audit", vm.CanViewAudit, vm.AuditEntries.Count > 0 ? $"Son {vm.AuditEntries.Count} işlem" : string.Empty);
        Set("license", true, vm.LicenseText);
        Set("about", true, $"Sürüm {vm.Updates.CurrentVersion}");

        foreach (var group in Groups)
        {
            var shown = group.Items.Where(i => i.IsShown).ToList();
            group.IsShown = shown.Count > 0;
            foreach (var item in group.Items)
            {
                item.ShowSeparator = shown.IndexOf(item) > 0;
            }
        }

        Backup = Summarize(vm);
        CanOpenCustomers = vm.Shell?.HasPage("customers") ?? false;
        RefreshIntegrations(vm);
        if (Section is { } open && Sections.FirstOrDefault(s => s.Key == open) is { IsShown: false })
        {
            Section = null;
        }

        UpdatePanes();
    }

    private void Set(string key, bool shown, string? detail, string? title = null, bool warn = false)
    {
        var section = Sections.First(s => s.Key == key);
        section.IsShown = shown;
        section.Detail = detail;
        section.Warn = warn;
        if (title is not null)
        {
            section.Title = title;
        }
    }

    private void UpdatePanes()
    {
        var wide = IsWide;
        if (wide && Section is null)
        {
            // An iPad never shows an empty right side.
            Section = Sections.FirstOrDefault(s => s.IsShown)?.Key;
            return;
        }

        if (_layoutWide != wide)
        {
            // iPad landscape: list | divider | section. Phone and iPad portrait: one column, list or section.
            _layoutWide = wide;
            Panes.ColumnDefinitions = wide ? new ColumnDefinitions($"{ListWidth.ToString(CultureInfo.InvariantCulture)},1,*") : new ColumnDefinitions("*");
            Grid.SetColumn(PaneDivider, wide ? 1 : 0);
            Grid.SetColumn(DetailPane, wide ? 2 : 0);
            BackBar.IsVisible = !wide;
            DetailTitle.Margin = wide ? new Thickness(28, 20, 28, 12) : new Thickness(16, 2, 16, 10);
            StatusBar.Margin = wide ? new Thickness(28, 0, 28, 12) : new Thickness(16, 0, 16, 10);
            DetailBody.Margin = wide ? new Thickness(28, 2, 28, 24) : new Thickness(16, 2, 16, 24);
            ListBody.Margin = wide ? new Thickness(16, 20, 16, 24) : new Thickness(16, 16, 16, 24);
        }

        ListPane.IsVisible = wide || Section is null;
        DetailPane.IsVisible = wide || Section is not null;
        PaneDivider.IsVisible = wide;
        foreach (var s in Sections)
        {
            s.IsSelected = wide && s.Key == Section;
        }

        SectionTitle = Sections.FirstOrDefault(s => s.Key == Section)?.Title ?? string.Empty;
    }

    private BackupSummary Summarize(SettingsViewModel vm)
    {
        var s = vm.BackupStatus;
        if (s is null)
        {
            return BackupSummary.Empty with { Location = Device.FilesRoot + " › Vernuko" };
        }

        var latest = LatestBackupPath();
        return new BackupSummary(
            s.KeyConfigured,
            s.RecoveryKeyConfirmed,
            s.LastSuccessUtc is { } last ? UtcText(last) : "Henüz yedek yok",
            !s.KeyConfigured ? "—" : s.Schedule switch
            {
                BackupSchedule.Daily => "Her gün",
                BackupSchedule.Weekly => "Haftada bir",
                BackupSchedule.Monthly => "Ayda bir",
                _ => "Kapalı",
            },
            string.IsNullOrEmpty(s.LastError) ? null : "Son otomatik yedekleme denemesi başarısız oldu. \"Şimdi yedekle\" ile yeniden deneyin; sorun sürerse cihazda yer olduğundan emin olun.",
            FilesLocation(s.Folder),
            latest is not null,
            latest is null ? string.Empty : Path.GetFileName(latest));
    }

    /// <summary>"iPhone'umda › Vernuko › Yedekler": where the Files app shows the backup folder.</summary>
    private string FilesLocation(string folder)
    {
        var parts = new List<string> { Device.FilesRoot, "Vernuko" };
        if (Platform is { } platform && !string.IsNullOrEmpty(folder))
        {
            var relative = Path.GetRelativePath(platform.DocumentsRoot, folder);
            if (!relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative) && relative != ".")
            {
                parts.AddRange(relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries));
            }
        }

        return string.Join(" › ", parts);
    }

    private void RefreshIntegrations(SettingsViewModel vm)
    {
        var rows = new List<IntegrationRow>();
        foreach (var row in vm.Integrations)
        {
            if (row.Name.StartsWith("Bulut kopyası", StringComparison.Ordinal))
            {
                // The desktop copies into a OneDrive/Drive sync folder; on the phone the user shares the file instead.
                continue;
            }

            if (row.Name.StartsWith("Yerel şifreli yedek", StringComparison.Ordinal))
            {
                rows.Add(row with { Name = "Şifreli yedek (" + Device.OnThis + ")", Note = $"Yedekler {Device.OnThis}, AES-256 ile şifreli; Dosyalar uygulamasında görünür." });
                rows.Add(new IntegrationRow("iCloud Drive / Google Drive kopyası", "Elle", "Kendi bulut kotanız",
                    "Yedeği siz gönderirsiniz: Ayarlar › Yedekleme › Yedeği paylaş. Vernuko bulut hesabınıza erişmez; dosya şifreli gider.", false));
                continue;
            }

            rows.Add(row.Note.Contains("Ayarlar › Mesajlaşma", StringComparison.Ordinal)
                ? row with { Note = row.Note.Replace("Ayarlar › Mesajlaşma", "Ayarlar › " + Sections.First(s => s.Key == "messaging").Title, StringComparison.Ordinal) }
                : row);
        }

        if (!rows.SequenceEqual(Integrations))
        {
            Integrations.Clear();
            foreach (var row in rows)
            {
                Integrations.Add(row);
            }
        }
    }

    private static (string Text, bool Warn) BackupDetail(BackupStatus? s)
    {
        if (s is null)
        {
            return (string.Empty, false);
        }

        if (!s.KeyConfigured)
        {
            return ("Kapalı — açmanız önerilir", true);
        }

        var failed = !string.IsNullOrEmpty(s.LastError);
        return s.LastSuccessUtc is { } last
            ? ("Son yedek: " + UtcText(last) + (failed ? " · son deneme başarısız" : string.Empty), failed)
            : ("Henüz yedek alınmadı", true);
    }

    private static string HoursDetail(IEnumerable<DayHoursRow> hours)
    {
        var open = hours.Where(h => h.IsWorking).ToList();
        return open.Count == 0 ? "Kapalı" : $"Haftada {open.Count} gün · {open[0].Start}–{open[0].End}";
    }

    private static string MessagingDetail(MessagingSettingsViewModel messaging, bool appointment)
    {
        if (messaging.Current is not { } s)
        {
            return string.Empty;
        }

        if (!appointment)
        {
            return s.MonthlyLimit > 0 ? $"Aylık limit {s.MonthlyLimit} mesaj" : "Kapalı (aylık limit 0)";
        }

        return s.RemindersEnabled ? "Açık · " + (s.ReminderChannel == MessageChannel.Sms ? "SMS" : "WhatsApp") : "Otomatik hatırlatma kapalı";
    }

    private static string CountText(int count, string noun, string none) =>
        count == 0 ? none : string.Create(CultureInfo.CurrentCulture, $"{count} {noun}");

    private static string UtcText(DateTime utc) => (string)SettingsConverters.UtcDateTime.Convert(utc, typeof(string), null, CultureInfo.CurrentCulture)!;

    private void OnOpenSection(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SettingsSection section })
        {
            Open(section.Key);
        }
    }

    private void OnBack(object? sender, RoutedEventArgs e)
    {
        ClearMessages();
        Section = null;
        ListScroller.Offset = default;
    }

    /// <summary>"Yedeği paylaş": the newest backup to the share sheet (Files › iCloud Drive, Google Drive, AirDrop…).</summary>
    private async void OnShareLatest(object? sender, RoutedEventArgs e) => await ShareAsync(LatestBackupPath());

    private async void OnShareSelected(object? sender, RoutedEventArgs e)
    {
        if (_vm is { SelectedBackup: { } selected, BackupStatus: { } status })
        {
            await ShareAsync(Path.Combine(status.Folder, selected.FileName));
        }
    }

    private async Task ShareAsync(string? path)
    {
        if (_vm is not { } vm)
        {
            return;
        }

        ClearMessages();
        if (path is null || !File.Exists(path))
        {
            vm.ErrorMessage = "Paylaşılacak yedek yok. Önce \"Şimdi yedekle\" ile bir yedek alın.";
            return;
        }

        if (Platform is not { } platform)
        {
            return;
        }

        try
        {
            if (!await platform.ShareFileAsync(path, "Vernuko yedeği"))
            {
                vm.ErrorMessage = "Paylaşım ekranı açılamadı. Yedeği Dosyalar uygulamasından da gönderebilirsiniz: " + Backup.Location + ".";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            vm.ErrorMessage = "Yedek paylaşılamadı. Yedeği Dosyalar uygulamasından da gönderebilirsiniz: " + Backup.Location + ".";
        }
    }

    private async void OnToggleUser(object? sender, RoutedEventArgs e)
    {
        if (_vm is { } vm && sender is Control { DataContext: UserSummary user })
        {
            await vm.ToggleUserActiveCommand.ExecuteAsync(user);
            vm.SelectedUser = vm.Users.FirstOrDefault(u => u.Id == user.Id);
        }
    }

    private async void OnUserRoleChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_vm is { } vm && sender is ComboBox { DataContext: UserSummary user, SelectedItem: Option<SystemRole> role } box && role.Value != user.Role)
        {
            await vm.ChangeUserRoleCommand.ExecuteAsync(new object[] { user, role });
            var saved = vm.Users.FirstOrDefault(u => u.Id == user.Id);
            vm.SelectedUser = saved;
            if (saved is not null && saved.Role != role.Value && ReferenceEquals(box.DataContext, saved))
            {
                // Refused (read-only license, the last owner…): the box goes back to the role the account really has.
                box.SetCurrentValue(SelectingItemsControl.SelectedValueProperty, saved.Role);
            }
        }
    }

    /// <summary>The components' notices are read from the app itself the first time they are asked for.</summary>
    private void OnToggleNotices(object? sender, RoutedEventArgs e)
    {
        if (!NoticesBox.IsVisible && string.IsNullOrEmpty(NoticesText.Text))
        {
            NoticesText.Text = ComponentNotices.Load();
        }

        NoticesBox.IsVisible = !NoticesBox.IsVisible;
        NoticesButton.Content = NoticesBox.IsVisible ? "Bileşen bildirimlerini gizle" : "Bileşen bildirimlerini göster";
    }

    private async void OnGoToCustomers(object? sender, RoutedEventArgs e)
    {
        if (_vm?.Shell is { } shell && shell.HasPage("customers"))
        {
            await shell.NavigateAsync("customers");
        }
    }
}

/// <summary>One row of the settings list.</summary>
public sealed partial class SettingsSection(string key, string title, string icon) : ObservableObject
{
    [ObservableProperty]
    private string _title = title;

    [ObservableProperty]
    private string? _detail;

    [ObservableProperty]
    private bool _warn;

    [ObservableProperty]
    private bool _isShown;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _showSeparator;

    public string Key { get; } = key;

    /// <summary>Resource key of the line icon ("IconCloud").</summary>
    public string Icon { get; } = icon;
}

/// <summary>A titled group of rows (one rounded card).</summary>
public sealed partial class SettingsGroup(string title, IReadOnlyList<SettingsSection> items) : ObservableObject
{
    [ObservableProperty]
    private bool _isShown;

    public string Title { get; } = title;

    public IReadOnlyList<SettingsSection> Items { get; } = items;
}

/// <summary>The backup status as the backup section shows it (never null, ready-made texts).</summary>
public sealed record BackupSummary(
    bool KeyConfigured,
    bool RecoveryKeyConfirmed,
    string LastBackupText,
    string ScheduleText,
    string? Problem,
    string Location,
    bool CanShare,
    string LatestFileName)
{
    public static readonly BackupSummary Empty = new(false, false, "—", "—", null, "Vernuko", false, string.Empty);

    public bool HasProblem => Problem is not null;

    public string RecoveryKeyText => !KeyConfigured ? "—" : RecoveryKeyConfirmed ? "Doğrulandı" : "Doğrulanmadı";

    public bool RecoveryKeyNeedsCheck => KeyConfigured && !RecoveryKeyConfirmed;
}

/// <summary>Turkish words for the device: "bu iPhone'da" / "bu iPad'de" (suffixes follow the pronunciation).</summary>
public sealed record DeviceWords(string Name, string OnThis, string Of, string FilesRoot, string Away)
{
    public static readonly DeviceWords IPhone = new("iPhone", "bu iPhone'da", "iPhone'un", "iPhone'umda", "telefondan");

    public static readonly DeviceWords IPad = new("iPad", "bu iPad'de", "iPad'in", "iPad'imde", "tabletten");
}

/// <summary>Small converters of the settings screens.</summary>
public static class SettingsConverters
{
    /// <summary>UTC → "02.12.2026 10:30" in business time, as the other screens show it.</summary>
    public static readonly IValueConverter UtcDateTime = new FuncValueConverter<DateTime?, string>(utc =>
        utc is { } value ? (string)Converters.Date.Convert(value, typeof(string), "utc-datetime", CultureInfo.CurrentCulture)! : string.Empty);

    /// <summary>Why a backup was taken, in Turkish.</summary>
    public static readonly IValueConverter Trigger = new FuncValueConverter<BackupTrigger?, string>(trigger => trigger switch
    {
        BackupTrigger.Manual => "Elle alındı",
        BackupTrigger.Scheduled => "Otomatik",
        BackupTrigger.OnExit => "Kapanışta",
        BackupTrigger.PreUpdate => "Güncelleme öncesi",
        BackupTrigger.PreRestore => "Geri yükleme öncesi",
        BackupTrigger.PreMigration => "Veritabanı güncellemesi öncesi",
        _ => "Yedek",
    });

    /// <summary>Bytes → "350 KB", "1,2 MB".</summary>
    public static readonly IValueConverter FileSize = new FuncValueConverter<long, string>(bytes => bytes switch
    {
        < 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{Math.Max(1, bytes / 1024):N0} KB"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024d * 1024d):N1} MB"),
    });
}
