using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Vernuko.Presentation;

namespace Vernuko.Mobile.Views;

/// <summary>
/// Navigation for the phone and the tablet. The menu is the view model's (the signed-in user's rights and the
/// program decide it); pages that are not in the iPhone/iPad version yet are left out.
/// </summary>
public partial class ShellView : UserControl
{
    /// <summary>Side menu instead of the tab bar from this width (iPad, landscape phones of the Plus/Max size do not reach it).</summary>
    public const double WideFrom = 700;

    /// <summary>Tabs before "Diğer" on the phone.</summary>
    public const int PhoneTabs = 4;

    public static readonly StyledProperty<bool> IsWideProperty = AvaloniaProperty.Register<ShellView, bool>(nameof(IsWide));

    public static readonly StyledProperty<bool> IsMoreOpenProperty = AvaloniaProperty.Register<ShellView, bool>(nameof(IsMoreOpen));

    public static readonly StyledProperty<bool> HasMoreItemsProperty = AvaloniaProperty.Register<ShellView, bool>(nameof(HasMoreItems));

    public static readonly StyledProperty<double> SheetMaxHeightProperty = AvaloniaProperty.Register<ShellView, double>(nameof(SheetMaxHeight), 600);

    private readonly NavItem _more = new("more", "Diğer", "IconMore", typeof(object), null);
    private ShellViewModel? _shell;

    public ShellView()
    {
        InitializeComponent();
    }

    public ObservableCollection<NavItem> TabItems { get; } = [];

    public ObservableCollection<NavItem> MenuItems { get; } = [];

    public ObservableCollection<NavItem> MoreItems { get; } = [];

    public bool IsWide
    {
        get => GetValue(IsWideProperty);
        set => SetValue(IsWideProperty, value);
    }

    public bool IsMoreOpen
    {
        get => GetValue(IsMoreOpenProperty);
        set => SetValue(IsMoreOpenProperty, value);
    }

    public bool HasMoreItems
    {
        get => GetValue(HasMoreItemsProperty);
        set => SetValue(HasMoreItemsProperty, value);
    }

    public double SheetMaxHeight
    {
        get => GetValue(SheetMaxHeightProperty);
        set => SetValue(SheetMaxHeightProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_shell is not null)
        {
            _shell.NavItems.CollectionChanged -= OnNavItemsChanged;
        }

        _shell = DataContext as ShellViewModel;
        if (_shell is not null)
        {
            _shell.NavItems.CollectionChanged += OnNavItemsChanged;
        }

        Rebuild();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        IsWide = e.NewSize.Width >= WideFrom;
        SheetMaxHeight = Math.Max(320, e.NewSize.Height - 80);
        if (IsWide)
        {
            IsMoreOpen = false;
        }
    }

    private void OnNavItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();

    private void Rebuild()
    {
        foreach (var item in MenuItems)
        {
            item.PropertyChanged -= OnItemChanged;
        }

        TabItems.Clear();
        MenuItems.Clear();
        MoreItems.Clear();
        if (_shell is null)
        {
            return;
        }

        foreach (var item in _shell.NavItems.Where(n => ViewLocator.IsSupported(n.PageType)))
        {
            MenuItems.Add(item);
            item.PropertyChanged += OnItemChanged;
            if (TabItems.Count < PhoneTabs)
            {
                TabItems.Add(item);
            }
            else
            {
                MoreItems.Add(item);
            }
        }

        TabItems.Add(_more);
        HasMoreItems = MoreItems.Count > 0;
        UpdateMoreSelection();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NavItem.IsSelected))
        {
            UpdateMoreSelection();
        }
    }

    private void UpdateMoreSelection() => _more.IsSelected = MoreItems.Any(i => i.IsSelected);

    private async void OnNavigate(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: NavItem item } || _shell is null)
        {
            return;
        }

        if (item == _more)
        {
            IsMoreOpen = true;
            return;
        }

        IsMoreOpen = false;
        try
        {
            await _shell.NavigateAsync(item, null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _shell.ErrorMessage = "Ekran açılamadı. Verileriniz korunuyor; tekrar deneyin.";
        }
    }

    private void OnOpenMore(object? sender, RoutedEventArgs e) => IsMoreOpen = true;

    /// <summary>The read-only notice's button: Ayarlar › Lisans (subscription, restore, key).</summary>
    private async void OnOpenLicense(object? sender, RoutedEventArgs e)
    {
        if (_shell is null || !_shell.HasPage("settings"))
        {
            return;
        }

        IsMoreOpen = false;
        try
        {
            await _shell.NavigateAsync("settings");
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                this.GetVisualDescendants().OfType<Pages.SettingsView>().FirstOrDefault()?.Open("license"));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _shell.ErrorMessage = "Lisans ekranı açılamadı.";
        }
    }

    private void OnCloseMore(object? sender, RoutedEventArgs e) => IsMoreOpen = false;
}
