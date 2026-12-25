// PackItPro/Shared/SystemMotion.cs (compiled into both programs)
using Avalonia.Controls;
using System.Runtime.InteropServices;

namespace StubInstaller.Core
{
    /// <summary>The "Animation effects" switch of Windows. Every animation of our own stands under the class "motion", which windows only get while it is on.</summary>
    internal static class SystemMotion
    {
        private const uint GetClientAreaAnimation = 0x1042; // SPI_GETCLIENTAREAANIMATION

        [DllImport("user32.dll")]
        private static extern bool SystemParametersInfoW(uint action, uint param, ref int value, uint winIni);

        /// <summary>True as well when Windows does not say.</summary>
        public static bool IsOn
        {
            get
            {
                int on = 1;
                return !SystemParametersInfoW(GetClientAreaAnimation, 0, ref on, 0) || on != 0;
            }
        }

        /// <summary>Call once, before the first window.</summary>
        public static void Attach() =>
            Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => window.Classes.Set("motion", IsOn));
    }
}
