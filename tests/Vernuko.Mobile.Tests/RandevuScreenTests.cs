using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Vernuko.Appointments;
using Vernuko.BusinessProfiles;
using Vernuko.Mobile.Views.Pages;
using Vernuko.Presentation.Dialogs;
using Vernuko.Presentation.Pages;

namespace Vernuko.Mobile.Tests;

/// <summary>
/// The Randevu screens beyond their first view, on an iPhone and an iPad (landscape and portrait): the appointment form
/// (new and moving an existing one), an appointment's detail and actions, staff, service, package and waitlist forms, the
/// package sale sheet. Every state is screenshotted; binding errors and missing screens fail the test.
/// </summary>
public class RandevuScreenTests
{
    public static TheoryData<string> Devices() => new() { "iphone", "ipad", "ipad-dikey" };

    private static Device DeviceOf(string name) => name switch
    {
        "ipad" => Device.IPad,
        "ipad-dikey" => Device.IPadPortrait,
        _ => Device.IPhone,
    };

    private static async Task<Phone> SignedInAsync(string device)
    {
        BindingErrors.Sink.Take();
        var phone = await Phone.StartAsync(DeviceOf(device), BusinessMode.Randevu, "randevu-detay");
        await phone.LoginDemoAsync(BusinessMode.Randevu);
        return phone;
    }

    private static void Check(Phone phone, string where)
    {
        Expect.NoBindingErrors($"{phone.Device.Name} {where}");
        Assert.Empty(phone.MissingScreens());
    }

    private static async Task ShotAsync(Phone phone, string name)
    {
        await phone.SettleAsync();
        phone.Shot(name);
        Check(phone, name);
    }

    private static T View<T>(Phone phone)
        where T : Control => phone.Root.GetVisualDescendants().OfType<T>().First(v => v.IsEffectivelyVisible);

    /// <summary>A tap on a button: its Click handlers and its command, as a finger would.</summary>
    private static async Task TapAsync(Phone phone, Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (button.Command is { } command && command.CanExecute(button.CommandParameter))
        {
            command.Execute(button.CommandParameter);
        }

        await phone.SettleAsync();
    }

