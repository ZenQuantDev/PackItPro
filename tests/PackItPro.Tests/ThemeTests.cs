using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using PackItPro.Services;

namespace PackItPro.Tests;

public class ThemeTests
{
    private static readonly Dictionary<string, Dictionary<string, Color>> Themes = new[] { "Dark", "Light" }.ToDictionary(theme => theme, theme =>
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        return XDocument.Parse(RepoFiles.Read("PackItPro/Themes/Colors.axaml")).Descendants()
            .Single(e => e.Name.LocalName == "ResourceDictionary" && (string?)e.Attribute(x + "Key") == theme).Elements()
            .ToDictionary(e => (string)e.Attribute(x + "Key")!, e => Color.Parse((string)e.Attribute("Color")!));
    });

    private static double Contrast(Color a, Color b)
    {
        static double Linear(byte v) => v <= 10 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
        static double Luminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
        double one = Luminance(a) + 0.05, two = Luminance(b) + 0.05;
        return Math.Max(one, two) / Math.Min(one, two);
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void Text_is_readable_on_everything_it_can_sit_on(string theme) // WCAG AA: 4.5 to 1
    {
        var colors = Themes[theme];
        string[] surfaces = ["AppBackgroundColor", "AppPanelColor", "AppCardColor", "AppPopupColor"];
        var pairs = new[] { "AppTextColor", "AppTextSecondaryColor", "AppTextTertiaryColor", "AppPrimaryTextColor",
                "AppStatusCleanColor", "AppStatusWarningColor", "AppStatusErrorColor", "AppStatusPendingColor", "AppStatusInfoColor" }
            .SelectMany(text => surfaces.Select(surface => (Text: text, Surface: surface)))
            .Concat(new[] { "AppTextColor", "AppTextSecondaryColor", "AppTextTertiaryColor" }.Select(text => (text, "AppSelectedRowColor")))
            .Concat([("AppTextColor", "AppPanelHoverColor"), ("AppStatusCleanColor", "AppSuccessSubtleBg"), ("AppTextTertiaryColor", "AppSuccessSubtleBg"), ("AppStatusWarningColor", "AppWarningSubtleBg"),
                ("AppStatusErrorColor", "AppErrorSubtleBg"), ("AppStatusPendingColor", "AppPendingSubtleBg"), ("AppStatusInfoColor", "AppInfoSubtleBg")])
            .Concat(new[] { "AppPrimaryColor", "AppPrimaryHoverColor", "AppPrimaryPressedColor" }.Select(button => ("AppOnPrimaryColor", button)));

        Assert.Empty(pairs.Select(p => (p, Ratio: Contrast(colors[p.Item1], colors[p.Item2]))).Where(r => r.Ratio < 4.5)
            .Select(r => $"{r.p.Item1} on {r.p.Item2}: {r.Ratio:F2}"));
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void Edges_and_the_focus_mark_stand_out(string theme) // WCAG AA for parts of the interface: 3 to 1
    {
        var pairs = from edge in new[] { "AppBorderLightColor", "AppPrimaryTextColor" }
                    from surface in new[] { "AppBackgroundColor", "AppPanelColor", "AppCardColor" }
                    select (edge, surface, Ratio: Contrast(Themes[theme][edge], Themes[theme][surface]));
        Assert.Empty(pairs.Where(p => p.Ratio < 3).Select(p => $"{p.edge} on {p.surface}: {p.Ratio:F2}"));
    }

    [Fact]
    public void Both_themes_define_every_color_the_windows_use()
    {
        Assert.Equal(Themes["Dark"].Keys.Order(), Themes["Light"].Keys.Order());
        var used = RepoFiles.Find("PackItPro", "*.axaml").Concat(RepoFiles.Find("StubInstaller", "*.axaml"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\{DynamicResource (App\w+)\}").Select(m => m.Groups[1].Value)).Distinct();
        Assert.Empty(used.Except(Themes["Dark"].Keys));
    }

    [Fact]
    public Task A_custom_color_file_is_applied_and_removed_again() => Ui.Run(Ui.App, () =>
    {
        Directory.CreateDirectory(AppPaths.ThemesDir);
        TestHome.File(AppPaths.ThemesDir, "Mint.xaml", """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <SolidColorBrush x:Key="AppBackgroundColor" Color="#F0FFF8"/>
              <SolidColorBrush x:Key="AppPrimaryColor" Color="#003322"/>
              <SolidColorBrush x:Key="Other" Color="#FF0000"/>
            </ResourceDictionary>
            """);
        TestHome.File(AppPaths.ThemesDir, "Broken.xaml", "<ResourceDictionary");
        var app = Application.Current!;

        Assert.Contains("Mint", ThemeService.AvailableThemes);
        Assert.True(ThemeService.Apply("mint"));
        Assert.Equal(ThemeVariant.Light, app.RequestedThemeVariant); // a light background
        Assert.Equal(Color.Parse("#003322"), ((SolidColorBrush)app.Resources["AppPrimaryColor"]!).Color);
        Assert.Equal(Colors.White, ((SolidColorBrush)app.Resources["AppOnPrimaryColor"]!).Color); // readable on the dark button
        Assert.False(app.Resources.ContainsKey("Other"));

        Assert.False(ThemeService.Apply("Broken"));
        Assert.False(ThemeService.Apply("No such theme"));
        ThemeService.ApplyFromSettings("Broken");
        Assert.Equal((AppTheme.Dark, ThemeVariant.Dark), (ThemeService.Current, app.RequestedThemeVariant));
        Assert.False(app.Resources.ContainsKey("AppPrimaryColor"));
        return Task.CompletedTask;
    });
}
