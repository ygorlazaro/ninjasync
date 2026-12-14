namespace NinjaSync.Core.Models;

/// <summary>
/// Item de navegação da shell principal do NinjaSync.
/// </summary>
public sealed class NavigationItem
{
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public string ViewModelType { get; init; } = string.Empty;
}

/// <summary>
/// Categoria de configuráveis do perfil NinjaSync.
/// Representa o escopo conceitual do perfil, não uma obrigação de
/// implementar coleta ou aplicação nesta POC.
/// </summary>
public sealed class ConfigurableCategory
{
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public bool IsSelected { get; set; }
}
