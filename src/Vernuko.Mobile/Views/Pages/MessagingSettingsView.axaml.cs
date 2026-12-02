using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>Ayarlar › Hatırlatma ve mesajlar (the business's own SMS / WhatsApp account), inside the settings page.</summary>
public partial class MessagingSettingsView : UserControl
{
    public static readonly StyledProperty<string> OnThisDeviceProperty =
        AvaloniaProperty.Register<MessagingSettingsView, string>(nameof(OnThisDevice), DeviceWords.IPhone.OnThis);

    public MessagingSettingsView()
    {
        InitializeComponent();
    }

    /// <summary>"bu iPhone'da" / "bu iPad'de" (the view model's wording speaks of a Windows account).</summary>
    public string OnThisDevice
    {
        get => GetValue(OnThisDeviceProperty);
        private set => SetValue(OnThisDeviceProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (this.FindAncestorOfType<RootView>()?.Host?.Platform is { } platform)
        {
            OnThisDevice = (platform.DeviceWord == "iPad" ? DeviceWords.IPad : DeviceWords.IPhone).OnThis;
        }
    }
}
