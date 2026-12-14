using System.Collections.Generic;
using NinjaSync.Desktop.Contracts;
using NinjaSync.Desktop.Models;

namespace NinjaSync.Desktop.Services;

/// <summary>
/// Implementação do serviço de navegação da shell.
/// Mantida no Desktop (composition root), livre de dependências de Avalonia
/// no Core.
/// </summary>
public sealed class NavigationService : INavigationService
{
    private readonly IReadOnlyDictionary<string, string> _viewModelKeys;
    private string _currentViewModelKey;

    public NavigationService(IReadOnlyDictionary<string, string> viewModelKeys, string initialKey)
    {
        _viewModelKeys = viewModelKeys;
        _currentViewModelKey = initialKey;
    }

    public string CurrentViewModelKey => _currentViewModelKey;

    public void NavigateTo(string viewModelKey)
    {
        if (!_viewModelKeys.ContainsKey(viewModelKey))
        {
            return;
        }

        _currentViewModelKey = viewModelKey;
    }
}
