using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Vernuko.BusinessProfiles;
using Vernuko.Mobile.Views;
using Vernuko.Mobile.Views.Pages;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Tests;

/// <summary>
/// The service ticket and customer screens in depth, on an iPhone and an iPad: a ticket's detail and its sections,
/// a status change, the intake form; a customer's card, each of its sections, the new-customer form. Every state is
/// tapped to like a person would (touch on the rendered screen), photographed, and checked for binding errors,
/// missing screens and anything wider than the screen.
/// </summary>
public class ServisScreenTests
{
    public static TheoryData<string> Devices() => new() { "iphone", "ipad" };

    private static Device DeviceNamed(string name) => name switch
    {
        "ipad" => Device.IPad,
        "ipad-dikey" => Device.IPadPortrait,
        _ => Device.IPhone,
    };

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Service_ticket_list_detail_and_actions(string deviceName)
    {
        var device = DeviceNamed(deviceName);
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(device, BusinessMode.TeknikServis, "servis-fis");
        await phone.LoginDemoAsync(BusinessMode.TeknikServis);
        await phone.GoAsync("servicetickets");
        var view = Screen.Page<ServiceTicketsView>(phone);
        var vm = Assert.IsType<ServiceTicketsViewModel>(view.DataContext);
        Assert.Equal(device == Device.IPad, view.IsWide);
        Assert.NotEmpty(vm.Tickets);
        Screen.Check(phone, "01-liste");

        // A ticket with an unlock code: asked first, then shown.
        var list = Screen.Named<ListBox>(phone, "TicketList");
        var locked = vm.Tickets.First(t => t.SerialNumber == "352099001761481");
        await Screen.TapItemAsync(phone, list, locked);
        Assert.Equal(locked.Id, vm.Ticket?.Summary.Id);
        Assert.True(Screen.Named<Control>(phone, "TicketDetail").IsEffectivelyVisible);
        Assert.Equal(device == Device.IPad, Screen.Named<Control>(phone, "ListPane").IsEffectivelyVisible);
        Screen.Check(phone, "02-fis");
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "RevealCodeButton"));
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "RevealCodeButton"));
        Assert.NotNull(phone.Host.Dialogs.Current);
        Screen.Check(phone, "03-sifre-sor");
        phone.Host.Dialogs.Current!.ConfirmCommand.Execute(null);
        await phone.SettleAsync();
        Assert.False(string.IsNullOrEmpty(vm.RevealedCode));
        Screen.Check(phone, "04-sifre-gosterildi");
        if (!view.IsWide)
        {
            await Screen.TapAsync(phone, Screen.Named<Control>(phone, "BackButton"));
            Assert.Null(vm.Ticket);
        }

        // A ticket waiting for the customer's approval.
        var pending = vm.Tickets.First(t => t.AwaitingApproval);
        await Screen.TapItemAsync(phone, list, pending);
        Assert.Equal(pending.Id, vm.Ticket?.Summary.Id);
        Screen.Check(phone, "05-fis-islem");
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "ApproveButton"), 330);
        Screen.Check(phone, "06-fis-onay");

        // The customer approved: the ticket moves on, a message confirms it.
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "ApproveButton"));
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "ApproveButton"));
        Assert.False(vm.IsApprovalPending);
        Assert.True(vm.HasInfo, vm.ErrorMessage);
        Screen.Check(phone, "07-onaylandi");

        // A status change with the tiles.
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "StatusAwaitingParts"));
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "StatusAwaitingParts"));
        Assert.Equal(ServiceDesk.TicketStatus.AwaitingParts, vm.Ticket?.Summary.Status);
        Screen.Check(phone, "08-durum-parca-bekliyor");

        // Parts and labour: a suggestion while typing, then the part is added.
        await Screen.ScrollToTopAsync(phone);
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "PartsTab"), 120);
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "PartsTab"));
        Screen.Check(phone, "09-parcalar");
        var part = vm.Parts.First(p => p.IsActive && p.Stock > 0);
        vm.PartCode = part.Name[..Math.Min(4, part.Name.Length)];
        await phone.SettleAsync();
        Assert.NotEmpty(view.PartSuggestions);
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "PartBox"), 120);
        Screen.Check(phone, "10-parca-oneri");
        var target = view.PartSuggestions.FirstOrDefault(p => p.Id == part.Id) ?? view.PartSuggestions[0];
        await Screen.TapAsync(phone, Screen.All<Button>(phone).First(b => ReferenceEquals(b.DataContext, target)));
        Assert.Empty(view.PartSuggestions);
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "AddPartButton"));
        Assert.True(vm.Ticket!.Lines.Count > 0, vm.ErrorMessage);
        vm.LaborItem = vm.LaborItems.FirstOrDefault();
        await phone.SettleAsync();
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "AddLaborButton"));
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "AddLaborButton"));
        Assert.True(vm.Ticket!.Lines.Count > 1, vm.ErrorMessage);
        await Screen.ScrollToTopAsync(phone);
        Screen.Check(phone, "11-parca-iscilik-eklendi");

        // Delivery and the ticket's history.
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "DeliveryTab"));
        Screen.Check(phone, "12-teslim");
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "HistoryTab"));
        Screen.Check(phone, "13-gecmis");

        // A delivered ticket (all tickets).
        if (!view.IsWide)
        {
            await Screen.TapAsync(phone, Screen.Named<Control>(phone, "BackButton"));
            Assert.Null(vm.Ticket);
            Assert.True(Screen.Named<Control>(phone, "ListPane").IsEffectivelyVisible);
        }

        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "AllTicketsButton"));
        Assert.False(vm.OpenOnly);
        Screen.Check(phone, "14-tum-fisler");
        var delivered = vm.Tickets.First(t => t.Status == ServiceDesk.TicketStatus.Delivered);
        await Screen.TapItemAsync(phone, Screen.Named<ListBox>(phone, "TicketList"), delivered);
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "DeliveryTab"));
        Assert.False(vm.IsOpenTicket);
        Screen.Check(phone, "15-teslim-edilmis");

        // A ticket just received: diagnosis starts with one tap.
        if (!view.IsWide)
        {
            await Screen.TapAsync(phone, Screen.Named<Control>(phone, "BackButton"));
        }

        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "OpenOnlyButton"));
        var received = vm.Tickets.First(t => t.Status == ServiceDesk.TicketStatus.Received);
        await Screen.TapItemAsync(phone, Screen.Named<ListBox>(phone, "TicketList"), received);
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "WorkTab"));
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "StatusDiagnosing"));
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "StatusDiagnosing"));
        Assert.Equal(ServiceDesk.TicketStatus.Diagnosing, vm.Ticket?.Summary.Status);
        Screen.Check(phone, "16-ariza-tespitinde");
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Service_ticket_intake_form(string deviceName)
    {
        var device = DeviceNamed(deviceName);
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(device, BusinessMode.TeknikServis, "servis-kabul");
        await phone.LoginDemoAsync(BusinessMode.TeknikServis);
        await phone.GoAsync("servicetickets");
        var view = Screen.Page<ServiceTicketsView>(phone);
        var vm = Assert.IsType<ServiceTicketsViewModel>(view.DataContext);
        if (view.IsWide)
        {
            Screen.Check(phone, "01-bos-detay");
        }

        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "NewTicketButton"));
        Assert.True(vm.IsEditingIntake);
        Assert.True(Screen.Named<Control>(phone, "IntakeForm").IsEffectivelyVisible);
        Screen.Check(phone, "02-kabul-bos");

        // Saving without a customer: the reason is shown.
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "SaveIntakeButton"));
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "SaveIntakeButton"));
        Assert.True(vm.HasError);
        Screen.Check(phone, "03-kabul-musteri-yok");

        await Screen.ScrollToTopAsync(phone);
        vm.CustomerSearch = "Ay";
        await Screen.WaitAsync(phone, () => vm.CustomerResults.Count > 0);
        Screen.Check(phone, "04-kabul-musteri-ara");
        var row = Screen.All<Button>(phone).First(b => ReferenceEquals(b.DataContext, vm.CustomerResults[0]));
        await Screen.TapAsync(phone, row);
        Assert.NotNull(vm.Customer);

        vm.Brand = "Telsa";
        vm.Model = "T12 Pro";
        vm.Serial = "352099001761481";
        vm.Complaint = "Ekran titriyor, zaman zaman dokunmatik tepki vermiyor.";
        vm.Accessories = "Kılıf";
        vm.Condition = "Köşede ezik";
        vm.OnSite = true;
        vm.SiteAddress = "Bağdat Cad. No: 12, Kadıköy";
        await Screen.WaitAsync(phone, () => vm.DeviceHistory.Count > 0);
        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "IntakeForm"), 260);
        Screen.Check(phone, "05-kabul-dolu");

        await Screen.ScrollToAsync(phone, Screen.Named<Control>(phone, "SaveIntakeButton"));
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "SaveIntakeButton"));
        Assert.False(vm.IsEditingIntake, vm.ErrorMessage);
        Assert.NotNull(vm.Ticket);
        Screen.Check(phone, "06-kabul-kaydedildi");

        // Editing the intake of the new ticket, then back.
        await Screen.TapAsync(phone, Screen.Named<Control>(phone, "EditIntakeButton"));
        Assert.True(vm.IsEditingIntake);
        Screen.Check(phone, "07-kabul-duzenle");
        if (!view.IsWide)
        {
            await Screen.TapAsync(phone, Screen.Named<Control>(phone, "BackButton"));
            Assert.False(vm.IsEditingIntake);
            Assert.NotNull(vm.Ticket);
            await Screen.TapAsync(phone, Screen.Named<Control>(phone, "BackButton"));
            Assert.Null(vm.Ticket);
            Screen.Check(phone, "08-listeye-don");
        }
    }
}

