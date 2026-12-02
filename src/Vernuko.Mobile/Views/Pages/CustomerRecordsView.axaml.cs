using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Vernuko.Application;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Onam ve dosyalar inside the customer card. An opened photo and a new message are scrolled into view (the
/// section is long on a phone).
/// </summary>
public partial class CustomerRecordsView : UserControl
{
    public static readonly StyledProperty<bool> CanManageFilesProperty = AvaloniaProperty.Register<CustomerRecordsView, bool>(nameof(CanManageFiles));

    private CustomerRecordsViewModel? _vm;

    public CustomerRecordsView()
    {
        InitializeComponent();
    }

    /// <summary>The signed-in user may delete files (used inside the file rows).</summary>
    public bool CanManageFiles
    {
        get => GetValue(CanManageFilesProperty);
        set => SetValue(CanManageFilesProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Watch(DataContext as CustomerRecordsViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(DataContext as CustomerRecordsViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch(null);
    }

    private void Watch(CustomerRecordsViewModel? vm)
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
        CanManageFiles = vm?.CanManageFiles ?? false;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnViewModelChanged;
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(CustomerRecordsViewModel.HasPreview) when _vm?.HasPreview == true:
                Show(Preview);
                break;
            case nameof(CustomerRecordsViewModel.ErrorMessage) when _vm?.HasError == true:
                Show(ErrorBanner);
                break;
            case nameof(CustomerRecordsViewModel.InfoMessage) when _vm?.HasInfo == true:
                Show(InfoBanner);
                break;
        }
    }

    /// <summary>Scrolls the card's scroll view to the control once it has been laid out.</summary>
    private static void Show(Control control) => Dispatcher.UIThread.Post(control.BringIntoView, DispatcherPriority.Background);

    private void OnRevokeConsent(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null && sender is Control { DataContext: CustomerConsentDto consent })
        {
            _vm.RevokeConsentCommand.Execute(consent);
        }
    }

    private void OnPreview(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null && sender is Control { DataContext: CustomerFileDto file })
        {
            _vm.PreviewCommand.Execute(file);
        }
    }

    private void OnExportFile(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null && sender is Control { DataContext: CustomerFileDto file })
        {
            _vm.ExportFileCommand.Execute(file);
        }
    }

    private void OnDeleteFile(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null && sender is Control { DataContext: CustomerFileDto file })
        {
            _vm.DeleteFileCommand.Execute(file);
        }
    }
}
