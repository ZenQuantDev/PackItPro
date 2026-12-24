// PackItPro/Views/EasterEggOverlay.axaml.cs
using PackItPro.Localization;
using Avalonia.Controls;
using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    /// <summary>
    /// Miku-themed celebration overlay triggered by the Konami code (↑↑↓↓←→←→BA).
    /// Hides itself when the fade-out animation is over.
    /// </summary>
    public partial class EasterEggOverlay : UserControl
    {
        private static readonly string[] Quotes =
        {
            "Hatsune Miku says: keep packaging and never stop. 💙",
            "\"The world is filled with lots of people. I want to meet them all!\" — Miku",
            "You pressed the Konami code in a packaging tool.\nMiku respects your priorities. 🎵",
            "Packaging is just music for files. — Miku, probably",
            "\"Even if we can't meet, I'll always be singing for you.\" — Miku",
            "39 (サンキュー) means 'thank you' in Miku-speak.\nThanks for using PackItPro! 🌟",
            "Miku has packaged 39,390,390 songs.\nYou've packed maybe fewer. Keep going! ✨",
            "In another life, StubInstaller.exe was a concert hall. — Miku lore",
            "\"I'll keep on singing until everyone can hear me!\" — Miku",
            "The real package was the friends we made along the way. 💙",
        };

        public EasterEggOverlay() => InitializeComponent();

        public async void Play()
        {
            QuoteText.Text = L.T(Quotes[Random.Shared.Next(Quotes.Length)]);
            IsVisible = true;
            Root.Classes.Add("playing");
            MessageBeep(0x40); // the system "Asterisk" sound

            await Task.Delay(TimeSpan.FromSeconds(4.8));
            Root.Classes.Remove("playing");
            IsVisible = false;
        }

        [DllImport("user32.dll")]
        private static extern bool MessageBeep(uint type);
    }
}
