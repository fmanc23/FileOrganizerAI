namespace FileOrganizerAI.Core.Interfaces;

/// <summary>
/// Interfaccia per l'estrazione del contenuto dai file
/// </summary>
public interface IContentExtractor
{
    /// <summary>
    /// Estrae il contenuto testuale da un file
    /// </summary>
    /// <param name="filePath">Percorso del file</param>
    /// <param name="maxWords">Numero massimo di parole da estrarre</param>
    /// <returns>Contenuto estratto o null se non supportato</returns>
    Task<string?> ExtractContentAsync(string filePath, int maxWords = 500);

    /// <summary>
    /// Verifica se l'estensione è supportata per l'estrazione
    /// </summary>
    bool SupportsExtension(string extension);

    /// <summary>
    /// Estensioni supportate da questo estrattore
    /// </summary>
    IEnumerable<string> SupportedExtensions { get; }
}
