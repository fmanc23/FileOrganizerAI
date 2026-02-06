namespace FileOrganizerAI.Core.Models;

/// <summary>
/// Rappresenta una proposta completa di riorganizzazione
/// </summary>
public class ReorganizationProposal
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    
    /// <summary>
    /// Struttura proposta (albero di cartelle)
    /// </summary>
    public ProposedFolder RootStructure { get; set; } = new();
    
    /// <summary>
    /// Lista delle operazioni da eseguire
    /// </summary>
    public List<FileOperation> Operations { get; set; } = new();
    
    /// <summary>
    /// Duplicati rilevati
    /// </summary>
    public List<DuplicateGroup> Duplicates { get; set; } = new();
    
    /// <summary>
    /// Punteggio di qualità (0-100)
    /// </summary>
    public int QualityScore { get; set; }
    
    /// <summary>
    /// Motivazione dell'IA per questa proposta
    /// </summary>
    public string Rationale { get; set; } = string.Empty;
}

/// <summary>
/// Rappresenta una cartella nella struttura proposta
/// </summary>
public class ProposedFolder
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsNew { get; set; }
    public List<ProposedFolder> SubFolders { get; set; } = new();
    public List<ProposedFile> Files { get; set; } = new();
}

/// <summary>
/// Rappresenta un file nella struttura proposta
/// </summary>
public class ProposedFile
{
    public string OriginalPath { get; set; } = string.Empty;
    public string NewPath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? NewFileName { get; set; }
    public bool WillBeMoved => OriginalPath != NewPath;
    public bool WillBeRenamed => NewFileName != null && NewFileName != FileName;
}

/// <summary>
/// Operazione singola da eseguire su un file
/// </summary>
public class FileOperation
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public FileOperationType Type { get; set; }
    public string SourcePath { get; set; } = string.Empty;
    public string? DestinationPath { get; set; }
    public string? NewName { get; set; }
    public OperationStatus Status { get; set; } = OperationStatus.Pending;
    public string? ErrorMessage { get; set; }
    public DateTime? ExecutedAt { get; set; }
}

public enum FileOperationType
{
    Move,
    Rename,
    CreateFolder,
    Delete
}

public enum OperationStatus
{
    Pending,
    Completed,
    Failed,
    RolledBack
}
