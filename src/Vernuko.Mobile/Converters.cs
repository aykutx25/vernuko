using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Vernuko.Core;

namespace Vernuko.Mobile;

/// <summary>The Windows app's converters (src/Vernuko.Desktop/Converters) for the phone screens.</summary>
public static class Converters
{
    private static readonly TimeZoneInfo BusinessZone = TimeZones.Find(TimeZones.Turkey);

    /// <summary>True when the bound enum value's name equals the parameter ("Welcome", "Finish"…).</summary>
    public static readonly IValueConverter EnumIs = new FuncValueConverter<object?, string?, bool>((value, name) =>
        value is not null && string.Equals(value.ToString(), name, StringComparison.Ordinal));

    /// <summary>True unless the bound enum value's name equals the parameter.</summary>
    public static readonly IValueConverter EnumIsNot = new FuncValueConverter<object?, string?, bool>((value, name) =>
        value is null || !string.Equals(value.ToString(), name, StringComparison.Ordinal));

    /// <summary>A whole number as text (counts on badges); empty for zero.</summary>
    public static readonly IValueConverter CountOrEmpty = new FuncValueConverter<int, string>(n => n > 0 ? n.ToString(CultureInfo.CurrentCulture) : string.Empty);

    /// <summary>True for a number above zero (a list's Count).</summary>
    public static readonly IValueConverter Positive = new FuncValueConverter<int, bool>(n => n > 0);

    /// <summary>Kuruş (long or int) → "1.234,50 ₺".</summary>
    public static readonly IValueConverter Money = new FuncValueConverter<object?, string>(value => value switch
    {
        long minor => new Money(minor).ToDisplayString(),
        int minor => new Money(minor).ToDisplayString(),
        _ => string.Empty,
    });

    /// <summary>Dates as in Windows: parameter "time", "date", "datetime", "long", "utc-datetime", "utc-date", "utc-time" (UTC → business time, Türkiye).</summary>
    public static readonly IValueConverter Date = new FuncValueConverter<object?, string?, string>((value, format) =>
    {
        if (value is DateOnly d)
        {
            value = d.ToDateTime(TimeOnly.MinValue);
        }

        if (value is not DateTime dt)
        {
            return string.Empty;
        }

        var tr = TurkishText.Culture;
        DateTime Local() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(dt, DateTimeKind.Utc), BusinessZone);
        return format switch
        {
            "time" => dt.ToString("HH:mm", tr),
            "date" => dt.ToString("dd.MM.yyyy", tr),
            "long" => dt.ToString("d MMMM yyyy, dddd", tr),
            "utc-datetime" => Local().ToString("dd.MM.yyyy HH:mm", tr),
            "utc-date" => Local().ToString("dd.MM.yyyy", tr),
            "utc-time" => Local().ToString("HH:mm", tr),
            _ => dt.ToString("dd.MM.yyyy HH:mm", tr),
        };
    });

    /// <summary>An icon's resource key ("IconCalendar", as the view models name them) → its geometry.</summary>
    public static readonly IValueConverter Icon = new FuncValueConverter<string?, Geometry?>(key =>
        key is not null && Avalonia.Application.Current is { } app && app.TryFindResource(key, out var value) ? value as Geometry : null);

    /// <summary>Decrypted photo bytes → an in-memory bitmap (no temp file), decoded at a bounded width.</summary>
    public static readonly IValueConverter BytesToImage = new FuncValueConverter<byte[]?, Bitmap?>(bytes =>
    {
        if (bytes is not { Length: > 0 })
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            return Bitmap.DecodeToWidth(stream, 900);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    });

    /// <summary>DateTime (view models) ↔ DateTimeOffset? (Avalonia's DatePicker).</summary>
    public static readonly IValueConverter DateOffset = new DateOffsetConverter();

    private sealed class DateOffsetConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
        {
            DateTime dt => new DateTimeOffset(DateTime.SpecifyKind(dt.Date, DateTimeKind.Unspecified), TimeSpan.Zero),
            DateOnly d => new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
            _ => null,
        };

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not DateTimeOffset o)
            {
                return Avalonia.Data.BindingOperations.DoNothing;
            }

            return targetType == typeof(DateOnly) || targetType == typeof(DateOnly?) ? DateOnly.FromDateTime(o.Date) : o.Date;
        }
    }

    /// <summary>
    /// A menu item's name on the iPhone tab bar, where there are five 78 pt tabs: the short form of the longer names
    /// ("Ürünler ve Stok" → "Ürünler"). The side menu on iPad keeps the full names.
    /// </summary>
    public static readonly IValueConverter TabTitle = new FuncValueConverter<Presentation.NavItem?, string>(item => item switch
    {
        null => string.Empty,
        { Key: "inventory" } when item.Title.StartsWith("Parça", StringComparison.Ordinal) => "Parça",
        { Key: "inventory" } => item.Title.StartsWith("Ürün", StringComparison.Ordinal) ? "Ürünler" : item.Title,
        { Key: "purchases" } => "Alış",
        { Key: "stocktools" } => "Sayım",
        { Key: "servicetickets" } => "Servis",
        { Key: "payments" } when item.Title.StartsWith("Kasa", StringComparison.Ordinal) => "Kasa",
        { Key: "packages" } => "Paketler",
        { Key: "waitlist" } => "Bekleme",
        _ => item.Title,
    });
}
