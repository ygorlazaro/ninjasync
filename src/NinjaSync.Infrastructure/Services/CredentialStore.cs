using System.Security.Cryptography;
using System.Text;
using NinjaSync.Core.Contracts;
using NinjaSync.Infrastructure.Crypto;
using NinjaSync.Infrastructure.SecretService;
using Tmds.DBus;

namespace NinjaSync.Infrastructure.Services;

/// <summary>
/// Implementação de <see cref="ICredentialStore"/> baseada no Linux Secret Service
/// via comunicação D-Bus direta usando <see cref="Tmds.DBus.Connection"/>.
/// O transporte utiliza <see cref="Tmds.DBus.Protocol"/> internamente através de
/// <see cref="Connection.CallMethodAsync"/>, sem processos externos (gdbus, dbus-send,
/// secret-tool, P/Invoke ou libsecret-1.so.0).
///
/// As interfaces proxy em <see cref="NinjaSync.Infrastructure.SecretService"/> definem
/// o contrato D-Bus com atributos <see cref="Tmds.DBus.DBusInterfaceAttribute"/> etc.,
/// configuradas para uso com o source generator <see cref="Tmds.DBus.Generator"/>
/// (DBusGeneratorMode=Proxy, XML org.freedesktop.Secrets.xml como AdditionalFiles).
/// </summary>
public sealed class CredentialStore : ICredentialStore, IDisposable
{
    private const string DefaultCollectionLabel = "NinjaSync";
    private const string ServiceBusName = "org.freedesktop.secrets";
    private const string ServiceObjectPath = "/org/freedesktop/secrets";

    private dynamic? _connection;
    private SecretSession? _session;
    private string? _defaultCollectionPath;
    private bool _disposed;

    public CredentialStore()
    {
    }

    private dynamic Connection => _connection ??= Tmds.DBus.Connection.Session;

    public async Task<SecretServiceAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await Connection.CallMethodAsync(
                ServiceBusName,
                ServiceObjectPath,
                "org.freedesktop.Secret.Service",
                "Collections",
                cancellationToken
            ).ConfigureAwait(false);

            if (result != null)
                return SecretServiceAvailability.Available;

