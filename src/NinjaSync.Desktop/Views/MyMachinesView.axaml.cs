using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace NinjaSync.Desktop.Views;

public partial class MyMachinesView : UserControl
{
    public MyMachinesView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
