using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Müşteriler on the phone and the tablet (all three programs). The Windows app's tabs of the customer card become
/// rows that open a section (iOS drill-down); "Geri" goes back one step: section → card → list.
/// </summary>
public partial class CustomersView : MobilePage
{
    /// <summary>The open section of the card: "" (the card itself), history, packages, account, records, notes, privacy.</summary>
    public static readonly StyledProperty<string> SectionProperty = AvaloniaProperty.Register<CustomersView, string>(nameof(Section), string.Empty);

    public static readonly StyledProperty<bool> HasDetailProperty = AvaloniaProperty.Register<CustomersView, bool>(nameof(HasDetail));

    public static readonly StyledProperty<bool> ShowEmptyProperty = AvaloniaProperty.Register<CustomersView, bool>(nameof(ShowEmpty));

    public static readonly StyledProperty<bool> ShowCardProperty = AvaloniaProperty.Register<CustomersView, bool>(nameof(ShowCard));

    public static readonly StyledProperty<bool> InSectionProperty = AvaloniaProperty.Register<CustomersView, bool>(nameof(InSection));

    public static readonly StyledProperty<bool> ShowBarProperty = AvaloniaProperty.Register<CustomersView, bool>(nameof(ShowBar));

    public static readonly StyledProperty<string> BarTitleProperty = AvaloniaProperty.Register<CustomersView, string>(nameof(BarTitle), string.Empty);

    public static readonly StyledProperty<string> SectionTitleProperty = AvaloniaProperty.Register<CustomersView, string>(nameof(SectionTitle), string.Empty);

    public static readonly StyledProperty<string> CustomerNameProperty = AvaloniaProperty.Register<CustomersView, string>(nameof(CustomerName), string.Empty);

    public static readonly StyledProperty<bool> IsArchivedProperty = AvaloniaProperty.Register<CustomersView, bool>(nameof(IsArchived));

    private const double ListWidth = 340;

    private static readonly Dictionary<string, string> SectionTitles = new()
    {
        ["history"] = "Randevu geçmişi",
        ["packages"] = "Paketler",
        ["account"] = "Hesap hareketleri",
        ["records"] = "Onam ve dosyalar",
        ["notes"] = "Gizli notlar",
        ["privacy"] = "Kişisel veriler",
    };

    private readonly DispatcherTimer _infoTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private readonly DispatcherTimer _errorTimer = new() { Interval = TimeSpan.FromSeconds(12) };
    private CustomersViewModel? _vm;
    private Guid? _shownCustomer;

    public CustomersView()
    {
        InitializeComponent();
        _infoTimer.Tick += (_, _) => Clear(info: true);
        _errorTimer.Tick += (_, _) => Clear(info: false);
        ApplyLayout();
        Update();
    }

    public string Section
    {
        get => GetValue(SectionProperty);
        set => SetValue(SectionProperty, value);
    }

    /// <summary>A card or the form is open (on the phone it replaces the list).</summary>
    public bool HasDetail
    {
        get => GetValue(HasDetailProperty);
        set => SetValue(HasDetailProperty, value);
    }

    public bool ShowEmpty
    {
        get => GetValue(ShowEmptyProperty);
        set => SetValue(ShowEmptyProperty, value);
    }

    public bool ShowCard
    {
        get => GetValue(ShowCardProperty);
        set => SetValue(ShowCardProperty, value);
    }

    public bool InSection
    {
        get => GetValue(InSectionProperty);
        set => SetValue(InSectionProperty, value);
    }

    public bool ShowBar
    {
        get => GetValue(ShowBarProperty);
        set => SetValue(ShowBarProperty, value);
    }

    public string BarTitle
    {
        get => GetValue(BarTitleProperty);
        set => SetValue(BarTitleProperty, value);
    }

    public string SectionTitle
    {
        get => GetValue(SectionTitleProperty);
        set => SetValue(SectionTitleProperty, value);
    }

    public string CustomerName
    {
        get => GetValue(CustomerNameProperty);
        set => SetValue(CustomerNameProperty, value);
    }

