using System.IO;
using System.Text;
using System.Text.Json;
using NinjaSync.Core.Contracts;

namespace NinjaSync.Infrastructure.Services;

/// <summary>
/// Implementação de <see cref="IMachineIdentityProvider"/> que persiste o
/// Machine ID localmente seguindo a convenção XDG.
/// </summary>
public sealed class MachineIdentityProvider : IMachineIdentityProvider
{
    private const string DirectoryName = "ninjasync";
    private const string FileName = "machine-id.json";

    private readonly string _directoryPath;
    private readonly string _filePath;

    public MachineIdentityProvider()
    {
        var configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        var basePath = string.IsNullOrEmpty(configHome)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config")
            : configHome;

        _directoryPath = Path.Combine(basePath, DirectoryName);
        _filePath = Path.Combine(_directoryPath, FileName);
    }

    /// <summary>
    /// Construtor interno para testes: permite injetar caminhos customizados
    /// sem depender do ambiente pessoal do usuário.
    /// </summary>
    internal MachineIdentityProvider(string directoryPath, string fileName)
    {
        _directoryPath = directoryPath;
        _filePath = Path.Combine(directoryPath, fileName);
    }

    /// <summary>
    /// Caminho do arquivo de identidade (exposto para testes de existência/atomicidade).
    /// </summary>
    internal string FilePath => _filePath;

    /// <summary>
    /// Caminho do diretório de identidade (exposto para testes de permissão).
    /// </summary>
    internal string DirectoryPath => _directoryPath;

