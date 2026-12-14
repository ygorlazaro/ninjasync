namespace NinjaSync.Desktop.Contracts;

/// <summary>
/// Contrato de navegação entre telas da aplicação.
/// Mantido no Desktop por se tratar de uma preocupação de interface.
/// </summary>
public interface INavigationService
{
    /// <summary>
    /// Navega para o view model identificado pela chave.
    /// </summary>
    /// <param name="viewModelKey">Chave do view model de destino.</param>
    void NavigateTo(string viewModelKey);

    /// <summary>
    /// Chave do view model atualmente ativo.
    /// </summary>
    string CurrentViewModelKey { get; }
}

/// <summary>
/// Contrato para resolução de view models pelo composition root.
/// Mantido no Desktop por se tratar de uma preocupação de interface.
/// </summary>
public interface IViewModelLocator
{
    /// <summary>
    /// Resolve o view model associado à chave informada.
    /// </summary>
    /// <param name="viewModelKey">Chave do view model.</param>
    object? Resolve(string viewModelKey);
}
