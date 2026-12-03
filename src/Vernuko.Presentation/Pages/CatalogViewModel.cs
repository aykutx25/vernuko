using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vernuko.Application;
using Vernuko.Application.Services;
using Vernuko.BusinessProfiles;
using Vernuko.Core;
using Vernuko.Presentation.Common;
using Vernuko.Security;

namespace Vernuko.Presentation.Pages;

/// <summary>Services, rooms/devices and package definitions.</summary>
public sealed partial class CatalogViewModel(ICatalogService catalog, ISettingsService settings) : PageViewModel, IShellAware
{
    // The record each form is editing (Guid.Empty = a new one). Not the list selection: reloading a list clears the
    // selection while the form keeps its values, and "Kaydet" then created a second copy instead of updating.
    private Guid _serviceId;
    private Guid _resourceId;
    private Guid _templateId;
    private bool _restoringSelection;

    [ObservableProperty]
    private ServiceDto? _selectedService;

    [ObservableProperty]
    private ResourceDto? _selectedResource;

    [ObservableProperty]
    private PackageTemplateDto? _selectedTemplate;

    // Service form
    [ObservableProperty]
    private string _serviceName = string.Empty;

    [ObservableProperty]
    private string? _serviceCategory;

    [ObservableProperty]
    private string _serviceDuration = "30";

    [ObservableProperty]
    private string _servicePrep = "0";

    [ObservableProperty]
    private string _serviceCleanup = "0";

    [ObservableProperty]
    private string _servicePrice = "0";

    [ObservableProperty]
    private Option<ResourceKind?>? _serviceRequires;

    [ObservableProperty]
    private bool _serviceActive = true;

    [ObservableProperty]
    private string _serviceProcessingStart = "0";

    [ObservableProperty]
    private string _serviceProcessingMinutes = "0";

    [ObservableProperty]
    private bool _showProcessing;

    // Resource form
    [ObservableProperty]
    private string _resourceName = string.Empty;

    [ObservableProperty]
    private Option<ResourceKind>? _resourceKind;

    [ObservableProperty]
    private bool _resourceActive = true;

    // Package template form
    [ObservableProperty]
    private string _templateName = string.Empty;

    [ObservableProperty]
    private ServiceDto? _templateService;

    [ObservableProperty]
    private string _templateSessions = "8";

    [ObservableProperty]
    private string _templatePrice = "0";

    [ObservableProperty]
    private string _templateValidity = "365";

    [ObservableProperty]
    private bool _templateActive = true;

    [ObservableProperty]
    private bool _showPackages;

    public override string Title => IsAppointmentMode ? "Hizmetler" : "İşçilik";

    public ShellViewModel? Shell { get; set; }

    /// <summary>Vernuko Randevu: durations, preparation, rooms and devices. Teknik Servis keeps only labour items and prices.</summary>
    public bool IsAppointmentMode => Shell?.IsAppointmentMode ?? true;

    public string ItemTitle => IsAppointmentMode ? "Hizmet bilgileri" : "İşçilik kalemi";

    public ObservableCollection<ServiceDto> Services { get; } = [];

    public ObservableCollection<ResourceDto> Resources { get; } = [];

    public ObservableCollection<PackageTemplateDto> Templates { get; } = [];

    /// <summary>Rooms/devices the edited service is limited to (none ticked = no limit).</summary>
    public ObservableCollection<ResourceChoice> ServiceResourceChoices { get; } = [];

    public IReadOnlyList<Option<ResourceKind?>> RequirementOptions { get; } =
        new[] { new Option<ResourceKind?>("Gerekmez", null) }.Concat(Enum.GetValues<ResourceKind>().Select(k => new Option<ResourceKind?>(BusinessProfileCatalog.ResourceKindName(k), k))).ToList();

    public IReadOnlyList<Option<ResourceKind>> KindOptions { get; } =
        Enum.GetValues<ResourceKind>().Select(k => new Option<ResourceKind>(BusinessProfileCatalog.ResourceKindName(k), k)).ToList();

    public bool CanManage => Shell?.Has(Permission.CatalogManage) ?? false;

    public override Task OnNavigatedToAsync(object? parameter) => RunAsync(async () =>
    {
        var info = await settings.GetBusinessInfoAsync();
        ShowPackages = info?.Features.Contains(ProfileFeature.SessionPackages) == true;
        ShowProcessing = info?.Features.Contains(ProfileFeature.ProcessingTimes) == true;
        await ReloadAsync();
        NewService();
        NewResource();
        NewTemplate();
    });

