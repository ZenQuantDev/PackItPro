// PackItPro/Views/SizeBar.cs
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using PackItPro.Localization;
using PackItPro.ViewModels;
using System;
using System.Collections.Generic;

namespace PackItPro.Views
{
    /// <summary>One bar that shows what takes the space in the package, with the names below it.</summary>
    public class SizeBar : UserControl
    {
        public static readonly StyledProperty<IReadOnlyList<SizePart>?> PartsProperty =
            AvaloniaProperty.Register<SizeBar, IReadOnlyList<SizePart>?>(nameof(Parts));

        public IReadOnlyList<SizePart>? Parts
        {
            get => GetValue(PartsProperty);
            set => SetValue(PartsProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == PartsProperty) Build(Parts ?? []);
        }

        private void Build(IReadOnlyList<SizePart> parts)
        {
            var bar = new Grid { Height = 8, ColumnSpacing = 2 };
            var names = new WrapPanel { ItemSpacing = 14, LineSpacing = 2, Margin = new(0, 6, 0, 0) };
            foreach (var part in parts)
            {
                bar.ColumnDefinitions.Add(new ColumnDefinition(part.Bytes, GridUnitType.Star) { MinWidth = 3 });
                var piece = Swatch(part);
                Grid.SetColumn(piece, bar.ColumnDefinitions.Count - 1);
                bar.Children.Add(piece);

                var swatch = Swatch(part);
                (swatch.Width, swatch.Height, swatch.VerticalAlignment) = (8, 8, VerticalAlignment.Center);
                var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Background = Brushes.Transparent, Children = { swatch,
                    new TextBlock { Classes = { "muted" }, Text = part.Name, MaxWidth = 130, TextTrimming = TextTrimming.CharacterEllipsis } } };
                ToolTip.SetTip(name, Text(part));
                names.Children.Add(name);
            }
            Content = new StackPanel { Children = { bar, names } };
        }

        private static Border Swatch(SizePart part)
        {
            var piece = new Border { CornerRadius = new(2) };
            piece[!Border.BackgroundProperty] = new DynamicResourceExtension(part.ColorKey);
            ToolTip.SetTip(piece, Text(part));
            return piece;
        }

        private static string Text(SizePart part) => $"{part.Name} · {L.FormatBytes(part.Bytes)}";
    }
}
