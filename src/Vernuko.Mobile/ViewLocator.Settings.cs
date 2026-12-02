using Avalonia.Controls;
using Vernuko.Mobile.Views.Pages;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile;

public sealed partial class ViewLocator
{
    /// <summary>
    /// Ayarlar and the sections it shows inside itself. "Çoklu bilgisayar" (MultiComputerViewModel) is left out on
    /// purpose: a phone or tablet is never a main or a connected computer.
    /// </summary>
    static partial void RegisterSettings(Dictionary<Type, Func<Control>> views)
    {
        views[typeof(SettingsViewModel)] = () => new SettingsView();
        views[typeof(MessagingSettingsViewModel)] = () => new MessagingSettingsView();
        views[typeof(CommissionRulesViewModel)] = () => new CommissionRulesView();
        views[typeof(ConsentTemplatesViewModel)] = () => new ConsentTemplatesView();
        views[typeof(UpdatesViewModel)] = () => new UpdatesView();
    }
}
