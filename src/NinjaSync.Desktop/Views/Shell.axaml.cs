using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using NinjaSync.Desktop.ViewModels;

namespace NinjaSync.Desktop.Views;

public partial class Shell : UserControl
{
    public Shell()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
