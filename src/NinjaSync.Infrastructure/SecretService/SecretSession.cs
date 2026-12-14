using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using NinjaSync.Core.Contracts;
using NinjaSync.Infrastructure.Crypto;
using NinjaSync.Infrastructure.Secrets;
using Tmds.DBus.Protocol;

namespace NinjaSync.Infrastructure.SecretService;

/// <summary>
/// Gerencia uma sessão criptográfica do Secret Service via D-Bus direto.
/// Realiza a negociação DH durante a abertura da sessão e deriva
/// a chave AES usada para cifrar segredos nas operações CreateItem/SetSecret/GetSecret.
/// Usa os proxies gerados <see cref="Secrets.Service"/> e <see cref="Secrets.Session"/>
/// sobre <see cref="Tmds.DBus.Protocol"/> para comunicação D-Bus direta.
/// </summary>
public sealed class SecretSession : IDisposable
{
    private const string ServiceBusName = "org.freedesktop.secrets";
    private const string ServiceObjectPath = "/org/freedesktop/secrets";

    private readonly DBusConnection _connection;
    private readonly Service _service;
    private Session? _sessionProxy;
    private readonly string _sessionPath;
    private readonly byte[] _aesKey;
    private bool _disposed;

    private SecretSession(DBusConnection connection, Service service, Session sessionProxy, string sessionPath, byte[] aesKey)
    {
        _connection = connection;
        _service = service;
        _sessionProxy = sessionProxy;
        _sessionPath = sessionPath;
        _aesKey = aesKey;
    }

    public string SessionPath => _sessionPath;
    public byte[] AesKey => _aesKey;

    public static async Task<SecretSession> OpenSessionAsync(CancellationToken cancellationToken = default)
    {
        var connection = DBusConnection.Session
            ?? throw new InvalidOperationException("Sessão D-Bus do session bus não está disponível.");
        var service = new Service(connection, ServiceBusName, new ObjectPath(ServiceObjectPath));

        // 1. Preparar parâmetros DH e gerar par de chaves local
        var dh = DiffieHellman.GenerateKeyPair();
        var publicKeyBytes = DiffieHellman.SharedSecretTo128Bytes(dh.PublicKeyY);

        // 2. Invocar OpenSession com algoritmo DH e chave pública como entrada
        // O resultado é (output: v, result: o) — output = chave pública remota,
        // result = ObjectPath da sessão.
        var result = await service.OpenSessionAsync(
                "dh-ietf1024-sha256-aes128-cbc-pkcs7",
                VariantValue.Array(publicKeyBytes))
            .ConfigureAwait(false);

        var remotePublicBytes = ExtractBytesFromVariant(result.Item1);
        var sessionPathStr = result.Item2.ToString();

        if (string.IsNullOrEmpty(sessionPathStr))
            throw new InvalidOperationException("OpenSession não retornou ObjectPath de sessão válido.");

        var remotePublicY = new BigInteger(1, remotePublicBytes);

        // 3. Calcular segredo compartilhado via DHBasicAgreement
        var sharedSecret = dh.CalculateSharedSecret(remotePublicY);
        var sharedSecret128 = DiffieHellman.SharedSecretTo128Bytes(sharedSecret);

        // 4. Derivar chave AES-128 via HKDF-SHA256 (salt nulo, info vazio)
        using var hkdf = new HkdfSha256(sharedSecret128, null, Array.Empty<byte>());
        var aesKey = hkdf.GenerateBytes(16);

        dh.Dispose();

        var sessionProxy = new Session(connection, ServiceBusName, new ObjectPath(sessionPathStr));
        return new SecretSession(connection, service, sessionProxy, sessionPathStr, aesKey);
    }

    private static byte[] ExtractBytesFromVariant(VariantValue variant)
    {
        if (variant.Type == VariantValueType.Array && variant.ItemType == VariantValueType.Byte)
        {
            var bytes = new byte[variant.Count];
            for (var i = 0; i < variant.Count; i++)
                bytes[i] = variant.GetItem(i).GetByte();
            return bytes;
        }
        throw new InvalidOperationException("Não foi possível extrair bytes da resposta de OpenSession.");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            Array.Clear(_aesKey, 0, _aesKey.Length);

            // Fecha o objeto de sessão no bus (melhor esforço; a conexão é compartilhada).
#pragma warning disable CS4014 // Chamada fire-and-forget intencional: não há ponto de espera síncrono seguro aqui.
            _ = _sessionProxy?.CloseAsync();
#pragma warning restore CS4014

            _sessionProxy = null;
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }
}
