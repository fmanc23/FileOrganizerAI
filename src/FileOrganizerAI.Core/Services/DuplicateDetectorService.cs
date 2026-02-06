using FileOrganizerAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace FileOrganizerAI.Core.Services;

/// <summary>
/// Servizio per il rilevamento dei file duplicati
/// </summary>
public class DuplicateDetectorService
{
    private readonly ILogger<DuplicateDetectorService> _logger;

    public DuplicateDetectorService(ILogger<DuplicateDetectorService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Trova gruppi di file duplicati basandosi sull'hash del contenuto
    /// </summary>
    public List<DuplicateGroup> FindDuplicates(List<AnalyzedFile> files)
    {
        var duplicates = files
            .Where(f => !string.IsNullOrEmpty(f.ContentHash))
            .GroupBy(f => f.ContentHash!)
            .Where(g => g.Count() > 1)
            .Select(g => new DuplicateGroup
            {
                Hash = g.Key,
                Files = g.OrderBy(f => f.CreatedAt).ToList()
            })
            .OrderByDescending(g => g.WastedSpaceBytes)
            .ToList();

        _logger.LogInformation(
            "Trovati {GroupCount} gruppi di duplicati, spazio recuperabile: {Space}",
            duplicates.Count,
            FormatSize(duplicates.Sum(d => d.WastedSpaceBytes)));

        return duplicates;
    }

    /// <summary>
    /// Trova file con nomi simili (potenziali duplicati o versioni)
    /// </summary>
    public List<SimilarNameGroup> FindSimilarNames(List<AnalyzedFile> files, double threshold = 0.8)
    {
        var groups = new List<SimilarNameGroup>();
        var processed = new HashSet<string>();

        foreach (var file in files)
        {
            if (processed.Contains(file.FullPath))
                continue;

            var baseName = GetBaseName(file.FileName);
            var similar = files
                .Where(f => f.FullPath != file.FullPath && !processed.Contains(f.FullPath))
                .Where(f => CalculateSimilarity(baseName, GetBaseName(f.FileName)) >= threshold)
                .ToList();

            if (similar.Any())
            {
                var group = new SimilarNameGroup
                {
                    BaseName = baseName,
                    Files = new List<AnalyzedFile> { file }.Concat(similar).ToList()
                };
                groups.Add(group);

                foreach (var f in group.Files)
                    processed.Add(f.FullPath);
            }
        }

        return groups;
    }

    /// <summary>
    /// Estrae il nome base senza numeri di versione e date
    /// </summary>
    private static string GetBaseName(string fileName)
    {
        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        
        // Rimuovi pattern comuni di versioning
        // es: "documento_v2", "documento (1)", "documento - Copy", "documento_2024-01-15"
        var patterns = new[]
        {
            @"[_\-\s]?v?\d+$",           // _v2, -v1, _2, -3
            @"\s*\(\d+\)$",              // (1), (2)
            @"[_\-\s]copy\s*\d*$",       // - Copy, _copy2
            @"[_\-\s]\d{4}[-_]\d{2}[-_]\d{2}$", // _2024-01-15
            @"[_\-\s]final\s*\d*$",      // _final, _final2
            @"[_\-\s]backup\s*\d*$",     // _backup
            @"[_\-\s]old\s*\d*$",        // _old
            @"[_\-\s]nuovo\s*\d*$",      // _nuovo
            @"[_\-\s]new\s*\d*$",        // _new
        };

        var result = nameWithoutExt;
        foreach (var pattern in patterns)
        {
            result = System.Text.RegularExpressions.Regex.Replace(
                result, pattern, "", 
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        return result.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Calcola la similarità tra due stringhe usando l'algoritmo di Levenshtein normalizzato
    /// </summary>
    private static double CalculateSimilarity(string s1, string s2)
    {
        if (string.IsNullOrEmpty(s1) || string.IsNullOrEmpty(s2))
            return 0;

        if (s1 == s2)
            return 1;

        var distance = LevenshteinDistance(s1, s2);
        var maxLength = Math.Max(s1.Length, s2.Length);
        
        return 1 - (double)distance / maxLength;
    }

    private static int LevenshteinDistance(string s1, string s2)
    {
        var m = s1.Length;
        var n = s2.Length;
        var d = new int[m + 1, n + 1];

        for (var i = 0; i <= m; i++)
            d[i, 0] = i;
        
        for (var j = 0; j <= n; j++)
            d[0, j] = j;

        for (var j = 1; j <= n; j++)
        {
            for (var i = 1; i <= m; i++)
            {
                var cost = s1[i - 1] == s2[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(
                    Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                    d[i - 1, j - 1] + cost);
            }
        }

        return d[m, n];
    }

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
/// Gruppo di file con nomi simili
/// </summary>
public class SimilarNameGroup
{
    public string BaseName { get; set; } = string.Empty;
    public List<AnalyzedFile> Files { get; set; } = new();
}
