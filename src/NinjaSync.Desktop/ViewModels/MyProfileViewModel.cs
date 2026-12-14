using System.Collections.ObjectModel;
using System.Linq;
using NinjaSync.Core.Models;

namespace NinjaSync.Desktop.ViewModels;

/// <summary>
/// View model do My Profile. Apresenta as sete categorias de configuráveis
/// e prepara a estrutura visual para seleção. Nesta etapa (M0.1), não
/// persiste configurações compartilhadas.
/// </summary>
public sealed class MyProfileViewModel : ViewModelBase
{
    private string _infoMessage =
        "Select the configuration categories you want to include in your NinjaSync profile. " +
        "Persistence to the shared profile will be available in a future milestone.";

    public ObservableCollection<ConfigurableCategory> Categories { get; } = new();

    public string InfoMessage
    {
        get => _infoMessage;
        set => SetProperty(ref _infoMessage, value);
    }

    public MyProfileViewModel()
    {
        Categories.Add(new ConfigurableCategory
        {
            Key = "Appearance",
            Title = "Appearance",
            Description = "Themes, icons, cursors, fonts and wallpaper.",
            Icon = "Palette",
            IsSelected = false
        });
        Categories.Add(new ConfigurableCategory
        {
            Key = "Desktop",
            Title = "Desktop",
            Description = "GNOME settings, extensions, shortcuts and preferences.",
            Icon = "Monitor",
            IsSelected = false
        });
        Categories.Add(new ConfigurableCategory
        {
            Key = "Terminal",
            Title = "Terminal",
            Description = "Fish shell, configuration, functions, plugins and themes.",
            Icon = "Console",
            IsSelected = false
        });
        Categories.Add(new ConfigurableCategory
        {
            Key = "Development",
            Title = "Development",
            Description = ".NET SDKs, global tools, Node.js, NVM and Git.",
            Icon = "Code",
            IsSelected = false
        });
        Categories.Add(new ConfigurableCategory
        {
            Key = "Editors",
            Title = "Editors",
            Description = "Vim, Neovim and respective configurations.",
            Icon = "Edit",
            IsSelected = false
        });
        Categories.Add(new ConfigurableCategory
        {
            Key = "Applications",
            Title = "Applications",
            Description = "APT and Flatpak applications.",
            Icon = "Window",
            IsSelected = false
        });
        Categories.Add(new ConfigurableCategory
        {
            Key = "Others",
            Title = "Others",
            Description = "Extensible category for future configurables.",
            Icon = "Plus",
            IsSelected = false
        });
    }

    public int SelectedCount => Categories.Count(c => c.IsSelected);

    public void ToggleCategory(string key)
    {
        var category = Categories.FirstOrDefault(c => c.Key == key);
        if (category is null)
        {
            return;
        }

        category.IsSelected = !category.IsSelected;
        OnPropertyChanged(nameof(SelectedCount));
    }
}
