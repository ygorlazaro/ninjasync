using System.Linq;
using NinjaSync.Core.Contracts;
using NinjaSync.Infrastructure.Services;
using Xunit;

namespace NinjaSync.Tests;

/// <summary>
/// Testes de integração com o Secret Service real (GNOME Keyring).
/// Estes testes exigem que o GNOME Keyring esteja rodando com o componente 'secrets'.
/// Eles criam, leem, atualizam e excluem uma credencial de teste, depois verificam
/// que ela foi removida.
/// </summary>
public class CredentialStoreIntegrationTests : IAsyncLifetime
{
    private const string TestService = "NinjaSync.Test";
    private const string TestAccount = "integration-test";
    private const string TestSecret = "test-secret-value-12345";
    private const string UpdatedSecret = "updated-secret-value-67890";

    private CredentialStore? _store;
    private bool _keyringAvailable;

    public async Task InitializeAsync()
    {
        _store = new CredentialStore();
        _keyringAvailable = await CheckKeyringAvailableAsync();
    }

    public async Task DisposeAsync()
    {
        if (_store != null)
        {
            try
            {
                await _store.DeleteAsync(TestService, TestAccount);
            }
            catch
            {
                // Ignorar erros na limpeza
            }
            _store.Dispose();
            _store = null;
        }
    }

    private static async Task<bool> CheckKeyringAvailableAsync()
    {
        try
        {
            using var store = new CredentialStore();
            var result = await store.CheckAvailabilityAsync();
            return result == SecretServiceAvailability.Available;
        }
        catch
        {
            return false;
        }
    }

    [Fact(DisplayName = "Integração: CheckAvailabilityAsync detecta serviço disponível")]
    public async Task Integration_CheckAvailability_Available()
    {
        if (!_keyringAvailable)
            return;

        var result = await _store!.CheckAvailabilityAsync();
        Assert.Equal(SecretServiceAvailability.Available, result);
    }

    [Fact(DisplayName = "Integração: SetAsync cria, GetAsync lê, SetAsync atualiza, GetAsync confirma, DeleteAsync remove")]
    public async Task Integration_FullCredentialLifecycle()
    {
        if (!_keyringAvailable)
            return;

        // 1. GetAsync de credencial inexistente deve retornar NotFound
        var getResult = await _store!.GetAsync(TestService, TestAccount);
        Assert.IsType<ReadCredentialResult.NotFound>(getResult);

        // 2. SetAsync cria nova credencial
        var setResult = await _store.SetAsync(TestService, TestAccount, TestSecret);
        Assert.IsType<WriteCredentialResult.Success>(setResult);

        // 3. GetAsync lê a credencial criada
        var getResult2 = await _store.GetAsync(TestService, TestAccount);
        var success = Assert.IsType<ReadCredentialResult.Success>(getResult2);
        Assert.Equal(TestSecret, success.Secret);

        // 4. SetAsync atualiza a credencial existente
        var setResult2 = await _store.SetAsync(TestService, TestAccount, UpdatedSecret);
        Assert.IsType<WriteCredentialResult.Success>(setResult2);

        // 5. GetAsync confirma o novo valor
        var getResult3 = await _store.GetAsync(TestService, TestAccount);
        var success3 = Assert.IsType<ReadCredentialResult.Success>(getResult3);
        Assert.Equal(UpdatedSecret, success3.Secret);

        // 6. DeleteAsync remove a credencial
        var deleteResult = await _store.DeleteAsync(TestService, TestAccount);
        Assert.IsType<DeleteCredentialResult.Success>(deleteResult);

        // 7. GetAsync após delete deve retornar NotFound
        var getResult4 = await _store.GetAsync(TestService, TestAccount);
        Assert.IsType<ReadCredentialResult.NotFound>(getResult4);
    }

    [Fact(DisplayName = "Integração: SetAsync com credencial existente atualiza (não duplica)")]
    public async Task Integration_SetAsync_UpdatesExisting()
    {
        if (!_keyringAvailable)
            return;

        // Criar primeira credencial
        var setResult1 = await _store!.SetAsync(TestService, TestAccount, TestSecret);
        Assert.IsType<WriteCredentialResult.Success>(setResult1);

        // Atualizar com mesmo service/account
        var setResult2 = await _store.SetAsync(TestService, TestAccount, UpdatedSecret);
        Assert.IsType<WriteCredentialResult.Success>(setResult2);

        // Verificar que só existe um item (GetAsync deve retornar o valor atualizado)
        var getResult = await _store.GetAsync(TestService, TestAccount);
        var success = Assert.IsType<ReadCredentialResult.Success>(getResult);
        Assert.Equal(UpdatedSecret, success.Secret);

        // Verificar que não há duplicatas (SetAsync com mesmo atributos não retorna Duplicate)
        var setResult3 = await _store.SetAsync(TestService, TestAccount, TestSecret);
        Assert.IsType<WriteCredentialResult.Success>(setResult3);

        // Limpar
        await _store.DeleteAsync(TestService, TestAccount);
    }
}
