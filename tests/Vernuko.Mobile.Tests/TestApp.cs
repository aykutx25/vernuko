using Avalonia;
using Avalonia.Headless;
using Avalonia.Logging;
using Vernuko.Mobile.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace Vernuko.Mobile.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp()
    {
        App.UseTurkishCulture();
        Logger.Sink = BindingErrors.Sink;
        return AppBuilder.Configure<App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}

/// <summary>Collects binding and property errors (a wrong name in a screen) so the tests can fail on them.</summary>
public sealed class BindingErrors : ILogSink
{
    public static readonly BindingErrors Sink = new();

    private readonly List<string> _messages = [];

    public IReadOnlyList<string> Take()
    {
        lock (_messages)
        {
            var copy = _messages.ToList();
            _messages.Clear();
            return copy;
        }
    }

    public bool IsEnabled(LogEventLevel level, string area) => level >= LogEventLevel.Warning && area is LogArea.Binding or LogArea.Property;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate) => Add(area, messageTemplate, []);

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues) => Add(area, messageTemplate, propertyValues);

    private void Add(string area, string template, object?[] values)
    {
        var text = template;
        foreach (var v in values)
        {
            var start = text.IndexOf('{', StringComparison.Ordinal);
            var end = start < 0 ? -1 : text.IndexOf('}', start);
            if (end < 0)
            {
                break;
            }

            text = text[..start] + v + text[(end + 1)..];
        }

        lock (_messages)
        {
            _messages.Add($"[{area}] {text}");
        }
    }
}
