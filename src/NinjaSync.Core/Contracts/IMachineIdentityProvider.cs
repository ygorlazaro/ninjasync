namespace NinjaSync.Core.Contracts;

/// <summary>
/// Resultado discriminado da obtenção ou criação da identidade da máquina.
/// Cada subclasse representa um cenário inequívoco, evitando que a mesma
/// falha seja representada ora por exceção, ora por retorno de erro.
/// </summary>
public abstract class MachineIdResult
{
    private MachineIdResult() { }

    public sealed class Success : MachineIdResult
    {
        public required Guid MachineId { get; init; }
    }

    public sealed class ReadFailure : MachineIdResult
    {
        public required string Message { get; init; }
    }

    public sealed class WriteFailure : MachineIdResult
    {
        public required string Message { get; init; }
    }

    public sealed class CorruptFile : MachineIdResult
    {
        public required string Message { get; init; }
    }

    public sealed class ConcurrencyFailure : MachineIdResult
    {
        public required string Message { get; init; }
    }
}

/// <summary>
/// Abstração para obter ou criar a identidade persistente da máquina.
/// Mantida no Core para manter a interface livre de dependências de
/// filesystem, Avalonia ou APIs específicas do Linux.
/// </summary>
public interface IMachineIdentityProvider
{
    /// <summary>
    /// Recupera o Machine ID existente ou cria um novo na primeira execução.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Resultado discriminado com o Machine ID ou a falha encontrada.</returns>
    Task<MachineIdResult> GetOrCreateMachineIdAsync(CancellationToken cancellationToken = default);
}
