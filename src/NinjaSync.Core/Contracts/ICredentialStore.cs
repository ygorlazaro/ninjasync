namespace NinjaSync.Core.Contracts;

/// <summary>
/// Resultado discriminado da obtenção de uma credencial do Secret Service.
/// Cada subclasse representa um cenário inequívoco, evitando que a mesma
/// falha seja representada ora por exceção, ora por retorno de erro.
/// A propriedade <see cref="Secret"/> está disponível apenas em <see cref="Success"/>.
/// </summary>
public abstract class ReadCredentialResult
{
    private ReadCredentialResult() { }

    public sealed class Success : ReadCredentialResult
    {
        public required string Secret { get; init; }
    }

    public sealed class NotFound : ReadCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class ServiceUnavailable : ReadCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class ServiceLocked : ReadCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class AccessDenied : ReadCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class Duplicate : ReadCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class CancelledByUser : ReadCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class UnexpectedFailure : ReadCredentialResult
    {
        public required string Message { get; init; }
    }
}

/// <summary>
/// Resultado discriminado da gravação de uma credencial no Secret Service.
/// Nunca devolve o segredo armazenado.
/// </summary>
public abstract class WriteCredentialResult
{
    private WriteCredentialResult() { }

    public sealed class Success : WriteCredentialResult { }

    public sealed class ServiceUnavailable : WriteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class ServiceLocked : WriteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class AccessDenied : WriteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class Duplicate : WriteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class CancelledByUser : WriteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class UnexpectedFailure : WriteCredentialResult
    {
        public required string Message { get; init; }
    }
}

/// <summary>
/// Resultado discriminado da exclusão de uma credencial do Secret Service.
/// Nunca devolve o segredo armazenado.
/// </summary>
public abstract class DeleteCredentialResult
{
    private DeleteCredentialResult() { }

    public sealed class Success : DeleteCredentialResult { }

    public sealed class NotFound : DeleteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class ServiceUnavailable : DeleteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class ServiceLocked : DeleteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class AccessDenied : DeleteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class Duplicate : DeleteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class CancelledByUser : DeleteCredentialResult
    {
        public required string Message { get; init; }
    }

    public sealed class UnexpectedFailure : DeleteCredentialResult
    {
        public required string Message { get; init; }
    }
}

/// <summary>
/// Disponibilidade do serviço Secret Service, verificada por <see cref="ICredentialStore.CheckAvailabilityAsync"/>.
/// </summary>
public enum SecretServiceAvailability
{
    /// <summary>Serviço acessível e coleção padrão desbloqueada.</summary>
    Available,
    /// <summary>Serviço não rodando / sem sessão D-Bus.</summary>
    Unavailable,
    /// <summary>Coleção padrão bloqueada (não é possível afirmar se um item específico está bloqueado).</summary>
    Locked,
    /// <summary>Falha na verificação sem causa identificável.</summary>
    Unknown,
}

/// <summary>
/// Abstração para armazenamento seguro de credenciais via Linux Secret Service.
/// Mantida no Core para manter a interface livre de dependências D-Bus, criptográficas
/// ou específicas do Linux.
/// </summary>
public interface ICredentialStore
{
    Task<ReadCredentialResult> GetAsync(string service, string account, CancellationToken cancellationToken = default);
    Task<WriteCredentialResult> SetAsync(string service, string account, string secret, CancellationToken cancellationToken = default);
    Task<DeleteCredentialResult> DeleteAsync(string service, string account, CancellationToken cancellationToken = default);
    Task<SecretServiceAvailability> CheckAvailabilityAsync(CancellationToken cancellationToken = default);
}
