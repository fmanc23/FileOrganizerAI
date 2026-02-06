using FileOrganizerAI.Core.Models;

namespace FileOrganizerAI.Core.Interfaces;

/// <summary>
/// Interfaccia per il provider di intelligenza artificiale
/// </summary>
public interface IAIProvider
{
    /// <summary>
    /// Verifica se il servizio IA è disponibile
    /// </summary>
    Task<bool> IsAvailableAsync();

    /// <summary>
    /// Ottiene il nome del modello in uso
    /// </summary>
    string ModelName { get; }

    /// <summary>
    /// Analizza i file e genera proposte di riorganizzazione
    /// </summary>
    /// <param name="files">Lista dei file analizzati</param>
    /// <param name="currentStructure">Struttura attuale delle cartelle</param>
    /// <param name="numberOfProposals">Numero di proposte da generare</param>
    /// <param name="progress">Progress reporter</param>
    /// <param name="cancellationToken">Token di cancellazione</param>
    Task<List<ReorganizationProposal>> GenerateProposalsAsync(
        List<AnalyzedFile> files,
        ProposedFolder currentStructure,
        int numberOfProposals = 3,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Categorizza un singolo file
    /// </summary>
    Task<(string category, List<string> tags)> CategorizeFileAsync(
        AnalyzedFile file,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Risultato di una chiamata al modello IA
/// </summary>
public class AIResponse
{
    public bool Success { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? Error { get; set; }
    public TimeSpan Duration { get; set; }
    public int TokensUsed { get; set; }
}
