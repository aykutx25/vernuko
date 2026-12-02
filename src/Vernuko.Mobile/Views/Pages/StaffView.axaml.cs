using Avalonia;
using Avalonia.Interactivity;
using Vernuko.Mobile.Randevu;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// Personel (Uzmanlar, Teknisyenler…): the people on the left, the picked one's details, hours, services and leave on
/// the right (iPad); on a phone the person's page replaces the list. The view model's form is "new" when nothing is
/// selected, so the view remembers whether the form is open.
/// </summary>
public partial class StaffView : RandevuPage
{
    public static readonly StyledProperty<StaffViewModel?> VmProperty = AvaloniaProperty.Register<StaffView, StaffViewModel?>(nameof(Vm));

    public static readonly StyledProperty<string> FormTitleProperty = AvaloniaProperty.Register<StaffView, string>(nameof(FormTitle), string.Empty);

    public StaffView()
    {
        InitializeComponent();
    }

    public StaffViewModel? Vm
    {
        get => GetValue(VmProperty);
        set => SetValue(VmProperty, value);
    }

    /// <summary>The person's name as typed, or "Yeni personel".</summary>
    public string FormTitle
    {
        get => GetValue(FormTitleProperty);
        set => SetValue(FormTitleProperty, value);
    }

    protected override Type? ModelType => typeof(StaffViewModel);

    protected override void OnModelChanged(object model)
    {
        Vm = (StaffViewModel)model;
        UpdateTitle();
    }

    protected override void OnModelPropertyChanged(string? propertyName)
    {
        switch (propertyName)
        {
            case nameof(StaffViewModel.Selected) when Vm?.Selected is not null:
                IsDetailOpen = true;
                ScrollToTop("DetailScroll");
                UpdateTitle();
                break;
            case nameof(StaffViewModel.DisplayName):
            case nameof(StaffViewModel.Selected):
                UpdateTitle();
                break;
        }
    }

    private void UpdateTitle() =>
        FormTitle = Vm is null ? string.Empty : string.IsNullOrWhiteSpace(Vm.DisplayName) ? Vm.NewText : Vm.DisplayName.Trim();

    private void OnNew(object? sender, RoutedEventArgs e)
    {
        Vm?.NewCommand.Execute(null);
        IsDetailOpen = true;
        ScrollToTop("DetailScroll");
    }

    /// <summary>Back to the list; the selection is cleared so the same person can be opened again.</summary>
    private void OnBack(object? sender, RoutedEventArgs e)
    {
        Vm?.NewCommand.Execute(null);
        IsDetailOpen = false;
    }
}
