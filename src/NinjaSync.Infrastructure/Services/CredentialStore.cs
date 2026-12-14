using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NinjaSync.Core.Contracts;
using NinjaSync.Infrastructure.Crypto;
using NinjaSync.Infrastructure.SecretService;
using NinjaSync.Infrastructure.Secrets;
using Tmds.DBus.Protocol;

namespace NinjaSync.Infrastructure.Services;

/// <summary>
/// Implementação de <see cref="ICredentialStore"/> baseada no Linux Secret Service
/// via D-Bus direto usando <see cref="Tmds.DBus.Protocol"/>, com os proxies
/// gerados pelo <see cref="Tmds.DBus.Generator"/> a partir do XML oficial
/// <c>org.freedesktop.Secrets.xml</c>.
/// Todas as chamadas ao Secret Service passam pelos proxies gerados
/// (<see cref="Secrets.Service"/>, <see cref="Secrets.Collection"/>,
/// <see cref="Secrets.Item"/>, <see cref="Secrets.Session"/>, <see cref="Secrets.Prompt"/>).
/// Não há processos externos (gdbus, dbus-send, secret-tool), P/Invoke de transporte
/// nem dependência de <c>libsecret-1.so.0</c>.
/// </summary>
public sealed class CredentialStore : ICredentialStore, IDisposable
{
    private const string DefaultCollectionLabel = "NinjaSync";
    private const string ServiceBusName = "org.freedesktop.secrets";
    private const string ServiceObjectPath = "/org/freedesktop/secrets";

    private DBusConnection? _connection;
    private Service? _service;
    private SecretSession? _session;
    private string? _defaultCollectionPath;
    private bool _disposed;

    public CredentialStore()
    {
    }

    private DBusConnection Connection => _connection ??= DBusConnection.Session
        ?? throw new InvalidOperationException("Sessão D-Bus do session bus não está disponível.");

    private Service SecretService => _service ??= new Service(Connection, ServiceBusName, new ObjectPath(ServiceObjectPath));

