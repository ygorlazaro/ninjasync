using NinjaSync.Core.Contracts;

namespace NinjaSync.Desktop.ViewModels;

/// <summary>
/// View model do My Machines. Apresenta o estado vazio nesta etapa,
/// explicando que as máquinas aparecerão após autenticação e cadastro
/// (funcionalidades de milestones futuros).
/// </summary>
public sealed class MyMachinesViewModel : ViewModelBase
{
    private string _emptyStateMessage =
        "No machines registered yet.";

    private string _emptyStateDescription =
        "Machines will appear here after you authenticate with GitHub and " +
        "register this machine in the shared profile. Machine registration " +
        "will be available in a future milestone.";

    public string EmptyStateMessage
    {
        get => _emptyStateMessage;
        set => SetProperty(ref _emptyStateMessage, value);
    }

    public string EmptyStateDescription
    {
        get => _emptyStateDescription;
        set => SetProperty(ref _emptyStateDescription, value);
    }
}
