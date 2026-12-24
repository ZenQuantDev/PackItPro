// PackItPro/Services/ThemeService.cs
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace PackItPro.Services
{
    /// <summary>
    /// Manages application themes at runtime.
    ///
    /// Built-in themes: the Dark and Light dictionaries in /Themes/Colors.axaml.
    ///
    /// Custom theme packs:
    ///   Drop a .xaml ResourceDictionary into
    ///   %AppData%\PackItPro\Themes\  and it appears in
    ///   <see cref="AvailableThemes"/> automatically.
    ///   Only its SolidColorBrush entries with an AppXxx key are read; packs made for the
    ///   earlier WPF versions still work. Keys a pack leaves out keep the built-in colour.
    ///
    /// Switching:
    ///   ThemeService.Apply(AppTheme.Light);
    ///   ThemeService.Apply("MyTheme");   // custom pack by display name
    ///   ThemeService.Toggle();           // flips between Dark and Light
    ///
    /// All views use {DynamicResource}, so changes show instantly.
    /// </summary>
    public static class ThemeService
    {
        // ── Custom themes folder ──────────────────────────────────────────────
        private static readonly string CustomThemesFolder = AppPaths.ThemesDir;

        // ── State ─────────────────────────────────────────────────────────────

        // Keys the active custom pack placed on top of the built-in colours.
        private static readonly List<string> _overrides = [];

        /// <summary>Current active theme (built-in enum value).</summary>
        public static AppTheme Current { get; private set; } = AppTheme.Dark;

        /// <summary>Display name of the active theme (e.g. "Dark", "Light", "Neon").</summary>
        public static string CurrentName { get; private set; } = "Dark";

        /// <summary>True when the dark built-in theme is active.</summary>
        public static bool IsDark => Current == AppTheme.Dark;

        /// <summary>Raised after the theme changes. Carries the new theme name.</summary>
        public static event EventHandler<string>? ThemeChanged;

        // ── Available themes ──────────────────────────────────────────────────

        /// <summary>
        /// Returns all available theme display names: built-ins first, then
        /// any .xaml files found in the custom themes folder.
        /// </summary>
        public static IReadOnlyList<string> AvailableThemes
        {
            get
            {
                var list = new List<string> { "Dark", "Light" };
                foreach (var pack in DiscoverCustomPacks())
                    list.Add(Path.GetFileNameWithoutExtension(pack));
                return list;
            }
        }

        // ── Apply ─────────────────────────────────────────────────────────────

        /// <summary>Applies a built-in theme. Thread-safe — marshals to UI thread.</summary>
        public static void Apply(AppTheme theme)
        {
            string name = theme.ToString();
            Current = theme;
            CurrentName = name;
            SwapColors(theme == AppTheme.Light ? ThemeVariant.Light : ThemeVariant.Dark, [], name);
        }

        /// <summary>
        /// Applies a theme by display name.
        /// "Dark" and "Light" resolve to built-ins.
        /// Any other name is looked up in the custom themes folder.
        /// Returns false if the name is not found or the file fails to load.
        /// </summary>
        public static bool Apply(string name)
        {
            if (string.Equals(name, "Dark", StringComparison.OrdinalIgnoreCase))
            { Apply(AppTheme.Dark); return true; }
            if (string.Equals(name, "Light", StringComparison.OrdinalIgnoreCase))
            { Apply(AppTheme.Light); return true; }

            // Look for a matching .xaml in the custom folder.
            foreach (var path in DiscoverCustomPacks())
            {
                if (!string.Equals(
                    Path.GetFileNameWithoutExtension(path), name,
                    StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    var colors = ReadPack(XDocument.Load(path));
                    var variant = colors.TryGetValue("AppBackgroundColor", out var bg) && IsLight(bg)
                        ? ThemeVariant.Light : ThemeVariant.Dark;
                    Current = AppTheme.Custom;
                    CurrentName = name;
                    SwapColors(variant, colors, name);
                    return true;
                }
                catch (Exception ex)
                {
                    Serilog.Log.Warning(ex, "The custom theme {Name} could not be loaded.", name);
                    return false;
                }
            }
            return false;
        }

        /// <summary>Toggles between Dark and Light (ignores custom themes).</summary>
        public static void Toggle() =>
            Apply(Current == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark);

        /// <summary>
        /// Restores the saved theme after settings are loaded at startup.
        /// <paramref name="savedName"/> can be "Dark", "Light", or a custom pack name.
        /// Falls back to Dark if the name is invalid.
        /// </summary>
        public static void ApplyFromSettings(string? savedName)
        {
            if (string.IsNullOrWhiteSpace(savedName) || !Apply(savedName))
                Apply(AppTheme.Dark);
        }

        // ── Custom packs ──────────────────────────────────────────────────────

        /// <summary>
        /// Returns all .xaml files in the custom themes folder.
        /// The folder is created automatically if it doesn't exist.
        /// </summary>
        public static IReadOnlyList<string> DiscoverCustomPacks()
        {
            try
            {
                if (!Directory.Exists(CustomThemesFolder))
                    Directory.CreateDirectory(CustomThemesFolder);

                return Directory.GetFiles(CustomThemesFolder, "*.xaml",
                    SearchOption.TopDirectoryOnly);
            }
            catch { return Array.Empty<string>(); }
        }

        /// <summary>
        /// Opens the custom themes folder in Windows Explorer so the user
        /// can drop in their own .xaml packs.
        /// </summary>
        public static void OpenThemesFolder()
        {
            try
            {
                if (!Directory.Exists(CustomThemesFolder))
                    Directory.CreateDirectory(CustomThemesFolder);

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = CustomThemesFolder,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        /// <summary>
        /// Reads the AppXxx brushes of a pack as plain XML (nothing in the file is executed)
        /// and derives the keys that older packs do not have.
        /// </summary>
        internal static Dictionary<string, Color> ReadPack(XDocument pack)
        {
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            var colors = new Dictionary<string, Color>();
            foreach (var brush in pack.Descendants().Where(e => e.Name.LocalName == "SolidColorBrush"))
            {
                string? key = (string?)brush.Attribute(x + "Key");
                if (key?.StartsWith("App", StringComparison.Ordinal) == true &&
                    Color.TryParse((string?)brush.Attribute("Color"), out var color))
                    colors[key] = color;
            }
            if (colors.Count == 0)
                throw new InvalidDataException("The file has no AppXxx brushes.");

            if (colors.TryGetValue("AppPrimaryColor", out var primary))
            {
                colors.TryAdd("AppPrimaryTextColor", primary);
                colors.TryAdd("AppOnPrimaryColor", IsLight(primary) ? Colors.Black : Colors.White);
            }
            if (colors.TryGetValue("AppPanelColor", out var panel))
            {
                colors.TryAdd("AppPopupColor", panel);
                colors["MenuFlyoutPresenterBackground"] = panel;
            }
            if (colors.TryGetValue("AppBorderColor", out var border))
                colors["MenuFlyoutPresenterBorderBrush"] = border;
            return colors;
        }

        // Relative luminance above 0.18: black text has more contrast than white.
        private static bool IsLight(Color c)
        {
            static double Linear(byte v) =>
                v <= 10 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
            return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B) > 0.18;
        }

        // ── Core swap ─────────────────────────────────────────────────────────

        private static void SwapColors(ThemeVariant variant, Dictionary<string, Color> colors, string name)
        {
            if (Application.Current is not { } app) return;

            if (!Dispatcher.UIThread.CheckAccess())
            {
                Dispatcher.UIThread.Invoke(() => SwapColors(variant, colors, name));
                return;
            }

            foreach (var key in _overrides)
                app.Resources.Remove(key);
            _overrides.Clear();

            foreach (var (key, color) in colors)
            {
                app.Resources[key] = new SolidColorBrush(color);
                _overrides.Add(key);
            }
            app.RequestedThemeVariant = variant;

            ThemeChanged?.Invoke(null, name);
        }
    }

    /// <summary>Built-in theme identifiers.</summary>
    public enum AppTheme
    {
        /// <summary>Dark (default) built-in theme.</summary>
        Dark,
        /// <summary>Light built-in theme.</summary>
        Light,
        /// <summary>A user-supplied custom theme pack.</summary>
        Custom,
    }
}
