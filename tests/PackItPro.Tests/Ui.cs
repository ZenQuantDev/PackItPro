using Avalonia.Headless;
using Avalonia.Logging;
using Avalonia.Threading;

namespace PackItPro.Tests;

/// <summary>Runs code on the UI thread of a real PackItPro or StubInstaller app that draws nothing on the screen.</summary>
internal static class Ui
{
    // Avalonia.Headless.XUnit needs xunit v3; this project is on v2, so the sessions are driven directly.
    public static readonly HeadlessUnitTestSession App = HeadlessUnitTestSession.StartNew(typeof(PackItPro.App));
    public static readonly HeadlessUnitTestSession Stub = HeadlessUnitTestSession.StartNew(typeof(StubInstaller.App));

    /// <summary>Runs the action and returns what Avalonia complained about meanwhile, broken bindings above all.</summary>
    public static Task<List<string>> Run(HeadlessUnitTestSession session, Func<Task> action) => session.Dispatch(async () =>
    {
        var sink = new Sink();
        var before = Logger.Sink;
        Logger.Sink = sink;
        try
        {
            await action();
            Dispatcher.UIThread.RunJobs();
        }
        finally { Logger.Sink = before; }
        return sink.Messages;
    }, CancellationToken.None);

    public static async Task WaitFor(Func<bool> done, string what)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!done())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException(what);
            await Task.Delay(20);
        }
    }

    private sealed class Sink : ILogSink
    {
        public List<string> Messages { get; } = [];
        public bool IsEnabled(LogEventLevel level, string area) => level >= LogEventLevel.Warning;
        public void Log(LogEventLevel level, string area, object? source, string messageTemplate) => Log(level, area, source, messageTemplate, []);
        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
        {
            if (IsEnabled(level, area)) lock (Messages) Messages.Add($"[{area}] {messageTemplate} | {string.Join(" | ", propertyValues)} ({source})");
        }
    }
}
