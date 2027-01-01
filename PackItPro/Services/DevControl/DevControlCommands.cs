// PackItPro/Services/DevControl/DevControlCommands.cs
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PackItPro.Models;
using PackItPro.Services.Logging;
using PackItPro.ViewModels;
using PackItPro.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PackItPro.Services.DevControl;

/// <summary>
/// Command dispatch for the dev control channel. Validation and refusals run first (testable without a window);
/// anything that touches view models or controls runs on the UI thread.
/// </summary>
internal sealed partial class DevControlCommands(MainViewModel? vm, Func<bool>? isScratchHome = null)
{
    public const string ScratchRefusal = "refused: this deletes something and needs a scratch " + AppPaths.HomeVariable;

    // Names of commands and buttons that delete or replace data.
    private static readonly string[] DestructiveWords = ["Delete", "Remove", "Clear", "Reset", "Install Update", "Download",
        "Удал", "Убрать", "Очист", "Скачать"];

    private readonly Func<bool> _isScratchHome = isScratchHome ?? (() => AppPaths.IsScratch);

    private MainViewModel Vm => vm ?? throw new DevCommandException("app not ready");

    /// <summary>Runs one command and returns its answer. A wrong command or argument throws DevCommandException.</summary>
    public Task<object?> ExecuteAsync(string cmd, JsonElement args, CancellationToken ct)
    {
        switch (cmd)
        {
            case "ping":
                return Task.FromResult<object?>(new { version = UpdateService.CurrentVersion, pid = Environment.ProcessId, home = AppPaths.DataDir, scratch = AppPaths.IsScratch });
            case "state": return Ui(State);
            case "list_files": return Ui(ListFiles);
            case "add_files":
            {
                var paths = Strings(args, "paths");
                return Ui(() =>
                {
                    Vm.FileList.AddFilesWithValidation(paths, out var result);
                    return new { added = result.SuccessCount, skipped = result.SkippedCount, reasons = result.SkipReasons, count = Vm.FileList.Count };
                });
            }
            case "edit_file":
            {
                var name = Str(args, "name") ?? throw new DevCommandException("missing \"name\"");
                var customArgs = Str(args, "customArgs");
                var position = (int?)Num(args, "position");
                var remove = Flag(args, "remove");
                return Ui(() => EditFile(name, customArgs, position, remove));
            }
            case "add_shortcut":
            {
                var name = Str(args, "name") ?? throw new DevCommandException("missing \"name\"");
                var target = Str(args, "targetPath") ?? throw new DevCommandException("missing \"targetPath\"");
                if (!Enum.TryParse<ShortcutLocation>(Str(args, "location") ?? "Desktop", true, out var location) || !Enum.IsDefined(location))
                    throw new DevCommandException("location must be " + string.Join(", ", Enum.GetNames<ShortcutLocation>()));
                var (arguments, description) = (Str(args, "arguments") ?? "", Str(args, "description") ?? "");
                return Ui(() =>
                {
                    Vm.Shortcuts.AddBlank();
                    var row = Vm.Shortcuts.Items[^1];
                    (row.Name, row.TargetPath, row.Arguments, row.Description, row.Location) = (name, target, arguments, description, location);
                    return new { shortcuts = Vm.Shortcuts.Items.Count, error = row.ValidationError };
                });
            }
            case "list_settings": return Ui(() => ListSettings(Vm.Settings));
            case "get_setting":
            {
                var name = RequireSettingName(args);
                return Ui(() => GetSetting(Vm.Settings, name));
            }
            case "set_setting":
            {
                var name = RequireSettingName(args);
                if (!args.TryGetProperty("value", out var value)) throw new DevCommandException("missing \"value\"");
                return Ui(() => SetSetting(Vm.Settings, name, value));
            }
            case "invoke":
            {
                var path = Str(args, "path") ?? throw new DevCommandException("missing \"path\"");
                if (IsDestructiveName(path) && !_isScratchHome()) throw new DevCommandException(ScratchRefusal);
                object? parameter = args.TryGetProperty("parameter", out var p) ? JsonToPlain(p) : null;
                return Ui(() => Invoke(path, parameter));
            }
            case "click":
            {
                var target = Target(args);
                var button = Str(args, "button") ?? "left";
                if (button is not ("left" or "right" or "double")) throw new DevCommandException("button must be left, right or double");
                return Ui(() => Click(target, button, Str(args, "window"), (int)(Num(args, "index") ?? 0)));
            }
            case "scroll":
            {
                var target = Target(args);
                var delta = Num(args, "delta");
                var intoView = Flag(args, "intoView");
                if (delta == null && !intoView) throw new DevCommandException("give \"delta\" or \"intoView\": true");
                return Ui(() => Scroll(target, delta, intoView, Str(args, "window"), (int)(Num(args, "index") ?? 0)));
            }
            case "key":
            {
                var gesture = ParseGesture(Str(args, "gesture") ?? throw new DevCommandException("missing \"gesture\""));
                if (gesture.Key == Key.Delete && !_isScratchHome()) throw new DevCommandException(ScratchRefusal);
                return Ui(() => PressKey(gesture, Str(args, "window"), Str(args, "focus")));
            }
            case "screenshot":
            {
                var path = ResolveScreenshotPath(Str(args, "path"), restrict: true);
                return ScreenshotWhenSettledAsync(path, Str(args, "window"), Num(args, "scale"), ct);
            }
            case "logs":
                return Task.FromResult<object?>(new { lines = InAppLogSink.Tail(Math.Clamp((int)(Num(args, "lines") ?? 100), 1, InAppLogSink.MaxLines)) });
            case "problems":
            {
                var found = InAppLogSink.Problems(Flag(args, "reset"));
                return Task.FromResult<object?>(new { count = found.Length, problems = found.Select(p => new { level = p.Level, times = p.Times, message = p.Message }).ToArray() });
            }
            case "controls":
            {
                var kind = Str(args, "kind") ?? "interactive";
                if (kind is not ("interactive" or "text" or "image" or "all")) throw new DevCommandException("kind must be interactive, text, image or all");
                return Ui(() => Controls(kind, Str(args, "filter"), Str(args, "window"), Math.Clamp((int)(Num(args, "limit") ?? 200), 1, 1000)));
            }
            case "set_text":
            {
                var target = Target(args);
                var text = Str(args, "text") ?? throw new DevCommandException("missing \"text\"");
                return Ui(() => SetText(target, text));
            }
            case "window":
                return UiAsync(() => ResizeWindow(Str(args, "window"), Num(args, "width"), Num(args, "height"), Str(args, "state")));
            case "pick": return Task.FromResult<object?>(Pick(args));
            case "wait_idle":
                return WaitIdleAsync(TimeSpan.FromMilliseconds(Math.Clamp(Num(args, "timeoutMs") ?? 10_000, 100, 600_000)), ct);
            case "exit":
                // Answer first; the shutdown runs once the response is on its way.
                Dispatcher.UIThread.Post(async () => { await Task.Delay(300); Vm.ExitCommand.Execute(null); });
                return Task.FromResult<object?>(new { exiting = true });
            default:
                throw new DevCommandException($"unknown command '{cmd}'");
        }
    }

