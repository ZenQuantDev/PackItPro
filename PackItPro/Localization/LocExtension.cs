// PackItPro/Localization/LocExtension.cs
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using System;

#if STUB
namespace StubInstaller.Localization
#else
namespace PackItPro.Localization
#endif
{
    /// <summary>Text="{loc:Loc 'English text'}": the text in the current language, updated when the language changes.</summary>
    public sealed class LocExtension(string text) : MarkupExtension
    {
        public override object ProvideValue(IServiceProvider serviceProvider) => new Binding(nameof(L.Version))
        {
            Source = L.Live,
            Mode = BindingMode.OneWay,
            Converter = new FuncValueConverter<int, string>(_ => L.T(text)),
        };
    }
}
