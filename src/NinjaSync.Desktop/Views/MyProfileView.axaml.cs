using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace NinjaSync.Desktop.Views;

public partial class MyProfileView : UserControl
{
    public MyProfileView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
