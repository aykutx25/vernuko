using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Vernuko.Application;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Randevular. iPhone: the day's agenda (or the week / month); tapping an appointment opens its detail with every action
/// the Windows row menu has (status, move, payment, WhatsApp, customer card, cancel series); the appointment form
/// replaces the list. iPad (landscape): agenda on the left, the form, the appointment or the day's summary on the right.
/// The view model has no "selected appointment": the view keeps it, and finds it again after each refresh.
/// </summary>
public partial class AppointmentsView : MobilePage
{
    public static readonly StyledProperty<AppointmentRow?> SelectedRowProperty = AvaloniaProperty.Register<AppointmentsView, AppointmentRow?>(nameof(SelectedRow));

    public static readonly StyledProperty<bool> ShowDetailProperty = AvaloniaProperty.Register<AppointmentsView, bool>(nameof(ShowDetail));

    public static readonly StyledProperty<bool> ShowRowDetailProperty = AvaloniaProperty.Register<AppointmentsView, bool>(nameof(ShowRowDetail));

    public static readonly StyledProperty<bool> ShowSummaryProperty = AvaloniaProperty.Register<AppointmentsView, bool>(nameof(ShowSummary), true);

    public static readonly StyledProperty<bool> ShowFiltersProperty = AvaloniaProperty.Register<AppointmentsView, bool>(nameof(ShowFilters));

    public static readonly StyledProperty<bool> HasFilterProperty = AvaloniaProperty.Register<AppointmentsView, bool>(nameof(HasFilter));

    public static readonly StyledProperty<Thickness> DetailBorderProperty = AvaloniaProperty.Register<AppointmentsView, Thickness>(nameof(DetailBorder));

    public static readonly StyledProperty<bool> IsSplitProperty = AvaloniaProperty.Register<AppointmentsView, bool>(nameof(IsSplit));

    public static readonly StyledProperty<AppointmentsViewModel?> VmProperty = AvaloniaProperty.Register<AppointmentsView, AppointmentsViewModel?>(nameof(Vm));

    private AppointmentsViewModel? _vm;
    private bool _subscribed;

    /// <summary>The appointment whose detail is open (kept across refreshes, which rebuild the rows).</summary>
    private Guid? _selectedId;

    /// <summary>Tapped in the week view: shown once that day's agenda has loaded.</summary>
    private Guid? _pendingId;

    public AppointmentsView()
    {
        InitializeComponent();
    }

    public AppointmentRow? SelectedRow
    {
        get => GetValue(SelectedRowProperty);
        set => SetValue(SelectedRowProperty, value);
    }

    /// <summary>Phone: the detail column (form or appointment) instead of the agenda.</summary>
    public bool ShowDetail
    {
        get => GetValue(ShowDetailProperty);
        set => SetValue(ShowDetailProperty, value);
    }

    public bool ShowRowDetail
    {
        get => GetValue(ShowRowDetailProperty);
        set => SetValue(ShowRowDetailProperty, value);
    }

    /// <summary>iPad, nothing picked: quick actions, upcoming appointments and the day's summary in the side column.</summary>
    public bool ShowSummary
    {
        get => GetValue(ShowSummaryProperty);
        set => SetValue(ShowSummaryProperty, value);
    }

    public bool ShowFilters
    {
        get => GetValue(ShowFiltersProperty);
        set => SetValue(ShowFiltersProperty, value);
    }

    /// <summary>A staff, room or service filter is set (the filter button is tinted).</summary>
    public bool HasFilter
    {
        get => GetValue(HasFilterProperty);
        set => SetValue(HasFilterProperty, value);
    }

    /// <summary>
    /// Agenda and side column next to each other: iPad landscape, in the day view or while a form or an appointment is
    /// open. The week and month views get the whole width otherwise (seven columns need it).
    /// </summary>
    public bool IsSplit
    {
        get => GetValue(IsSplitProperty);
        set => SetValue(IsSplitProperty, value);
    }

    public Thickness DetailBorder
    {
        get => GetValue(DetailBorderProperty);
        set => SetValue(DetailBorderProperty, value);
    }

    /// <summary>
    /// The page's view model for bindings inside templates and the detail. Unlike DataContext it never changes to
    /// another page's view model while the shell swaps pages (which made "#Root.DataContext" bindings fail).
    /// </summary>
    public AppointmentsViewModel? Vm
    {
        get => GetValue(VmProperty);
        set => SetValue(VmProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is not AppointmentsViewModel vm || vm == _vm)
        {
            return;
        }

        Unsubscribe();
        _vm = vm;
        Vm = vm;
        if (this.IsAttachedToVisualTree())
        {
            Subscribe();
        }

        ClearSelection();
        UpdateFilter();
        UpdateDetail();
    }

