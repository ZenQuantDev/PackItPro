// PackItPro/Services/Logging/AvaloniaLogSink.cs
using Avalonia.Logging;

namespace PackItPro.Services.Logging;

/// <summary>Sends Avalonia's own warnings (broken bindings above all) to the log. Installed only with --dev.</summary>
internal sealed class AvaloniaLogSink : ILogSink
{
    public bool IsEnabled(LogEventLevel level, string area) => level >= LogEventLevel.Warning;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
        Log(level, area, source, messageTemplate, []);

    // Avalonia's templates have the same {Name} placeholders as Serilog's.
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        if (!IsEnabled(level, area)) return;
        Serilog.Log.Warning("[Avalonia " + area + "] " + messageTemplate + " (source: {LogSource})", [.. propertyValues, source?.GetType().Name]);
    }
}
