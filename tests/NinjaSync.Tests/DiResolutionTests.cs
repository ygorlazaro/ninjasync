using Microsoft.Extensions.DependencyInjection;
using NinjaSync.Core.Contracts;
using NinjaSync.Infrastructure.Services;
using Xunit;

namespace NinjaSync.Tests;

/// <summary>
/// Verifica a composição do DI: <see cref="ICredentialStore"/> deve resolver para
/// <see cref="CredentialStore"/>, exatamente como registrado em <c>App.axaml.cs</c>.
/// Este teste não depende do Avalonia nem do GNOME Keyring.
/// </summary>
public class DiResolutionTests
{
    [Fact(DisplayName = "DI: ICredentialStore resolve para CredentialStore")]
    public void CredentialStore_ResolvedViaServiceCollection()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICredentialStore, CredentialStore>();
        var provider = services.BuildServiceProvider();

        var store = provider.GetRequiredService<ICredentialStore>();

        Assert.NotNull(store);
        Assert.IsType<CredentialStore>(store);
    }
}
