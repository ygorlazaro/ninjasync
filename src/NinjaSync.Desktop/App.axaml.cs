using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using NinjaSync.Core.Contracts;
using NinjaSync.Desktop.Contracts;
using NinjaSync.Desktop.Services;
using NinjaSync.Desktop.ViewModels;
using NinjaSync.Infrastructure.Services;
using System;
using System.Collections.Generic;

namespace NinjaSync.Desktop;

public partial class App : Application
{
    public IServiceProvider? Services { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        ConfigureServices();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var shell = Services!.GetRequiredService<ShellViewModel>();
            desktop.MainWindow = new MainWindow(shell);
        }

        base.OnFrameworkInitializationCompleted();
    }

    // AVLN3001 (MainWindow sem construtor público padrão): intencional. O MainWindow
    // é instanciado exclusivamente via DI com construtor que recebe ShellViewModel
    // (composition root no Desktop, ADR-0006). Nunca é instanciado pelo carregador de
    // recursos XAML do Avalonia. Não se introduz construtor padrão apenas para silenciar
    // o warning, pois isso quebraria a injeção de dependência.

    private void ConfigureServices()
    {
        var services = new ServiceCollection();

        // Navigation configuration
        var viewModelKeys = new Dictionary<string, string>
        {
            ["Dashboard"] = "Dashboard",
            ["MyProfile"] = "MyProfile",
            ["MyMachines"] = "MyMachines",
            ["Settings"] = "Settings",
        };

        var navigationService = new NavigationService(viewModelKeys, "Dashboard");
        services.AddSingleton<INavigationService>(navigationService);
        services.AddSingleton<IViewModelLocator, ViewModelLocator>();

        // View models
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<MyProfileViewModel>();
        services.AddSingleton<MyMachinesViewModel>();
        services.AddSingleton<SettingsViewModel>();

        // Machine identity
        services.AddSingleton<IMachineIdentityProvider, MachineIdentityProvider>();

        // Credential store
        services.AddSingleton<ICredentialStore, CredentialStore>();

        Services = services.BuildServiceProvider();
    }
}
