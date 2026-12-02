using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Vernuko.Mobile.Services;
using Vernuko.Presentation;

namespace Vernuko.Mobile.Views;

public partial class SetupWizardView : UserControl
{
    public static readonly StyledProperty<string> BackupHintProperty =
        AvaloniaProperty.Register<SetupWizardView, string>(nameof(BackupHint), "Yedekler bu cihazda şifrelenir; şifreyi yalnızca siz açabilirsiniz.");

    public SetupWizardView()
    {
        InitializeComponent();
    }

    /// <summary>The backup step's hint, in the device's words (the view model's says "bilgisayar").</summary>
    public string BackupHint
    {
        get => GetValue(BackupHintProperty);
        set => SetValue(BackupHintProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is SetupWizardViewModel wizard)
        {
            wizard.PropertyChanged += (_, args) =>
            {
                // A new step starts at the top.
                if (args.PropertyName == nameof(SetupWizardViewModel.Step))
                {
                    Scroller.Offset = default;
                }
            };
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (this.FindAncestorOfType<RootView>()?.Host?.Platform is { } platform)
        {
            BackupHint = $"Yedekler bu {platform.DeviceLocative} şifrelenir ve Dosyalar uygulamasında \"Vernuko\" klasöründe durur; şifreyi yalnızca siz açabilirsiniz.";
        }
    }
}
