using Avalonia;
using Avalonia.Controls;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>
/// The appointment form (new or moving one), shown by <see cref="AppointmentsView"/> in place of the agenda on a phone
/// and in the side column on an iPad. Save stays at the bottom of the screen; problems are shown right above it.
/// </summary>
public partial class AppointmentEditorView : UserControl
{
    public static readonly StyledProperty<AppointmentEditorViewModel?> VmProperty = AvaloniaProperty.Register<AppointmentEditorView, AppointmentEditorViewModel?>(nameof(Vm));

    public AppointmentEditorView()
    {
        InitializeComponent();
    }

    /// <summary>The form's view model for bindings inside item templates (kept while the form is being closed).</summary>
    public AppointmentEditorViewModel? Vm
    {
        get => GetValue(VmProperty);
        set => SetValue(VmProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is AppointmentEditorViewModel vm)
        {
            Vm = vm;
        }
    }
}
