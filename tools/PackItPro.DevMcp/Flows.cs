using System.Diagnostics;
using System.Text.Json;

namespace PackItPro.DevMcp;

/// <summary>Steps that take several commands.</summary>
public static class Flows
{
    /// <summary>Pack Now, accept the notice, save to <paramref name="path"/>, wait, close the result window.</summary>
    public static async Task<object> PackAsync(PipeClient pipe, string path, CancellationToken ct)
    {
        path = Path.GetFullPath(path);
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) throw new DevControlException("path must end in .exe");

        Task<JsonElement> Call(string cmd, params (string Key, object? Value)[] args) =>
            pipe.CallAsync(cmd, args.ToDictionary(a => a.Key, a => a.Value), ct: ct);
        async Task<bool> IsOpen(string window) =>
            (await Call("state")).GetProperty("windows").EnumerateArray().Any(w => w.GetString() == window);

        var watch = Stopwatch.StartNew();
        await Call("invoke", ("path", "PackCommand"));
        for (int i = 0; !await IsOpen("DisclaimerWindow"); i++)
        {
            if (i == 20) throw new DevControlException(await Why());
            await Task.Delay(100, ct);
        }
        try { await Call("pick", ("paths", new[] { path })); }
        catch (DevControlException) // path refused
        {
            await Call("window", ("window", "DisclaimerWindow"), ("state", "close"));
            throw;
        }
        await Call("click", ("name", "AcceptButton"), ("window", "DisclaimerWindow"));

        // The result window opens on success. Without it, packing has stopped once the app is no longer busy.
        for (int idle = 0; !await IsOpen("ConfirmDialog");)
        {
            idle = (await Call("state")).GetProperty("busy").GetBoolean() ? 0 : idle + 1;
            if (idle == 10) throw new DevControlException(await Why());
            await Task.Delay(200, ct);
        }
        await Call("click", ("automationId", "NoButton"), ("window", "ConfirmDialog"));
        return new { path, bytes = new FileInfo(path).Length, seconds = Math.Round(watch.Elapsed.TotalSeconds, 1) };

        async Task<string> Why()
        {
            var state = await Call("state");
            return "packing did not finish: " + (state.GetProperty("error").GetString() ?? state.GetProperty("message").GetString());
        }
    }
}
