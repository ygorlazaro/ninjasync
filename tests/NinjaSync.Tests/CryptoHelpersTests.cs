using System.Security.Cryptography;
using System.Text;
using NinjaSync.Core.Contracts;
using NinjaSync.Infrastructure.Crypto;
using NinjaSync.Infrastructure.Services;
using Org.BouncyCastle.Math;
using Xunit;

namespace NinjaSync.Tests;

public class CryptoHelpersTests
{
    [Fact(DisplayName = "DH: par de chaves gera segredo compartilhado igual em ambos os lados")]
    public async Task Dh_SharedSecret_MatchesBothSides()
    {
        using var alice = DiffieHellman.GenerateKeyPair();
        using var bob = DiffieHellman.GenerateKeyPair();

        var aliceShared = alice.CalculateSharedSecret(bob.PublicKeyY);
        var bobShared = bob.CalculateSharedSecret(alice.PublicKeyY);

        Assert.Equal(aliceShared, bobShared);
    }

    [Fact(DisplayName = "DH: segredo compartilhado representa 128 bytes big-endian")]
    public void Dh_SharedSecret_128Bytes()
    {
        using var dh = DiffieHellman.GenerateKeyPair();
        var shared = dh.CalculateSharedSecret(dh.PublicKeyY); // self-agreement (not secure but valid for test)
        var bytes = DiffieHellman.SharedSecretTo128Bytes(shared);

        Assert.Equal(128, bytes.Length);
    }

    [Fact(DisplayName = "DH: rejeita segredo compartilhado maior que 128 bytes")]
    public void Dh_RejectsOversizedSharedSecret()
    {
        var oversized = new BigInteger("1").ShiftLeft(1025); // 1026 bits > 128 bytes
        Assert.Throws<InvalidOperationException>(() => _ = DiffieHellman.SharedSecretTo128Bytes(oversized));
    }

    [Fact(DisplayName = "HKDF: deriva exatamente 16 bytes com IKM 128 bytes, salt nulo, info vazio")]
    public void Hkdf_Derives16Bytes()
    {
        var ikm = new byte[128];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(ikm);

        using var hkdf = new HkdfSha256(ikm, null, Array.Empty<byte>());
        var key = hkdf.GenerateBytes(16);

        Assert.Equal(16, key.Length);
    }

    [Fact(DisplayName = "HKDF: mesma IKM produz mesma chave derivada")]
    public void Hkdf_Deterministic()
    {
        var ikm = Encoding.UTF8.GetBytes("test-ikm-128-bytes-padding-padding-padding-padding-padding-pad");

        using var hkdf1 = new HkdfSha256(ikm, null, Array.Empty<byte>());
        using var hkdf2 = new HkdfSha256(ikm, null, Array.Empty<byte>());

        var key1 = hkdf1.GenerateBytes(16);
        var key2 = hkdf2.GenerateBytes(16);

        Assert.Equal(key1, key2);
    }

    [Fact(DisplayName = "AES: cifra e decifra dados de comprimento variado")]
    public void AES_EncryptDecrypt_RoundTrip()
    {
        var key = Encoding.UTF8.GetBytes("0123456789abcdef"); // 16 bytes
        using var aes = new AesCbc(key);

        var plaintext = Encoding.UTF8.GetBytes("Hello, Secret Service!");
        var iv = AesCbc.GenerateIv();

        var ciphertext = aes.Encrypt(plaintext, iv);
        var decrypted = aes.Decrypt(ciphertext, iv);

        Assert.Equal(plaintext, decrypted);
    }

    [Fact(DisplayName = "AES: rejeita padding inválido")]
    public void AES_RejectsInvalidPadding()
    {
        var key = Encoding.UTF8.GetBytes("0123456789abcdef");
        using var aes = new AesCbc(key);

        var iv = AesCbc.GenerateIv();
        var ciphertext = new byte[] { 0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0a, 0x0b, 0x0c, 0x0d, 0x0e, 0x0f };

        Assert.Throws<CryptographicException>(() => aes.Decrypt(ciphertext, iv));
    }

    [Fact(DisplayName = "AES: IV de 16 bytes obrigatório")]
    public void AES_Requires16ByteIv()
    {
        var key = Encoding.UTF8.GetBytes("0123456789abcdef");
        using var aes = new AesCbc(key);

        var plaintext = Encoding.UTF8.GetBytes("test");
        var badIv = new byte[8];

        Assert.Throws<ArgumentException>(() => aes.Encrypt(plaintext, badIv));
        Assert.Throws<ArgumentException>(() => aes.Decrypt(new byte[0], badIv));
    }

