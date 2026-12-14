namespace NinjaSync.Core.Models;

/// <summary>
/// Resultado de uma operação de navegação ou ação de interface.
/// Mantido no Core para evitar vazamento de preocupações de UI.
/// </summary>
public sealed class NavigationResult
{
    private NavigationResult(bool success, string? message = null)
    {
        Success = success;
        Message = message;
    }

    public bool Success { get; }
    public string? Message { get; }

    public static NavigationResult Ok(string? message = null) =>
        new(true, message);

    public static NavigationResult Fail(string message) =>
        new(false, message);
}
