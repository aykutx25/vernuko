using Avalonia;
using Avalonia.Interactivity;
using Vernuko.Mobile.Randevu;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Hizmetler (Teknik Servis: İşçilik). One list page with the services, rooms and devices and package definitions (the
/// Windows tabs); tapping one opens its form next to the lists (iPad) or in place of them (phone). The view model keeps
/// three forms; the view shows the one that was picked last.
/// </summary>
public partial class CatalogView : RandevuPage
{
    public const string ServiceForm = "service";
    public const string ResourceForm = "resource";
    public const string TemplateForm = "template";

    public static readonly StyledProperty<CatalogViewModel?> VmProperty = AvaloniaProperty.Register<CatalogView, CatalogViewModel?>(nameof(Vm));

    public static readonly StyledProperty<string> FormProperty = AvaloniaProperty.Register<CatalogView, string>(nameof(Form), ServiceForm);

    public static readonly StyledProperty<string> FormKindProperty = AvaloniaProperty.Register<CatalogView, string>(nameof(FormKind), string.Empty);

    public static readonly StyledProperty<string> FormTitleProperty = AvaloniaProperty.Register<CatalogView, string>(nameof(FormTitle), string.Empty);

    private bool _switching;

    public CatalogView()
    {
        InitializeComponent();
    }

    public CatalogViewModel? Vm
    {
        get => GetValue(VmProperty);
        set => SetValue(VmProperty, value);
    }

    /// <summary>Which form is shown: service, resource or template.</summary>
    public string Form
    {
        get => GetValue(FormProperty);
        set => SetValue(FormProperty, value);
    }

    public string FormKind
    {
        get => GetValue(FormKindProperty);
        set => SetValue(FormKindProperty, value);
    }

    public string FormTitle
    {
        get => GetValue(FormTitleProperty);
        set => SetValue(FormTitleProperty, value);
    }

    protected override Type? ModelType => typeof(CatalogViewModel);

    protected override void OnModelChanged(object model)
    {
        Vm = (CatalogViewModel)model;
        UpdateTitle();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FormProperty)
        {
            UpdateTitle();
        }
    }

    protected override void OnModelPropertyChanged(string? propertyName)
    {
        if (Vm is not { } vm || _switching)
        {
            return;
        }

        switch (propertyName)
        {
            case nameof(CatalogViewModel.SelectedService) when vm.SelectedService is not null:
                Open(ServiceForm);
                break;
            case nameof(CatalogViewModel.SelectedResource) when vm.SelectedResource is not null:
                Open(ResourceForm);
                break;
            case nameof(CatalogViewModel.SelectedTemplate) when vm.SelectedTemplate is not null:
                Open(TemplateForm);
                break;
            case nameof(CatalogViewModel.ServiceName):
            case nameof(CatalogViewModel.ResourceName):
            case nameof(CatalogViewModel.TemplateName):
            case nameof(CatalogViewModel.IsAppointmentMode):
                UpdateTitle();
                break;
        }
    }

    /// <summary>Shows a form and clears the other lists' selection (one highlighted row, and a second tap works).</summary>
    private void Open(string form)
    {
        if (Vm is { } vm)
        {
            _switching = true;
            if (form != ServiceForm)
            {
                vm.SelectedService = null;
            }

            if (form != ResourceForm)
            {
                vm.SelectedResource = null;
            }

            if (form != TemplateForm)
            {
                vm.SelectedTemplate = null;
            }

            _switching = false;
        }

        Form = form;
        IsDetailOpen = true;
        UpdateTitle();
        ScrollToTop("DetailScroll");
    }

    private void UpdateTitle()
    {
        if (Vm is not { } vm)
        {
            return;
        }

        (FormKind, FormTitle) = Form switch
        {
            ResourceForm => ("Oda / cihaz", Named(vm.ResourceName, "Yeni oda / cihaz")),
            TemplateForm => ("Paket tanımı", Named(vm.TemplateName, "Yeni paket tanımı")),
            _ => (vm.ItemTitle, Named(vm.ServiceName, vm.IsAppointmentMode ? "Yeni hizmet" : "Yeni işçilik kalemi")),
        };
    }

    private static string Named(string? name, string fallback) => string.IsNullOrWhiteSpace(name) ? fallback : name.Trim();

    private void OnNewService(object? sender, RoutedEventArgs e)
    {
        Vm?.NewServiceCommand.Execute(null);
        Open(ServiceForm);
    }

    private void OnNewResource(object? sender, RoutedEventArgs e)
    {
        Vm?.NewResourceCommand.Execute(null);
        Open(ResourceForm);
    }

    private void OnNewTemplate(object? sender, RoutedEventArgs e)
    {
        Vm?.NewTemplateCommand.Execute(null);
        Open(TemplateForm);
    }

    /// <summary>
    /// Back to the list. The forms are emptied too (as in Personel): on an iPad the detail pane shows again after a
    /// rotation, and a form still holding the closed record's values looked like that record with nothing selected.
    /// </summary>
    private void OnBack(object? sender, RoutedEventArgs e)
    {
        if (Vm is { } vm)
        {
            _switching = true;
            vm.NewServiceCommand.Execute(null);
            vm.NewResourceCommand.Execute(null);
            vm.NewTemplateCommand.Execute(null);
            _switching = false;
        }

        IsDetailOpen = false;
    }
}
