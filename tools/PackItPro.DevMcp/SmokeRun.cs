using System.Text.Json;

namespace PackItPro.DevMcp;

/// <summary>
/// Drives a running dev app through every window in both themes and two sizes, then packs two small files.
/// Reports the warnings and errors each step produced.
/// </summary>
public static class SmokeRun
{
    // The key window is left out: a screenshot of it is refused as soon as it holds a key.
    private static readonly (string Command, string Window)[] Windows =
    [
        ("PackItProSettingsCommand", "PackItProSettingsWindow"),
        ("ManageShortcutsCommand", "ShortcutsManagerWindow"),
        ("AboutCommand", "AboutWindow"),
    ];

    public sealed record Step(string Name, bool Ok, string? Error, string[] Problems, string? Screenshot);

    public static async Task<object> RunAsync(PipeClient pipe, CancellationToken ct)
    {
        var steps = new List<Step>();
        object? package = null;
        Task<JsonElement> Call(string cmd, params (string Key, object? Value)[] args) =>
            pipe.CallAsync(cmd, args.ToDictionary(a => a.Key, a => a.Value), TimeSpan.FromSeconds(30), ct);

        var ping = await Call("ping");
        if (!ping.GetProperty("scratch").GetBoolean()) throw new DevControlException("the smoke test needs a scratch home (see launch)");
        var work = Path.Combine(ping.GetProperty("home").GetString()!, "smoke");

        async Task<string[]> Problems() =>
            (await Call("problems", ("reset", true))).GetProperty("problems").EnumerateArray()
                .Select(p => $"{p.GetProperty("level").GetString()} x{p.GetProperty("times").GetInt32()}: {p.GetProperty("message").GetString()}").ToArray();

        async Task Do(string name, Func<Task> action, string? shotOf = null, bool shot = true)
        {
            string? error = null, path = null;
            try
            {
                await action();
                await Call("wait_idle");
                if (shot) path = (await Call("screenshot", ("window", shotOf))).GetProperty("path").GetString();
            }
            catch (DevControlException ex) { error = ex.Message; }
            var problems = await Problems();
            steps.Add(new Step(name, error == null && !problems.Any(p => p.StartsWith("Error")), error, problems, path));
        }

        steps.Add(new Step("start-up", true, null, await Problems(), null));

        // "echo"-only scripts: the package is never run here, and running it would do nothing either.
        Directory.CreateDirectory(work);
        string first = Path.Combine(work, "a-first.bat"), second = Path.Combine(work, "b-second.bat");
        File.WriteAllText(first, "@echo first\r\n");
        File.WriteAllText(second, "@echo second\r\n");
        await Do("main window", () => Task.CompletedTask);
        await Do("add two files", async () =>
        {
            await Call("add_files", ("paths", new[] { first, second }));
            var count = (await Call("list_files")).GetArrayLength();
            if (count < 2) throw new DevControlException($"{count} files in the list instead of 2");
        });
        await Do("reorder", async () =>
        {
            var list = await Call("edit_file", ("name", "b-second.bat"), ("position", 0));
            if (list[0].GetProperty("name").GetString() != "b-second.bat") throw new DevControlException("b-second.bat did not move to the top");
        }, shot: false);

        foreach (var theme in new[] { "Dark", "Light" })
        {
            await Do($"{theme}: theme", () => Call("invoke", ("path", $"SetTheme{theme}Command")), shot: false);
            foreach (var size in new[] { "maximized", "normal" })
                await Do($"{theme} {size}: main window", () => Call("window", ("state", size)));
            foreach (var (command, window) in Windows)
            {
                await Do($"{theme}: {window}", () => Call("invoke", ("path", command)), window);
                await Do($"{theme}: close {window}", () => Call("window", ("window", window), ("state", "close")), shot: false);
            }
        }

        await Do("pack", async () => package = await Flows.PackAsync(pipe, Path.Combine(work, "smoke.exe"), ct));

        var failed = steps.Where(s => !s.Ok).ToArray();
        return new
        {
            steps = steps.Count, failed = failed.Length, failures = failed,
            warnings = steps.Where(s => s.Ok && s.Problems.Length > 0),
            screenshots = steps.Where(s => s.Screenshot != null).Select(s => s.Screenshot),
            package,
        };
    }
}