    private static Button ButtonFor(Phone phone, object dataContext) =>
        phone.Root.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && ReferenceEquals(b.DataContext, dataContext));

    /// <summary>A visible button showing this text on the page (not in the shell's menu).</summary>
    private static Button ButtonWithText(Phone phone, string text) =>
        phone.Root.GetVisualDescendants().OfType<ContentControl>().First(c => ReferenceEquals(c.Content, phone.Shell.CurrentPage)).GetVisualDescendants()
            .OfType<Button>().First(b => b.IsEffectivelyVisible
                && (Equals(b.Content, text) || b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text)));

    private static List<Button> ButtonsWithText(Phone phone, string text) =>
        phone.Root.GetVisualDescendants().OfType<ContentControl>().First(c => ReferenceEquals(c.Content, phone.Shell.CurrentPage)).GetVisualDescendants()
            .OfType<Button>().Where(b => b.IsEffectivelyVisible
                && (Equals(b.Content, text) || b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text))).ToList();

    private static async Task ScrollToEndAsync(Phone phone, string scrollName)
    {
        // An empty name: the page's own (unnamed) scroll viewers.
        foreach (var scroll in phone.Root.GetVisualDescendants().OfType<ScrollViewer>()
                     .Where(s => s.IsEffectivelyVisible && (string.IsNullOrEmpty(scrollName) ? string.IsNullOrEmpty(s.Name) : s.Name == scrollName)))
        {
            scroll.ScrollToEnd();
        }

        await phone.SettleAsync();
    }

    private static async Task WaitAsync(Phone phone, Func<bool> condition)
    {
        for (var i = 0; i < 60 && !condition(); i++)
        {
            await Task.Delay(25);
            await phone.SettleAsync();
        }

        Assert.True(condition());
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Home(string device)
    {
        await using var phone = await SignedInAsync(device);
        await phone.GoAsync("home");
        await ShotAsync(phone, "home");
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Appointments_day_detail_and_actions(string device)
    {
        await using var phone = await SignedInAsync(device);
        await phone.GoAsync("appointments");
        var vm = Assert.IsType<AppointmentsViewModel>(phone.Shell.CurrentPage);
        await ShotAsync(phone, "randevu-01-gun");

        var view = View<AppointmentsView>(phone);
        await TapAsync(phone, phone.Root.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("filter")));
        Assert.True(view.ShowFilters);
        await ShotAsync(phone, "randevu-02-filtre");
        await TapAsync(phone, phone.Root.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("filter")));

        // An appointment: its detail with every action.
        var row = vm.Rows.OfType<AppointmentRow>().First(r => r.Actions.Count > 0);
        await TapAsync(phone, ButtonFor(phone, row));
        Assert.Same(row, view.SelectedRow);
        Assert.True(view.ShowRowDetail);
        await ShotAsync(phone, "randevu-03-ayrinti");
        await ScrollToEndAsync(phone, "DetailScroll");
        await ShotAsync(phone, "randevu-04-ayrinti-islemler");

        // A status change keeps the same appointment open, with its new status.
        var action = row.Actions.First(a => !a.IsDestructive);
        var actionButton = phone.Root.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.DataContext is StatusAction s && s.Label == action.Label);
        await TapAsync(phone, actionButton);
        await WaitAsync(phone, () => view.SelectedRow is { } r && r.Item.Id == row.Item.Id && r.Status == action.Target);
        await ShotAsync(phone, "randevu-05-durum-degisti");

        // Move it: the form opens with the appointment filled in.
        vm.RescheduleCommand.Execute(view.SelectedRow);
        await WaitAsync(phone, () => vm.Editor is { IsReschedule: true });
        await ShotAsync(phone, "randevu-06-tasi");
        vm.CloseEditorCommand.Execute(null);
        await phone.SettleAsync();
        Assert.Null(vm.Editor);
        Assert.True(view.ShowRowDetail);

        // Take a payment: the shell's sheet.
        vm.TakePaymentCommand.Execute(view.SelectedRow);
        await phone.SettleAsync();
        Assert.IsType<PaymentDialogViewModel>(phone.Shell.Overlay);
        phone.Shot("randevu-07-odeme");
        Expect.NoBindingErrors("randevu ödeme");
        phone.Shell.CloseOverlay();
        await phone.SettleAsync();

        if (!view.IsWide)
        {
            await TapAsync(phone, ButtonWithText(phone, "Randevular"));
            Assert.Null(view.SelectedRow);
            Assert.False(view.ShowDetail);
        }

        // A day without appointments.
        vm.SelectedDate = vm.SelectedDate.AddDays(9);
        await WaitAsync(phone, () => vm.IsEmpty);
        await ShotAsync(phone, "randevu-08-bos-gun");
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Appointment_form_new(string device)
    {
        await using var phone = await SignedInAsync(device);
        await phone.GoAsync("appointments");
        var vm = Assert.IsType<AppointmentsViewModel>(phone.Shell.CurrentPage);
        await TapAsync(phone, ButtonWithText(phone, "Yeni randevu"));
        await WaitAsync(phone, () => vm.Editor is { Slots.Count: > 0 });
        await ShotAsync(phone, "randevu-10-yeni");

        var editor = vm.Editor!;
        editor.CustomerSearch = "Ay";
        await WaitAsync(phone, () => editor.CustomerResults.Count > 0);
        await ShotAsync(phone, "randevu-11-yeni-musteri-ara");
        editor.SelectedCustomer = editor.CustomerResults[0];
        editor.IsRecurring = true;
        await ScrollToEndAsync(phone, "FormScroll");
        await ShotAsync(phone, "randevu-12-yeni-alt");

        editor.StartAddCustomerCommand.Execute(null);
        await ScrollToEndAsync(phone, "FormScroll");
        var scroll = phone.Root.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Name == "FormScroll");
        scroll.ScrollToHome();
        await ShotAsync(phone, "randevu-13-yeni-musteri-ekle");

        editor.CancelCommand.Execute(null);
        await phone.SettleAsync();
        Assert.Null(vm.Editor);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Appointments_week_and_month(string device)
    {
        await using var phone = await SignedInAsync(device);
        await phone.GoAsync("appointments");
        var vm = Assert.IsType<AppointmentsViewModel>(phone.Shell.CurrentPage);
        var view = View<AppointmentsView>(phone);

        await TapAsync(phone, ButtonWithText(phone, "Hafta"));
        await WaitAsync(phone, () => vm.View == CalendarView.Week && vm.WeekDays.Count == 7);
        await ShotAsync(phone, "randevu-20-hafta");

        // A week item opens its day and the appointment.
        var item = vm.WeekDays.SelectMany(d => d.Items).First();
        await TapAsync(phone, ButtonFor(phone, item));
        await WaitAsync(phone, () => view.SelectedRow?.Item.Id == item.Id);
        Assert.Equal(CalendarView.Day, vm.View);
        await ShotAsync(phone, "randevu-21-hafta-randevu");
        if (!view.IsWide)
        {
            await TapAsync(phone, ButtonWithText(phone, "Randevular"));
        }

        await TapAsync(phone, ButtonWithText(phone, "Ay"));
        await WaitAsync(phone, () => vm.View == CalendarView.Month && vm.MonthCells.Count == 42);
        await ShotAsync(phone, "randevu-22-ay");

        var today = vm.MonthCells.First(c => c.IsToday);
        await TapAsync(phone, ButtonFor(phone, today));
        await WaitAsync(phone, () => vm.View == CalendarView.Day);
        await ShotAsync(phone, "randevu-23-ay-gun");
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Staff_list_person_and_new(string device)
    {
        await using var phone = await SignedInAsync(device);
        await phone.GoAsync("staff");
        var vm = Assert.IsType<StaffViewModel>(phone.Shell.CurrentPage);
        var view = View<StaffView>(phone);
        await ShotAsync(phone, "personel-01-liste");

        vm.Selected = vm.Staff[0];
        await phone.SettleAsync();
        Assert.True(view.IsDetailOpen);
        Assert.Equal(vm.Staff[0].DisplayName, view.FormTitle);
        await ShotAsync(phone, "personel-02-kisi");
        vm.UseBusinessHours = false;
        await phone.SettleAsync();
        await ScrollToEndAsync(phone, "DetailScroll");
        await ShotAsync(phone, "personel-03-saatler-izin");

        if (!view.IsWide)
        {
            await TapAsync(phone, ButtonWithText(phone, vm.Title));
            Assert.False(view.IsDetailOpen);
            Assert.Null(vm.Selected);
        }

        await TapAsync(phone, ButtonWithText(phone, "Yeni"));
        Assert.True(view.IsDetailOpen);
        Assert.Null(vm.Selected);
        await ShotAsync(phone, "personel-04-yeni");
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Catalog_service_room_and_package_definition(string device)
    {
        await using var phone = await SignedInAsync(device);
        await phone.GoAsync("catalog");
        var vm = Assert.IsType<CatalogViewModel>(phone.Shell.CurrentPage);
        var view = View<CatalogView>(phone);
        await ShotAsync(phone, "hizmet-01-liste");

        vm.SelectedService = vm.Services.First(s => s.AllowedResourceIds is { Count: > 0 });
        await phone.SettleAsync();
        Assert.True(view.IsDetailOpen);
        Assert.Equal(CatalogView.ServiceForm, view.Form);
        await ShotAsync(phone, "hizmet-02-hizmet");
        await ScrollToEndAsync(phone, "DetailScroll");
        await ShotAsync(phone, "hizmet-03-hizmet-alt");

        if (!view.IsWide)
        {
            await TapAsync(phone, ButtonWithText(phone, vm.Title));
            Assert.False(view.IsDetailOpen);
            await ScrollToEndAsync(phone, string.Empty);
        }

        vm.SelectedResource = vm.Resources[0];
        await phone.SettleAsync();
        Assert.Equal(CatalogView.ResourceForm, view.Form);
        Assert.Null(vm.SelectedService);
        await ShotAsync(phone, "hizmet-04-oda");

        if (!view.IsWide)
        {
            await TapAsync(phone, ButtonWithText(phone, vm.Title));
        }

        // The third "Yeni": a new package definition.
        await TapAsync(phone, ButtonsWithText(phone, "Yeni")[2]);
        Assert.Equal(CatalogView.TemplateForm, view.Form);
        Assert.True(view.IsDetailOpen);
        await ShotAsync(phone, "hizmet-05-paket-tanimi");
    }

    [AvaloniaTheory]
    [InlineData("iphone")]
    [InlineData("ipad")]
    public async Task Catalog_as_labour_in_teknik_servis(string device)
    {
        BindingErrors.Sink.Take();
        await using var phone = await Phone.StartAsync(DeviceOf(device), BusinessMode.TeknikServis, "servis-detay");
        await phone.LoginDemoAsync(BusinessMode.TeknikServis);
        await phone.GoAsync("catalog");
        var vm = Assert.IsType<CatalogViewModel>(phone.Shell.CurrentPage);
        Assert.Equal("İşçilik", vm.Title);
        await ShotAsync(phone, "iscilik-01-liste");
        if (vm.Services.Count > 0)
        {
            vm.SelectedService = vm.Services[0];
        }
        else
        {
            await TapAsync(phone, ButtonWithText(phone, "Yeni"));
        }

        await ShotAsync(phone, "iscilik-02-kalem");
        await phone.GoAsync("staff");
        await ShotAsync(phone, "iscilik-03-teknisyenler");
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Packages_detail_and_sale_sheet(string device)
    {
        await using var phone = await SignedInAsync(device);
        await phone.GoAsync("packages");
        var vm = Assert.IsType<PackagesViewModel>(phone.Shell.CurrentPage);
        var view = View<PackagesView>(phone);
        await WaitAsync(phone, () => vm.Items.Count > 0);
        await ShotAsync(phone, "paket-01-liste");

        vm.Selected = vm.Items[0];
        await WaitAsync(phone, () => view.IsDetailOpen && vm.Ledger.Count >= 0);
        await ShotAsync(phone, "paket-02-ayrinti");
        await ScrollToEndAsync(phone, "DetailScroll");
        await ShotAsync(phone, "paket-03-ayrinti-gecmis");

        if (!view.IsWide)
        {
            await TapAsync(phone, ButtonWithText(phone, "Paketler"));
            Assert.False(view.IsDetailOpen);
            Assert.Null(vm.Selected);
        }

        await TapAsync(phone, ButtonWithText(phone, "Paket satışı"));
        var sale = await WaitForAsync(phone, () => phone.Shell.Overlay as SellPackageDialogViewModel);
        await ShotAsync(phone, "paket-04-satis");
        sale.CustomerSearch = "Ze";
        await WaitAsync(phone, () => sale.CustomerResults.Count > 0);
        await ShotAsync(phone, "paket-05-satis-musteri");
        sale.Customer = sale.CustomerResults[0];
        sale.CancelCommand.Execute(null);
        await phone.SettleAsync();
        Assert.Null(phone.Shell.Overlay);

        vm.SearchText = "bulunmayan müşteri";
        await WaitAsync(phone, () => vm.Items.Count == 0);
        await ShotAsync(phone, "paket-06-bos");
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Waitlist_empty_add_and_entry(string device)
    {
        await using var phone = await SignedInAsync(device);
        await phone.GoAsync("waitlist");
        var vm = Assert.IsType<WaitlistViewModel>(phone.Shell.CurrentPage);
        var view = View<WaitlistView>(phone);
        await ShotAsync(phone, "bekleme-01-bos");

        if (!view.IsWide)
        {
            await TapAsync(phone, ButtonWithText(phone, "Ekle"));
            Assert.True(view.IsDetailOpen);
        }

        vm.CustomerSearch = "Elif";
        await WaitAsync(phone, () => vm.CustomerResults.Count > 0);
        await ShotAsync(phone, "bekleme-02-ekle");
        vm.Customer = vm.CustomerResults[0];
        vm.PreferredTime = "hafta içi öğleden sonra";
        await vm.AddCommand.ExecuteAsync(null);
        await WaitAsync(phone, () => vm.Items.Count == 1);
        Assert.False(view.IsDetailOpen);
        await ShotAsync(phone, "bekleme-03-liste");
    }

    [AvaloniaTheory]
    [MemberData(nameof(Devices))]
    public async Task Reports(string device)
    {
        await using var phone = await SignedInAsync(device);

        // Two finished appointments, so the busy-ness bars have something to show.
        await phone.GoAsync("appointments");
        var appointments = Assert.IsType<AppointmentsViewModel>(phone.Shell.CurrentPage);
        foreach (var row in appointments.Rows.OfType<AppointmentRow>().Where(r => r.Actions.Any(a => a.Target == AppointmentStatus.Completed)).Take(2).ToList())
        {
            await appointments.ChangeStatusCommand.ExecuteAsync(new object[] { row, row.Actions.First(a => a.Target == AppointmentStatus.Completed) });
        }

        await phone.GoAsync("reports");
        var vm = Assert.IsType<ReportsViewModel>(phone.Shell.CurrentPage);
        await WaitAsync(phone, () => vm.Report is not null);
        await ShotAsync(phone, "rapor-01");
        await ScrollToEndAsync(phone, string.Empty);
        await ShotAsync(phone, "rapor-02-alt");
        await TapAsync(phone, ButtonWithText(phone, "Bugün"));
        Assert.Equal("today", View<ReportsView>(phone).Range);
        await ShotAsync(phone, "rapor-03-bugun");
    }

    private static async Task<T> WaitForAsync<T>(Phone phone, Func<T?> value)
        where T : class
    {
        await WaitAsync(phone, () => value() is not null);
        return value()!;
    }
}