    public bool IsArchived
    {
        get => GetValue(IsArchivedProperty);
        set => SetValue(IsArchivedProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsWideProperty)
        {
            ApplyLayout();
            Update();
        }
        else if (change.Property == SectionProperty)
        {
            DetailScroll.Offset = default;
            Update();
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Watch(DataContext as CustomersViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(DataContext as CustomersViewModel);
    }

    /// <summary>The view model outlives this view (the shell keeps pages): never leave a handler on it.</summary>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch(null);
        _infoTimer.Stop();
        _errorTimer.Stop();
    }

    private void Watch(CustomersViewModel? vm)
    {
        if (ReferenceEquals(vm, _vm))
        {
            return;
        }

        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnViewModelChanged;
        }

        _vm = vm;
        _shownCustomer = vm?.Details?.Id;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnViewModelChanged;
        }

        Update();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_vm is null)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(CustomersViewModel.InfoMessage):
                Restart(_infoTimer, _vm.HasInfo);
                break;
            case nameof(CustomersViewModel.ErrorMessage):
                Restart(_errorTimer, _vm.HasError);
                break;
            case nameof(CustomersViewModel.Details):
                if (_vm.Details?.Id != _shownCustomer)
                {
                    // Another customer: their card from the top (a "kaydedildi" message comes after this).
                    _shownCustomer = _vm.Details?.Id;
                    _vm.InfoMessage = null;
                    Section = string.Empty;
                    DetailScroll.Offset = default;
                }

                Update();
                break;
            case nameof(CustomersViewModel.IsEditing):
                Section = string.Empty;
                DetailScroll.Offset = default;
                Update();
                break;
            case nameof(CustomersViewModel.IsNew):
            case nameof(CustomersViewModel.HasSelection):
                Update();
                break;
        }
    }

    private static void Restart(DispatcherTimer timer, bool on)
    {
        timer.Stop();
        if (on)
        {
            timer.Start();
        }
    }

    /// <summary>Which part of the screen is shown, and the bar's title.</summary>
    private void Update()
    {
        var editing = _vm?.IsEditing ?? false;
        var selected = _vm?.HasSelection ?? false;
        var name = _vm?.Details?.FullName ?? string.Empty;
        var inSection = selected && !editing && Section.Length > 0;
        HasDetail = selected || editing;
        ShowEmpty = !HasDetail;
        ShowCard = selected && !editing && !inSection;
        InSection = inSection;
        ShowBar = !IsWide || inSection;
        CustomerName = name;
        SectionTitle = SectionTitles.GetValueOrDefault(Section, string.Empty);
        IsArchived = _vm?.Details?.State == "Archived";
        BarTitle = editing ? (_vm!.IsNew ? "Yeni müşteri" : "Müşteriyi düzenle") : name;
    }

    /// <summary>iPad: list | card. Phone: one column, the list or the card.</summary>
    private void ApplyLayout()
    {
        var columns = Split.ColumnDefinitions;
        columns[0].Width = IsWide ? new GridLength(ListWidth) : new GridLength(1, GridUnitType.Star);
        columns[1].Width = IsWide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumn(DetailPane, IsWide ? 1 : 0);
    }

    private void OnSection(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: string section })
        {
            Section = section;
        }
    }

    /// <summary>"Geri": section → card → list (the form closes without saving, as "Vazgeç").</summary>
    private void OnBack(object? sender, RoutedEventArgs e)
    {
        if (_vm is null)
        {
            return;
        }

        if (Section.Length > 0)
        {
            Section = string.Empty;
            return;
        }

        if (_vm.IsEditing)
        {
            _vm.CancelEditCommand.Execute(null);
            return;
        }

        _vm.Selected = null;
        _vm.Details = null;
        _vm.ErrorMessage = null;
        _vm.InfoMessage = null;
    }

    private void OnDismissMessages(object? sender, RoutedEventArgs e)
    {
        Clear(info: true);
        Clear(info: false);
    }

    private void Clear(bool info)
    {
        (info ? _infoTimer : _errorTimer).Stop();
        if (_vm is null)
        {
            return;
        }

        if (info)
        {
            _vm.InfoMessage = null;
        }
        else
        {
            _vm.ErrorMessage = null;
        }
    }
}