    // ---- PackItPro state ---------------------------------------------------------------

    private object State() => new
    {
        windows = Windows().Select(w => w.GetType().Name).ToArray(),
        openPopups = OpenPopups().Count(),
        files = Vm.FileList.Count,
        shortcuts = Vm.Shortcuts.Items.Count,
        busy = Vm.Status.IsBusy,
        operation = Vm.Status.OperationName,
        message = Vm.Status.Message,
        progress = Vm.Status.ProgressPercentage,
        success = Vm.Status.IsSuccess,
        packageReady = Vm.Status.IsPackageReady,
        error = Vm.Error.IsErrorVisible ? Vm.Error.ErrorMessage : null,
        lastPackage = Vm.Settings.SettingsModel.RecentPackages.FirstOrDefault(),
        theme = ThemeService.CurrentName,
    };

    private object ListFiles() => Vm.FileList.Items.Select((f, i) => new
    {
        position = i,
        name = f.FileName,
        path = f.FilePath,
        size = f.Size,
        status = f.StatusDisplay,
        positives = f.Positives,
        totalScans = f.TotalScans,
        customArgs = f.CustomArgs,
    }).ToArray();

    private object EditFile(string name, string? customArgs, int? position, bool remove)
    {
        var file = Vm.FileList.Items.FirstOrDefault(f => string.Equals(f.FileName, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new DevCommandException($"no file '{name}' in the list");
        if (position < 0 || position >= Vm.FileList.Count) throw new DevCommandException($"position must be 0..{Vm.FileList.Count - 1}");

        if (customArgs != null) file.CustomArgs = customArgs;
        // MoveRow takes the gap to drop into, counted before the row is taken out.
        if (position is { } to) FileListPanel.MoveRow(Vm.FileList, file, to > Vm.FileList.Items.IndexOf(file) ? to + 1 : to);
        if (remove) file.RemoveCommand?.Execute(null); // only the row, the file stays on disk
        return ListFiles();
    }

    // ---- UI-thread helpers -------------------------------------------------------------

    /// <summary>Lets the UI queue drain and animations (theme and accent fades) finish first: a shot taken right after a change showed the old frame.</summary>
    private static async Task<object?> ScreenshotWhenSettledAsync(string path, string? window, double? scale, CancellationToken ct)
    {
        await WaitIdleAsync(TimeSpan.FromSeconds(3), ct);
        await Task.Delay(450, ct);
        return await Dispatcher.UIThread.InvokeAsync(() => Screenshot(path, window, scale));
    }

    private static async Task<object?> Ui(Func<object?> work) => await Dispatcher.UIThread.InvokeAsync(work);
    private static async Task<object?> UiAsync(Func<Task<object?>> work) => await Dispatcher.UIThread.InvokeAsync(work);

    private static IReadOnlyList<Window> Windows() =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d
            ? d.Windows.Where(w => w.IsVisible).ToList()
            : [];

    private static Window? MainWindow() =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    private static Window? FindWindow(string name) =>
        Windows().FirstOrDefault(w => string.Equals(w.GetType().Name, name, StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(w.Title, name, StringComparison.OrdinalIgnoreCase));

    private object Invoke(string path, object? parameter)
    {
        object? current = Vm;
        foreach (var segment in path.Split('.'))
        {
            if (current == null) throw new DevCommandException($"'{path}': null before '{segment}'");
            var prop = current.GetType().GetProperty(segment, BindingFlags.Public | BindingFlags.Instance)
                       ?? throw new DevCommandException($"'{path}': no public property '{segment}' on {current.GetType().Name}");
            current = prop.GetValue(current);
        }
        if (current is not ICommand command) throw new DevCommandException($"'{path}' is not a command");
        if (!command.CanExecute(parameter)) throw new DevCommandException($"'{path}' cannot execute right now");
        command.Execute(parameter); // async commands go on in the background: watch state
        return new { executed = path };
    }

    /// <summary>True when the name of a command contains a word such as delete or wipe, so a test must not press it by accident.</summary>
    internal static bool IsDestructiveName(string? path) =>
        path != null && DestructiveWords.Any(w => path.Contains(w, StringComparison.OrdinalIgnoreCase));

    private static Control FindControl(string id, string? window = null, int index = 0) => FindControl(id, window, index, out _);

    /// <summary>
    /// The first lookup rule (AutomationId, x:Name, AutomationProperties.Name, button text, label text) that finds anything
    /// wins; <paramref name="index"/> picks among its hits, in window order. <paramref name="matches"/> is how many there were,
    /// so a caller can see that a name was ambiguous.
    /// </summary>
    private static Control FindControl(string id, string? window, int index, out int matches)
    {
        var roots = window == null ? Roots() : [FindWindow(window) ?? throw new DevCommandException($"no open window '{window}'")];
        var controls = VisibleControls(roots);
        var hits = new Func<List<Control>>[]
        {
            () => controls.Where(c => AutomationProperties.GetAutomationId(c) == id).ToList(),
            () => controls.Where(c => c.Name == id).ToList(),
            () => controls.Where(c => AutomationProperties.GetName(c) == id).ToList(),
            () => controls.Where(c => c is not TextBox && IsInteractive(c) && TextOf(c) == id).ToList(),
            () => controls.OfType<TextBlock>().Where(t => t.Text == id).OrderByDescending(t => t.FindAncestorOfType<ListBoxItem>() != null).Cast<Control>().ToList(),
        }.Select(rule => rule()).FirstOrDefault(list => list.Count > 0)
            ?? throw new DevCommandException($"no visible control with AutomationId, Name or text '{id}'" + (window == null ? "" : $" in {window}"));
        matches = hits.Count;
        if (index < 0 || index >= hits.Count) throw new DevCommandException($"index {index} is out of range: '{id}' has {hits.Count} match(es)");
        return hits[index];
    }

    private object Click(string id, string button, string? window = null, int index = 0)
    {
        var control = FindControl(id, window, index, out var matches);
        if (button != "left")
        {
            if (button == "right") control.RaiseEvent(new ContextRequestedEventArgs());
            else DoubleTap(control);
            return new { clicked = id, type = control.GetType().Name, matches };
        }
        // Found by its label: the thing to click is the row or button around it.
        if (control is TextBlock)
            control = control.GetVisualAncestors().OfType<Control>().FirstOrDefault(IsInteractive) ?? control;
        RefuseDestructiveClick(control, id);
        var peer = ControlAutomationPeer.CreatePeerForElement(control);
        if (peer is IInvokeProvider invoke) invoke.Invoke();
        else if (peer is IToggleProvider toggle) toggle.Toggle();
        else if (peer is ISelectionItemProvider item) item.Select(); // tabs and list items
        else if (control is ICommandSource { Command: { } cmd } source && cmd.CanExecute(source.CommandParameter)) cmd.Execute(source.CommandParameter);
        else throw new DevCommandException($"'{id}' ({control.GetType().Name}) is not clickable");
        return new { clicked = id, type = control.GetType().Name, matches };
    }

    private static object Scroll(string id, double? delta, bool intoView, string? window = null, int index = 0)
    {
        var control = FindControl(id, window, index);
        if (intoView && delta == null) { control.BringIntoView(); return new { broughtIntoView = id }; }
        var viewer = control as ScrollViewer
            ?? control.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault()
            ?? control.FindAncestorOfType<ScrollViewer>()
            ?? throw new DevCommandException($"'{id}' has no ScrollViewer");
        var maxY = Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height);
        viewer.Offset = new Vector(viewer.Offset.X, Math.Clamp(viewer.Offset.Y + (delta ?? 0), 0, maxY));
        if (intoView) control.BringIntoView();
        return new { offsetY = viewer.Offset.Y, maxY };
    }

    /// <summary>
    /// Raises KeyDown then KeyUp on the focused element of a window (or the window itself). Both are routed
    /// events with tunnel + bubble routing, so window tunnel handlers, the focused control and the window's
    /// bubbling handler all see them in the same order as real input. Modifier keys are not sent separately.
    /// </summary>
    private static object PressKey(KeyGesture gesture, string? windowName, string? focusId)
    {
        var window = windowName == null ? MainWindow() : FindWindow(windowName);
        if (window == null) throw new DevCommandException(windowName == null ? "no main window" : $"no open window '{windowName}' (type name or title)");
        if (focusId != null)
        {
            // A list is not focusable itself; its first focusable item (e.g. a ListBoxItem) is.
            var control = FindControl(focusId);
            var focusable = control.GetSelfAndVisualDescendants().OfType<InputElement>().FirstOrDefault(c => c.Focusable && c.IsEffectivelyVisible);
            if (focusable?.Focus(NavigationMethod.Tab) != true) throw new DevCommandException($"'{focusId}' cannot take focus");
        }
        var target = window.FocusManager?.GetFocusedElement() is Interactive f && TopLevel.GetTopLevel(f as Visual) == window ? f : window;
        var down = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = gesture.Key, KeyModifiers = gesture.KeyModifiers, Source = target };
        // Real input checks the key bindings from the focused control up to the window before it raises the event.
        foreach (var element in (target as Visual)!.GetSelfAndVisualAncestors().OfType<InputElement>())
            foreach (var binding in element.KeyBindings.ToList())
                if (!down.Handled) binding.TryHandle(down);
        if (!down.Handled) target.RaiseEvent(down);
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = gesture.Key, KeyModifiers = gesture.KeyModifiers, Source = target });
        return new { gesture = gesture.ToString(), window = window.GetType().Name, target = target.GetType().Name, targetName = (target as Control)?.Name, targetTip = target is Control c ? ToolTip.GetTip(c)?.ToString() : null, handled = down.Handled };
    }

    /// <summary>Default: data dir/dev-screenshots/&lt;timestamp&gt;.png. Restricted paths must sit under the data dir or temp.</summary>
    public static string ResolveScreenshotPath(string? requested, bool restrict)
    {
        var path = string.IsNullOrWhiteSpace(requested)
            ? Path.Combine(AppPaths.DataDir, "dev-screenshots", $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.png")
            : Path.GetFullPath(requested);
        if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new DevCommandException("screenshot path must end in .png");
        if (restrict && !IsUnder(path, AppPaths.DataDir) && !IsUnder(path, Path.GetTempPath()))
            throw new DevCommandException("screenshot path must be under the data dir or the temp dir");
        return path;
    }

    private static bool IsUnder(string path, string dir)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir)) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    /// <param name="requestedScale">Pixels per layout unit, 1 to 3 (sharp pictures for the website); default the scale of the screen.</param>
    internal static object Screenshot(string path, string? windowName, double? requestedScale = null)
    {
        // "Popup" is the newest open flyout, menu or dropdown: they are separate top levels that a window screenshot leaves out.
        TopLevel? window = string.Equals(windowName, "Popup", StringComparison.OrdinalIgnoreCase)
            ? OpenPopups().LastOrDefault()
            : windowName == null ? MainWindow() : FindWindow(windowName);
        if (window == null) throw new DevCommandException(windowName == null ? "no main window" : $"no open window '{windowName}' (type name or title, or \"Popup\" for the open flyout)");
        if (window.GetVisualDescendants().OfType<TextBox>().Any(b => b.IsEffectivelyVisible && IsSecretBox(b) && !string.IsNullOrEmpty(b.Text)))
            throw new DevCommandException("refused: a box in that window shows a secret");
        var scale = requestedScale is { } s ? Math.Clamp(s, 1, 3) : window.RenderScaling;
        var size = new PixelSize(Math.Max(1, (int)(window.Bounds.Width * scale)), Math.Max(1, (int)(window.Bounds.Height * scale)));
        using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
        bitmap.Render(window);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var file = File.Create(path)) bitmap.Save(file, PngBitmapEncoderOptions.Default);
        return new { path, width = size.Width, height = size.Height, window = window.GetType().Name };
    }

    /// <summary>Waits until a Background-priority post runs twice in a row with nothing newer queued in between.</summary>
    public static async Task<object?> WaitIdleAsync(TimeSpan timeout, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            ct.ThrowIfCancellationRequested();
            var t0 = sw.ElapsedMilliseconds;
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            // No busy flag exists for maintenance/backfill, so "idle" means the UI queue drains quickly.
            if (sw.ElapsedMilliseconds - t0 < 50) return new { idle = true, waitedMs = sw.ElapsedMilliseconds };
            await Task.Delay(50, ct);
        }
        return new { idle = false, waitedMs = sw.ElapsedMilliseconds };
    }

    // ---- settings reflection (pure; unit-tested on a fake object) ----------------------

    /// <summary>True for settings that may hold a key or password. Their values are never shown or changed here.</summary>
    public static bool IsSecretSetting(string name) =>
        new[] { "Key", "Secret", "Token", "Password" }.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));

    private static bool IsSimple(Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        return t == typeof(bool) || t == typeof(int) || t == typeof(double) || t == typeof(float) || t == typeof(string) || t.IsEnum;
    }

    private static IEnumerable<PropertyInfo> SettingProperties(object target) =>
        target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && p.GetMethod!.IsPublic && p.SetMethod!.IsPublic
                        && p.GetIndexParameters().Length == 0 && IsSimple(p.PropertyType))
            .OrderBy(p => p.Name, StringComparer.Ordinal);

    private static PropertyInfo SettingProperty(object target, string name) =>
        SettingProperties(target).FirstOrDefault(p => p.Name == name)
        ?? throw new DevCommandException($"no settable simple property '{name}' (see list_settings)");

    private static string TypeName(Type t)
    {
        var u = Nullable.GetUnderlyingType(t);
        return u != null ? TypeName(u) + "?" : t.IsEnum ? "enum:" + t.Name : t.Name.ToLowerInvariant() switch { "boolean" => "bool", "int32" => "int", "single" => "float", var n => n };
    }

    private static object? Plain(object? value) => value is Enum e ? e.ToString() : value;

    /// <summary>Every simple setting with its type, value and choices; secret values show as "&lt;hidden&gt;".</summary>
    public static object ListSettings(object target) =>
        SettingProperties(target).Select(p => new
        {
            name = p.Name,
            type = TypeName(p.PropertyType),
            value = IsSecretSetting(p.Name) ? "<hidden>" : Plain(p.GetValue(target)),
            options = (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType) is { IsEnum: true } et ? Enum.GetNames(et) : null,
        }).ToArray();

    private static string RequireSettingName(JsonElement args)
    {
        var name = Str(args, "name") ?? throw new DevCommandException("missing \"name\"");
        if (IsSecretSetting(name)) throw new DevCommandException($"refused: '{name}' looks like a secret");
        return name;
    }

    /// <summary>One setting by name; refuses secret ones.</summary>
    public static object GetSetting(object target, string name)
    {
        if (IsSecretSetting(name)) throw new DevCommandException($"refused: '{name}' looks like a secret");
        var p = SettingProperty(target, name);
        return new { name, type = TypeName(p.PropertyType), value = Plain(p.GetValue(target)) };
    }

    /// <summary>Sets through the real property setter, so the same logic runs as the UI control.</summary>
    public static object SetSetting(object target, string name, JsonElement value)
    {
        if (IsSecretSetting(name)) throw new DevCommandException($"refused: '{name}' looks like a secret");
        var p = SettingProperty(target, name);
        p.SetValue(target, ConvertJson(value, p.PropertyType, name));
        return new { name, value = Plain(p.GetValue(target)) };
    }

    /// <summary>Turns a JSON value into the type of the setting, or throws with a readable reason.</summary>
    public static object? ConvertJson(JsonElement value, Type type, string name = "value")
    {
        var underlying = Nullable.GetUnderlyingType(type);
        if (value.ValueKind == JsonValueKind.Null)
        {
            if (underlying != null || !type.IsValueType) return null;
            throw new DevCommandException($"'{name}' cannot be null");
        }
        var t = underlying ?? type;
        try
        {
            if (t == typeof(bool) && value.ValueKind is JsonValueKind.True or JsonValueKind.False) return value.GetBoolean();
            if (t == typeof(int) && value.ValueKind == JsonValueKind.Number) return value.GetInt32();
            if (t == typeof(double) && value.ValueKind == JsonValueKind.Number) return value.GetDouble();
            if (t == typeof(float) && value.ValueKind == JsonValueKind.Number) return value.GetSingle();
            // A value wrapped in quotes twice ("\"Light\"") is a client mistake, and would be saved with the quotes in it.
            if (t == typeof(string) && value.ValueKind == JsonValueKind.String)
                return value.GetString() is { Length: >= 2 } s && s[0] == '"' && s[^1] == '"' ? s[1..^1] : value.GetString();
            if (t.IsEnum && value.ValueKind == JsonValueKind.String && Enum.TryParse(t, value.GetString(), true, out var e) && Enum.IsDefined(t, e!)) return e;
            if (t.IsEnum && value.ValueKind == JsonValueKind.Number && Enum.IsDefined(t, value.GetInt32())) return Enum.ToObject(t, value.GetInt32());
        }
        catch (FormatException) { /* falls through to the type error */ }
        throw new DevCommandException($"'{name}' expects {TypeName(type)}, got {value.ValueKind} {Truncate(value.ToString(), 50)}");
    }

    // ---- arg helpers -------------------------------------------------------------------

    private static string? Str(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? Num(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static bool Flag(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private static string Target(JsonElement args) =>
        Str(args, "automationId") ?? Str(args, "name") ?? throw new DevCommandException("missing \"automationId\" or \"name\"");

    private static string[] Strings(JsonElement args, string name) =>
        args.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array && list.EnumerateArray().All(p => p.ValueKind == JsonValueKind.String)
            ? list.EnumerateArray().Select(p => p.GetString()!).ToArray()
            : throw new DevCommandException($"missing \"{name}\" (array of strings)");

    private static KeyGesture ParseGesture(string text)
    {
        try { return KeyGesture.Parse(text); }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            throw new DevCommandException($"cannot read gesture '{text}' (examples: Space, Ctrl+K, Ctrl+Shift+Tab)");
        }
    }

    private static object? JsonToPlain(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.String => v.GetString(),
        JsonValueKind.Number => v.TryGetInt32(out var i) ? i : v.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        _ => throw new DevCommandException("parameter must be a string, number, bool or null"),
    };

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + $"...({s.Length} chars)";
}
