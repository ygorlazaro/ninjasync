using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace NinjaSync.Desktop.Views.Controls;

public partial class EmptyStateControl : UserControl
{
    public static readonly StyledProperty<string> IconProperty =
        AvaloniaProperty.Register<EmptyStateControl, string>(nameof(Icon));

    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<EmptyStateControl, string>(nameof(Title));

    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<EmptyStateControl, string>(nameof(Description));

    public string Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public EmptyStateControl()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
