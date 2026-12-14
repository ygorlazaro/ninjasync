using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace NinjaSync.Desktop.Views.Controls;

/// <summary>
/// View model para o componente EmptyStateControl.
/// </summary>
public sealed class EmptyStateViewModel : INotifyPropertyChanged
{
    private string _icon = "&#xE783;"; // Segoe MDL2 Assets: Info
    private string _title = string.Empty;
    private string _description = string.Empty;

    public string Icon
    {
        get => _icon;
        set
        {
            _icon = value;
            OnPropertyChanged();
        }
    }

    public string Title
    {
        get => _title;
        set
        {
            _title = value;
            OnPropertyChanged();
        }
    }

    public string Description
    {
        get => _description;
        set
        {
            _description = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
