using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Threading;
using NinjaSync.Core.Contracts;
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
    private readonly IMachineIdentityProvider _machineIdentityProvider;

    private object? _currentViewModel;
    private string _currentViewModelKey = string.Empty;
    private bool _isNavigationEnabled = true;
    private string? _machineId;
    private string? _identityError;

    public ShellViewModel(INavigationService navigationService, IViewModelLocator viewModelLocator, IMachineIdentityProvider machineIdentityProvider)
    {
        _navigationService = navigationService;
        _viewModelLocator = viewModelLocator;
        _machineIdentityProvider = machineIdentityProvider;
        _currentViewModelKey = navigationService.CurrentViewModelKey;
        CurrentViewModel = _viewModelLocator.Resolve(_currentViewModelKey);
        NavigateCommand = new RelayCommand(parameter =>
        {
            if (parameter is string key)
            {
                NavigateTo(key);
            }
        });
        // Obtém ou cria a identidade da máquina de forma assíncrona, sem
        // bloquear a interface gráfica. Falhas são apresentadas como erro
        // controlado na propriedade IdentityError.
        _ = InitializeIdentityAsync();
    }

    /// <summary>
    /// Machine ID obtido ou criado. Nulo até que a inicialização assíncrona
    /// termine com sucesso.
    /// </summary>
    public string? MachineId
    {
        get => _machineId;
        private set => SetProperty(ref _machineId, value);
    }

    /// <summary>
    /// Mensagem de erro controlado caso a obtenção/criação da identidade
    /// falhe. Nulo quando a identidade estiver disponível.
    /// </summary>
    public string? IdentityError
    {
        get => _identityError;
        private set => SetProperty(ref _identityError, value);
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

    private async Task InitializeIdentityAsync()
    {
        try
        {
            var result = await _machineIdentityProvider.GetOrCreateMachineIdAsync();
            // Atualiza propriedades de binding na UI thread do Avalonia,
            // pois InitializeIdentityAsync roda em thread pool (fire-and-forget do construtor).
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (result is MachineIdResult.Success success)
                {
                    MachineId = success.MachineId.ToString();
                    IdentityError = null;
                }
                else
                {
                    IdentityError = result switch
                    {
                        MachineIdResult.ReadFailure r => r.Message,
                        MachineIdResult.WriteFailure w => w.Message,
                        MachineIdResult.CorruptFile c => c.Message,
                        MachineIdResult.ConcurrencyFailure c => c.Message,
                        _ => "Falha desconhecida ao obter a identidade da máquina."
                    };
                    MachineId = null;
                }
            });
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                IdentityError = $"Falha inesperada ao obter a identidade da máquina: {ex.Message}";
                MachineId = null;
            });
        }
    }
}
