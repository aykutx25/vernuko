using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Vernuko.Mobile.Views;
using Vernuko.Mobile.Views.Pages;
using Vernuko.Presentation;
using Vernuko.Presentation.Common;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile;

/// <summary>
/// View model → phone/tablet screen. An explicit list (no reflection), so the iOS build can trim safely. Pages that
/// are not in the iPhone/iPad version are left out here and hidden from the menu (<see cref="IsSupported"/>).
/// Each area registers its screens in its own file (ViewLocator.Randevu.cs, ViewLocator.Stok.cs…).
/// </summary>
public sealed partial class ViewLocator : IDataTemplate
{
    public const string MissingText = "Bu ekran telefonda henüz yok.";

    private static readonly Dictionary<Type, Func<Control>> Views = Build();

    public static bool IsSupported(Type viewModelType) => Views.ContainsKey(viewModelType);

    public Control? Build(object? param)
    {
        var control = param is not null && Views.TryGetValue(param.GetType(), out var create)
            ? create()
            : new TextBlock { Text = MissingText, Margin = new Avalonia.Thickness(20) };

        // Each screen keeps its own view model. Otherwise, while the shell swaps pages, the old screen inherits the
        // new page's view model for a moment and its compiled bindings fail.
        control.DataContext = param;
        return control;
    }

    public bool Match(object? data) => data is ViewModelBase;

    private static Dictionary<Type, Func<Control>> Build()
    {
        var views = new Dictionary<Type, Func<Control>>
        {
            [typeof(SetupWizardViewModel)] = () => new SetupWizardView(),
            [typeof(LoginViewModel)] = () => new LoginView(),
            [typeof(LockViewModel)] = () => new LockView(),
            [typeof(ShellViewModel)] = () => new ShellView(),
            [typeof(PaymentsViewModel)] = () => new PaymentsView(),
        };
        RegisterRandevu(views);
        RegisterStok(views);
        RegisterServis(views);
        RegisterSettings(views);
        return views;
    }

    /// <summary>Calendar, appointments, services, staff, packages, waitlist, reports (ViewLocator.Randevu.cs).</summary>
    static partial void RegisterRandevu(Dictionary<Type, Func<Control>> views);

    /// <summary>Sales, products and stock, purchases, counting, the payment dialog (ViewLocator.Stok.cs).</summary>
    static partial void RegisterStok(Dictionary<Type, Func<Control>> views);

    /// <summary>Service tickets, customers and their records, gift cards (ViewLocator.Servis.cs).</summary>
    static partial void RegisterServis(Dictionary<Type, Func<Control>> views);

    /// <summary>Settings and their sections, backup (ViewLocator.Settings.cs).</summary>
    static partial void RegisterSettings(Dictionary<Type, Func<Control>> views);
}
