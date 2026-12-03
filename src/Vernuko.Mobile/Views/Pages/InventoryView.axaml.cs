using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Vernuko.Application;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Ürünler ve Stok. Phone: a searchable list; a product opens its stock, details, movements and "sell to a customer"
/// in place of the list. iPad: list and detail side by side (the detail is the new-product form until one is
/// chosen, as in Windows). The search is the screen's own (the view model lists every product).
/// </summary>
public partial class InventoryView : StokPage
{
    public static readonly StyledProperty<string> SearchTextProperty = AvaloniaProperty.Register<InventoryView, string>(nameof(SearchText), string.Empty);

    public static readonly StyledProperty<string> PageTitleProperty = AvaloniaProperty.Register<InventoryView, string>(nameof(PageTitle), "Stok");

    public static readonly StyledProperty<string> EmptyTextProperty = AvaloniaProperty.Register<InventoryView, string>(nameof(EmptyText), string.Empty);

    public static readonly StyledProperty<InventoryViewModel?> ModelProperty = AvaloniaProperty.Register<InventoryView, InventoryViewModel?>(nameof(Model));

    private InventoryViewModel? _vm;

    public InventoryView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// The page's view model for rows inside lists (commands, the chosen product). Unlike DataContext it never turns
    /// into the next page's view model while this view is being replaced.
    /// </summary>
    public InventoryViewModel? Model
    {
        get => GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is InventoryViewModel vm)
        {
            Model = vm;
        }
    }

    /// <summary>Name, code, barcode, shelf or category; a scanner types the barcode here.</summary>
    public string SearchText
    {
        get => GetValue(SearchTextProperty);
        set => SetValue(SearchTextProperty, value);
    }

    /// <summary>The menu's name for the page: "Ürünler ve Stok" (Stok), "Parça ve Stok" (Teknik Servis), "Stok" (Randevu).</summary>
    public string PageTitle
    {
        get => GetValue(PageTitleProperty);
        set => SetValue(PageTitleProperty, value);
    }

    public string EmptyText
    {
        get => GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    /// <summary>The view model's products that match <see cref="SearchText"/>.</summary>
    public ObservableCollection<ProductDto> VisibleProducts { get; } = [];

    private bool _refilterQueued;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SearchTextProperty)
        {
            Refilter();
        }
    }

    protected override void OnViewModelAttached(object viewModel)
    {
        if (viewModel is not InventoryViewModel vm)
        {
            return;
        }

        _vm = vm;
        vm.Products.CollectionChanged += OnProductsChanged;
        PageTitle = vm.Shell?.NavItems.FirstOrDefault(n => n.PageType == typeof(InventoryViewModel))?.Title ?? vm.Title;
        Refilter();
    }

    protected override void OnViewModelDetached(object viewModel)
    {
        if (viewModel is InventoryViewModel vm)
        {
            vm.Products.CollectionChanged -= OnProductsChanged;
        }

        _vm = null;
    }

    protected override void OnViewModelChanged(string? propertyName)
    {
        switch (propertyName)
        {
            // A product chosen (or saved and chosen again): the phone shows its detail.
            case nameof(InventoryViewModel.Selected) when _vm?.Selected is not null && !IsDetailOpen:
                IsDetailOpen = true;
                if (!IsWide)
                {
                    Scroller.Offset = default;
                }

                break;
            case nameof(InventoryViewModel.LowOnly):
                Refilter();
                break;
        }
    }

    /// <summary>
    /// A reload empties the list and adds the products one by one. Filtering on each of them rebuilt the visible list
    /// once per product — with a few thousand products that is millions of rows and a frozen screen after every save
    /// or stock entry. Once, when the reload is done.
    /// </summary>
    private void OnProductsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_refilterQueued)
        {
            return;
        }

        _refilterQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _refilterQueued = false;
            Refilter();
        });
    }

    private void Refilter()
    {
        var vm = _vm;
        var text = SearchText.Trim();
        var matches = vm is null ? [] : vm.Products.Where(p => Matches(p, text)).ToList();
        if (!matches.SequenceEqual(VisibleProducts))
        {
            VisibleProducts.Clear();
            foreach (var p in matches)
            {
                VisibleProducts.Add(p);
            }
        }

        EmptyText = text.Length > 0 ? $"\"{text}\" ile eşleşen ürün yok."
            : vm?.LowOnly == true ? "Kritik seviyede ürün yok."
            : "Henüz ürün yok. Sağ üstteki \"Yeni ürün\" ile ilk ürünü ekleyin.";
    }

    private static bool Matches(ProductDto p, string text) =>
        text.Length == 0
        || p.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
        || (p.Sku?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
        || (p.Barcode?.Contains(text, StringComparison.Ordinal) ?? false)
        || (p.ShelfLocation?.Contains(text, StringComparison.CurrentCultureIgnoreCase) ?? false)
        || (p.Category?.Contains(text, StringComparison.CurrentCultureIgnoreCase) ?? false);

    private void Open(ProductDto product)
    {
        if (_vm is null)
        {
            return;
        }

        _vm.Selected = product;
        IsDetailOpen = true;
        if (!IsWide)
        {
            Scroller.Offset = default;
        }
    }

    private void OnTab(object? sender, RoutedEventArgs e) => SelectTab(sender);

    private void OnProductTapped(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ProductDto product })
        {
            Open(product);
        }
    }

    /// <summary>A scanned barcode ends with Enter: one match opens that product.</summary>
    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && VisibleProducts.Count == 1)
        {
            Open(VisibleProducts[0]);
            e.Handled = true;
        }
    }

    private void OnNew(object? sender, RoutedEventArgs e)
    {
        _vm?.NewCommand.Execute(null);
        IsDetailOpen = true;
        Scroller.Offset = default;
    }

    private void OnBack(object? sender, RoutedEventArgs e) => IsDetailOpen = false;

    private void OnCustomerPicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: CustomerListItem customer } && _vm is not null)
        {
            _vm.SaleCustomer = customer;
        }
    }
}