    public async Task<MachineIdResult> GetOrCreateMachineIdAsync(CancellationToken cancellationToken = default)
    {
        // 1. Tenta ler uma identidade existente.
        if (File.Exists(_filePath))
        {
            var readResult = await ReadMachineIdAsync(cancellationToken);
            if (readResult is MachineIdResult.Success success)
            {
                return success;
            }

            // Arquivo existe mas está corrompido ou inacessível: erro explícito.
            return readResult;
        }

        // 2. Arquivo não existe. Tenta criar de forma exclusiva (atomicidade contra concorrência).
        try
        {
            EnsureDirectoryWithPermissions();

            var newId = Guid.NewGuid();
            var writeResult = await WriteMachineIdAtomicallyAsync(newId, cancellationToken);
            if (writeResult is MachineIdResult.Success success)
            {
                return success;
            }

            // Falha na escrita.
            return writeResult;
        }
        catch (IOException ex) when (ex.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase))
        {
            // Outra instância venceu a criação entre nossa verificação e a criação.
            // Lê o arquivo definitivo e utiliza o GUID persistido pela outra instância.
            return await ReadMachineIdAsync(cancellationToken);
        }
        catch (UnauthorizedAccessException ex)
        {
            return new MachineIdResult.WriteFailure { Message = $"Sem permissão para criar o diretório ou arquivo de identidade: {ex.Message}" };
        }
        catch (Exception ex)
        {
            return new MachineIdResult.WriteFailure { Message = $"Falha inesperada ao criar a identidade da máquina: {ex.Message}" };
        }
    }

    private async Task<MachineIdResult> ReadMachineIdAsync(CancellationToken cancellationToken)
    {
        try
        {
            var json = await File.ReadAllTextAsync(_filePath, cancellationToken);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new MachineIdResult.CorruptFile { Message = "O arquivo de identidade da máquina está vazio." };
            }

            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("machineId", out var machineIdElement))
            {
                return new MachineIdResult.CorruptFile { Message = "O arquivo de identidade da máquina não contém a propriedade 'machineId'." };
            }

            var machineIdText = machineIdElement.GetString();
            if (string.IsNullOrWhiteSpace(machineIdText) ||
                !Guid.TryParse(machineIdText, out var machineId))
            {
                return new MachineIdResult.CorruptFile { Message = "O arquivo de identidade da máquina contém um GUID inválido." };
            }

            return new MachineIdResult.Success { MachineId = machineId };
        }
        catch (UnauthorizedAccessException ex)
        {
            return new MachineIdResult.ReadFailure { Message = $"Sem permissão para ler o arquivo de identidade da máquina: {ex.Message}" };
        }
        catch (DirectoryNotFoundException)
        {
            // O diretório não existe mais; não é um arquivo corrompido, simplesmente não há identidade.
            return new MachineIdResult.ReadFailure { Message = "O diretório de identidade da máquina não foi encontrado." };
        }
        catch (JsonException ex)
        {
            return new MachineIdResult.CorruptFile { Message = $"O arquivo de identidade da máquina está corrompido (JSON inválido): {ex.Message}" };
        }
        catch (IOException ex)
        {
            return new MachineIdResult.ReadFailure { Message = $"Falha ao ler o arquivo de identidade da máquina: {ex.Message}" };
        }
    }

    private async Task<MachineIdResult> WriteMachineIdAtomicallyAsync(Guid machineId, CancellationToken cancellationToken)
    {
        var tempFile = Path.Combine(_directoryPath, $".{FileName}.tmp.{Guid.NewGuid():N}");

        try
        {
            var payload = JsonSerializer.Serialize(new { machineId });
            await File.WriteAllTextAsync(tempFile, payload, Encoding.UTF8, cancellationToken);

            // Define permissões restritas no arquivo temporário ANTES da publicação,
            // para não deixar uma janela de exposição com permissões padrão (geralmente 0644/0666).
            SetUnixFilePermissions(tempFile, 384); // 0o600

            // Publicação atômica e exclusiva: Move SEM overwrite garante que apenas
            // uma instância cria o arquivo definitivo. Se outra instância já criou,
            // Move lança IOException e lemos o arquivo vencedor.
            File.Move(tempFile, _filePath, overwrite: false);

            SetUnixFilePermissions(_filePath, 384); // 0o600 (reaplica por segurança)

            return new MachineIdResult.Success { MachineId = machineId };
        }
        catch (UnauthorizedAccessException ex)
        {
            return new MachineIdResult.WriteFailure { Message = $"Sem permissão para escrever o arquivo de identidade da máquina: {ex.Message}" };
        }
        catch (IOException ex) when (ex.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase))
        {
            // Outra instância publicou primeiro. Não é erro nosso: lemos o vencedor.
            return await ReadMachineIdAsync(cancellationToken);
        }
        catch (IOException ex)
        {
            return new MachineIdResult.WriteFailure { Message = $"Falha ao escrever o arquivo de identidade da máquina: {ex.Message}" };
        }
        finally
        {
            // Garante que não reste um arquivo temporário parcialmente gravado.
            if (File.Exists(tempFile))
            {
                try
                {
                    File.Delete(tempFile);
                }
                catch
                {
                    // Melhor esforço: o importante é não deixar o temp bloqueando.
                }
            }
        }
    }

    private void EnsureDirectoryWithPermissions()
    {
        if (!Directory.Exists(_directoryPath))
        {
            Directory.CreateDirectory(_directoryPath);
            SetUnixFilePermissions(_directoryPath, 448); // 0o700
        }
        else
        {
            SetUnixFilePermissions(_directoryPath, 448); // 0o700
        }
    }

    private static void SetUnixFilePermissions(string path, int octalMode)
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        try
        {
            // Usa chmod via P/Invoke para definir permissões Unix (0700 / 0600).
            var mode = (uint)octalMode;
            if (NativeMethods.chmod(path, mode) != 0)
            {
                // Melhor esforço: falha na definição de permissão não impede a operação.
            }
        }
        catch
        {
            // Melhor esforço.
        }
    }
}

internal static class NativeMethods
{
    [System.Runtime.InteropServices.DllImport("libc", SetLastError = true)]
    public static extern int chmod(string path, uint mode);
}
