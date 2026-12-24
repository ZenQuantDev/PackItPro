// PackItPro/Services/Logging/InAppLogSink.cs
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PackItPro.Services.Logging;

/// <summary>Keeps the last log lines and the distinct warnings and errors in memory, for the dev tools.</summary>
internal sealed class InAppLogSink(ITextFormatter formatter) : ILogEventSink
{
    public const int MaxLines = 500;
    private const int MaxProblems = 200;

    private static readonly ConcurrentQueue<string> Lines = new();
    private static readonly Dictionary<string, (LogEventLevel Level, int Count)> Seen = [];

    public static string[] Tail(int lines) => Lines.TakeLast(lines).ToArray();

    /// <summary>Distinct warnings and errors since the start or the last reset, most serious first.</summary>
    public static (string Level, int Times, string Message)[] Problems(bool reset)
    {
        lock (Seen)
        {
            var list = Seen.OrderByDescending(p => p.Value.Level).ThenByDescending(p => p.Value.Count)
                .Select(p => (p.Value.Level.ToString(), p.Value.Count, p.Key)).ToArray();
            if (reset) Seen.Clear();
            return list;
        }
    }

    public void Emit(LogEvent logEvent)
    {
        using var writer = new StringWriter();
        formatter.Format(logEvent, writer);
        Lines.Enqueue(writer.ToString().TrimEnd());
        while (Lines.Count > MaxLines) Lines.TryDequeue(out _);

        if (logEvent.Level < LogEventLevel.Warning) return;
        var message = logEvent.RenderMessage();
        if (logEvent.Exception is { } ex) message += $" ({ex.GetType().Name}: {ex.Message})";
        message = LogRedactor.Redact(message);
        lock (Seen)
        {
            if (Seen.TryGetValue(message, out var seen)) Seen[message] = (seen.Level, seen.Count + 1);
            else if (Seen.Count < MaxProblems) Seen[message] = (logEvent.Level, 1);
        }
    }
}
