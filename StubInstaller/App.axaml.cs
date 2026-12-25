// StubInstaller/App.axaml.cs
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using System;

namespace StubInstaller
{
    public partial class App : Application
    {
        /// <summary>Set by Program before Avalonia starts; builds the installer window.</summary>
        internal static Func<Window>? CreateMainWindow { get; set; }

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
            Core.SystemMotion.Attach();
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.MainWindow = CreateMainWindow?.Invoke();
            base.OnFrameworkInitializationCompleted();
        }
    }
}
