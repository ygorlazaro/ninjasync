using System.Collections.ObjectModel;
using NinjaSync.Core.Contracts;
using NinjaSync.Core.Models;

namespace NinjaSync.Desktop.ViewModels;

/// <summary>
/// View model do Dashboard. Exibe o estado inicial da aplicação sem
/// depender de autenticação, Gist ou máquinas remotas (funcionalidades
/// de milestones futuros).
/// </summary>
public sealed class DashboardViewModel : ViewModelBase
{
    private string _welcomeMessage = "Welcome to NinjaSync";
    private string _authStatus = "Disconnected";
    private string _profileStatus = "Not configured";
    private string _machinesStatus = "Not available";
    private string _categorySummary = "0 categories selected";

    public DashboardViewModel()
    {
        // Dados de desenvolvimento, claramente identificados como tais.
        _ = new ObservableCollection<string>();
    }

    public string WelcomeMessage
    {
        get => _welcomeMessage;
        set => SetProperty(ref _welcomeMessage, value);
    }

    public string AuthStatus
    {
        get => _authStatus;
        set => SetProperty(ref _authStatus, value);
    }

    public string ProfileStatus
    {
        get => _profileStatus;
        set => SetProperty(ref _profileStatus, value);
    }

    public string MachinesStatus
    {
        get => _machinesStatus;
        set => SetProperty(ref _machinesStatus, value);
    }

    public string CategorySummary
    {
        get => _categorySummary;
        set => SetProperty(ref _categorySummary, value);
    }
}
