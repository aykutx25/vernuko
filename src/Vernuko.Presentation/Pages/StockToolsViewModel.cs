using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vernuko.Application;
using Vernuko.Application.Services;
using Vernuko.Core;
using Vernuko.Presentation.Common;
using Vernuko.Security;

namespace Vernuko.Presentation.Pages;

public sealed partial class CountRow(ProductDto product) : ObservableObject
{
    [ObservableProperty]
    private string _counted = string.Empty;

    public ProductDto Product { get; } = product;

    /// <summary>A whole number, also written with thousands dots ("1.200"). Null when empty or not readable.</summary>
    public int? CountedValue
    {
        get
        {
            var text = Counted.Trim();
            if (GroupedThousands().IsMatch(text))
            {
                text = text.Replace(".", string.Empty, StringComparison.Ordinal);
            }

            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var q) ? q : null;
        }
    }

    /// <summary>Something was typed that is not a count ("12,5", "12 adet"): it must not pass as "not counted".</summary>
    public bool IsUnreadable => !string.IsNullOrWhiteSpace(Counted) && CountedValue is null;

    [System.Text.RegularExpressions.GeneratedRegex(@"^\d{1,3}(\.\d{3})+$")]
    private static partial System.Text.RegularExpressions.Regex GroupedThousands();

    public string DifferenceText => CountedValue is { } c && c != Product.Stock ? (c - Product.Stock).ToString("+0;−0", TurkishText.Culture) : string.Empty;

    partial void OnCountedChanged(string value) => OnPropertyChanged(nameof(DifferenceText));
}

/// <summary>Sayım (count the shelves, post the differences once), sipariş önerisi (by supplier) and stock value.</summary>
public sealed partial class StockToolsViewModel(ICommerceService commerce, IInventoryService inventory) : PageViewModel, IShellAware
{
    private string _countKey = Guid.NewGuid().ToString("N");

    [ObservableProperty]
    private string _filter = string.Empty;

    [ObservableProperty]
    private string? _countNote;

    [ObservableProperty]
    private StockValueDto? _value;

    public override string Title => "Sayım ve Sipariş";

    public ShellViewModel? Shell { get; set; }

    public ObservableCollection<CountRow> Rows { get; } = [];

    public ObservableCollection<CountRow> VisibleRows { get; } = [];

    public ObservableCollection<ReorderGroupDto> Reorder { get; } = [];

    public bool CanManage => Shell?.Has(Permission.InventoryManage) ?? false;

    public override Task OnNavigatedToAsync(object? parameter) => RunAsync(() => LoadAsync());

    partial void OnFilterChanged(string value) => ApplyFilter();

    [RelayCommand]
    private Task ApplyCountAsync() => RunAsync(async () =>
    {
        if (Rows.FirstOrDefault(r => r.IsUnreadable) is { } unreadable)
        {
            // Was: skipped as "not counted"; the only hint was a smaller "N ürün sayıldı".
            ErrorMessage = $"\"{unreadable.Product.Name}\" için yazılan sayım (\"{unreadable.Counted.Trim()}\") okunamadı. Tam sayı yazın (ör. 1200); hiçbir fark kaydedilmedi.";
            return;
        }

        var lines = Rows.Where(r => r.CountedValue is not null).Select(r => new StockCountLine(r.Product.Id, r.CountedValue!.Value)).ToList();
        if (lines.Count == 0)
        {
            ErrorMessage = "Saydığınız ürünlerin miktarını yazın; boş bıraktıklarınız değişmez.";
            return;
        }

        var r = await commerce.ApplyStockCountAsync(new StockCountRequest(lines, CountNote, _countKey));
        if (!Check(r))
        {
            return;
        }

        InfoMessage = $"{r.Value.CountedProducts} ürün sayıldı; {r.Value.AdjustedProducts} üründe fark kaydedildi ({r.Value.QuantityDifference:+0;−0;0} adet, {Formatting.Money(r.Value.ValueDifferenceMinor)}).";
        _countKey = Guid.NewGuid().ToString("N");
        CountNote = null;
        await LoadAsync(keepCounts: false);
    });

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(() => LoadAsync());

    /// <param name="keepCounts">
    /// Counts typed and not posted yet stay (by product): leaving the page to serve a customer, tapping the tab again
    /// or "Yenile" used to throw away a whole shelf round. They are cleared only once the count has been posted.
    /// </param>
    private async Task LoadAsync(bool keepCounts = true)
    {
        var typed = keepCounts
            ? Rows.Where(r => !string.IsNullOrWhiteSpace(r.Counted)).ToDictionary(r => r.Product.Id, r => r.Counted)
            : [];
        var products = (await inventory.GetProductsAsync()).OrEmpty();
        Rows.Clear();
        foreach (var p in products)
        {
            var row = new CountRow(p);
            if (typed.TryGetValue(p.Id, out var counted))
            {
                row.Counted = counted;
            }

            Rows.Add(row);
        }

        ApplyFilter();
        Reorder.Clear();
        foreach (var g in (await commerce.GetReorderSuggestionsAsync()).OrEmpty())
        {
            Reorder.Add(g);
        }

        Value = (await commerce.GetStockValueAsync()) is { IsSuccess: true } v ? v.Value : null;
    }

    private void ApplyFilter()
    {
        VisibleRows.Clear();
        var t = Filter.Trim();
        foreach (var r in Rows.Where(r => t.Length == 0 || r.Product.Name.Contains(t, StringComparison.CurrentCultureIgnoreCase)
            || (r.Product.Barcode?.Contains(t, StringComparison.Ordinal) ?? false) || (r.Product.ShelfLocation?.Contains(t, StringComparison.CurrentCultureIgnoreCase) ?? false)))
        {
            VisibleRows.Add(r);
        }
    }
}