    partial void OnSelectedServiceChanged(ServiceDto? value)
    {
        if (value is null || _restoringSelection)
        {
            return;
        }

        _serviceId = value.Id;
        FillService(value);
    }

    private void FillService(ServiceDto value)
    {
        ServiceName = value.Name;
        ServiceCategory = value.Category;
        ServiceDuration = value.DurationMinutes.ToString(CultureInfo.InvariantCulture);
        ServicePrep = value.PrepMinutes.ToString(CultureInfo.InvariantCulture);
        ServiceCleanup = value.CleanupMinutes.ToString(CultureInfo.InvariantCulture);
        ServicePrice = (value.PriceMinor / 100m).ToString("0.##", TurkishText.Culture);
        ServiceRequires = RequirementOptions.FirstOrDefault(o => o.Value == value.RequiredResourceKind);
        ServiceActive = value.IsActive;
        ServiceProcessingStart = value.ProcessingStartMinutes.ToString(CultureInfo.InvariantCulture);
        ServiceProcessingMinutes = value.ProcessingMinutes.ToString(CultureInfo.InvariantCulture);
        ShowProcessing |= value.ProcessingMinutes > 0;
        foreach (var c in ServiceResourceChoices)
        {
            c.IsSelected = value.AllowedResourceIds?.Contains(c.Resource.Id) == true;
        }
    }

    partial void OnSelectedResourceChanged(ResourceDto? value)
    {
        if (value is null || _restoringSelection)
        {
            return;
        }

        _resourceId = value.Id;
        FillResource(value);
    }

    private void FillResource(ResourceDto value)
    {
        ResourceName = value.Name;
        ResourceKind = KindOptions.FirstOrDefault(k => k.Value == value.Kind);
        ResourceActive = value.IsActive;
    }

    partial void OnSelectedTemplateChanged(PackageTemplateDto? value)
    {
        if (value is null || _restoringSelection)
        {
            return;
        }

        _templateId = value.Id;
        FillTemplate(value);
    }

    private void FillTemplate(PackageTemplateDto value)
    {
        TemplateName = value.Name;
        TemplateService = Services.FirstOrDefault(s => s.Id == value.ServiceId);
        TemplateSessions = value.SessionCount.ToString(CultureInfo.InvariantCulture);
        TemplatePrice = (value.PriceMinor / 100m).ToString("0.##", TurkishText.Culture);
        TemplateValidity = value.ValidityDays?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        TemplateActive = value.IsActive;
    }

    [RelayCommand]
    private void NewService()
    {
        _serviceId = Guid.Empty;
        SelectedService = null;
        ServiceName = string.Empty;
        ServiceCategory = null;
        ServiceDuration = "30";
        ServicePrep = "0";
        ServiceCleanup = "0";
        ServicePrice = "0";
        ServiceRequires = RequirementOptions[0];
        ServiceActive = true;
        ServiceProcessingStart = "0";
        ServiceProcessingMinutes = "0";
        foreach (var c in ServiceResourceChoices)
        {
            c.IsSelected = false;
        }
    }

    [RelayCommand]
    private Task SaveServiceAsync() => RunAsync(async () =>
    {
        var price = Money.Parse(ServicePrice);
        if (!Check(price))
        {
            return;
        }

        if (!int.TryParse(ServiceDuration, out var duration) || !int.TryParse(ServicePrep, out var prep) || !int.TryParse(ServiceCleanup, out var cleanup))
        {
            ErrorMessage = "Süreler dakika olarak tam sayı girilmelidir.";
            return;
        }

        var allowed = ServiceResourceChoices.Where(c => c.IsSelected).Select(c => c.Resource.Id).ToList();
        if (!int.TryParse(ServiceProcessingStart, out var processingStart) || !int.TryParse(ServiceProcessingMinutes, out var processingMinutes))
        {
            ErrorMessage = "Bekleme süreleri dakika olarak tam sayı girilmelidir (yoksa 0).";
            return;
        }

        var r = await catalog.SaveServiceAsync(new ServiceDto(_serviceId, ServiceName, ServiceCategory, duration, prep, cleanup, price.Value.Minor, ServiceRequires?.Value, ServiceActive, allowed, processingStart, processingMinutes));
        if (Check(r))
        {
            _serviceId = r.Value;
            await ReloadAsync();
            if (Services.FirstOrDefault(s => s.Id == r.Value) is { } saved)
            {
                SelectedService = saved;
                FillService(saved);
            }

            InfoMessage = "Hizmet kaydedildi.";
        }
    });