    public async Task<SecretServiceAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await SecretService.GetCollectionsAsync().ConfigureAwait(false);
            return SecretServiceAvailability.Available;
        }
        catch (Exception)
        {
            return SecretServiceAvailability.Unavailable;
        }
    }

    public async Task<ReadCredentialResult> GetAsync(
        string service,
        string account,
        CancellationToken cancellationToken = default)
    {
        if (_disposed)
            return new ReadCredentialResult.UnexpectedFailure { Message = "CredentialStore foi descartado." };

        try
        {
            await EnsureSessionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            return new ReadCredentialResult.NotFound
                { Message = $"Serviço indisponível para service='{service}', account='{account}'." };
        }

        try
        {
            var attributes = new Dictionary<string, string>
            {
                { "service", service },
                { "account", account },
            };

            ObjectPath[] unlocked;
            ObjectPath[] locked;
            try
            {
                (unlocked, locked) = await SecretService.SearchItemsAsync(attributes).ConfigureAwait(false);
            }
            catch
            {
                return new ReadCredentialResult.NotFound
                    { Message = $"Serviço indisponível para service='{service}', account='{account}'." };
            }

            var allItems = unlocked
                .Concat(locked)
                .Select(path => path.ToString())
                .Where(path => !string.IsNullOrEmpty(path))
                .ToList();

            if (allItems.Count == 0)
                return new ReadCredentialResult.NotFound
                    { Message = $"Nenhuma credencial encontrada para service='{service}', account='{account}'." };

            if (allItems.Count > 1)
                return new ReadCredentialResult.Duplicate
                    { Message = $"Múltiplos itens encontrados para service='{service}', account='{account}'." };

            var itemPath = new ObjectPath(allItems[0]);
            if (!await UnlockItemIfNeededAsync(itemPath, cancellationToken).ConfigureAwait(false))
                return new ReadCredentialResult.ServiceLocked
                    { Message = "Item bloqueado e não pôde ser desbloqueado." };

            var secretResult = await GetSecretAsync(itemPath, cancellationToken).ConfigureAwait(false);
            var secret = DecryptSecret(_session!.AesKey, secretResult.parameters, secretResult.value);
            return new ReadCredentialResult.Success { Secret = secret };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new ReadCredentialResult.UnexpectedFailure
                { Message = $"Falha inesperada ao ler credencial: {ex.Message}" };
        }
    }

    public async Task<WriteCredentialResult> SetAsync(
        string service,
        string account,
        string secret,
        CancellationToken cancellationToken = default)
    {
        if (_disposed)
            return new WriteCredentialResult.UnexpectedFailure { Message = "CredentialStore foi descartado." };

        try
        {
            await EnsureSessionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            return new WriteCredentialResult.ServiceUnavailable { Message = "Serviço indisponível." };
        }

        try
        {
            var attributes = new Dictionary<string, string>
            {
                { "service", service },
                { "account", account },
            };

            ObjectPath[] unlocked;
            ObjectPath[] locked;
            try
            {
                (unlocked, locked) = await SecretService.SearchItemsAsync(attributes).ConfigureAwait(false);
            }
            catch
            {
                return new WriteCredentialResult.ServiceUnavailable { Message = "Serviço indisponível." };
            }

            var allItems = unlocked
                .Concat(locked)
                .Select(path => path.ToString())
                .Where(path => !string.IsNullOrEmpty(path))
                .ToList();

            if (allItems.Count > 1)
                return new WriteCredentialResult.Duplicate
                    { Message = $"Múltiplos itens encontrados para service='{service}', account='{account}'." };

            var iv = AesCbc.GenerateIv();
            using var aes = new AesCbc(_session!.AesKey);
            var ciphertext = aes.Encrypt(Encoding.UTF8.GetBytes(secret), iv);

            // Estrutura Secret D-Bus (oayays): session ObjectPath, IV, ciphertext, content_type
            var secretStruct = (
                session: new ObjectPath(_session.SessionPath),
                parameters: iv,
                value: ciphertext,
                content_type: "application/octet-stream"
            );

            if (allItems.Count == 0)
            {
                var collectionPath = await GetOrCreateDefaultCollectionAsync(cancellationToken).ConfigureAwait(false);
                var properties = new Dictionary<string, VariantValue>
                {
                    { "Label", VariantValue.String($"NinjaSync: {service}/{account}") },
                    { "Attributes", BuildAttributesVariant(attributes) },
                };

                var collection = new Collection(Connection, ServiceBusName, new ObjectPath(collectionPath));
                var (item, prompt) = await collection.CreateItemAsync(properties, secretStruct, false).ConfigureAwait(false);

                var promptOutcome = await HandlePromptAsync(prompt, cancellationToken).ConfigureAwait(false);
                if (promptOutcome == PromptOutcome.DismissedByApp)
                    throw new OperationCanceledException(cancellationToken);
                if (promptOutcome == PromptOutcome.DismissedByUser)
                    return new WriteCredentialResult.CancelledByUser
                        { Message = "Prompt do Secret Service requer interação do usuário." };

                return new WriteCredentialResult.Success();
            }

            var existingItemPath = new ObjectPath(allItems[0]);
            if (!await UnlockItemIfNeededAsync(existingItemPath, cancellationToken).ConfigureAwait(false))
                return new WriteCredentialResult.ServiceLocked
                    { Message = "Item bloqueado e não pôde ser desbloqueado." };

            var itemProxy = new Item(Connection, ServiceBusName, existingItemPath);
            await itemProxy.SetSecretAsync(secretStruct).ConfigureAwait(false);

            return new WriteCredentialResult.Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new WriteCredentialResult.UnexpectedFailure
                { Message = $"Falha inesperada ao gravar credencial: {ex.Message}" };
        }
    }

    public async Task<DeleteCredentialResult> DeleteAsync(
        string service,
        string account,
        CancellationToken cancellationToken = default)
    {
        if (_disposed)
            return new DeleteCredentialResult.UnexpectedFailure { Message = "CredentialStore foi descartado." };

        try
        {
            await EnsureSessionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            return new DeleteCredentialResult.NotFound
                { Message = $"Serviço indisponível para service='{service}', account='{account}'." };
        }

        try
        {
            var attributes = new Dictionary<string, string>
            {
                { "service", service },
                { "account", account },
            };

            ObjectPath[] unlocked;
            ObjectPath[] locked;
            try
            {
                (unlocked, locked) = await SecretService.SearchItemsAsync(attributes).ConfigureAwait(false);
            }
            catch
            {
                return new DeleteCredentialResult.NotFound
                    { Message = $"Serviço indisponível para service='{service}', account='{account}'." };
            }

            var allItems = unlocked
                .Concat(locked)
                .Select(path => path.ToString())
                .Where(path => !string.IsNullOrEmpty(path))
                .ToList();

            if (allItems.Count == 0)
                return new DeleteCredentialResult.NotFound
                    { Message = $"Nenhuma credencial encontrada para service='{service}', account='{account}'." };

            if (allItems.Count > 1)
                return new DeleteCredentialResult.Duplicate
                    { Message = $"Múltiplos itens encontrados para service='{service}', account='{account}'." };

            var itemPath = new ObjectPath(allItems[0]);
            if (!await UnlockItemIfNeededAsync(itemPath, cancellationToken).ConfigureAwait(false))
                return new DeleteCredentialResult.ServiceLocked
                    { Message = "Item bloqueado e não pôde ser desbloqueado." };

            var itemProxy = new Item(Connection, ServiceBusName, itemPath);
            await itemProxy.DeleteAsync().ConfigureAwait(false);

            return new DeleteCredentialResult.Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new DeleteCredentialResult.UnexpectedFailure
                { Message = $"Falha inesperada ao excluir credencial: {ex.Message}" };
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _session?.Dispose();
            _session = null;
            _service = null;
            _connection = null;
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }

    #region Sessão e criptografia

    private async Task EnsureSessionAsync(CancellationToken cancellationToken)
    {
        if (_session != null && !_disposed)
            return;

        _session = await SecretSession.OpenSessionAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string DecryptSecret(byte[] aesKey, byte[] parameters, byte[] value)
    {
        using var aes = new AesCbc(aesKey);
        var plaintext = aes.Decrypt(value, parameters);
        return Encoding.UTF8.GetString(plaintext);
    }

    #endregion

    #region Coleção e itens

    private async Task<string> GetOrCreateDefaultCollectionAsync(CancellationToken cancellationToken)
    {
        if (_defaultCollectionPath != null)
            return _defaultCollectionPath;

        foreach (var collPath in await SecretService.GetCollectionsAsync().ConfigureAwait(false))
        {
            var collection = new Collection(Connection, ServiceBusName, collPath);
            if ((await collection.GetLabelAsync().ConfigureAwait(false))?.Contains(DefaultCollectionLabel) == true)
            {
                _defaultCollectionPath = collPath;
                return collPath;
            }
        }

        var props = new Dictionary<string, VariantValue> { { "Label", VariantValue.String(DefaultCollectionLabel) } };
        var (collectionPath, prompt) = await SecretService.CreateCollectionAsync(props, DefaultCollectionLabel).ConfigureAwait(false);

        var promptOutcome = await HandlePromptAsync(prompt, cancellationToken).ConfigureAwait(false);
        if (promptOutcome == PromptOutcome.DismissedByApp)
            throw new OperationCanceledException(cancellationToken);

        _defaultCollectionPath = collectionPath.ToString();
        return _defaultCollectionPath;
    }

    private async Task<bool> UnlockItemIfNeededAsync(ObjectPath itemPath, CancellationToken cancellationToken)
    {
        var item = new Item(Connection, ServiceBusName, itemPath);
        if (!await item.GetLockedAsync().ConfigureAwait(false))
            return true;

        var (unlocked, prompt) = await SecretService.UnlockAsync(new ObjectPath[] { itemPath }).ConfigureAwait(false);
        if (unlocked.Contains(itemPath))
            return !await item.GetLockedAsync().ConfigureAwait(false);

        var promptOutcome = await HandlePromptAsync(prompt, cancellationToken).ConfigureAwait(false);
        if (promptOutcome == PromptOutcome.DismissedByApp)
            throw new OperationCanceledException(cancellationToken);
        if (promptOutcome == PromptOutcome.DismissedByUser)
            return false;

        return !await item.GetLockedAsync().ConfigureAwait(false);
    }

    private async Task<(ObjectPath session, byte[] parameters, byte[] value, string content_type)> GetSecretAsync(
        ObjectPath itemPath,
        CancellationToken cancellationToken)
    {
        var item = new Item(Connection, ServiceBusName, itemPath);
        return await item.GetSecretAsync(new ObjectPath(_session!.SessionPath)).ConfigureAwait(false);
    }

    private static bool IsValidPromptPath(ObjectPath prompt)
    {
        var path = prompt.ToString();
        return !string.IsNullOrEmpty(path) && path != "/";
    }

    /// <summary>
    /// Registra o observador do sinal <c>Completed</c> <b>antes</b> de invocar <c>Prompt</c>,
    /// de modo a não perder a conclusão, e trata a corrida entre <c>Completed</c> e
    /// <c>Dismiss</c> preservando a origem do encerramento.
    /// </summary>
    private async Task<PromptOutcome> HandlePromptAsync(ObjectPath promptPath, CancellationToken cancellationToken)
    {
        if (!IsValidPromptPath(promptPath))
            return PromptOutcome.Completed;

        var prompt = new Prompt(Connection, ServiceBusName, promptPath);
        var tcs = new TaskCompletionSource<(bool Dismissed, VariantValue Result)>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var observer = await prompt.WatchCompletedAsync(
            result => { tcs.TrySetResult(result); return; }, false).ConfigureAwait(false);

        var dismissedByApp = false;
        using (cancellationToken.Register(() => { dismissedByApp = true; _ = prompt.DismissAsync(); }))
        {
            await prompt.PromptAsync("NinjaSync").ConfigureAwait(false);
            var (dismissed, _) = await tcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            if (dismissed)
                return dismissedByApp ? PromptOutcome.DismissedByApp : PromptOutcome.DismissedByUser;
            return PromptOutcome.Completed;
        }
    }

    #endregion

    #region Mapeamento de erros D-Bus

    private enum PromptOutcome
    {
        Completed,
        DismissedByUser,
        DismissedByApp
    }

    private static string GetErrorName(Exception ex)
        => ex is DBusErrorReplyException dbusError ? dbusError.ErrorName : ex.Message;

    private static TResult MapDbusException<TResult>(Exception ex)
        where TResult : class
    {
        var errorName = GetErrorName(ex);

        if (errorName.Contains("IsLocked") || errorName.Contains("Locked"))
            return CreateLocked<TResult>();
        if (errorName.Contains("AccessDenied"))
            return CreateAccessDenied<TResult>();
        if (errorName.Contains("NoSuchObject") || errorName.Contains("NoSession"))
            return CreateServiceUnavailable<TResult>("Sessão ou objeto do Secret Service não encontrado.");
        if (errorName.Contains("NotSupported"))
            return CreateServiceUnavailable<TResult>("Operação não suportada pelo Secret Service.");

        return CreateUnexpectedFailure<TResult>($"Erro D-Bus: {ex.Message}");
    }

    private static TResult CreateLocked<TResult>() where TResult : class
    {
        if (typeof(TResult) == typeof(ReadCredentialResult))
            return (TResult)(object)new ReadCredentialResult.ServiceLocked { Message = "Coleção ou item bloqueado." };
        if (typeof(TResult) == typeof(WriteCredentialResult))
            return (TResult)(object)new WriteCredentialResult.ServiceLocked { Message = "Coleção ou item bloqueado." };
        if (typeof(TResult) == typeof(DeleteCredentialResult))
            return (TResult)(object)new DeleteCredentialResult.ServiceLocked { Message = "Coleção ou item bloqueado." };
        throw new InvalidOperationException($"Tipo {typeof(TResult).Name} não suportado para ServiceLocked.");
    }

    private static TResult CreateAccessDenied<TResult>() where TResult : class
    {
        if (typeof(TResult) == typeof(ReadCredentialResult))
            return (TResult)(object)new ReadCredentialResult.AccessDenied { Message = "Acesso negado pelo Secret Service." };
        if (typeof(TResult) == typeof(WriteCredentialResult))
            return (TResult)(object)new WriteCredentialResult.AccessDenied { Message = "Acesso negado pelo Secret Service." };
        if (typeof(TResult) == typeof(DeleteCredentialResult))
            return (TResult)(object)new DeleteCredentialResult.AccessDenied { Message = "Acesso negado pelo Secret Service." };
        throw new InvalidOperationException($"Tipo {typeof(TResult).Name} não suportado para AccessDenied.");
    }

    private static TResult CreateServiceUnavailable<TResult>(string message) where TResult : class
    {
        if (typeof(TResult) == typeof(ReadCredentialResult))
            return (TResult)(object)new ReadCredentialResult.ServiceUnavailable { Message = message };
        if (typeof(TResult) == typeof(WriteCredentialResult))
            return (TResult)(object)new WriteCredentialResult.ServiceUnavailable { Message = message };
        if (typeof(TResult) == typeof(DeleteCredentialResult))
            return (TResult)(object)new DeleteCredentialResult.ServiceUnavailable { Message = message };
        throw new InvalidOperationException($"Tipo {typeof(TResult).Name} não suportado para ServiceUnavailable.");
    }

    private static TResult CreateUnexpectedFailure<TResult>(string message) where TResult : class
    {
        if (typeof(TResult) == typeof(ReadCredentialResult))
            return (TResult)(object)new ReadCredentialResult.UnexpectedFailure { Message = message };
        if (typeof(TResult) == typeof(WriteCredentialResult))
            return (TResult)(object)new WriteCredentialResult.UnexpectedFailure { Message = message };
        if (typeof(TResult) == typeof(DeleteCredentialResult))
            return (TResult)(object)new DeleteCredentialResult.UnexpectedFailure { Message = message };
        throw new InvalidOperationException($"Tipo {typeof(TResult).Name} não suportado para UnexpectedFailure.");
    }

    #endregion

    #region Estrutura Secret (atributos do item)

    private static readonly ConstructorInfo s_attributesVariantConstructor = typeof(VariantValue)
        .GetConstructor(
            BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[]
            {
                typeof(VariantValueType),
                typeof(VariantValueType),
                typeof(object),
                typeof(KeyValuePair<VariantValue, VariantValue>[]),
                typeof(byte)
            },
            null)
        ?? throw new InvalidOperationException(
            "Construtor de dicionário de VariantValue não encontrado; verifique a versão do Tmds.DBus.Protocol.");

    private static VariantValue BuildAttributesVariant(Dictionary<string, string> attributes)
    {
        // a{ss}: dicionário de string para string.
        var pairs = attributes
            .Select(kv => new KeyValuePair<VariantValue, VariantValue>(
                VariantValue.String(kv.Key),
                VariantValue.String(kv.Value)))
            .ToArray();
        return (VariantValue)s_attributesVariantConstructor.Invoke(
            new object?[]
            {
                VariantValueType.String, VariantValueType.String, "sa", pairs, (byte)0
            });
    }

    #endregion
}
