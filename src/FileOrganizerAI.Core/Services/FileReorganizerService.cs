using System.Text.Json;
using FileOrganizerAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace FileOrganizerAI.Core.Services;

/// <summary>
/// Servizio per eseguire le operazioni di riorganizzazione con supporto rollback
/// </summary>
public class FileReorganizerService
{
    private readonly AppConfiguration _config;
    private readonly ILogger<FileReorganizerService> _logger;
    private readonly string _logDirectory;

    public FileReorganizerService(AppConfiguration config, ILogger<FileReorganizerService> logger)
    {
        _config = config;
        _logger = logger;
        _logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FileOrganizerAI",
            config.OperationsLogPath);
        
        Directory.CreateDirectory(_logDirectory);
    }

    /// <summary>
    /// Esegue una proposta di riorganizzazione
    /// </summary>
    public async Task<ExecutionResult> ExecuteProposalAsync(
        ReorganizationProposal proposal,
        string targetRootPath,
        IProgress<(int current, int total, string operation)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var result = new ExecutionResult
        {
            ProposalId = proposal.Id,
            StartedAt = DateTime.Now
        };

        var logFile = Path.Combine(_logDirectory, $"{proposal.Id}_{DateTime.Now:yyyyMMdd_HHmmss}.json");
        var executedOperations = new List<ExecutedOperation>();

        try
        {
            var total = proposal.Operations.Count;
            var current = 0;

            foreach (var operation in proposal.Operations)
            {
                cancellationToken.ThrowIfCancellationRequested();
                
                current++;
                progress?.Report((current, total, DescribeOperation(operation)));

                var executed = await ExecuteOperationAsync(operation, targetRootPath);
                executedOperations.Add(executed);

                if (!executed.Success)
                {
                    result.FailedOperations.Add(executed);
                    _logger.LogWarning(
                        "Operazione fallita: {Type} - {Error}", 
                        operation.Type, executed.ErrorMessage);
                }
                else
                {
                    result.SuccessfulOperations++;
                }
            }

            result.Success = result.FailedOperations.Count == 0;
            result.CompletedAt = DateTime.Now;

            // Salva il log per il rollback
            var logData = new OperationsLog
            {
                ProposalId = proposal.Id,
                ProposalName = proposal.Name,
                ExecutedAt = result.StartedAt,
                TargetRootPath = targetRootPath,
                Operations = executedOperations
            };

            await File.WriteAllTextAsync(logFile, 
                JsonSerializer.Serialize(logData, new JsonSerializerOptions { WriteIndented = true }),
                cancellationToken);

            result.LogFilePath = logFile;

            _logger.LogInformation(
                "Riorganizzazione completata: {Success}/{Total} operazioni riuscite",
                result.SuccessfulOperations, total);
        }
        catch (OperationCanceledException)
        {
            result.WasCancelled = true;
            _logger.LogWarning("Riorganizzazione annullata dall'utente");
            
            // Rollback automatico in caso di cancellazione
            await RollbackOperationsAsync(executedOperations.Where(e => e.Success).ToList(), progress);
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = ex.Message;
            _logger.LogError(ex, "Errore durante la riorganizzazione");
        }

        return result;
    }

    /// <summary>
    /// Annulla una riorganizzazione precedente
    /// </summary>
    public async Task<bool> RollbackAsync(
        string logFilePath,
        IProgress<(int current, int total, string operation)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!File.Exists(logFilePath))
            {
                _logger.LogError("File di log non trovato: {Path}", logFilePath);
                return false;
            }

            var logContent = await File.ReadAllTextAsync(logFilePath, cancellationToken);
            var log = JsonSerializer.Deserialize<OperationsLog>(logContent);

            if (log?.Operations == null || !log.Operations.Any())
            {
                _logger.LogWarning("Nessuna operazione da annullare nel log");
                return false;
            }

            // Esegui il rollback in ordine inverso
            var operationsToRollback = log.Operations
                .Where(o => o.Success)
                .Reverse()
                .ToList();

            return await RollbackOperationsAsync(operationsToRollback, progress, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Errore durante il rollback");
            return false;
        }
    }

    /// <summary>
    /// Ottiene la lista dei log disponibili per il rollback
    /// </summary>
    public List<OperationsLogInfo> GetAvailableLogs()
    {
        var logs = new List<OperationsLogInfo>();

        if (!Directory.Exists(_logDirectory))
            return logs;

        foreach (var file in Directory.GetFiles(_logDirectory, "*.json").OrderByDescending(f => f))
        {
            try
            {
                var content = File.ReadAllText(file);
                var log = JsonSerializer.Deserialize<OperationsLog>(content);
                
                if (log != null)
                {
                    logs.Add(new OperationsLogInfo
                    {
                        FilePath = file,
                        ProposalName = log.ProposalName,
                        ExecutedAt = log.ExecutedAt,
                        OperationsCount = log.Operations.Count,
                        TargetPath = log.TargetRootPath
                    });
                }
            }
            catch
            {
                // Ignora file non validi
            }
        }

        return logs;
    }

    private async Task<ExecutedOperation> ExecuteOperationAsync(FileOperation operation, string rootPath)
    {
        var executed = new ExecutedOperation
        {
            OperationId = operation.Id,
            Type = operation.Type,
            SourcePath = operation.SourcePath,
            DestinationPath = operation.DestinationPath,
            ExecutedAt = DateTime.Now
        };

        try
        {
            switch (operation.Type)
            {
                case FileOperationType.CreateFolder:
                    var folderPath = Path.Combine(rootPath, operation.DestinationPath ?? "");
                    if (!Directory.Exists(folderPath))
                    {
                        Directory.CreateDirectory(folderPath);
                        executed.ActualDestination = folderPath;
                    }
                    break;

                case FileOperationType.Move:
                    if (string.IsNullOrEmpty(operation.SourcePath) || 
                        string.IsNullOrEmpty(operation.DestinationPath))
                    {
                        throw new InvalidOperationException("Percorsi sorgente o destinazione mancanti");
                    }

                    var destPath = Path.IsPathRooted(operation.DestinationPath)
                        ? operation.DestinationPath
                        : Path.Combine(rootPath, operation.DestinationPath);

                    // Crea la cartella di destinazione se non esiste
                    var destDir = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                    {
                        Directory.CreateDirectory(destDir);
                    }

                    // Gestisci conflitti di nome
                    destPath = GetUniqueFilePath(destPath);

                    if (File.Exists(operation.SourcePath))
                    {
                        File.Move(operation.SourcePath, destPath);
                        executed.ActualSource = operation.SourcePath;
                        executed.ActualDestination = destPath;
                    }
                    else
                    {
                        throw new FileNotFoundException("File sorgente non trovato", operation.SourcePath);
                    }
                    break;

                case FileOperationType.Rename:
                    if (string.IsNullOrEmpty(operation.SourcePath) || 
                        string.IsNullOrEmpty(operation.NewName))
                    {
                        throw new InvalidOperationException("Percorso o nuovo nome mancanti");
                    }

                    var dir = Path.GetDirectoryName(operation.SourcePath) ?? "";
                    var newPath = Path.Combine(dir, operation.NewName);
                    newPath = GetUniqueFilePath(newPath);

                    File.Move(operation.SourcePath, newPath);
                    executed.ActualSource = operation.SourcePath;
                    executed.ActualDestination = newPath;
                    break;

                case FileOperationType.Delete:
                    // Non implementato per sicurezza - i file vengono solo spostati
                    _logger.LogWarning("Operazione Delete ignorata per sicurezza");
                    break;
            }

            executed.Success = true;
        }
        catch (Exception ex)
        {
            executed.Success = false;
            executed.ErrorMessage = ex.Message;
            _logger.LogError(ex, "Errore nell'esecuzione dell'operazione {Type}", operation.Type);
        }

        return executed;
    }

    private async Task<bool> RollbackOperationsAsync(
        List<ExecutedOperation> operations,
        IProgress<(int current, int total, string operation)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var total = operations.Count;
        var current = 0;
        var success = true;

        foreach (var operation in operations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            current++;
            progress?.Report((current, total, $"Annullamento: {operation.Type}"));

            try
            {
                switch (operation.Type)
                {
                    case FileOperationType.Move:
                    case FileOperationType.Rename:
                        if (!string.IsNullOrEmpty(operation.ActualDestination) && 
                            !string.IsNullOrEmpty(operation.ActualSource) &&
                            File.Exists(operation.ActualDestination))
                        {
                            // Ricrea la cartella sorgente se necessario
                            var sourceDir = Path.GetDirectoryName(operation.ActualSource);
                            if (!string.IsNullOrEmpty(sourceDir) && !Directory.Exists(sourceDir))
                            {
                                Directory.CreateDirectory(sourceDir);
                            }

                            File.Move(operation.ActualDestination, operation.ActualSource);
                        }
                        break;

                    case FileOperationType.CreateFolder:
                        if (!string.IsNullOrEmpty(operation.ActualDestination) &&
                            Directory.Exists(operation.ActualDestination) &&
                            !Directory.EnumerateFileSystemEntries(operation.ActualDestination).Any())
                        {
                            Directory.Delete(operation.ActualDestination);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Errore nel rollback dell'operazione {Id}", operation.OperationId);
                success = false;
            }
        }

        return success;
    }

    private string GetUniqueFilePath(string path)
    {
        if (!File.Exists(path))
            return path;

        var directory = Path.GetDirectoryName(path) ?? "";
        var nameWithoutExt = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        var counter = 1;

        string newPath;
        do
        {
            newPath = Path.Combine(directory, $"{nameWithoutExt} ({counter}){extension}");
            counter++;
        } while (File.Exists(newPath));

        return newPath;
    }

    private string DescribeOperation(FileOperation operation)
    {
        return operation.Type switch
        {
            FileOperationType.Move => $"Sposta: {Path.GetFileName(operation.SourcePath)}",
            FileOperationType.Rename => $"Rinomina: {Path.GetFileName(operation.SourcePath)} → {operation.NewName}",
            FileOperationType.CreateFolder => $"Crea cartella: {operation.DestinationPath}",
            FileOperationType.Delete => $"Elimina: {Path.GetFileName(operation.SourcePath)}",
            _ => "Operazione sconosciuta"
        };
    }
}

#region Result Classes

public class ExecutionResult
{
    public string ProposalId { get; set; } = string.Empty;
    public bool Success { get; set; }
    public bool WasCancelled { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int SuccessfulOperations { get; set; }
    public List<ExecutedOperation> FailedOperations { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public string? LogFilePath { get; set; }
}

public class ExecutedOperation
{
    public string OperationId { get; set; } = string.Empty;
    public FileOperationType Type { get; set; }
    public string? SourcePath { get; set; }
    public string? DestinationPath { get; set; }
    public string? ActualSource { get; set; }
    public string? ActualDestination { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime ExecutedAt { get; set; }
}

public class OperationsLog
{
    public string ProposalId { get; set; } = string.Empty;
    public string ProposalName { get; set; } = string.Empty;
    public DateTime ExecutedAt { get; set; }
    public string TargetRootPath { get; set; } = string.Empty;
    public List<ExecutedOperation> Operations { get; set; } = new();
}

public class OperationsLogInfo
{
    public string FilePath { get; set; } = string.Empty;
    public string ProposalName { get; set; } = string.Empty;
    public DateTime ExecutedAt { get; set; }
    public int OperationsCount { get; set; }
    public string TargetPath { get; set; } = string.Empty;
}

#endregion
