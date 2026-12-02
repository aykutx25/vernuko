using Avalonia;
using Avalonia.Controls;

namespace Vernuko.Mobile.Views;

/// <summary>
/// Base of the page screens. <see cref="IsWide"/> is true when the page itself has room for two columns (iPad,
/// landscape) — list and detail side by side; on a phone the detail replaces the list.
/// </summary>
public class MobilePage : UserControl
{
    /// <summary>Two columns from this page width (iPad landscape: about 930 pt next to the menu; iPad portrait: about 570).</summary>
    public const double TwoColumnsFrom = 760;

    public static readonly StyledProperty<bool> IsWideProperty = AvaloniaProperty.Register<MobilePage, bool>(nameof(IsWide));

    public bool IsWide
    {
        get => GetValue(IsWideProperty);
        set => SetValue(IsWideProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(UserControl);

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        IsWide = e.NewSize.Width >= TwoColumnsFrom;
        Classes.Set("wide", IsWide);
    }
}
