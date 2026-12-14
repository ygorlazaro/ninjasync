using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Paddings;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using InvalidCipherTextException = Org.BouncyCastle.Crypto.InvalidCipherTextException;

namespace NinjaSync.Infrastructure.Crypto;

/// <summary>
/// Parâmetros Diffie-Hellman do grupo IETF Second Oakley Group de 1024 bits,
/// definido na seção 6.2 da RFC 2409.
/// </summary>
public static class DhParameterValues
{
    /// <summary>Primo p do Second Oakley Group (1024 bits).</summary>
    public static readonly BigInteger P = new BigInteger(
        "FFFFFFFFFFFFFFFFC90FDAA22168C234C4C6628B80DC1CD129024E088A67CC74020BBEA63B139B22514A08798E3404DDEF9519B3CD3A431B302B0A6DF25F14374FE1356D6D51C245E485B576625E7EC6F44C42E9A637ED6B0BFF5CB6F406B7EDEE386BFB5A899FA5AE9F24117C4B1FE649286651ECE65381FFFFFFFFFFFFFFFF",
        16);

    /// <summary>Gerador g = 2.</summary>
    public static readonly BigInteger G = new BigInteger("2");

    /// <summary>Tamanho do primo em bytes (1024 bits = 128 bytes).</summary>
    public const int PrimeSizeBytes = 128;
}

/// <summary>
/// Negociação Diffie-Hellman clássica com parâmetros fixos do Second Oakley Group.
/// </summary>
public sealed class DiffieHellman : IDisposable
{
    private readonly DHParameters _dhParams;
    private readonly DHBasicAgreement _agreement;
    private readonly DHPrivateKeyParameters _privateKey;
    private readonly DHPublicKeyParameters _publicKey;

    private DiffieHellman(DHParameters dhParams, DHPrivateKeyParameters privateKey, DHPublicKeyParameters publicKey)
    {
        _dhParams = dhParams;
        _privateKey = privateKey;
        _publicKey = publicKey;
        _agreement = new DHBasicAgreement();
        _agreement.Init(privateKey);
    }

    /// <summary>Parâmetros DH utilizados.</summary>
    public DHParameters DhParameters => _dhParams;

    /// <summary>Chave pública local, como inteiro unsigned big-endian.</summary>
    public BigInteger PublicKeyY => _publicKey.Y;

    /// <summary>Gera um novo par de chaves DH com fonte criptograficamente segura.</summary>
    public static DiffieHellman GenerateKeyPair()
    {
        var dhParams = new DHParameters(DhParameterValues.P, DhParameterValues.G);
        var keyGenParams = new DHKeyGenerationParameters(new SecureRandom(), dhParams);
        var keyPairGen = GeneratorUtilities.GetKeyPairGenerator("DH");
        keyPairGen.Init(keyGenParams);
        var keyPair = keyPairGen.GenerateKeyPair();

        var publicKey = (DHPublicKeyParameters)keyPair.Public;
        var privateKey = (DHPrivateKeyParameters)keyPair.Private;

        return new DiffieHellman(dhParams, privateKey, publicKey);
    }

    /// <summary>
    /// Constrói uma instância a partir de uma chave privada existente (para uso interno/testes).
    /// </summary>
    internal static DiffieHellman FromExisting(DHParameters dhParams, DHPrivateKeyParameters privateKey, DHPublicKeyParameters publicKey)
    {
        return new DiffieHellman(dhParams, privateKey, publicKey);
    }

    /// <summary>
    /// Calcula o segredo compartilhado DH a partir da chave pública remota.
    /// A chave pública remota deve ser fornecida como inteiro unsigned big-endian.
    /// </summary>
    public BigInteger CalculateSharedSecret(BigInteger remotePublicKeyY)
    {
        var remotePublic = new DHPublicKeyParameters(remotePublicKeyY, _dhParams);
        return _agreement.CalculateAgreement(remotePublic);
    }

    /// <summary>
    /// Converte o segredo compartilhado para exatamente 128 bytes unsigned big-endian,
    /// preservando zeros à esquerda. Lança se o valor for maior que 128 bytes.
    /// </summary>
    public static byte[] SharedSecretTo128Bytes(BigInteger sharedSecret)
    {
        var bytes = sharedSecret.ToByteArrayUnsigned();
        if (bytes.Length > DhParameterValues.PrimeSizeBytes)
            throw new InvalidOperationException($"Segredo compartilhado excede {DhParameterValues.PrimeSizeBytes} bytes.");

        var result = new byte[DhParameterValues.PrimeSizeBytes];
        Array.Copy(bytes, 0, result, DhParameterValues.PrimeSizeBytes - bytes.Length, bytes.Length);
        return result;
    }