    // The view model outlives the view (the shell keeps pages): listen only while on screen.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe();
        UpdateFilter();
        UpdateDetail();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Unsubscribe();
    }

    private void Subscribe()
    {
        if (_vm is null || _subscribed)
        {
            return;
        }

        _vm.PropertyChanged += OnViewModelChanged;
        _vm.Rows.CollectionChanged += OnRowsChanged;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (_vm is null || !_subscribed)
        {
            return;
        }

        _vm.PropertyChanged -= OnViewModelChanged;
        _vm.Rows.CollectionChanged -= OnRowsChanged;
        _subscribed = false;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SelectedRowProperty)
        {
            UpdateDetail();
        }
        else if (change.Property == IsWideProperty || change.Property == ShowDetailProperty)
        {
            UpdateSplit();
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppointmentsViewModel.Editor):
            case nameof(AppointmentsViewModel.IsEditorOpen):
                UpdateDetail();
                break;
            case nameof(AppointmentsViewModel.SelectedDate):
            case nameof(AppointmentsViewModel.View):
                // Another day: the open appointment is not in the list any more (unless it is the one being opened).
                SelectedRow = null;
                _selectedId = null;
                UpdateSplit();
                break;
            case nameof(AppointmentsViewModel.SelectedStaff):
            case nameof(AppointmentsViewModel.SelectedResource):
            case nameof(AppointmentsViewModel.SelectedService):
                UpdateFilter();
                break;
            case nameof(AppointmentsViewModel.IsBusy) when _vm is { IsBusy: false }:
                Rematch(final: true);
                break;
        }
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rematch(final: false);

    /// <summary>After a refresh the rows are new objects: show the same appointment's fresh row (new status, new time).</summary>
    private void Rematch(bool final)
    {
        var id = _pendingId ?? _selectedId;
        if (_vm is null || id is null)
        {
            return;
        }

        var match = _vm.Rows.OfType<AppointmentRow>().FirstOrDefault(r => r.Item.Id == id);
        if (match is not null)
        {
            _selectedId = id;
            _pendingId = null;
            SelectedRow = match;
        }
        else if (final && _pendingId is null)
        {
            // Not in the refreshed list any more (moved to another day, filtered out) — also when the list is empty
            // now: the detail must not keep showing the old time and its buttons.
            ClearSelection();
        }
    }

    private void ClearSelection()
    {
        _selectedId = null;
        _pendingId = null;
        SelectedRow = null;
    }

    private void UpdateDetail()
    {
        var editor = _vm?.IsEditorOpen == true;
        ShowDetail = editor || SelectedRow is not null;
        ShowRowDetail = !editor && SelectedRow is not null;
        ShowSummary = !editor && SelectedRow is null;
        UpdateSplit();
    }

    private void UpdateSplit()
    {
        IsSplit = IsWide && (ShowDetail || _vm is null || _vm.View == CalendarView.Day);
        DetailBorder = IsSplit ? new Thickness(1, 0, 0, 0) : default;
    }

    private void UpdateFilter() =>
        HasFilter = _vm is not null && (_vm.SelectedStaff?.Value is not null || _vm.SelectedResource?.Value is not null || _vm.SelectedService?.Value is not null);

    private void OnRowTapped(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: AppointmentRow row })
        {
            _pendingId = null;
            _selectedId = row.Item.Id;
            SelectedRow = row;
            this.FindControl<ScrollViewer>("DetailScroll")?.ScrollToHome();
        }
    }

    /// <summary>Week view: open that day and the appointment's detail.</summary>
    private void OnWeekItemTapped(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: AppointmentListItem item } && _vm is not null)
        {
            _vm.OpenDayCommand.Execute(new MonthCell(DateOnly.FromDateTime(item.StartLocal), true, false, 0, 0));
            _pendingId = item.Id;
            Rematch(final: false);
        }
    }

    private void OnBack(object? sender, RoutedEventArgs e) => ClearSelection();

    private void OnToggleFilters(object? sender, RoutedEventArgs e) => ShowFilters = !ShowFilters;

    /// <summary>A status button: the view model expects the row and the action together (as the Windows row menu sends them).</summary>
    private void OnStatusAction(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: StatusAction action } && SelectedRow is { } row && _vm is not null)
        {
            _vm.ChangeStatusCommand.Execute(new object[] { row, action });

            // The outcome ("Ayşe Kara: Geldi", or why not) is shown at the top of the detail.
            this.FindControl<ScrollViewer>("DetailScroll")?.ScrollToHome();
        }
    }
}
