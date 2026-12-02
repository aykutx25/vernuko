using Avalonia.Data.Converters;
using Vernuko.Presentation.Common;

namespace Vernuko.Mobile.Views.Pages;

/// <summary>Small converters of the service ticket and customer screens.</summary>
public static class ServisConverters
{
    /// <summary>"Ayşe Kara" → "AK" (the round avatar of a customer).</summary>
    public static readonly IValueConverter Initials = new FuncValueConverter<string?, string>(Formatting.Initials);

    /// <summary>True when two bound values are the same object (the file whose photo is open, the current status…).</summary>
    public static readonly IMultiValueConverter Same = new FuncMultiValueConverter<object?, bool>(values =>
    {
        var list = values.ToList();
        return list.Count == 2 && list[0] is not null && Equals(list[0], list[1]);
    });
}
