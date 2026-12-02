using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Vernuko.Mobile.Views;
using Vernuko.Mobile.Views.Pages;

using Vernuko.Presentation;
using Vernuko.Presentation.Common;
using Vernuko.Presentation.Dialogs;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile;

/// <summary>
/// View model → phone/tablet screen. An explicit list (no reflection), so the iOS build can trim safely. Pages that
/// are not in the iPhone/iPad version yet are left out here and hidden from the menu (<see cref="IsSupported"/>).
/// </summary>
public sealed class ViewLocator : IDataTemplate
{
    private static readonly Dictionary<Type, Func<Control>> Views = new()
    {
        [typeof(SetupWizardViewModel)] = () => new SetupWizardView(),
        [typeof(LoginViewModel)] = () => new LoginView(),
        [typeof(LockViewModel)] = () => new LockView(),
        [typeof(ShellViewModel)] = () => new ShellView(),
        [typeof(PaymentsViewModel)] = () => new PaymentsView(),
    };

    public const string MissingText = "Bu ekran telefonda henüz yok.";

    public static bool IsSupported(Type viewModelType) => Views.ContainsKey(viewModelType);

    public Control? Build(object? param) =>
        param is not null && Views.TryGetValue(param.GetType(), out var create)
            ? create()
            : new TextBlock { Text = MissingText, Margin = new Avalonia.Thickness(20) };

    public bool Match(object? data) => data is ViewModelBase;
}