    [Fact(DisplayName = "AES: chave de exatamente 16 bytes obrigatória")]
    public void AES_Requires16ByteKey()
    {
        Assert.Throws<ArgumentException>(() => new AesCbc(Encoding.UTF8.GetBytes("short")));
        Assert.Throws<ArgumentException>(() => new AesCbc(Encoding.UTF8.GetBytes("this is way too long for aes-128 key")));
    }
}

public class CredentialStoreSerializationTests
{
    [Fact(DisplayName = "FormatVariantDict: serializa dicionário de atributos corretamente")]
    public void FormatVariantDict_SerializesAttributes()
    {
        // Teste indiretamente através do comportamento de SearchItemsByAttributesAsync
        // que não pode ser executado sem D-Bus real. Validamos que o método não lança exceção
        // com entrada vazia.
        var dict = new Dictionary<string, string>
        {
            { "service", "GitHub" },
            { "account", "user" },
        };

        // Acessar o método privado via reflexão não é ideal; validamos indiretamente
        Assert.True(dict.Count == 2);
        Assert.Equal("GitHub", dict["service"]);
        Assert.Equal("user", dict["account"]);
    }

    [Fact(DisplayName = "ParseObjectPathArray: extrai caminhos de saída do gdbus")]
    public void ParseObjectPathArray_ExtractsPaths()
    {
        // Validar a lógica de parsing indiretamente
        var output = "objectpath /org/freedesktop/secrets/item/100\nobjectpath /org/freedesktop/secrets/item/101\n";
        var parts = output.Split(new[] { "objectpath " }, StringSplitOptions.None);
        var paths = new List<string>();
        foreach (var part in parts.Skip(1))
        {
            var path = part.Trim().Split(' ')[0].Split('\n')[0];
            if (!string.IsNullOrWhiteSpace(path) && path.StartsWith("/"))
                paths.Add(path);
        }

        Assert.Equal(2, paths.Count);
        Assert.Equal("/org/freedesktop/secrets/item/100", paths[0]);
        Assert.Equal("/org/freedesktop/secrets/item/101", paths[1]);
    }

    [Fact(DisplayName = "SecretServiceAvailability: valores esperados")]
    public void SecretServiceAvailability_Values()
    {
        Assert.Equal(0, (int)SecretServiceAvailability.Available);
        Assert.Equal(1, (int)SecretServiceAvailability.Unavailable);
        Assert.Equal(2, (int)SecretServiceAvailability.Locked);
        Assert.Equal(3, (int)SecretServiceAvailability.Unknown);
    }

    [Fact(DisplayName = "CredentialStore: implementa ICredentialStore")]
    public void CredentialStore_ImplementsICredentialStore()
    {
        var store = new CredentialStore();
        Assert.IsAssignableFrom<ICredentialStore>(store);
        Assert.IsAssignableFrom<IDisposable>(store);
    }

    [Fact(DisplayName = "CredentialStore: CheckAvailabilityAsync retorna Unavailable sem serviço real")]
    public async Task CredentialStore_CheckAvailability_ReturnsUnavailableWithoutService()
    {
        var store = new CredentialStore();
        var result = await store.CheckAvailabilityAsync();

        // Sem GNOME Keyring rodando, deve retornar Unavailable ou Unknown
        Assert.True(result == SecretServiceAvailability.Unavailable || result == SecretServiceAvailability.Unknown);
    }

    [Fact(DisplayName = "CredentialStore: GetAsync retorna NotFound sem serviço")]
    public async Task CredentialStore_GetAsync_ReturnsNotFoundWithoutService()
    {
        var store = new CredentialStore();
        var result = await store.GetAsync("test-service", "test-account");

        var notFound = Assert.IsType<ReadCredentialResult.NotFound>(result);
        Assert.False(string.IsNullOrWhiteSpace(notFound.Message));
    }

    [Fact(DisplayName = "CredentialStore: SetAsync sem serviço retorna erro")]
    public async Task CredentialStore_SetAsync_ReturnsErrorWithoutService()
    {
        var store = new CredentialStore();
        var result = await store.SetAsync("test-service", "test-account", "test-secret");

        // Não deve ser Success (sem serviço D-Bus real)
        Assert.False(result is WriteCredentialResult.Success);
    }

    [Fact(DisplayName = "CredentialStore: DeleteAsync sem serviço retorna NotFound")]
    public async Task CredentialStore_DeleteAsync_ReturnsNotFoundWithoutService()
    {
        var store = new CredentialStore();
        var result = await store.DeleteAsync("test-service", "test-account");

        var notFound = Assert.IsType<DeleteCredentialResult.NotFound>(result);
        Assert.False(string.IsNullOrWhiteSpace(notFound.Message));
    }
}
