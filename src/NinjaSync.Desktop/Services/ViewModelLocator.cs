using NinjaSync.Desktop.Contracts;
using System;

namespace NinjaSync.Desktop.Services;

/// <summary>
/// Localizador de view models usado pelo composition root do Desktop.
/// Resolve instâncias de view models registradas no contêiner DI.
/// </summary>
public sealed class ViewModelLocator : IViewModelLocator
{
    private readonly IServiceProvider _serviceProvider;

    public ViewModelLocator(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public object? Resolve(string viewModelKey)
    {
        return viewModelKey switch
        {
            "Dashboard" => _serviceProvider.GetService(typeof(ViewModels.DashboardViewModel)),
            "MyProfile" => _serviceProvider.GetService(typeof(ViewModels.MyProfileViewModel)),
            "MyMachines" => _serviceProvider.GetService(typeof(ViewModels.MyMachinesViewModel)),
            "Settings" => _serviceProvider.GetService(typeof(ViewModels.SettingsViewModel)),
            _ => null
        };
    }
}
