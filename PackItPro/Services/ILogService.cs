// PackItPro/Services/ILogService.cs
using Serilog;
using System;

namespace PackItPro.Services
{
    public interface ILogService
    {
        void Debug(string message);
        void Info(string message);
        void Warning(string message);
        void Error(string message, Exception? ex = null);
    }

    /// <summary>Writes to the app's Serilog log. Before <see cref="Logging.LogConfig.Initialize"/> (tests) that goes nowhere.</summary>
    public sealed class LogService : ILogService
    {
        public static readonly LogService Instance = new();

        // The text is a value, not a template: a file named "{0}.exe" would be read as a placeholder.
        public void Debug(string message) => Log.Debug("{Message:l}", message);
        public void Info(string message) => Log.Information("{Message:l}", message);
        public void Warning(string message) => Log.Warning("{Message:l}", message);
        public void Error(string message, Exception? ex = null) => Log.Error(ex, "{Message:l}", message);
    }
}