    public void Dispose()
    {
        // BigInteger e parâmetros DH são imutáveis; não há buffers sensíveis
        // mutáveis para limpar além do que o GC gerencia.
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Derivação de chave com HKDF-SHA256 (RFC 5869).
/// </summary>
public sealed class HkdfSha256 : IDisposable
{
    private readonly HkdfBytesGenerator _generator;

    public HkdfSha256(byte[] ikm, byte[]? salt, byte[] info)
    {
        _generator = new HkdfBytesGenerator(new Sha256Digest());
        _generator.Init(new HkdfParameters(ikm, salt, info));
    }

    /// <summary>Gera <paramref name="length"/> bytes de chave derivada.</summary>
    public byte[] GenerateBytes(int length)
    {
        var output = new byte[length];
        _generator.GenerateBytes(output, 0, length);
        return output;
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Criptografia e descriptografia AES-128-CBC com padding PKCS#7.
/// </summary>
public sealed class AesCbc : IDisposable
{
    private readonly byte[] _key;
    private readonly bool _disposed;

    public AesCbc(byte[] key16Bytes)
    {
        if (key16Bytes.Length != 16)
            throw new ArgumentException("AES-128 requer chave de exatamente 16 bytes.", nameof(key16Bytes));
        _key = (byte[])key16Bytes.Clone();
    }

    /// <summary>Cifra <paramref name="plaintext"/> com o IV fornecido.</summary>
    /// <returns>Ciphertext com padding PKCS#7 aplicado.</returns>
    public byte[] Encrypt(byte[] plaintext, byte[] iv16Bytes)
    {
        if (iv16Bytes.Length != 16)
            throw new ArgumentException("IV deve ter exatamente 16 bytes.", nameof(iv16Bytes));

        var engine = new AesEngine();
        var cipher = new CbcBlockCipher(engine);
        var paddedCipher = new PaddedBufferedBlockCipher(cipher, new Pkcs7Padding());

        var keyParam = new KeyParameter(_key);
        var paramsWithIV = new ParametersWithIV(keyParam, iv16Bytes);

        paddedCipher.Init(true, paramsWithIV);

        var output = new byte[paddedCipher.GetOutputSize(plaintext.Length)];
        var length = paddedCipher.ProcessBytes(plaintext, 0, plaintext.Length, output, 0);
        length += paddedCipher.DoFinal(output, length);

        var result = new byte[length];
        Array.Copy(output, 0, result, 0, length);
        return result;
    }

    /// <description>Decifra <paramref name="ciphertext"/> com o IV fornecido.</description>
    /// <returns>Texto claro original.</returns>
    /// <exception cref="CryptographicException">Quando o padding PKCS#7 é inválido (ciphertext corrompido ou chave incorreta).</exception>
    public byte[] Decrypt(byte[] ciphertext, byte[] iv16Bytes)
    {
        if (iv16Bytes.Length != 16)
            throw new ArgumentException("IV deve ter exatamente 16 bytes.", nameof(iv16Bytes));

        var engine = new AesEngine();
        var cipher = new CbcBlockCipher(engine);
        var paddedCipher = new PaddedBufferedBlockCipher(cipher, new Pkcs7Padding());

        var keyParam = new KeyParameter(_key);
        var paramsWithIV = new ParametersWithIV(keyParam, iv16Bytes);

        paddedCipher.Init(false, paramsWithIV);

        var output = new byte[paddedCipher.GetOutputSize(ciphertext.Length)];
        try
        {
            var length = paddedCipher.ProcessBytes(ciphertext, 0, ciphertext.Length, output, 0);
            length += paddedCipher.DoFinal(output, length);

            var result = new byte[length];
            Array.Copy(output, 0, result, 0, length);
            return result;
        }
        catch (InvalidCipherTextException)
        {
            throw new CryptographicException("Padding PKCS#7 inválido: ciphertext corrompido ou chave incorreta.");
        }
    }

    /// <summary>Gera um IV aleatório de 16 bytes.</summary>
    public static byte[] GenerateIv()
    {
        var iv = new byte[16];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(iv);
        return iv;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            Array.Clear(_key, 0, _key.Length);
        }
        GC.SuppressFinalize(this);
    }
}
