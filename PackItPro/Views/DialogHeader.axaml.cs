// PackItPro/Views/DialogHeader.axaml.cs
using Avalonia;
using Avalonia.Controls;
using Material.Icons;

namespace PackItPro.Views
{
    /// <summary>Icon, title and one short line. The kind (success, warning, error or none) picks the colors of the icon.</summary>
    public partial class DialogHeader : UserControl
    {
        public static readonly StyledProperty<MaterialIconKind> IconProperty = AvaloniaProperty.Register<DialogHeader, MaterialIconKind>(nameof(Icon));
        public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<DialogHeader, string?>(nameof(Title));
        public static readonly StyledProperty<string?> SubtitleProperty = AvaloniaProperty.Register<DialogHeader, string?>(nameof(Subtitle));
        public static readonly StyledProperty<string?> KindProperty = AvaloniaProperty.Register<DialogHeader, string?>(nameof(Kind));
        public static readonly StyledProperty<Control?> ActionProperty = AvaloniaProperty.Register<DialogHeader, Control?>(nameof(Action));

        public DialogHeader() => InitializeComponent();

        public MaterialIconKind Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
        public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public string? Subtitle { get => GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
        public string? Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }

        /// <summary>A button on the right.</summary>
        public Control? Action { get => GetValue(ActionProperty); set => SetValue(ActionProperty, value); }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property != KindProperty) return;
            foreach (var kind in new[] { "success", "warning", "error" }) IconTile.Classes.Set(kind, kind == Kind);
        }
    }
}
