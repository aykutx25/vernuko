using Avalonia.Controls;
using Avalonia.Interactivity;
using Vernuko.Application.Services;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>Gizli notlar inside the customer card (psychology, counselling and law profiles).</summary>
public partial class PrivateNotesView : UserControl
{
    public PrivateNotesView()
    {
        InitializeComponent();
    }

    private void OnDelete(object? sender, RoutedEventArgs e)
    {
        if (DataContext is PrivateNotesViewModel vm && sender is Control { DataContext: PrivateNoteDto note })
        {
            vm.DeleteCommand.Execute(note);
        }
    }
}
