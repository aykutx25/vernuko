using System.Text;

namespace Vernuko.Mobile.Services;

/// <summary>
/// The notices of the open source components inside the app (THIRD-PARTY-NOTICES.md, built into the app). Their
/// licenses ask for the copyright line and the license text to come with every copy, and a phone has no program
/// folder to open: Ayarlar › Uygulama hakkında shows them.
/// </summary>
public static class ComponentNotices
{
    private const string Resource = "THIRD-PARTY-NOTICES.md";

    public static string Load()
    {
        using var stream = typeof(ComponentNotices).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException("The component notices are not built into the app.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Format(reader.ReadToEnd());
    }

    /// <summary>
    /// The Markdown file as plain text for a narrow screen: a table row becomes one line per component (name,
    /// version, license, copyright line), headings stand on their own, marks are dropped. No text is left out.
    /// </summary>
    public static string Format(string markdown)
    {
        var text = new StringBuilder(markdown.Length);
        foreach (var raw in markdown.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = raw.TrimEnd();
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                continue;
            }

            if (trimmed.StartsWith('|'))
            {
                var cells = trimmed.Trim('|').Split('|', StringSplitOptions.TrimEntries);
                if (cells.All(c => c.Length > 0 && c.All(ch => ch is '-' or ':')) || cells[0] == "Bileşen")
                {
                    continue; // the header row and the rule under it
                }

                text.Append("• ").AppendJoin(" — ", new[] { $"{cells[0]} {(cells.Length > 1 ? cells[1] : string.Empty)}".TrimEnd() }.Concat(cells.Skip(2)).Where(c => c.Length > 0)).Append('\n');
                continue;
            }

            if (trimmed.StartsWith('#'))
            {
                text.Append('\n').Append("— ").Append(trimmed.TrimStart('#').Trim()).Append(" —").Append('\n');
                continue;
            }

            var plain = line.Replace("**", string.Empty, StringComparison.Ordinal).Replace("`", string.Empty, StringComparison.Ordinal);
            text.Append(plain.StartsWith("- ", StringComparison.Ordinal) ? "• " + plain[2..] : plain).Append('\n');
        }

        return text.ToString().Trim();
    }
}