    [RelayCommand]
    private void NewResource()
    {
        _resourceId = Guid.Empty;
        SelectedResource = null;
        ResourceName = string.Empty;
        ResourceKind = KindOptions[0];
        ResourceActive = true;
    }

    [RelayCommand]
    private Task SaveResourceAsync() => RunAsync(async () =>
    {
        var r = await catalog.SaveResourceAsync(new ResourceDto(_resourceId, ResourceName, ResourceKind?.Value ?? Core.ResourceKind.Room, ResourceActive, null));
        if (Check(r))
        {
            _resourceId = r.Value;
            await ReloadAsync();
            if (Resources.FirstOrDefault(x => x.Id == r.Value) is { } saved)
            {
                SelectedResource = saved;
                FillResource(saved);
            }

            InfoMessage = "Kaydedildi.";
        }
    });

    [RelayCommand]
    private void NewTemplate()
    {
        _templateId = Guid.Empty;
        SelectedTemplate = null;
        TemplateName = string.Empty;
        TemplateService = Services.FirstOrDefault();
        TemplateSessions = "8";
        TemplatePrice = "0";
        TemplateValidity = "365";
        TemplateActive = true;
    }

    [RelayCommand]
    private Task SaveTemplateAsync() => RunAsync(async () =>
    {
        var price = Money.Parse(TemplatePrice);
        if (!Check(price))
        {
            return;
        }

        if (TemplateService is null || !int.TryParse(TemplateSessions, out var sessions))
        {
            ErrorMessage = "Hizmet ve seans sayısı girilmelidir.";
            return;
        }

        int? validity = int.TryParse(TemplateValidity, out var v) ? v : null;
        var r = await catalog.SavePackageTemplateAsync(new PackageTemplateDto(_templateId, TemplateName, TemplateService.Id, TemplateService.Name, sessions, price.Value.Minor, validity, TemplateActive));
        if (Check(r))
        {
            _templateId = r.Value;
            await ReloadAsync();
            if (Templates.FirstOrDefault(t => t.Id == r.Value) is { } saved)
            {
                SelectedTemplate = saved;
                FillTemplate(saved);
            }

            InfoMessage = "Paket tanımı kaydedildi.";
        }
    });

    /// <summary>
    /// Reloads the three lists. What the forms hold stays as it is: the records they are editing are selected again,
    /// and the rooms/devices ticked for the service and the package's service are kept (saving a room used to untick
    /// every box of the service open on the other tab).
    /// </summary>
    private async Task ReloadAsync()
    {
        var ticked = ServiceResourceChoices.Where(c => c.IsSelected).Select(c => c.Resource.Id).ToHashSet();
        var templateServiceId = TemplateService?.Id;
        Services.Clear();
        foreach (var s in (await catalog.GetServicesAsync(includeInactive: true)).OrEmpty())
        {
            Services.Add(s);
        }

        Resources.Clear();
        ServiceResourceChoices.Clear();
        foreach (var r in (await catalog.GetResourcesAsync(includeInactive: true)).OrEmpty())
        {
            Resources.Add(r);
            if (r.IsActive)
            {
                ServiceResourceChoices.Add(new ResourceChoice(r));
            }
        }

        Templates.Clear();
        if (ShowPackages)
        {
            foreach (var t in (await catalog.GetPackageTemplatesAsync(includeInactive: true)).OrEmpty())
            {
                Templates.Add(t);
            }
        }

        _restoringSelection = true;
        try
        {
            SelectedService = Services.FirstOrDefault(x => x.Id == _serviceId);
            SelectedResource = Resources.FirstOrDefault(x => x.Id == _resourceId);
            SelectedTemplate = Templates.FirstOrDefault(x => x.Id == _templateId);
        }
        finally
        {
            _restoringSelection = false;
        }

        foreach (var c in ServiceResourceChoices)
        {
            c.IsSelected = ticked.Contains(c.Resource.Id);
        }

        if (templateServiceId is { } serviceId)
        {
            TemplateService = Services.FirstOrDefault(x => x.Id == serviceId);
        }
    }
}
