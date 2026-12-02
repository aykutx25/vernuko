using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Vernuko.Application;
using Vernuko.Presentation;
using Vernuko.Presentation.Common;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Servis fişleri on the phone and the tablet. The view model is the Windows app's; this view adds what a touch
/// screen needs: list / detail navigation ("Geri"), the detail's sections, part suggestions while typing (there is
/// no barcode scanner on the phone) and messages that close by themselves.
/// </summary>
public partial class ServiceTicketsView : MobilePage
{
    /// <summary>Which section of a ticket is shown: work, parts, delivery, history.</summary>
    public static readonly StyledProperty<string> TabProperty = AvaloniaProperty.Register<ServiceTicketsView, string>(nameof(Tab), "work");

    // The shown ticket's parts that the screen binds to directly: never a null in the middle of a binding path.
    public static readonly StyledProperty<string?> TicketStatusProperty = AvaloniaProperty.Register<ServiceTicketsView, string?>(nameof(TicketStatus));

    public static readonly StyledProperty<bool> HasUnlockCodeProperty = AvaloniaProperty.Register<ServiceTicketsView, bool>(nameof(HasUnlockCode));

    public static readonly StyledProperty<bool> HasDepositsProperty = AvaloniaProperty.Register<ServiceTicketsView, bool>(nameof(HasDeposits));

    public static readonly StyledProperty<IReadOnlyList<TicketLineDto>> LinesProperty =
        AvaloniaProperty.Register<ServiceTicketsView, IReadOnlyList<TicketLineDto>>(nameof(Lines), []);

    public static readonly StyledProperty<int> LineCountProperty = AvaloniaProperty.Register<ServiceTicketsView, int>(nameof(LineCount));

    public static readonly StyledProperty<IReadOnlyList<TicketEventDto>> HistoryProperty =
        AvaloniaProperty.Register<ServiceTicketsView, IReadOnlyList<TicketEventDto>>(nameof(History), []);

    public static readonly StyledProperty<string> RemainingTextProperty = AvaloniaProperty.Register<ServiceTicketsView, string>(nameof(RemainingText), string.Empty);

    public static readonly StyledProperty<bool> CanEditLinesProperty = AvaloniaProperty.Register<ServiceTicketsView, bool>(nameof(CanEditLines));

    private const double ListWidth = 340;
    private readonly DispatcherTimer _infoTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private readonly DispatcherTimer _errorTimer = new() { Interval = TimeSpan.FromSeconds(12) };
    private ServiceTicketsViewModel? _vm;
    private Guid? _shownTicket;

    public ServiceTicketsView()
    {
        InitializeComponent();
        _infoTimer.Tick += OnInfoTimer;
        _errorTimer.Tick += OnErrorTimer;
        ApplyLayout();
    }

    /// <summary>A part or labour line can be removed: the ticket is open and the user may manage tickets.</summary>
    public bool CanEditLines
    {
        get => GetValue(CanEditLinesProperty);
        set => SetValue(CanEditLinesProperty, value);
    }

    /// <summary>What is paid at delivery: the amount due less the deposit taken.</summary>
    public string RemainingText
    {
        get => GetValue(RemainingTextProperty);
        set => SetValue(RemainingTextProperty, value);
    }

    public string Tab
    {
        get => GetValue(TabProperty);
        set => SetValue(TabProperty, value);
    }

    /// <summary>The shown ticket's status ("Repairing"…): the status tile of it is framed.</summary>
    public string? TicketStatus
    {
        get => GetValue(TicketStatusProperty);
        set => SetValue(TicketStatusProperty, value);
    }

    public bool HasUnlockCode
    {
        get => GetValue(HasUnlockCodeProperty);
        set => SetValue(HasUnlockCodeProperty, value);
    }

    public bool HasDeposits
    {
        get => GetValue(HasDepositsProperty);
        set => SetValue(HasDepositsProperty, value);
    }

    public IReadOnlyList<TicketLineDto> Lines
    {
        get => GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    public int LineCount
    {
        get => GetValue(LineCountProperty);
        set => SetValue(LineCountProperty, value);
    }

    public IReadOnlyList<TicketEventDto> History
    {
        get => GetValue(HistoryProperty);
        set => SetValue(HistoryProperty, value);
    }

    /// <summary>Parts matching what is typed in "Parça" (name, code or barcode), at most five.</summary>
    public ObservableCollection<ProductDto> PartSuggestions { get; } = [];

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsWideProperty)
        {
            ApplyLayout();
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Watch(DataContext as ServiceTicketsViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(DataContext as ServiceTicketsViewModel);
    }

    /// <summary>The view model outlives this view (the shell keeps pages): never leave a handler on it.</summary>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch(null);
        _infoTimer.Stop();
        _errorTimer.Stop();
    }

