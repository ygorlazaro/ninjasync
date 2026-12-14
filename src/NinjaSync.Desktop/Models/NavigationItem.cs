namespace NinjaSync.Desktop.Models;

/// <summary>
/// Item de navegação da shell principal do NinjaSync.
/// Pertence à camada de interface.
/// </summary>
public sealed class NavigationItem
{
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public string ViewModelType { get; init; } = string.Empty;
}
