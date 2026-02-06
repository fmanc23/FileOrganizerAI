using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileOrganizerAI.Core.Interfaces;
using FileOrganizerAI.Core.Models;
using FileOrganizerAI.Core.Services;
using Microsoft.Extensions.Logging;
using Ookii.Dialogs.Wpf;

namespace FileOrganizerAI.WPF.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly FileScannerService _scanner;
    private readonly ContentExtractorService _contentExtractor;
    private readonly DuplicateDetectorService _duplicateDetector;
    private readonly IAIProvider _aiProvider;
    private readonly FileReorganizerService _reorganizer;
    private readonly ILogger<MainViewModel> _logger;
    private readonly AppConfiguration _config;

    private CancellationTokenSource? _cancellationTokenSource;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanFolderCommand))]
    private string _selectedFolderPath = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeWithAICommand))]
    [NotifyCanExecuteChangedFor(nameof(ExecuteProposalCommand))]
    private bool _isScanning;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeWithAICommand))]
    [NotifyCanExecuteChangedFor(nameof(ExecuteProposalCommand))]
    private bool _isAnalyzing;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeWithAICommand))]
    [NotifyCanExecuteChangedFor(nameof(ExecuteProposalCommand))]
    private bool _isExecuting;

    [ObservableProperty]
    private string _statusMessage = "Pronto. Seleziona una cartella per iniziare.";

    [ObservableProperty]
    private int _progressValue;

    [ObservableProperty]
    private int _progressMax = 100;

    [ObservableProperty]
    private string _progressText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeWithAICommand))]
    private bool _isOllamaAvailable;

    [ObservableProperty]
    private string _ollamaStatus = "Verifica connessione...";

    [ObservableProperty]
    private ObservableCollection<AnalyzedFile> _analyzedFiles = new();

    [ObservableProperty]
    private ObservableCollection<ReorganizationProposal> _proposals = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExecuteProposalCommand))]
    private ReorganizationProposal? _selectedProposal;

    [ObservableProperty]
    private ObservableCollection<DuplicateGroup> _duplicates = new();

    [ObservableProperty]
    private ObservableCollection<OperationsLogInfo> _availableRollbacks = new();

    [ObservableProperty]
    private int _totalFiles;

    [ObservableProperty]
    private int _sensitiveFiles;

    [ObservableProperty]
    private string _totalSize = "0 B";

    public MainViewModel(
        FileScannerService scanner,
        ContentExtractorService contentExtractor,
        DuplicateDetectorService duplicateDetector,
        IAIProvider aiProvider,
        FileReorganizerService reorganizer,
        AppConfiguration config,
        ILogger<MainViewModel> logger)
    {
        _scanner = scanner;
        _contentExtractor = contentExtractor;
        _duplicateDetector = duplicateDetector;
        _aiProvider = aiProvider;
        _reorganizer = reorganizer;
        _config = config;
        _logger = logger;

        // Verifica Ollama all'avvio
        _ = CheckOllamaAsync();
        
        // Carica i rollback disponibili
        LoadAvailableRollbacks();
    }

    private async Task CheckOllamaAsync()
    {
        try
        {
            IsOllamaAvailable = await _aiProvider.IsAvailableAsync();
            OllamaStatus = IsOllamaAvailable 
                ? $"✓ Ollama connesso ({_aiProvider.ModelName})"
                : $"✗ Ollama non disponibile - Avvia Ollama con il modello {_config.OllamaModel}";
        }
        catch (Exception ex)
        {
            IsOllamaAvailable = false;
            OllamaStatus = $"✗ Errore: {ex.Message}";
            _logger.LogError(ex, "Errore nella verifica di Ollama");
        }
    }

    [RelayCommand]
    private void SelectFolder()
    {
        var dialog = new VistaFolderBrowserDialog
        {
            Description = "Seleziona la cartella da organizzare",
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() == true)
        {
            SelectedFolderPath = dialog.SelectedPath;
            StatusMessage = $"Cartella selezionata: {SelectedFolderPath}";
            
            // Reset
            AnalyzedFiles.Clear();
            Proposals.Clear();
            Duplicates.Clear();
            SelectedProposal = null;
        }
    }

    [RelayCommand(CanExecute = nameof(CanScan))]
    private async Task ScanFolderAsync()
    {
        if (string.IsNullOrEmpty(SelectedFolderPath))
            return;

        _cancellationTokenSource = new CancellationTokenSource();
        IsScanning = true;
        AnalyzedFiles.Clear();
        Duplicates.Clear();
        StatusMessage = "Scansione in corso...";

        try
        {
            var progress = new Progress<(int current, int total, string file)>(p =>
            {
                ProgressMax = p.total;
                ProgressValue = p.current;
                ProgressText = $"{p.current}/{p.total} - {p.file}";
                StatusMessage = $"Scansione: {p.file}";
            });

            // Esegui la scansione in background
            var files = await Task.Run(async () => 
                await _scanner.ScanDirectoryAsync(
                    SelectedFolderPath, 
                    progress, 
                    _cancellationTokenSource.Token));

            StatusMessage = $"Scansione completata. Estrazione contenuto da {files.Count} file...";
            await Task.Delay(100); // Lascia aggiornare la UI

            // Estrai contenuto per file non sensibili (in background)
            var filesToExtract = files.Where(f => !f.IsSensitive && _contentExtractor.SupportsExtension(f.Extension)).ToList();
            int current = 0;
            int total = filesToExtract.Count;
            
            ProgressMax = total;
            ProgressValue = 0;

            foreach (var file in filesToExtract)
            {
                if (_cancellationTokenSource.Token.IsCancellationRequested)
                    break;

                current++;
                ProgressValue = current;
                ProgressText = $"Estrazione: {current}/{total} - {file.FileName}";
                StatusMessage = $"Estrazione contenuto: {file.FileName}";

                try
                {
                    // Esegui estrazione in background con timeout
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    file.ExtractedContent = await Task.Run(async () =>
                        await _contentExtractor.ExtractContentAsync(file.FullPath, _config.MaxWordsToExtract), 
                        cts.Token);
                }
                catch (OperationCanceledException)
                {
                    // Timeout - salta questo file
                }
                catch (Exception)
                {
                    // Ignora errori di estrazione
                }
                
                // Cedi il controllo alla UI ogni tanto
                if (current % 5 == 0)
                    await Task.Delay(10);
            }

            // Trova duplicati
            StatusMessage = "Ricerca duplicati...";
            var duplicates = await Task.Run(() => _duplicateDetector.FindDuplicates(files));

            // Aggiorna UI
            foreach (var file in files)
                AnalyzedFiles.Add(file);

            foreach (var dup in duplicates)
                Duplicates.Add(dup);

            TotalFiles = files.Count;
            SensitiveFiles = files.Count(f => f.IsSensitive);
            TotalSize = FormatSize(files.Sum(f => f.SizeBytes));

            StatusMessage = $"Scansione completata: {TotalFiles} file trovati, {Duplicates.Count} gruppi di duplicati";
            
            // Notifica che AnalyzeWithAI può essere eseguito
            AnalyzeWithAICommand.NotifyCanExecuteChanged();
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Scansione annullata";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Errore: {ex.Message}";
            _logger.LogError(ex, "Errore durante la scansione");
            MessageBox.Show($"Errore durante la scansione:\n{ex.Message}", "Errore", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsScanning = false;
            ProgressValue = 0;
            ProgressText = string.Empty;
        }
    }

    private bool CanScan() => !string.IsNullOrEmpty(SelectedFolderPath) && !IsScanning && !IsAnalyzing && !IsExecuting;

    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    private async Task AnalyzeWithAIAsync()
    {
        if (!IsOllamaAvailable)
        {
            MessageBox.Show(
                "Ollama non è disponibile.\n\nAssicurati che Ollama sia in esecuzione e che il modello sia installato.",
                "Errore", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _cancellationTokenSource = new CancellationTokenSource();
        IsAnalyzing = true;
        Proposals.Clear();
        SelectedProposal = null;
        
        ProgressMax = 3;
        ProgressValue = 0;

        try
        {
            var currentStructure = _scanner.GetCurrentStructure(SelectedFolderPath);

            StatusMessage = "Preparazione dati per l'IA...";
            await Task.Delay(100);

            // Genera proposte una alla volta con feedback
            var proposals = new List<ReorganizationProposal>();
            
            for (int i = 1; i <= 3; i++)
            {
                if (_cancellationTokenSource.Token.IsCancellationRequested)
                    break;
                    
                ProgressValue = i;
                StatusMessage = $"Generazione proposta {i} di 3... (può richiedere 1-2 minuti)";
                
                // Timer per mostrare che sta lavorando
                var startTime = DateTime.Now;
                var timerCts = new CancellationTokenSource();
                var timerTask = Task.Run(async () =>
                {
                    while (!timerCts.Token.IsCancellationRequested)
                    {
                        await Task.Delay(5000, timerCts.Token).ConfigureAwait(false);
                        var elapsed = (DateTime.Now - startTime).TotalSeconds;
                        Application.Current?.Dispatcher?.Invoke(() =>
                        {
                            StatusMessage = $"Generazione proposta {i} di 3... ({elapsed:F0}s trascorsi)";
                        });
                    }
                }, timerCts.Token);

                try
                {
                    var progress = new Progress<string>(msg =>
                    {
                        StatusMessage = msg;
                    });

                    // Timeout di 3 minuti per proposta
                    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(_cancellationTokenSource.Token);
                    timeoutCts.CancelAfter(TimeSpan.FromMinutes(3));

                    var result = await Task.Run(async () =>
                        await _aiProvider.GenerateProposalsAsync(
                            AnalyzedFiles.ToList(),
                            currentStructure,
                            1, // Una proposta alla volta
                            progress,
                            timeoutCts.Token));

                    if (result.Any())
                    {
                        proposals.AddRange(result);
                    }
                }
                catch (OperationCanceledException) when (!_cancellationTokenSource.Token.IsCancellationRequested)
                {
                    // Timeout - continua con la prossima
                    StatusMessage = $"Proposta {i} saltata (timeout)";
                    await Task.Delay(500);
                }
                finally
                {
                    timerCts.Cancel();
                }
            }

            // Aggiungi i duplicati alle proposte
            foreach (var proposal in proposals)
            {
                proposal.Duplicates = Duplicates.ToList();
            }

            foreach (var proposal in proposals.OrderByDescending(p => p.QualityScore))
                Proposals.Add(proposal);

            if (Proposals.Any())
            {
                SelectedProposal = Proposals.First();
                StatusMessage = $"Analisi completata: {Proposals.Count} proposte generate";
            }
            else
            {
                StatusMessage = "Nessuna proposta generata. Verifica che Ollama funzioni correttamente.";
                MessageBox.Show(
                    "Nessuna proposta è stata generata.\n\n" +
                    "Possibili cause:\n" +
                    "- Ollama è sovraccarico\n" +
                    "- Il modello non è installato correttamente\n" +
                    "- Timeout durante la generazione\n\n" +
                    "Prova a eseguire nel terminale:\n" +
                    "ollama run mistral \"Ciao\"",
                    "Nessuna proposta", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Analisi annullata";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Errore: {ex.Message}";
            _logger.LogError(ex, "Errore durante l'analisi IA");
            MessageBox.Show($"Errore durante l'analisi:\n{ex.Message}", "Errore", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsAnalyzing = false;
            ProgressValue = 0;
        }
    }

    private bool CanAnalyze() => AnalyzedFiles.Any() && !IsScanning && !IsAnalyzing && !IsExecuting && IsOllamaAvailable;

    [RelayCommand(CanExecute = nameof(CanExecuteProposal))]
    private async Task ExecuteProposalAsync()
    {
        if (SelectedProposal == null)
            return;

        var result = MessageBox.Show(
            $"Vuoi applicare la proposta '{SelectedProposal.Name}'?\n\n" +
            $"Verranno eseguite {SelectedProposal.Operations.Count} operazioni.\n\n" +
            "Potrai annullare le modifiche in seguito tramite la funzione Rollback.",
            "Conferma riorganizzazione",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        _cancellationTokenSource = new CancellationTokenSource();
        IsExecuting = true;

        try
        {
            var progress = new Progress<(int current, int total, string operation)>(p =>
            {
                ProgressMax = p.total;
                ProgressValue = p.current;
                ProgressText = p.operation;
                StatusMessage = $"Esecuzione: {p.current}/{p.total} - {p.operation}";
            });

            var execResult = await _reorganizer.ExecuteProposalAsync(
                SelectedProposal,
                SelectedFolderPath,
                progress,
                _cancellationTokenSource.Token);

            if (execResult.Success)
            {
                StatusMessage = $"Riorganizzazione completata: {execResult.SuccessfulOperations} operazioni eseguite";
                MessageBox.Show(
                    $"Riorganizzazione completata con successo!\n\n" +
                    $"Operazioni eseguite: {execResult.SuccessfulOperations}\n" +
                    $"Log salvato per rollback.",
                    "Completato", MessageBoxButton.OK, MessageBoxImage.Information);

                // Ricarica i rollback disponibili
                LoadAvailableRollbacks();
            }
            else if (execResult.WasCancelled)
            {
                StatusMessage = "Riorganizzazione annullata e ripristinata";
            }
            else
            {
                StatusMessage = $"Completato con errori: {execResult.FailedOperations.Count} falliti";
                MessageBox.Show(
                    $"Riorganizzazione completata con errori.\n\n" +
                    $"Riuscite: {execResult.SuccessfulOperations}\n" +
                    $"Fallite: {execResult.FailedOperations.Count}",
                    "Attenzione", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Errore: {ex.Message}";
            _logger.LogError(ex, "Errore durante l'esecuzione");
            MessageBox.Show($"Errore durante l'esecuzione:\n{ex.Message}", "Errore", 
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsExecuting = false;
            ProgressValue = 0;
            ProgressText = string.Empty;
        }
    }

    private bool CanExecuteProposal() => SelectedProposal != null && !IsScanning && !IsAnalyzing && !IsExecuting;

    [RelayCommand]
    private async Task RollbackAsync(OperationsLogInfo? logInfo)
    {
        if (logInfo == null)
            return;

        var result = MessageBox.Show(
            $"Vuoi annullare la riorganizzazione '{logInfo.ProposalName}'?\n\n" +
            $"Eseguita il: {logInfo.ExecutedAt:g}\n" +
            $"Operazioni: {logInfo.OperationsCount}",
            "Conferma rollback",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        IsExecuting = true;
        StatusMessage = "Rollback in corso...";

        try
        {
            var progress = new Progress<(int current, int total, string operation)>(p =>
            {
                ProgressMax = p.total;
                ProgressValue = p.current;
                StatusMessage = $"Rollback: {p.current}/{p.total}";
            });

            var success = await _reorganizer.RollbackAsync(logInfo.FilePath, progress);

            if (success)
            {
                StatusMessage = "Rollback completato";
                MessageBox.Show("Rollback completato con successo!", "Completato", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                StatusMessage = "Rollback completato con errori";
                MessageBox.Show("Rollback completato con alcuni errori.", "Attenzione", 
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Errore: {ex.Message}";
            _logger.LogError(ex, "Errore durante il rollback");
        }
        finally
        {
            IsExecuting = false;
            ProgressValue = 0;
        }
    }

    [RelayCommand]
    private void CancelOperation()
    {
        _cancellationTokenSource?.Cancel();
        StatusMessage = "Annullamento in corso...";
    }

    [RelayCommand]
    private async Task RefreshOllamaStatusAsync()
    {
        OllamaStatus = "Verifica connessione...";
        await CheckOllamaAsync();
    }

    private void LoadAvailableRollbacks()
    {
        AvailableRollbacks.Clear();
        foreach (var log in _reorganizer.GetAvailableLogs())
        {
            AvailableRollbacks.Add(log);
        }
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
