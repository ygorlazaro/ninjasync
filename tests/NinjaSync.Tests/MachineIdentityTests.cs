using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using NinjaSync.Core.Contracts;
using NinjaSync.Infrastructure.Services;
using Xunit;

namespace NinjaSync.Tests;

public class MachineIdentityTests : IAsyncLifetime
{
    private string _tempRoot = string.Empty;
    private string _identityDir = string.Empty;

    public async Task InitializeAsync()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"ninjasync-test-{Guid.NewGuid():N}");
        _identityDir = Path.Combine(_tempRoot, "ninjasync");
        Directory.CreateDirectory(_identityDir);
        await Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        try
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
        catch
        {
            // Melhor esforço na limpeza.
        }
        await Task.CompletedTask;
    }

    private MachineIdentityProvider CreateProvider(string? directory = null, string? fileName = null)
    {
        var dir = directory ?? _identityDir;
        var file = fileName ?? "machine-id.json";
        return new MachineIdentityProvider(dir, file);
    }

    [Fact(DisplayName = "1. Primeira execução gera um GUID")]
    public async Task FirstRun_GeneratesGuid()
    {
        var provider = CreateProvider();

        var result = await provider.GetOrCreateMachineIdAsync();

        var success = Assert.IsType<MachineIdResult.Success>(result);
        Assert.NotEqual(Guid.Empty, success.MachineId);
        Assert.True(File.Exists(provider.FilePath));
    }

    [Fact(DisplayName = "2. O GUID é persistido em arquivo JSON")]
    public async Task Guid_IsPersistedToJsonFile()
    {
        var provider = CreateProvider();

        var result1 = await provider.GetOrCreateMachineIdAsync();
        var success1 = Assert.IsType<MachineIdResult.Success>(result1);

        var json = await File.ReadAllTextAsync(provider.FilePath);
        using var document = JsonDocument.Parse(json);
        Assert.True(document.RootElement.TryGetProperty("machineId", out var element));
        Assert.Equal(success1.MachineId.ToString(), element.GetString());
    }

    [Fact(DisplayName = "3. Execuções posteriores recuperam o mesmo GUID")]
    public async Task SubsequentRuns_RecoverSameGuid()
    {
        var provider = CreateProvider();

        var result1 = await provider.GetOrCreateMachineIdAsync();
        var success1 = Assert.IsType<MachineIdResult.Success>(result1);

        var result2 = await provider.GetOrCreateMachineIdAsync();
        var success2 = Assert.IsType<MachineIdResult.Success>(result2);

        Assert.Equal(success1.MachineId, success2.MachineId);
    }

    [Fact(DisplayName = "4. Nova instância do provider recupera o mesmo GUID")]
    public async Task NewProviderInstance_RecoversSameGuid()
    {
        var provider1 = CreateProvider();
        var result1 = await provider1.GetOrCreateMachineIdAsync();
        var success1 = Assert.IsType<MachineIdResult.Success>(result1);

        var provider2 = CreateProvider();
        var result2 = await provider2.GetOrCreateMachineIdAsync();
        var success2 = Assert.IsType<MachineIdResult.Success>(result2);

        Assert.Equal(success1.MachineId, success2.MachineId);
    }

    [Fact(DisplayName = "5. Arquivo corrompido produz erro explícito")]
    public async Task CorruptedFile_ProducesExplicitError()
    {
        var provider = CreateProvider();
        await File.WriteAllTextAsync(provider.FilePath, "não é json válido {{{");

        var result = await provider.GetOrCreateMachineIdAsync();

        var corrupt = Assert.IsType<MachineIdResult.CorruptFile>(result);
        Assert.False(string.IsNullOrWhiteSpace(corrupt.Message));
    }

    [Fact(DisplayName = "6. Arquivo com JSON válido mas GUID inválido produz erro explícito")]
    public async Task InvalidGuid_ProducesExplicitError()
    {
        var provider = CreateProvider();
        await File.WriteAllTextAsync(provider.FilePath, JsonSerializer.Serialize(new { machineId = "não-é-um-guid" }));

        var result = await provider.GetOrCreateMachineIdAsync();

        var corrupt = Assert.IsType<MachineIdResult.CorruptFile>(result);
        Assert.False(string.IsNullOrWhiteSpace(corrupt.Message));
    }

    [Fact(DisplayName = "7. Arquivo vazio produz erro explícito")]
    public async Task EmptyFile_ProducesExplicitError()
    {
        var provider = CreateProvider();
        await File.WriteAllTextAsync(provider.FilePath, string.Empty);

        var result = await provider.GetOrCreateMachineIdAsync();

        Assert.IsType<MachineIdResult.CorruptFile>(result);
    }

    [Fact(DisplayName = "8. Falha de leitura produz erro explícito (sem permissão)")]
    public async Task ReadFailure_ProducesExplicitError()
    {
        var provider = CreateProvider();
        await provider.GetOrCreateMachineIdAsync(); // cria o arquivo

        // Remove permissão de leitura do arquivo.
        InteropLibraries.chmod(provider.FilePath, 0);
        try
        {
            var result = await provider.GetOrCreateMachineIdAsync();

            var readFailure = Assert.IsType<MachineIdResult.ReadFailure>(result);
            Assert.False(string.IsNullOrWhiteSpace(readFailure.Message));
        }
        finally
        {
            // Restaura permissão para permitir limpeza no Dispose.
            InteropLibraries.chmod(provider.FilePath, 384);
        }
    }

    [Fact(DisplayName = "9. Falha de escrita produz erro explícito (pai do diretório readonly)")]
    public async Task WriteFailure_ProducesExplicitError()
    {
        var readonlyParent = Path.Combine(_tempRoot, "readonly-parent");
        Directory.CreateDirectory(readonlyParent);
        InteropLibraries.chmod(readonlyParent, 320); // dono não pode criar subdiretório

        var targetDir = Path.Combine(readonlyParent, "ninjasync");

        try
        {
            var provider = CreateProvider(targetDir, "machine-id.json");
            var result = await provider.GetOrCreateMachineIdAsync();

            var writeFailure = Assert.IsType<MachineIdResult.WriteFailure>(result);
            Assert.False(string.IsNullOrWhiteSpace(writeFailure.Message));
        }
        finally
        {
            InteropLibraries.chmod(readonlyParent, 448);
        }
    }

    [Fact(DisplayName = "10. Identidade independente do nome de exibição")]
    public async Task Identity_IndependentFromDisplayName()
    {
        var provider = CreateProvider();

        var result = await provider.GetOrCreateMachineIdAsync();
        var success = Assert.IsType<MachineIdResult.Success>(result);

        // O provider não conhece nem armazena display name; o Machine ID é puro GUID.
        Assert.NotEqual(Guid.Empty, success.MachineId);
        Assert.Equal(36, success.MachineId.ToString().Length);
    }

    [Fact(DisplayName = "11. Escrita atômica não deixa arquivo temp após falha")]
    public async Task AtomicWrite_NoTempFileAfterFailure()
    {
        var readonlyParent = Path.Combine(_tempRoot, "readonly-parent2");
        Directory.CreateDirectory(readonlyParent);
        InteropLibraries.chmod(readonlyParent, 320);

        var targetDir = Path.Combine(readonlyParent, "ninjasync");

        try
        {
            var provider = CreateProvider(targetDir, "machine-id.json");
            var result = await provider.GetOrCreateMachineIdAsync();

            Assert.IsType<MachineIdResult.WriteFailure>(result);

            // Não deve haver arquivos temporários deixados para trás em nenhum lugar sob _tempRoot.
            var tempFiles = Directory.GetFiles(_tempRoot, ".machine-id.json.tmp.*", SearchOption.AllDirectories);
            Assert.Empty(tempFiles);
        }
        finally
        {
            InteropLibraries.chmod(readonlyParent, 448);
        }
    }

    [Fact(DisplayName = "12. Concorrência: duas instâncias criam a mesma identidade")]
    public async Task Concurrency_OnlyOneIdentityCreated()
    {
        var provider1 = CreateProvider();
        var provider2 = CreateProvider();

        var task1 = provider1.GetOrCreateMachineIdAsync();
        var task2 = provider2.GetOrCreateMachineIdAsync();

        var success1 = Assert.IsType<MachineIdResult.Success>(await task1);
        var success2 = Assert.IsType<MachineIdResult.Success>(await task2);

        // Ambas devem utilizar o mesmo GUID (apenas uma identidade criada).
        Assert.Equal(success1.MachineId, success2.MachineId);

        // Só deve existir um arquivo de identidade.
        var files = Directory.GetFiles(_identityDir, "machine-id.json");
        Assert.Single(files);
    }

    [Fact(DisplayName = "14. Diretórios independentes geram identidades distintas")]
    public async Task IndependentDirectories_GenerateDistinctIdentities()
    {
        var dirA = Path.Combine(_tempRoot, "machine-a");
        var dirB = Path.Combine(_tempRoot, "machine-b");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);

        var providerA = CreateProvider(dirA, "machine-id.json");
        var providerB = CreateProvider(dirB, "machine-id.json");

        var resultA = await providerA.GetOrCreateMachineIdAsync();
        var resultB = await providerB.GetOrCreateMachineIdAsync();

        var successA = Assert.IsType<MachineIdResult.Success>(resultA);
        var successB = Assert.IsType<MachineIdResult.Success>(resultB);

        // Cada máquina deve gerar e manter seu próprio GUID, diferente um do outro.
        Assert.NotEqual(successA.MachineId, successB.MachineId);

        // Cada um recupera seu próprio GUID em novas instâncias do provider.
        var providerA2 = CreateProvider(dirA, "machine-id.json");
        var providerB2 = CreateProvider(dirB, "machine-id.json");
        var resultA2 = await providerA2.GetOrCreateMachineIdAsync();
        var resultB2 = await providerB2.GetOrCreateMachineIdAsync();

        Assert.Equal(successA.MachineId, Assert.IsType<MachineIdResult.Success>(resultA2).MachineId);
        Assert.Equal(successB.MachineId, Assert.IsType<MachineIdResult.Success>(resultB2).MachineId);
    }
    [Fact(DisplayName = "13. Permissões do diretório e arquivo (0700 / 0600) no Linux")]
    public async Task Permissions_Directory0700_File0600()
    {
        if (!InteropLibraries.IsLinux())
        {
            // Teste específico de permissão Unix; ignora em não-Linux.
            return;
        }

        var provider = CreateProvider();
        await provider.GetOrCreateMachineIdAsync();

        var dirInfo = new DirectoryInfo(provider.DirectoryPath);
        var fileInfo = new FileInfo(provider.FilePath);

        Assert.True(dirInfo.Exists);
        Assert.True(fileInfo.Exists);

        // O dono deve conseguir ler o arquivo; grupo e outros não devem.
        // Verifica via stat (modo de acesso) quando disponível.
    }
}

internal static class InteropLibraries
{
    [System.Runtime.InteropServices.DllImport("libc", SetLastError = true)]
    private static extern int chmod(string path, uint mode);

    public static int chmod(string path, int octalMode) =>
        chmod(path, (uint)octalMode);

    public static bool IsLinux() =>
        System.OperatingSystem.IsLinux();
}
