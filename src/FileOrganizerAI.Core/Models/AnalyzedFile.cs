namespace FileOrganizerAI.Core.Models;

/// <summary>
/// Rappresenta un file analizzato dal sistema
/// </summary>
public class AnalyzedFile
{
    public string FullPath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ModifiedAt { get; set; }
    
    /// <summary>
    /// Hash MD5 per rilevamento duplicati
    /// </summary>
    public string? ContentHash { get; set; }
    
    /// <summary>
    /// Contenuto estratto (prime N parole o metadati)
    /// </summary>
    public string? ExtractedContent { get; set; }
    
    /// <summary>
    /// True se il file è stato classificato come sensibile
    /// </summary>
    public bool IsSensitive { get; set; }
    
    /// <summary>
    /// Categoria suggerita dall'IA
    /// </summary>
    public string? SuggestedCategory { get; set; }
    
    /// <summary>
    /// Tag suggeriti dall'IA
    /// </summary>
    public List<string> SuggestedTags { get; set; } = new();
    
    /// <summary>
    /// Dimensione formattata per UI
    /// </summary>
    public string FormattedSize => FormatSize(SizeBytes);
    
    private static string FormatSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        int order = 0;
        double size = bytes;
        while (size >= 1024 && order < sizes.Length - 1)
        {
            order++;
            size /= 1024;
        }
        return $"{size:0.##} {sizes[order]}";
    }
}

/// <summary>
/// Gruppo di file duplicati
/// </summary>
public class DuplicateGroup
{
    public string Hash { get; set; } = string.Empty;
    public List<AnalyzedFile> Files { get; set; } = new();
    public long WastedSpaceBytes => Files.Skip(1).Sum(f => f.SizeBytes);
}
