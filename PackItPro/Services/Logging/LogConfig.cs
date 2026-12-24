// PackItPro/Services/Logging/LogConfig.cs
using Serilog;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;
using System;
using System.IO;
using System.Linq;

namespace PackItPro.Services.Logging;

/// <summary>
/// The log files in the Logs folder of the data directory: one main and one errors-only file per day.
/// Old ones are deleted. A full disk or a missing right never stops the app: Serilog then drops the line.
/// </summary>
internal static class LogConfig
{
    private const string Template = "{Timestamp:dd-MM-yyyy HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}";

    public static string LogDir => Path.Combine(AppPaths.DataDir, AppConstants.LogsSubDir);

    public static void Initialize()
    {
        var format = new RedactingFormatter(new MessageTemplateTextFormatter(Template));
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(format, Path.Combine(LogDir, "PackItPro-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true)
            .WriteTo.File(format, Path.Combine(LogDir, "Errors-.log"),
                restrictedToMinimumLevel: LogEventLevel.Error,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                fileSizeLimitBytes: 5 * 1024 * 1024,
                rollOnFileSizeLimit: true)
            .WriteTo.Sink(new InAppLogSink(format))
            .CreateLogger();
    }

    /// <summary>The newest main log file, or null. The date is part of the name, so the last name is the newest.</summary>
    public static string? CurrentFile() =>
        Directory.Exists(LogDir)
            ? Directory.GetFiles(LogDir, "PackItPro-*.log").Max(StringComparer.OrdinalIgnoreCase)
            : null;

    /// <summary>Runs every line through <see cref="LogRedactor"/>, the text of exceptions included.</summary>
    private sealed class RedactingFormatter(ITextFormatter inner) : ITextFormatter
    {
        public void Format(LogEvent logEvent, TextWriter output)
        {
            using var line = new StringWriter();
            inner.Format(logEvent, line);
            output.Write(LogRedactor.Redact(line.ToString()));
        }
    }
}
