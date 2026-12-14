using System.Collections.Generic;
using System.Windows.Input;
using NinjaSync.Desktop.Contracts;
using NinjaSync.Desktop.Models;

namespace NinjaSync.Desktop.ViewModels;

/// <summary>
/// View model da shell principal. Gerencia a navegação entre as quatro
/// áreas da aplicação (Dashboard, My Profile, My Machines, Settings).
/// </summary>
public sealed class ShellViewModel : ViewModelBase
{
    private readonly INavigationService _navigationService;
    private readonly IViewModelLocator _viewModelLocator;

    private object? _currentViewModel;
    private string _currentViewModelKey = string.Empty;
    private bool _isNavigationEnabled = true;

    public ShellViewModel(INavigationService navigationService, IViewModelLocator viewModelLocator)
    {
        _navigationService = navigationService;
        _viewModelLocator = viewModelLocator;
        _currentViewModelKey = navigationService.CurrentViewModelKey;
        CurrentViewModel = _viewModelLocator.Resolve(_currentViewModelKey);
        NavigateCommand = new RelayCommand(parameter =>
        {
            if (parameter is string key)
            {
                NavigateTo(key);
            }
        });
    }

    public ICommand NavigateCommand { get; }

    public object? CurrentViewModel
    {
        get => _currentViewModel;
        private set => SetProperty(ref _currentViewModel, value);
    }

    public string CurrentViewModelKey
    {
        get => _currentViewModelKey;
        private set => SetProperty(ref _currentViewModelKey, value);
    }

    public bool IsNavigationEnabled
    {
        get => _isNavigationEnabled;
        set => SetProperty(ref _isNavigationEnabled, value);
    }

    public IReadOnlyList<NavigationItem> NavigationItems { get; } =
    [
        new() { Key = "Dashboard", Title = "Dashboard", Icon = "Home" },
        new() { Key = "MyProfile", Title = "My Profile", Icon = "Card" },
        new() { Key = "MyMachines", Title = "My Machines", Icon = "Devices" },
        new() { Key = "Settings", Title = "Settings", Icon = "Cog" },
    ];

    public void NavigateTo(string viewModelKey)
    {
        if (!IsNavigationEnabled)
        {
            return;
        }

        _navigationService.NavigateTo(viewModelKey);
        CurrentViewModelKey = _navigationService.CurrentViewModelKey;
        CurrentViewModel = _viewModelLocator.Resolve(CurrentViewModelKey);
    }
}
