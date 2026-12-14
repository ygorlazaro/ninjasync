using NinjaSync.Core.Contracts;
using NinjaSync.Core.Models;

namespace NinjaSync.Desktop.ViewModels;

/// <summary>
/// View model para seleção de uma única categoria de configuráveis.
/// Reutilizado por todas as sete categorias da tela My Profile.
/// </summary>
public sealed class CategorySelectionViewModel : ViewModelBase
{
    private readonly ConfigurableCategory _category;

    public CategorySelectionViewModel(ConfigurableCategory category)
    {
        _category = category;
    }

    public string Key => _category.Key;
    public string Title => _category.Title;
    public string Description => _category.Description;
    public string Icon => _category.Icon;

    public bool IsSelected
    {
        get => _category.IsSelected;
        set
        {
            _category.IsSelected = value;
            OnPropertyChanged(nameof(IsSelected));
        }
    }
}