            return SecretServiceAvailability.Unavailable;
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
            return new ReadCredentialResult.NotFound { Message = $"Serviço indisponível para service='{service}', account='{account}'." };
        }

        try
        {
            var attributes = new Dictionary<string, string>
            {
                { "service", service },
                { "account", account },
            };

            object searchResult;
            try
            {
                searchResult = await Connection.CallMethodAsync(
                    ServiceBusName,
                    ServiceObjectPath,
                    "org.freedesktop.Secret.Service",
                    "SearchItems",
                    attributes,
                    cancellationToken
                ).ConfigureAwait(false);
            }
            catch
            {
                return new ReadCredentialResult.NotFound { Message = $"Serviço indisponível para service='{service}', account='{account}'." };
            }

            var allItems = ExtractObjectPaths(searchResult);

            if (allItems.Count == 0)
                return new ReadCredentialResult.NotFound { Message = $"Nenhuma credencial encontrada para service='{service}', account='{account}'." };

            if (allItems.Count > 1)
                return new ReadCredentialResult.Duplicate { Message = $"Múltiplos itens encontrados para service='{service}', account='{account}'." };

            var itemPath = allItems[0];

            var unlockResult = await UnlockItemIfNeededAsync(itemPath, cancellationToken).ConfigureAwait(false);
            if (!unlockResult)
                return new ReadCredentialResult.ServiceLocked { Message = "Item bloqueado e não pôde ser desbloqueado." };

            var secretResult = await Connection.CallMethodAsync(
                ServiceBusName,
                itemPath,
                "org.freedesktop.Secret.Item",
                "GetSecret",
                _session!.SessionPath,
                cancellationToken
            ).ConfigureAwait(false);

            var secretStruct = ParseSecretStruct(secretResult);
            var secret = DecryptSecret(_session!.AesKey, secretStruct.parameters, secretStruct.value);
            return new ReadCredentialResult.Success { Secret = secret };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new ReadCredentialResult.UnexpectedFailure { Message = $"Falha inesperada ao ler credencial: {ex.Message}" };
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

            object searchResult;
            try
            {
                searchResult = await Connection.CallMethodAsync(
                    ServiceBusName,
                    ServiceObjectPath,
                    "org.freedesktop.Secret.Service",
                    "SearchItems",
                    attributes,
                    cancellationToken
                ).ConfigureAwait(false);
            }
            catch
            {
                return new WriteCredentialResult.ServiceUnavailable { Message = "Serviço indisponível." };
            }

            var allItems = ExtractObjectPaths(searchResult);

            if (allItems.Count > 1)
                return new WriteCredentialResult.Duplicate { Message = $"Múltiplos itens encontrados para service='{service}', account='{account}'." };

            var iv = AesCbc.GenerateIv();
            using var aes = new AesCbc(_session!.AesKey);
            var ciphertext = aes.Encrypt(Encoding.UTF8.GetBytes(secret), iv);

            // Estrutura Secret D-Bus (oayays): session ObjectPath, IV, ciphertext, content_type
            var secretStruct = new object[]
            {
                _session.SessionPath,
                iv,
                ciphertext,
                "application/octet-stream"
            };

            if (allItems.Count == 0)
            {
                var collectionPath = await GetOrCreateDefaultCollectionAsync(cancellationToken).ConfigureAwait(false);
                var properties = new Dictionary<string, object>
                {
                    { "Label", $"NinjaSync: {service}/{account}" },
                    { "Attributes", attributes },
                };

                var createResult = await Connection.CallMethodAsync(
                    ServiceBusName,
                    collectionPath,
                    "org.freedesktop.Secret.Collection",
                    "CreateItem",
                    properties,
                    secretStruct,
                    false,
                    cancellationToken
                ).ConfigureAwait(false);

                if (IsPromptResult(createResult))
                    return new WriteCredentialResult.CancelledByUser { Message = "Prompt do Secret Service requer interação do usuário." };

                return new WriteCredentialResult.Success();
            }
            else
            {
                var itemPath = allItems[0];

                var unlockResult = await UnlockItemIfNeededAsync(itemPath, cancellationToken).ConfigureAwait(false);
                if (!unlockResult)
                    return new WriteCredentialResult.ServiceLocked { Message = "Item bloqueado e não pôde ser desbloqueado." };

                var setResult = await Connection.CallMethodAsync(
                    ServiceBusName,
                    itemPath,
                    "org.freedesktop.Secret.Item",
                    "SetSecret",
                    secretStruct,
                    cancellationToken
                ).ConfigureAwait(false);

                if (IsFailure(setResult))
                    return new WriteCredentialResult.ServiceUnavailable { Message = "Secret Service indisponível." };

                return new WriteCredentialResult.Success();
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new WriteCredentialResult.UnexpectedFailure { Message = $"Falha inesperada ao gravar credencial: {ex.Message}" };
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
            return new DeleteCredentialResult.NotFound { Message = $"Serviço indisponível para service='{service}', account='{account}'." };
        }

        try
        {
            var attributes = new Dictionary<string, string>
            {
                { "service", service },
                { "account", account },
            };

            object searchResult;
            try
            {
                searchResult = await Connection.CallMethodAsync(
                    ServiceBusName,
                    ServiceObjectPath,
                    "org.freedesktop.Secret.Service",
                    "SearchItems",
                    attributes,
                    cancellationToken
                ).ConfigureAwait(false);
            }
            catch
            {
                return new DeleteCredentialResult.NotFound { Message = $"Serviço indisponível para service='{service}', account='{account}'." };
            }

            var allItems = ExtractObjectPaths(searchResult);

            if (allItems.Count == 0)
                return new DeleteCredentialResult.NotFound { Message = $"Nenhuma credencial encontrada para service='{service}', account='{account}'." };

            if (allItems.Count > 1)
                return new DeleteCredentialResult.Duplicate { Message = $"Múltiplos itens encontrados para service='{service}', account='{account}'." };

            var itemPath = allItems[0];

            var unlockResult = await UnlockItemIfNeededAsync(itemPath, cancellationToken).ConfigureAwait(false);
            if (!unlockResult)
                return new DeleteCredentialResult.ServiceLocked { Message = "Item bloqueado e não pôde ser desbloqueado." };

            var deleteResult = await Connection.CallMethodAsync(
                ServiceBusName,
                itemPath,
                "org.freedesktop.Secret.Item",
                "Delete",
                cancellationToken
            ).ConfigureAwait(false);

            if (IsFailure(deleteResult))
                return new DeleteCredentialResult.ServiceUnavailable { Message = "Secret Service indisponível." };

            return new DeleteCredentialResult.Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new DeleteCredentialResult.UnexpectedFailure { Message = $"Falha inesperada ao excluir credencial: {ex.Message}" };
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _session = null;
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

        var collectionsResult = await Connection.CallMethodAsync(
            ServiceBusName,
            ServiceObjectPath,
            "org.freedesktop.Secret.Service",
            "Collections",
            cancellationToken
        ).ConfigureAwait(false);

        var collections = ExtractObjectPaths(collectionsResult);

        foreach (var collPath in collections)
        {
            var labelResult = await Connection.CallMethodAsync(
                ServiceBusName,
                collPath,
                "org.freedesktop.Secret.Collection",
                "Properties",
                cancellationToken
            ).ConfigureAwait(false);

            if (LabelContains(labelResult, DefaultCollectionLabel))
            {
                _defaultCollectionPath = collPath;
                return collPath;
            }
        }

        var props = new Dictionary<string, object> { { "Label", DefaultCollectionLabel } };
        var createResult = await Connection.CallMethodAsync(
            ServiceBusName,
            ServiceObjectPath,
            "org.freedesktop.Secret.Service",
            "CreateCollection",
            props,
            DefaultCollectionLabel,
            cancellationToken
        ).ConfigureAwait(false);

        var newPaths = ExtractObjectPaths(createResult);
        _defaultCollectionPath = newPaths.Count > 0 ? newPaths[0] : ServiceObjectPath;
        return _defaultCollectionPath;
    }

    private async Task<bool> UnlockItemIfNeededAsync(string itemPath, CancellationToken cancellationToken)
    {
        var lockedResult = await Connection.CallMethodAsync(
            ServiceBusName,
            itemPath,
            "org.freedesktop.Secret.Item",
            "Properties",
            cancellationToken
        ).ConfigureAwait(false);

        if (!IsItemLocked(lockedResult))
            return true;

        var unlockResult = await Connection.CallMethodAsync(
            ServiceBusName,
            ServiceObjectPath,
            "org.freedesktop.Secret.Service",
            "Unlock",
            new object[] { itemPath },
            cancellationToken
        ).ConfigureAwait(false);

        if (ItemWasUnlocked(unlockResult, itemPath))
            return true;

        var promptPath = ExtractPromptPath(unlockResult);
        if (promptPath != null)
        {
            return await HandleUnlockPromptAsync(promptPath, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private async Task<bool> HandleUnlockPromptAsync(string promptPath, CancellationToken cancellationToken)
    {
        await Connection.CallMethodAsync(
            ServiceBusName,
            promptPath,
            "org.freedesktop.Secret.Prompt",
            "Prompt",
            "NinjaSync",
            cancellationToken
        ).ConfigureAwait(false);

        return true;
    }

    #endregion

    #region D-Bus value parsing

    private static List<string> ExtractObjectPaths(object result)
    {
        var paths = new List<string>();
        if (result == null) return paths;

        if (result is System.Collections.IEnumerable enumerable)
        {
            foreach (var item in enumerable)
            {
                var path = item?.ToString();
                if (!string.IsNullOrWhiteSpace(path) && path.StartsWith("/"))
                    paths.Add(path);
            }
        }
        else if (result is string s && s.StartsWith("/"))
        {
            paths.Add(s);
        }

        return paths;
    }

    private static (string session, byte[] parameters, byte[] value, string content_type) ParseSecretStruct(object result)
    {
        if (result is object[] arr && arr.Length >= 4)
        {
            var sessionPath = arr[0] as string ?? "";
            var parameters = arr[1] as byte[] ?? Array.Empty<byte>();
            var value = arr[2] as byte[] ?? Array.Empty<byte>();
            var contentType = arr[3] as string ?? "";
            return (sessionPath, parameters, value, contentType);
        }

        throw new InvalidOperationException("Não foi possível fazer parse da estrutura Secret D-Bus.");
    }

    private static bool IsPromptResult(object result)
    {
        return result != null;
    }

    private static bool IsFailure(object result)
    {
        if (result is object[] arr && arr.Length >= 2)
        {
            var first = arr[0];
            if (first is string s && s.StartsWith("org.freedesktop.DBus.Error"))
                return true;
        }
        return false;
    }

    private static bool LabelContains(object result, string label)
    {
        return result?.ToString()?.Contains(label) ?? false;
    }

    private static bool IsItemLocked(object result)
    {
        var str = result?.ToString();
        return str != null && (str.Contains("true") || str.Contains("Locked"));
    }

    private static bool ItemWasUnlocked(object result, string itemPath)
    {
        var str = result?.ToString();
        return str != null && str.Contains(itemPath);
    }

    private static string? ExtractPromptPath(object result)
    {
        if (result is object[] arr && arr.Length > 0)
        {
            var prompt = arr[arr.Length - 1] as string;
            if (!string.IsNullOrEmpty(prompt) && prompt.StartsWith("/"))
                return prompt;
        }
        else if (result is string s && !string.IsNullOrEmpty(s) && s.StartsWith("/"))
        {
            return s;
        }
        return null;
    }

    #endregion

    #region Mapeamento de erros D-Bus

    private static TResult MapDbusException<TResult>(Exception ex)
        where TResult : class
    {
        var errorName = ex.Message ?? string.Empty;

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
}
