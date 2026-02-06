using System.Security.Cryptography;
using FileOrganizerAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace FileOrganizerAI.Core.Services;

/// <summary>
/// Servizio per la scansione e analisi dei file
/// </summary>
public class FileScannerService
{
    private readonly AppConfiguration _config;
    private readonly ILogger<FileScannerService> _logger;

    public FileScannerService(AppConfiguration config, ILogger<FileScannerService> logger)
    {
        _config = config;
        _logger = logger;
    }

    /// <summary>
    /// Scansiona una cartella e restituisce tutti i file analizzati
    /// </summary>
    public async Task<List<AnalyzedFile>> ScanDirectoryAsync(
        string rootPath,
        IProgress<(int current, int total, string file)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var files = new List<AnalyzedFile>();
        
        if (!Directory.Exists(rootPath))
        {
            _logger.LogError("Directory non trovata: {Path}", rootPath);
            return files;
        }

        // Prima passa: conta i file
        var allFiles = GetAllFiles(rootPath).ToList();
        var total = allFiles.Count;
        var current = 0;

        _logger.LogInformation("Trovati {Count} file da analizzare in {Path}", total, rootPath);

        foreach (var filePath in allFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            current++;
            progress?.Report((current, total, Path.GetFileName(filePath)));

            try
            {
                var analyzedFile = await AnalyzeFileAsync(filePath, rootPath);
                if (analyzedFile != null)
                {
                    files.Add(analyzedFile);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Errore nell'analisi del file: {Path}", filePath);
            }
        }

        return files;
    }

    /// <summary>
    /// Ottiene la struttura corrente delle cartelle
    /// </summary>
    public ProposedFolder GetCurrentStructure(string rootPath)
    {
        var root = new ProposedFolder
        {
            Name = Path.GetFileName(rootPath) ?? rootPath,
            FullPath = rootPath,
            IsNew = false
        };

        PopulateFolder(root, rootPath);
        return root;
    }

    private void PopulateFolder(ProposedFolder folder, string path)
    {
        try
        {
            foreach (var dir in Directory.GetDirectories(path))
            {
                if (ShouldExcludePath(dir)) continue;

                var subFolder = new ProposedFolder
                {
                    Name = Path.GetFileName(dir),
                    FullPath = dir,
                    IsNew = false
                };

                PopulateFolder(subFolder, dir);
                folder.SubFolders.Add(subFolder);
            }
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogWarning("Accesso negato alla cartella: {Path}", path);
        }
    }

    private IEnumerable<string> GetAllFiles(string rootPath)
    {
        var stack = new Stack<string>();
        stack.Push(rootPath);

        while (stack.Count > 0)
        {
            var currentDir = stack.Pop();

            if (ShouldExcludePath(currentDir))
                continue;

            string[] files;
            try
            {
                files = Directory.GetFiles(currentDir);
            }
            catch (UnauthorizedAccessException)
            {
                _logger.LogWarning("Accesso negato: {Path}", currentDir);
                continue;
            }

            foreach (var file in files)
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                
                // Salta file di sistema
                if (_config.SystemExtensions.Contains(ext))
                    continue;

                yield return file;
            }

            try
            {
                foreach (var dir in Directory.GetDirectories(currentDir))
                {
                    stack.Push(dir);
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Ignora cartelle inaccessibili
            }
        }
    }

    private async Task<AnalyzedFile?> AnalyzeFileAsync(string filePath, string rootPath)
    {
        var fileInfo = new FileInfo(filePath);
        
        if (!fileInfo.Exists)
            return null;

        var ext = fileInfo.Extension.ToLowerInvariant();
        var isSensitive = IsSensitiveFile(filePath, ext);

        var analyzedFile = new AnalyzedFile
        {
            FullPath = filePath,
            FileName = fileInfo.Name,
            Extension = ext,
            RelativePath = Path.GetRelativePath(rootPath, filePath),
            SizeBytes = fileInfo.Length,
            CreatedAt = fileInfo.CreationTime,
            ModifiedAt = fileInfo.LastWriteTime,
            IsSensitive = isSensitive
        };

        // Calcola hash per rilevamento duplicati (solo per file non troppo grandi)
        if (fileInfo.Length <= _config.MaxFileSizeForContentMB * 1024 * 1024)
        {
            analyzedFile.ContentHash = await ComputeHashAsync(filePath);
        }

        return analyzedFile;
    }

    private bool ShouldExcludePath(string path)
    {
        var normalizedPath = path.Replace('/', '\\');
        
        return _config.ExcludedPathPatterns.Any(pattern => 
            normalizedPath.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    private bool IsSensitiveFile(string filePath, string extension)
    {
        // Controlla estensione
        if (_config.SensitiveExtensions.Contains(extension))
            return true;

        // Controlla pattern nel percorso
        var normalizedPath = filePath.Replace('/', '\\');
        return _config.ExcludedPathPatterns.Any(pattern =>
            normalizedPath.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<string> ComputeHashAsync(string filePath)
    {
        using var md5 = MD5.Create();
        await using var stream = File.OpenRead(filePath);
        var hash = await md5.ComputeHashAsync(stream);
        return Convert.ToHexString(hash);
    }
}
