using Avalonia.Controls;
using NinjaSync.Desktop.ViewModels;

namespace NinjaSync.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(ShellViewModel shellViewModel)
    {
        InitializeComponent();
        DataContext = shellViewModel;
    }
}
