using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace PackItPro.DevMcp;

/// <summary>One MCP tool per dev control command (docs/DEV-CONTROL.md). Each returns the command's JSON result as text.</summary>
[McpServerToolType]
public sealed class DevTools(PipeClient pipe)
{
    private const int MaxImageBytes = 2 * 1024 * 1024;

    private async Task<string> Call(string cmd, CancellationToken ct, Dictionary<string, object?>? args = null, TimeSpan? timeout = null)
    {
        try
        {
            // Optional parameters the agent left out are not sent, so the app applies its own defaults.
            var sent = args?.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value);
            return (await pipe.CallAsync(cmd, sent, timeout, ct)).GetRawText();
        }
        catch (DevControlException ex) { throw new McpException(ex.Message); }
    }

    [McpServerTool(Name = "ping", ReadOnly = true), Description("Check that a PackItPro dev instance is reachable. Returns {version, pid, home, scratch}; home is the data dir the app runs on. Call this first; if it fails, use launch.")]
    public Task<string> Ping(CancellationToken ct) => Call("ping", ct);

    [McpServerTool(Name = "state", ReadOnly = true), Description("Snapshot of the app: {windows[], openPopups, files, shortcuts, busy, operation, message, progress (percent), success, error (shown error text or null), lastPackage, theme}. Poll it while packing or scanning.")]
    public Task<string> State(CancellationToken ct) => Call("state", ct);

    [McpServerTool(Name = "list_files", ReadOnly = true), Description("The file list in install order: [{position, name, path, size, status, positives, totalScans, customArgs}].")]
    public Task<string> ListFiles(CancellationToken ct) => Call("list_files", ct);

    [McpServerTool(Name = "add_files", Destructive = false), Description("Add installers to the list with the same checks as Add Files, but without the result dialog and the scan-on-add. Returns {added, skipped, reasons[], count}.")]
    public Task<string> AddFiles([Description("Absolute paths.")] string[] paths, CancellationToken ct = default) =>
        Call("add_files", ct, new() { ["paths"] = paths });

    [McpServerTool(Name = "edit_file", Destructive = false), Description("Change one row of the file list; returns the new list. remove takes the row out, the file on disk stays.")]
    public Task<string> EditFile(
        [Description("File name as shown by list_files.")] string name,
        [Description("Silent install arguments; empty text = back to the detected ones.")] string? customArgs = null,
        [Description("New place in the install order, 0 = first.")] int? position = null,
        [Description("true: take the row out of the list.")] bool? remove = null,
        CancellationToken ct = default) =>
        Call("edit_file", ct, new() { ["name"] = name, ["customArgs"] = customArgs, ["position"] = position, ["remove"] = remove });

    [McpServerTool(Name = "add_shortcut", Destructive = false), Description("Add a shortcut the package creates on the other PC. Returns {shortcuts, error}; error is empty when the row is valid.")]
    public Task<string> AddShortcut(
        [Description("Shortcut name without .lnk.")] string name,
        [Description("Program it opens; %VARIABLES% are allowed.")] string targetPath,
        [Description("Desktop (default), StartMenu or Startup.")] string? location = null,
        [Description("Arguments for the program.")] string? arguments = null,
        [Description("Tooltip text.")] string? description = null,
        CancellationToken ct = default) =>
        Call("add_shortcut", ct, new() { ["name"] = name, ["targetPath"] = targetPath, ["location"] = location, ["arguments"] = arguments, ["description"] = description });

    [McpServerTool(Name = "pack", Destructive = false), Description("Build the package from the current list, through the real windows: Pack Now, accept the notice, save, close the result. Waits until it is done. Returns {path, bytes, seconds}. Does not run the package.")]
    public async Task<string> Pack(
        [Description("Output .exe path; must lie under the app's data dir or the temp dir. An existing file there is replaced.")] string path,
        CancellationToken ct = default)
    {
        try { return JsonSerializer.Serialize(await Flows.PackAsync(pipe, path, ct)); }
        catch (DevControlException ex) { throw new McpException(ex.Message); }
    }

    [McpServerTool(Name = "list_settings", ReadOnly = true), Description("All settings the app exposes: [{name, type, value, options}]. type is bool/int/double/float/string/enum:<Name> (? suffix if nullable); options lists enum names. Secret-looking settings show \"<hidden>\".")]
    public Task<string> ListSettings(CancellationToken ct) => Call("list_settings", ct);

    [McpServerTool(Name = "get_setting", ReadOnly = true), Description("Read one setting: {name, type, value}. Secret-looking names are refused.")]
    public Task<string> GetSetting([Description("Setting name as shown by list_settings, e.g. RequiresAdmin.")] string name, CancellationToken ct = default) =>
        Call("get_setting", ct, new() { ["name"] = name });

    [McpServerTool(Name = "set_setting", Destructive = false), Description("Change one setting through its property setter (same logic as the UI control; the change is saved like a user change). Returns {name, value} read back. Secret-looking names are refused.")]
    public Task<string> SetSetting(
        [Description("Setting name as shown by list_settings.")] string name,
        [Description("New value as JSON of the setting's type: true, 42, 0.5, \"text\", enum name (case-insensitive) or number, null for nullable.")] JsonElement value,
        CancellationToken ct = default) =>
        Call("set_setting", ct, new() { ["name"] = name, ["value"] = value });

    [McpServerTool(Name = "invoke", Destructive = true), Description("Run any command of MainViewModel by name or property path, e.g. ToggleThemeCommand, AboutCommand, PackItProSettingsCommand, ManageShortcutsCommand, ScanFilesCommand, Shortcuts.AddShortcutCommand. Returns {executed} at once; windows and long work go on, see state. Error if the command is disabled. The app refuses names with Delete, Remove, Clear or Reset unless it runs on a scratch home. ScanFilesCommand sends data to VirusTotal.")]
    public Task<string> Invoke(
        [Description("Property path to the command from MainViewModel.")] string path,
        [Description("Optional command parameter: string, number, bool or null.")] JsonElement? parameter = null,
        CancellationToken ct = default) =>
        Call("invoke", ct, new() { ["path"] = path, ["parameter"] = parameter });

    [McpServerTool(Name = "click", Destructive = false), Description("Click a visible control in any open window, found by AutomationId, then x:Name, then AutomationProperties.Name (e.g. \"Pack Now\"). Returns {clicked, type, matches}; matches above 1 means the name was ambiguous (use window or index). Give automationId or name.")]
    public Task<string> Click(
        [Description("AutomationProperties.AutomationId or x:Name of the control.")] string? automationId = null,
        [Description("AutomationProperties.Name, or the visible text of a button, tab or row.")] string? name = null,
        [Description("left (default), right (context menu) or double.")] string? button = null,
        [Description("Window type name or title to search in; default every window and popup.")] string? window = null,
        [Description("Which hit to click when several controls share the name (0 = first, in window order). The result's matches says how many there were.")] int? index = null,
        CancellationToken ct = default) =>
        Call("click", ct, new() { ["automationId"] = automationId, ["name"] = name, ["button"] = button, ["window"] = window, ["index"] = index });

    [McpServerTool(Name = "controls", ReadOnly = true), Description("What is on screen, including open menus: {total, controls:[{type, name, automation, text, tooltip, enabled, isChecked, window, bounds:[x,y,w,h], hasSource}]}. Use it to find click targets and to check text, state and layout without a screenshot.")]
    public Task<string> Controls(
        [Description("interactive (default), text (TextBlocks), image (images and icons; hasSource says if a picture loaded) or all.")] string? kind = null,
        [Description("Only entries whose type, name, text or tooltip contains this.")] string? filter = null,
        [Description("Window type name or title; default every window and popup.")] string? window = null,
        [Description("Max entries (default 200).")] int? limit = null,
        CancellationToken ct = default) =>
        Call("controls", ct, new() { ["kind"] = kind, ["filter"] = filter, ["window"] = window, ["limit"] = limit });

    [McpServerTool(Name = "set_text", Destructive = false), Description("Type into a text box (replaces its text). Boxes that may hold a key or password are refused.")]
    public Task<string> SetText(
        [Description("The new text.")] string text,
        [Description("x:Name or AutomationId of the box or its container.")] string? automationId = null,
        [Description("AutomationProperties.Name of the box.")] string? name = null,
        CancellationToken ct = default) =>
        Call("set_text", ct, new() { ["automationId"] = automationId, ["name"] = name, ["text"] = text });

    [McpServerTool(Name = "window", Destructive = false), Description("Resize, maximize, restore or close a window, for layout checks.")]
    public Task<string> Window(
        [Description("normal, maximized or close.")] string? state = null,
        [Description("Width in layout units.")] double? width = null,
        [Description("Height in layout units.")] double? height = null,
        [Description("Window type name or title; default the main window.")] string? window = null,
        CancellationToken ct = default) =>
        Call("window", ct, new() { ["state"] = state, ["width"] = width, ["height"] = height, ["window"] = window });

    [McpServerTool(Name = "pick", Destructive = false), Description("Queue what the next file/folder picker returns, so no OS dialog opens. Call it before the click that opens the picker. Empty array = cancel. Paths must be under the app's data dir or the temp dir.")]
    public Task<string> Pick([Description("Absolute paths.")] string[] paths, CancellationToken ct = default) =>
        Call("pick", ct, new() { ["paths"] = paths });

    [McpServerTool(Name = "problems", ReadOnly = true), Description("Distinct warnings and errors since start or the last reset, with counts. Reset before a step and read after it to see what that step broke.")]
    public Task<string> Problems([Description("Clear the list after reading.")] bool? reset = null, CancellationToken ct = default) =>
        Call("problems", ct, new() { ["reset"] = reset });

    [McpServerTool(Name = "smoke", Destructive = false), Description("Smoke test on the running app: every window in both themes, normal and maximized, then add, reorder and pack two small files. Needs a scratch home. Returns {steps, failed, failures, warnings, screenshots, package}.")]
    public async Task<string> Smoke(CancellationToken ct)
    {
        try { return JsonSerializer.Serialize(await SmokeRun.RunAsync(pipe, ct), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true }); }
        catch (DevControlException ex) { throw new McpException(ex.Message); }
    }

    [McpServerTool(Name = "scroll", Destructive = false), Description("Scroll the ScrollViewer that is, is inside, or surrounds the given control. Returns {offsetY, maxY}, or {broughtIntoView} when only intoView is given. Give automationId or name.")]
    public Task<string> Scroll(
        [Description("Pixels to scroll; positive = down. Omit when using intoView.")] double? delta = null,
        [Description("AutomationProperties.AutomationId or x:Name of the control.")] string? automationId = null,
        [Description("AutomationProperties.Name of the control.")] string? name = null,
        [Description("true: scroll so the control is visible (use before screenshot or click on a long page).")] bool? intoView = null,
        [Description("Window type name or title to search in; default every window and popup.")] string? window = null,
        [Description("Which hit to use when several controls share the name (0 = first).")] int? index = null,
        CancellationToken ct = default) =>
        Call("scroll", ct, new() { ["automationId"] = automationId, ["name"] = name, ["delta"] = delta, ["intoView"] = intoView, ["window"] = window, ["index"] = index });

    [McpServerTool(Name = "key", Destructive = false), Description("Press a key gesture: raises KeyDown then KeyUp (tunnel + bubble, like real input) on the focused element of the main window, or of the named window. Returns {gesture, window, target, targetName, handled}. Modifier keys are not sent on their own.")]
    public Task<string> Key(
        [Description("Avalonia KeyGesture text, e.g. \"Space\", \"Ctrl+K\", \"Ctrl+Shift+Tab\", \"Escape\".")] string gesture,
        [Description("Window type name (e.g. AboutWindow) or title; default the main window.")] string? window = null,
        [Description("Focus this control first (AutomationId or x:Name, as for click).")] string? focus = null,
        CancellationToken ct = default) =>
        Call("key", ct, new() { ["gesture"] = gesture, ["window"] = window, ["focus"] = focus });

    [McpServerTool(Name = "screenshot", ReadOnly = true), Description("Render a window to PNG at its current size and DPI. Returns {path, width, height, window} plus the image itself (if under 2 MB). Default: the main window, saved under <data dir>/dev-screenshots/.")]
    public async Task<IEnumerable<ContentBlock>> Screenshot(
        [Description("Window type name (e.g. AboutWindow) or title; default the main window. 'Popup' is the newest open flyout, menu or dropdown (a window screenshot leaves those out).")] string? window = null,
        [Description("Output .png path; must lie under the app's data dir or the system temp dir.")] string? path = null,
        [Description("Pixels per layout unit, 1 to 3, for sharp pictures; default the screen's own scale.")] double? scale = null,
        CancellationToken ct = default)
    {
        var json = await Call("screenshot", ct, new() { ["window"] = window, ["path"] = path, ["scale"] = scale });
        var blocks = new List<ContentBlock> { new TextContentBlock { Text = json } };
        var file = JsonDocument.Parse(json).RootElement.TryGetProperty("path", out var p) ? p.GetString() : null;
        if (file != null && File.Exists(file) && new FileInfo(file).Length <= MaxImageBytes)
            blocks.Add(ImageContentBlock.FromBytes(await File.ReadAllBytesAsync(file, ct), "image/png"));
        return blocks;
    }

    [McpServerTool(Name = "logs", ReadOnly = true), Description("Last lines of the app's log. Returns {lines[]}.")]
    public Task<string> Logs([Description("Number of lines (default 100, max 500).")] int? lines = null, CancellationToken ct = default) =>
        Call("logs", ct, new() { ["lines"] = lines });

    [McpServerTool(Name = "wait_idle", ReadOnly = true), Description("Wait until the UI dispatcher is idle (use after navigate/click/set_setting before screenshot). UI idle only: packing or scanning may still run, see state. Returns {idle, waitedMs}.")]
    public Task<string> WaitIdle([Description("Max wait in ms (default 10000, max 600000).")] int? timeoutMs = null, CancellationToken ct = default) =>
        Call("wait_idle", ct, new() { ["timeoutMs"] = timeoutMs }, TimeSpan.FromMilliseconds(Math.Clamp(timeoutMs ?? 10_000, 100, 600_000)) + TimeSpan.FromSeconds(5));

    [McpServerTool(Name = "exit", Destructive = true), Description("DESTRUCTIVE: shut the app down cleanly (same as File > Exit). Returns {exiting:true}; the app exits right after.")]
    public Task<string> Exit(CancellationToken ct) => Call("exit", ct);

    [McpServerTool(Name = "launch", Destructive = false), Description("Build the current code (or use env PACKITPRO_EXE), start it with --dev --home <home>, wait for it and return ping. If an app already runs on that home, just returns its ping. The real data dirs are refused. In a scratch home the app shows no toasts and checks for no updates.")]
    public async Task<string> Launch(
        [Description("Scratch data dir for the app. Default: the --home of this server, else a new folder under the system temp dir.")] string? home = null,
        CancellationToken ct = default)
    {
        home = Path.GetFullPath(home ?? pipe.Home ?? Path.Combine(Path.GetTempPath(), "packitpro-dev-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")));
        if (PipeClient.RealDataDirs.Any(real => (home + "\\").StartsWith(real + "\\", StringComparison.OrdinalIgnoreCase)))
            throw new McpException($"refused: '{home}' holds real PackItPro data");

        pipe.Home = home;
        if (PipeClient.ReadLiveDiscovery(home) != null) return await Call("ping", ct);

        var exe = await FindExeAsync(ct);
        Directory.CreateDirectory(home);
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            // Our stdin/stdout are the MCP channel: the child must not inherit them.
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(exe)!,
        };
        foreach (var a in (string[])["--dev", "--home", home]) psi.ArgumentList.Add(a);
        var proc = Process.Start(psi) ?? throw new McpException("could not start " + exe);
        proc.OutputDataReceived += (_, _) => { };
        proc.ErrorDataReceived += (_, _) => { };
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        proc.StandardInput.Close();

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (PipeClient.ReadLiveDiscovery(home)?.Pid != proc.Id)
        {
            if (proc.HasExited) throw new McpException($"PackItPro exited during start-up (code {proc.ExitCode}); see {home}");
            if (DateTime.UtcNow > deadline) throw new McpException($"PackItPro (pid {proc.Id}) did not open the dev channel within 30 s");
            await Task.Delay(250, ct);
        }
        return await Call("ping", ct);
    }

    /// <summary>PACKITPRO_EXE, else a fresh build in PackItPro/bin/mcp, so a running or stale bin/Debug is never in the way.</summary>
    private static async Task<string> FindExeAsync(CancellationToken ct)
    {
        var env = Environment.GetEnvironmentVariable("PACKITPRO_EXE");
        if (!string.IsNullOrWhiteSpace(env))
            return File.Exists(env) ? Path.GetFullPath(env) : throw new McpException("PACKITPRO_EXE does not exist: " + env);

        // Walk up from this tool's output (tools/PackItPro.DevMcp/bin/...) to the repo root.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "PackItPro", "PackItPro.csproj"))) root = root.Parent;
        if (root == null) throw new McpException("PackItPro.csproj not found; set PACKITPRO_EXE");

        var project = Path.Combine(root.FullName, "PackItPro");
        var output = Path.Combine(project, "bin", "mcp") + Path.DirectorySeparatorChar;
        var psi = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = project,
        };
        foreach (var a in (string[])["build", "PackItPro.csproj", "-v", "q", "-nologo", "-p:OutDir=" + output]) psi.ArgumentList.Add(a);
        using var build = Process.Start(psi) ?? throw new McpException("could not start dotnet");
        build.StandardInput.Close();
        var stdout = build.StandardOutput.ReadToEndAsync(ct);
        var stderr = build.StandardError.ReadToEndAsync(ct);
        await build.WaitForExitAsync(ct);
        if (build.ExitCode != 0)
            throw new McpException("build failed:\n" + string.Join('\n', (await stdout + await stderr).Split('\n').Where(l => l.Contains("error")).Distinct().Take(20)));
        return output + "PackItPro.exe";
    }
}