    private void Watch(ServiceTicketsViewModel? vm)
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
        _shownTicket = vm?.Ticket?.Summary.Id;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnViewModelChanged;
        }

        ShowTicket(vm?.Ticket);
    }

    private void ShowTicket(TicketDto? ticket)
    {
        TicketStatus = ticket?.Summary.Status.ToString();
        HasUnlockCode = ticket?.HasUnlockCode ?? false;
        HasDeposits = ticket?.DepositsMinor > 0;
        Lines = ticket?.Lines ?? [];
        LineCount = Lines.Count;
        History = ticket?.History ?? [];
        RemainingText = ticket is null ? string.Empty : Formatting.Money(Math.Max(0, ticket.AmountDueMinor - ticket.DepositsMinor));
        CanEditLines = ticket is { DeliveredAtUtc: null } && (_vm?.CanManage ?? false);
    }

    private void OnPickCustomer(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null && sender is Control { DataContext: CustomerListItem customer })
        {
            _vm.PickCustomerCommand.Execute(customer);
        }
    }

    private void OnRemoveLine(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null && sender is Control { DataContext: TicketLineDto line })
        {
            _vm.RemoveLineCommand.Execute(line);
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_vm is null)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(ServiceTicketsViewModel.InfoMessage):
                _infoTimer.Stop();
                if (_vm.HasInfo)
                {
                    _infoTimer.Start();
                }

                break;
            case nameof(ServiceTicketsViewModel.ErrorMessage):
                _errorTimer.Stop();
                if (_vm.HasError)
                {
                    _errorTimer.Start();
                }

                break;
            case nameof(ServiceTicketsViewModel.Customer) when _vm.Customer is not null && _vm.HasError:
                // "Müşteriyi listeden seçin" is answered by picking one.
                _vm.ErrorMessage = null;
                break;
            case nameof(ServiceTicketsViewModel.PartCode):
                UpdatePartSuggestions();
                break;
            case nameof(ServiceTicketsViewModel.Ticket):
                ShowTicket(_vm.Ticket);

                // Another ticket: start at its top, on the first section.
                var id = _vm.Ticket?.Summary.Id;
                if (id != _shownTicket)
                {
                    // A message was about the ticket that was open (a new ticket's "kaydedildi" comes after this).
                    _shownTicket = id;
                    _vm.InfoMessage = null;
                    DetailScroll.Offset = default;
                    if (!IsWide || id is null)
                    {
                        Tab = "work";
                    }
                }

                break;
            case nameof(ServiceTicketsViewModel.IsEditingIntake):
                DetailScroll.Offset = default;
                break;
        }
    }

    /// <summary>iPad: list | ticket. Phone: one column, the list or the ticket.</summary>
    private void ApplyLayout()
    {
        var columns = Split.ColumnDefinitions;
        columns[0].Width = IsWide ? new GridLength(ListWidth) : new GridLength(1, GridUnitType.Star);
        columns[1].Width = IsWide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumn(DetailPane, IsWide ? 1 : 0);
    }

    private void UpdatePartSuggestions()
    {
        PartSuggestions.Clear();
        var text = _vm?.PartCode.Trim() ?? string.Empty;
        if (_vm is null || text.Length < 2)
        {
            return;
        }

        // A code or barcode typed (or picked) exactly: the view model finds it, nothing to suggest.
        var parts = _vm.Parts.Where(p => p.IsActive).ToList();
        if (parts.Any(p => string.Equals(p.Barcode, text, StringComparison.Ordinal) || string.Equals(p.Sku, text, StringComparison.OrdinalIgnoreCase)
                           || string.Equals(p.Name, text, StringComparison.CurrentCultureIgnoreCase)))
        {
            return;
        }

        foreach (var p in parts.Where(p => p.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                                           || (p.Sku?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
                                           || (p.Barcode?.StartsWith(text, StringComparison.Ordinal) ?? false)).Take(5))
        {
            PartSuggestions.Add(p);
        }
    }

    private void OnPickPart(object? sender, RoutedEventArgs e)
    {
        if (_vm is null || sender is not Control { DataContext: ProductDto part })
        {
            return;
        }

        // The view model looks a part up by barcode, code or (a single matching) name.
        _vm.PartCode = !string.IsNullOrWhiteSpace(part.Barcode) ? part.Barcode : !string.IsNullOrWhiteSpace(part.Sku) ? part.Sku : part.Name;
        PartSuggestions.Clear();
    }

    /// <summary>"Geri" on the phone: the intake form closes, or the ticket gives way to the list.</summary>
    private void OnBack(object? sender, RoutedEventArgs e)
    {
        if (_vm is null)
        {
            return;
        }

        if (_vm.IsEditingIntake)
        {
            _vm.CancelIntakeCommand.Execute(null);
            return;
        }

        _vm.Selected = null;
        _vm.Ticket = null;
        _vm.ErrorMessage = null;
        _vm.InfoMessage = null;
        Tab = "work";
    }

    private void OnTab(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: string tab })
        {
            return;
        }

        Tab = tab;

        // On a phone the ticket's header fills most of the screen: bring the chosen section up under the tabs.
        if (TicketTabs.TranslatePoint(default, DetailScroll) is { } at && at.Y > DetailScroll.Viewport.Height * 0.55)
        {
            DetailScroll.Offset = new Vector(0, Math.Max(0, DetailScroll.Offset.Y + at.Y - 8));
        }
    }

    private void OnOpenOnly(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.OpenOnly = true;
        }
    }

    private void OnAllTickets(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.OpenOnly = false;
        }
    }

    /// <summary>A customer who is not registered yet: the customer screen, with the typed name to start from.</summary>
    private async void OnOpenCustomers(object? sender, RoutedEventArgs e)
    {
        if (_vm?.Shell is not { } shell)
        {
            return;
        }

        try
        {
            await shell.NavigateAsync("customers", new CustomerSearchRequest(_vm.CustomerSearch.Trim()));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _vm.ErrorMessage = "Müşteriler ekranı açılamadı. Tekrar deneyin.";
        }
    }

    private void OnDismissMessages(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.ErrorMessage = null;
            _vm.InfoMessage = null;
        }
    }

    private void OnInfoTimer(object? sender, EventArgs e)
    {
        _infoTimer.Stop();
        if (_vm is not null)
        {
            _vm.InfoMessage = null;
        }
    }

    private void OnErrorTimer(object? sender, EventArgs e)
    {
        _errorTimer.Stop();
        if (_vm is not null)
        {
            _vm.ErrorMessage = null;
        }
    }
}
