// PackItPro/Shared/ScreenFit.cs (compiled into both programs)
using Avalonia.Controls;
using System;

namespace StubInstaller.Core
{
    /// <summary>Keeps a window, and the buttons at its bottom, on the screen: 1920x1080 at 200 % leaves only about 960x460.</summary>
    internal static class ScreenFit
    {
        private const double TitleBarHeight = 40;

        /// <summary>Call before the window is shown. It opens on the screen of its owner, else on the main one.</summary>
        public static void FitToScreen(this Window window, Window? owner = null)
        {
            if (((owner == null ? null : window.Screens.ScreenFromWindow(owner)) ?? window.Screens.Primary) is { } screen)
                Limit(window, screen.WorkingArea.Width / screen.Scaling, screen.WorkingArea.Height / screen.Scaling - TitleBarHeight);
        }

        internal static void Limit(Window window, double width, double height)
        {
            window.MinWidth = Math.Min(window.MinWidth, width);
            window.MinHeight = Math.Min(window.MinHeight, height);
            window.Width = Math.Min(window.Width, width);
            if (window.SizeToContent == SizeToContent.Height) window.MaxHeight = Math.Min(window.MaxHeight, height); // then the content scrolls
            else window.Height = Math.Min(window.Height, height);
        }
    }
}
