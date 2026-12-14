using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using NinjaSync.Core.Contracts;
using NinjaSync.Infrastructure.Crypto;
using Tmds.DBus;

namespace NinjaSync.Infrastructure.SecretService;

/// <summary>
/// Gerencia uma sessão criptográfica do Secret Service via D-Bus direto.
/// Realiza a negociação DH durante a abertura da sessão e deriva
/// a chave AES usada para cifrar segredos nas operações CreateItem/SetSecret/GetSecret.
/// Usa <see cref="Tmds.DBus.Connection.CallMethodAsync"/> para comunicação D-Bus direta.
/// </summary>
public sealed class SecretSession : IDisposable
{
    private readonly dynamic _connection;
    private readonly string _sessionPath;
    private readonly byte[] _aesKey;
    private bool _disposed;

    private SecretSession(dynamic connection, string sessionPath, byte[] aesKey)
    {
        _connection = connection;
        _sessionPath = sessionPath;
        _aesKey = aesKey;
    }

    public string SessionPath => _sessionPath;
    public byte[] AesKey => _aesKey;

    public static async Task<SecretSession> OpenSessionAsync(CancellationToken cancellationToken = default)
    {
        dynamic connection = Tmds.DBus.Connection.Session;

        // 1. Preparar parâmetros DH e gerar par de chaves local
        var dh = DiffieHellman.GenerateKeyPair();
        var publicKeyBytes = DiffieHellman.SharedSecretTo128Bytes(dh.PublicKeyY);

        // 2. Invocar OpenSession com algoritmo DH e chave pública como entrada
        var result = await connection.CallMethodAsync(
            "org.freedesktop.secrets",
            "/org/freedesktop/secrets",
            "org.freedesktop.Secret.Service",
            "OpenSession",
            "dh-ietf1024-sha256-aes128-cbc-pkcs7",
            publicKeyBytes,
            cancellationToken
        ).ConfigureAwait(false);

        // O resultado é (output: v, result: o)
        // output = chave pública remota (bytes dentro de variant/object)
        // result = ObjectPath da sessão (string)
        var resultArray = result as object[];
        if (resultArray == null || resultArray.Length < 2)
            throw new InvalidOperationException("OpenSession retornou resultado inesperado.");

        var remotePublicBytes = ExtractBytesFromResult(resultArray[0]);
        var sessionPathStr = resultArray[1] as string;

        if (string.IsNullOrEmpty(sessionPathStr))
            throw new InvalidOperationException("OpenSession não retornou ObjectPath de sessão válido.");

        var remotePublicY = new BigInteger(1, remotePublicBytes);

        // 3. Calcular segredo compartilhado via DHBasicAgreement
        var sharedSecret = dh.CalculateSharedSecret(remotePublicY);
        var sharedSecret128 = DiffieHellman.SharedSecretTo128Bytes(sharedSecret);

        // 4. Derivar chave AES-128 via HKDF-SHA256
        using var hkdf = new HkdfSha256(sharedSecret128, null, Array.Empty<byte>());
        var aesKey = hkdf.GenerateBytes(16);

        dh.Dispose();

        return new SecretSession(connection, sessionPathStr, aesKey);
    }

    private static byte[] ExtractBytesFromResult(object variantObj)
    {
        if (variantObj is byte[] bytes)
            return bytes;
        if (variantObj is System.Collections.IEnumerable enumerable)
        {
            var list = new List<byte>();
            foreach (var item in enumerable)
            {
                if (item is byte b)
                    list.Add(b);
            }
            return list.ToArray();
        }
        throw new InvalidOperationException("Não foi possível extrair bytes do resultado.");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            Array.Clear(_aesKey, 0, _aesKey.Length);
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }
}
