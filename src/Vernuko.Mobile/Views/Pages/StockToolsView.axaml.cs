using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Sayım ve Sipariş. Phone: stock value on top, then the count or the reorder suggestions (segmented control),
/// with "Sayımı kaydet" in a bar that stays above the tab bar however long the list. iPad: count and suggestions
/// side by side.
/// </summary>
public partial class StockToolsView : StokPage
{
    public static readonly StyledProperty<string> CountSummaryProperty = AvaloniaProperty.Register<StockToolsView, string>(nameof(CountSummary), string.Empty);

    private StockToolsViewModel? _vm;
    private readonly List<CountRow> _hooked = [];

    public StockToolsView()
    {
        InitializeComponent();
    }

    /// <summary>"3 ürün sayıldı, 1 üründe fark var" (what saving will post).</summary>
    public string CountSummary
    {
        get => GetValue(CountSummaryProperty);
        set => SetValue(CountSummaryProperty, value);
    }

    private bool _hookQueued;

    protected override void OnViewModelAttached(object viewModel)
    {
        if (viewModel is StockToolsViewModel vm)
        {
            _vm = vm;
            vm.Rows.CollectionChanged += OnRowsChanged;
            HookRows();
        }
    }

    protected override void OnViewModelDetached(object viewModel)
    {
        if (viewModel is StockToolsViewModel vm)
        {
            vm.Rows.CollectionChanged -= OnRowsChanged;
        }

        UnhookRows();
        _vm = null;
    }

    /// <summary>A reload adds the rows one by one: listen to them once when it is done, not once per row.</summary>
    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_hookQueued)
        {
            return;
        }

        _hookQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _hookQueued = false;
            HookRows();
        });
    }

    private void HookRows()
    {
        UnhookRows();
        if (_vm is not null)
        {
            foreach (var row in _vm.Rows)
            {
                row.PropertyChanged += OnRowChanged;
                _hooked.Add(row);
            }
        }

        Summarize();
    }

    private void UnhookRows()
    {
        foreach (var row in _hooked)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        _hooked.Clear();
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CountRow.Counted))
        {
            Summarize();
        }
    }

    private void Summarize()
    {
        var counted = _hooked.Where(r => r.CountedValue is not null).ToList();
        var differ = counted.Count(r => r.CountedValue != r.Product.Stock);
        CountSummary = counted.Count == 0
            ? "Henüz sayım girilmedi."
            : $"{counted.Count} ürün sayıldı" + (differ > 0 ? $", {differ} üründe fark var." : ", fark yok.");
    }

    private void OnTab(object? sender, RoutedEventArgs e) => SelectTab(sender);

    /// <summary>Scanner: the barcode narrows the list to one product, Enter goes to its count.</summary>
    private void OnFilterKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _vm is not { VisibleRows.Count: 1 })
        {
            return;
        }

        var box = CountList.ContainerFromIndex(0)?.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
        if (box is not null)
        {
            box.Focus();
            box.SelectAll();
            e.Handled = true;
        }
    }
}
