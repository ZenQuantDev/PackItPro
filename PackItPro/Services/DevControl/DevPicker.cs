// PackItPro/Services/DevControl/DevPicker.cs
using System.Collections.Concurrent;

namespace PackItPro.Services.DevControl;

/// <summary>Answers for the next file and folder pickers, queued by the "pick" command. Always empty in normal use.</summary>
internal static class DevPicker
{
    private static readonly ConcurrentQueue<string[]> Queue = new();

    public static void Enqueue(string[] paths) => Queue.Enqueue(paths);
    public static bool TryTake(out string[] paths) => Queue.TryDequeue(out paths!);
}