/// <summary>Finding, tapping and photographing things on the simulated screen.</summary>
internal static class Screen
{
    public static T Page<T>(Phone phone)
        where T : Control =>
        phone.Root.GetVisualDescendants().OfType<T>().Single();

    public static IEnumerable<T> All<T>(Phone phone)
        where T : Control =>
        phone.Root.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible);

    public static T Named<T>(Phone phone, string name)
        where T : Control =>
        phone.Root.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} named {name} on screen.");

    /// <summary>A finger on the middle of the control (it must be on screen and not covered).</summary>
    public static async Task TapAsync(Phone phone, Control control)
    {
        await phone.SettleAsync();
        Assert.True(control.IsEffectivelyVisible, $"{control.Name ?? control.GetType().Name} is not visible.");
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), phone.Window)
                     ?? throw new InvalidOperationException("Not on screen.");
        Assert.InRange(center.Y, 0, phone.Device.Height);
        Assert.InRange(center.X, 0, phone.Device.Width);
        var hit = phone.Window.InputHitTest(center) as Visual;
        Assert.True(hit is not null && (hit == control || hit.GetVisualAncestors().Contains(control)),
            $"{control.Name ?? control.GetType().Name} is covered by {hit?.GetType().Name} at {center}, in "
            + string.Join(" < ", hit?.GetVisualAncestors().Take(8).Select(a => a.GetType().Name + (a is Control { Name: { } n } ? "#" + n : string.Empty)) ?? []));
        var finger = phone.Window.TouchBegin(center, RawInputModifiers.None);
        phone.Window.TouchEnd(finger, center, RawInputModifiers.None);
        await phone.SettleAsync();
    }

    public static async Task TapItemAsync(Phone phone, ListBox list, object item)
    {
        list.ScrollIntoView(item);
        await phone.SettleAsync();
        var container = list.ContainerFromItem(item) ?? throw new InvalidOperationException("Row not realized.");
        await TapAsync(phone, container);
        await Task.Delay(30);
        await phone.SettleAsync();
    }

    /// <summary>Scrolls the screen's scroll view so the control is near the top (as a finger would).</summary>
    public static async Task ScrollToAsync(Phone phone, Control control, double above = 90)
    {
        await phone.SettleAsync();
        var scroll = control.GetVisualAncestors().OfType<ScrollViewer>().First();
        var y = control.TranslatePoint(default, (Visual)scroll.Content!)?.Y ?? 0;
        scroll.Offset = new Vector(0, Math.Max(0, y - above));
        await phone.SettleAsync();
    }

    public static async Task ScrollToTopAsync(Phone phone)
    {
        foreach (var scroll in All<ScrollViewer>(phone))
        {
            scroll.Offset = default;
        }

        await phone.SettleAsync();
    }

    /// <summary>Waits for a debounced search (a quarter second in the view models).</summary>
    public static async Task WaitAsync(Phone phone, Func<bool> done)
    {
        for (var i = 0; i < 40 && !done(); i++)
        {
            await Task.Delay(50);
            await phone.SettleAsync();
        }

        Assert.True(done(), "Timed out.");
    }

    /// <summary>Screenshot, no binding errors, no missing screen, nothing wider than the screen.</summary>
    public static void Check(Phone phone, string name)
    {
        phone.Shot(name);
        Expect.NoBindingErrors($"{phone.Label} {phone.Device.Name} {name}");
        Assert.Empty(phone.MissingScreens());
        var overflow = phone.Root.GetVisualDescendants().OfType<Control>()
            .Where(c => c.IsEffectivelyVisible && c is TextBlock or Button or TextBox or ComboBox or Border)
            .Select(c => (Control: c, Box: c.TranslatePoint(default, phone.Window) is { } p ? new Rect(p, c.Bounds.Size) : default))
            .Where(x => x.Box.Width > 0 && x.Box.Right > phone.Device.Width + 0.5 && !IsClipped(x.Control, phone))
            .Select(x => $"{x.Control.GetType().Name} {x.Control.Name} '{(x.Control as TextBlock)?.Text}' right={x.Box.Right:0} in "
                         + string.Join(" < ", x.Control.GetVisualAncestors().Take(6).Select(a => a.GetType().Name + (a is Control { Name: { } n } ? "#" + n : string.Empty))))
            .ToList();
        Assert.True(overflow.Count == 0, $"{name}: wider than the screen:\n" + string.Join("\n", overflow.Take(10)));
    }

    /// <summary>Inside something that scrolls sideways on purpose (a text box's own text), or a scroll bar's parts.</summary>
    private static bool IsClipped(Control control, Phone phone) =>
        control.GetVisualAncestors().Any(a => a is Avalonia.Controls.Primitives.ScrollBar
                                              || (a is ScrollViewer s && s.HorizontalScrollBarVisibility != Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled));
}
