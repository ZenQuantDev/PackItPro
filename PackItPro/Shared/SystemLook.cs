// PackItPro/Shared/SystemLook.cs (compiled into both programs)
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

#if STUB
namespace StubInstaller.Shared
#else
namespace PackItPro.Shared
#endif
{
    /// <summary>The contrast themes and the text size of Windows.</summary>
    internal static class SystemLook
    {
        // ── Text size ─────────────────────────────────────────────────────────

        /// <summary>1 to 2.25; what "Text size" in the accessibility settings of Windows says.</summary>
        public static double TextScale { get; private set; } = 1;

        /// <summary>Call before the first window. shortcut: read once, a change counts from the next start on.</summary>
        public static void UseTextSize(Application app) => UseTextSize(app, ReadTextScale());

        /// <summary>Views say {DynamicResource Text13} where they would say 13; line heights too.</summary>
        internal static void UseTextSize(Application app, double scale)
        {
            TextScale = scale;
            for (int size = 9; size <= 44; size++) app.Resources["Text" + size] = size * scale;
            // What the Fluent theme gives texts that set no size
            app.Resources["ControlContentThemeFontSize"] = 14 * scale;
            app.Resources["ToolTipContentThemeFontSize"] = 12 * scale;
            // The columns of the file list that hold short texts
            app.Resources["SizeColumn"] = new GridLength(75 * scale);
            app.Resources["StatusColumn"] = new GridLength(100 * scale);
        }

        private static double ReadTextScale()
        {
            try { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", null) is int percent ? Math.Clamp(percent, 100, 225) / 100.0 : 1; }
            catch (Exception ex) when (ex is System.Security.SecurityException or System.IO.IOException or UnauthorizedAccessException) { return 1; }
        }

        // ── Colors ────────────────────────────────────────────────────────────

        // What lies on top of Colors.axaml now
        private static readonly List<string> _painted = [];

        public static bool IsContrast(Application app) => app.PlatformSettings?.GetColorValues().ContrastPreference == ColorContrastPreference.High;

        /// <summary>Shows a theme: a variant of Colors.axaml with other colors on top. While a contrast theme is on in Windows, its colors win.</summary>
        public static void Paint(Application app, ThemeVariant variant, IReadOnlyDictionary<string, Color> colors)
        {
            if (IsContrast(app))
            {
                colors = ContrastColors(SysColor(5), SysColor(8), SysColor(13), SysColor(14), SysColor(26));
                variant = IsLight(colors["AppBackgroundColor"]) ? ThemeVariant.Light : ThemeVariant.Dark;
            }
            foreach (var key in _painted) app.Resources.Remove(key);
            _painted.Clear();
            foreach (var (key, color) in colors)
            {
                app.Resources[key] = new SolidColorBrush(color);
                _painted.Add(key);
            }
            app.RequestedThemeVariant = variant;
        }

        /// <summary>All colors of Colors.axaml out of the five of a contrast theme. What a color means is always said in words too.</summary>
        internal static Dictionary<string, Color> ContrastColors(Color window, Color text, Color highlight, Color onHighlight, Color link)
        {
            var colors = new Dictionary<string, Color>();
            void Set(Color color, params string[] keys) { foreach (var key in keys) colors[key] = color; }

            Set(window, "AppBackgroundColor", "AppPanelColor", "AppCardColor", "AppPopupColor", "MenuFlyoutPresenterBackground",
                "AppSuccessSubtleBg", "AppWarningSubtleBg", "AppErrorSubtleBg", "AppPendingSubtleBg", "AppInfoSubtleBg");
            Set(text, "AppTextColor", "AppTextSecondaryColor", "AppTextTertiaryColor", "AppBorderColor", "AppBorderLightColor", "AppDividerColor",
                "AppWarningSubtleBorder", "AppErrorSubtleBorder", "MenuFlyoutPresenterBorderBrush",
                "AppStatusCleanColor", "AppStatusWarningColor", "AppStatusErrorColor", "AppStatusPendingColor", "AppStatusInfoColor", "AppShare2Color");
            Set(Mix(window, highlight, 0.25), "AppPanelHoverColor", "AppHoverOverlayColor", "AppSelectedRowColor");
            Set(highlight, "AppPrimaryColor", "AppDropAreaHoverColor", "AppShare1Color");
            Set(Mix(highlight, onHighlight, 0.1), "AppPrimaryHoverColor", "AppPrimaryPressedColor");
            Set(onHighlight, "AppOnPrimaryColor");
            Set(link, "AppPrimaryTextColor", "AppShare3Color");
            Set(Mix(window, text, 0.5), "AppShare4Color");
            return colors;
        }

        private static Color Mix(Color a, Color b, double part)
        {
            byte One(byte x, byte y) => (byte)Math.Round(x + (y - x) * part);
            return Color.FromRgb(One(a.R, b.R), One(a.G, b.G), One(a.B, b.B));
        }

        // Relative luminance above 0.18: black text has more contrast than white.
        public static bool IsLight(Color c)
        {
            static double Linear(byte v) => v <= 10 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
            return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B) > 0.18;
        }

        /// <summary>5 window, 8 its text, 13 highlight, 14 text on it, 26 link.</summary>
        private static Color SysColor(int index)
        {
            uint bgr = GetSysColor(index);
            return Color.FromRgb((byte)bgr, (byte)(bgr >> 8), (byte)(bgr >> 16));
        }

        [DllImport("user32.dll")]
        private static extern uint GetSysColor(int index);
    }
}
