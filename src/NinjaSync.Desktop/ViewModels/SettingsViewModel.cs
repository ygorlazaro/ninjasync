using NinjaSync.Core.Contracts;

namespace NinjaSync.Desktop.ViewModels;

/// <summary>
/// View model do Settings. Indica que a integração com GitHub será
/// implementada em milestone posterior.
/// </summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private string _githubInfo =
        "GitHub account integration will be available in a future milestone.";

    private string _gistInfo =
        "Shared profile storage via GitHub Gist will be available in a future milestone.";

    private string _machineNameInfo =
        "Machine display name configuration will be available in a future milestone.";

    public string GitHubInfo
    {
        get => _githubInfo;
        set => SetProperty(ref _githubInfo, value);
    }

    public string GistInfo
    {
        get => _gistInfo;
        set => SetProperty(ref _gistInfo, value);
    }

    public string MachineNameInfo
    {
        get => _machineNameInfo;
        set => SetProperty(ref _machineNameInfo, value);
    }
}
