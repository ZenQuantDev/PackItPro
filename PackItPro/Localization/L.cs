// PackItPro/Localization/L.cs
// Also compiled into StubInstaller, in its own namespace so that the tests can use both.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

#if STUB
namespace StubInstaller.Localization
#else
namespace PackItPro.Localization
#endif
{
    /// <summary>
    /// The texts of the program. The English text in the code is the key; a language is one table from it (Russian.cs).
    /// A text without a translation stays English. To add a language: a table like Russian.cs and a line in <see cref="Languages"/>.
    /// </summary>
    internal sealed class L : INotifyPropertyChanged
    {
        /// <summary>Code, own name and texts of every language.</summary>
        public static readonly (string Code, string Name, IReadOnlyDictionary<string, string> Texts)[] Languages =
        [
            ("en", "English", new Dictionary<string, string>()),
            ("ru", "Русский", Russian.Texts),
        ];

        private static (string Code, string Name, IReadOnlyDictionary<string, string> Texts) _current = Languages[0];

        /// <summary>What the texts in the windows are bound to: raises a change when the language does.</summary>
        public static L Live { get; } = new();
        public int Version { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;

        public static string Code => _current.Code;

        /// <summary>For month names. Numbers keep the format chosen in Windows.</summary>
        public static CultureInfo Culture => CultureInfo.GetCultureInfo(_current.Code);

        /// <summary>Switches the language. Empty or unknown: the one Windows shows, or English if there is no table for it. Call on the UI thread.</summary>
        public static void Use(string? code)
        {
            int Find(string? c) => Array.FindIndex(Languages, l => l.Code == c);
            int i = Find(code);
            if (i < 0) i = Find(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
            _current = Languages[Math.Max(i, 0)];
            Live.Version++;
            Live.PropertyChanged?.Invoke(Live, new PropertyChangedEventArgs(nameof(Version)));
        }

        /// <summary>A file size for the screen, e.g. "47.3 MB".</summary>
        public static string FormatBytes(long bytes)
        {
            string[] units = [T("B"), T("KB"), T("MB"), T("GB"), T("TB")];
            double size = Math.Max(bytes, 0);
            int i = 0;
            // Rounded first: a file just below 1 MB is "1 MB", not "1024 KB".
            while (Math.Round(size, 2) >= 1024 && i < units.Length - 1) { size /= 1024; i++; }
            return $"{size:0.##} {units[i]}";
        }

        /// <summary>The text in the current language, with {0}, {1}... filled in.</summary>
        public static string T(string english, params object?[] args)
        {
            string text = _current.Texts.GetValueOrDefault(english, english);
            return args.Length == 0 ? text : string.Format(text, args);
        }
    }
}
