using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FileOrganizerAI.Core.Interfaces;
using FileOrganizerAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace FileOrganizerAI.Core.Services;

/// <summary>
/// Provider per l'integrazione con Ollama (modelli locali)
/// </summary>
public class OllamaProvider : IAIProvider
{
    private readonly HttpClient _httpClient;
    private readonly AppConfiguration _config;
    private readonly ILogger<OllamaProvider> _logger;

    public OllamaProvider(HttpClient httpClient, AppConfiguration config, ILogger<OllamaProvider> logger)
    {
        _httpClient = httpClient;
        _config = config;
        _logger = logger;
        
        _httpClient.BaseAddress = new Uri(config.OllamaBaseUrl);
        _httpClient.Timeout = TimeSpan.FromMinutes(10); // Timeout lungo per elaborazioni complesse
    }

    public string ModelName => _config.OllamaModel;

    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            var response = await _httpClient.GetAsync("/api/tags");
            if (!response.IsSuccessStatusCode)
                return false;

            var content = await response.Content.ReadAsStringAsync();
            var models = JsonSerializer.Deserialize<OllamaModelsResponse>(content);
            
            var isAvailable = models?.Models?.Any(m => 
                m.Name.StartsWith(_config.OllamaModel, StringComparison.OrdinalIgnoreCase)) ?? false;

            if (!isAvailable)
            {
                _logger.LogWarning(
                    "Modello {Model} non trovato. Modelli disponibili: {Available}",
                    _config.OllamaModel,
                    string.Join(", ", models?.Models?.Select(m => m.Name) ?? Array.Empty<string>()));
            }

            return isAvailable;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Errore nella connessione a Ollama su {Url}", _config.OllamaBaseUrl);
            return false;
        }
    }

    public async Task<List<ReorganizationProposal>> GenerateProposalsAsync(
        List<AnalyzedFile> files,
        ProposedFolder currentStructure,
        int numberOfProposals = 3,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var proposals = new List<ReorganizationProposal>();

        progress?.Report("Preparazione dati per l'analisi IA...");

        // Prepara il contesto per l'IA
        var filesSummary = PrepareFilesSummary(files);
        var structureSummary = PrepareStructureSummary(currentStructure);

        for (int i = 1; i <= numberOfProposals; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            progress?.Report($"Generazione proposta {i} di {numberOfProposals}...");

            var proposal = await GenerateSingleProposalAsync(
                files, filesSummary, structureSummary, i, numberOfProposals, cancellationToken);

            if (proposal != null)
            {
                proposals.Add(proposal);
            }
        }

        return proposals;
    }

    private async Task<ReorganizationProposal?> GenerateSingleProposalAsync(
        List<AnalyzedFile> files,
        string filesSummary,
        string structureSummary,
        int proposalIndex,
        int totalProposals,
        CancellationToken cancellationToken)
    {
        var prompt = BuildReorganizationPrompt(filesSummary, structureSummary, proposalIndex, totalProposals);
        
        var response = await SendPromptAsync(prompt, cancellationToken);
        
        if (!response.Success || string.IsNullOrEmpty(response.Content))
        {
            _logger.LogWarning("Risposta IA non valida: {Error}", response.Error);
            return null;
        }

        return ParseProposalResponse(response.Content, files, proposalIndex);
    }

    public async Task<(string category, List<string> tags)> CategorizeFileAsync(
        AnalyzedFile file,
        CancellationToken cancellationToken = default)
    {
        var contentPart = file.ExtractedContent != null 
            ? $"Contenuto (estratto): {file.ExtractedContent[..Math.Min(500, file.ExtractedContent.Length)]}" 
            : "";
            
        var prompt = $@"Analizza questo file e fornisci:
1. Una categoria principale (una sola parola o frase breve)
2. Da 1 a 5 tag descrittivi

File: {file.FileName}
Estensione: {file.Extension}
Dimensione: {file.FormattedSize}
Percorso: {file.RelativePath}
{contentPart}

Rispondi SOLO in formato JSON:
{{""category"": ""nome_categoria"", ""tags"": [""tag1"", ""tag2""]}}";


        var response = await SendPromptAsync(prompt, cancellationToken);

        if (!response.Success)
            return ("Altro", new List<string>());

        try
        {
            // Estrai JSON dalla risposta
            var jsonMatch = System.Text.RegularExpressions.Regex.Match(
                response.Content, @"\{[^}]+\}");
            
            if (jsonMatch.Success)
            {
                var result = JsonSerializer.Deserialize<CategoryResponse>(jsonMatch.Value);
                return (result?.Category ?? "Altro", result?.Tags ?? new List<string>());
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Errore nel parsing della categorizzazione");
        }

        return ("Altro", new List<string>());
    }

    private async Task<AIResponse> SendPromptAsync(string prompt, CancellationToken cancellationToken)
    {
        var startTime = DateTime.UtcNow;
        
        try
        {
            var request = new OllamaGenerateRequest
            {
                Model = _config.OllamaModel,
                Prompt = prompt,
                Stream = false,
                Options = new OllamaOptions
                {
                    Temperature = 0.7,
                    TopP = 0.9,
                    NumPredict = 4096
                }
            };

            var response = await _httpClient.PostAsJsonAsync(
                "/api/generate", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(cancellationToken);
                return new AIResponse
                {
                    Success = false,
                    Error = $"HTTP {response.StatusCode}: {error}",
                    Duration = DateTime.UtcNow - startTime
                };
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<OllamaGenerateResponse>(content);

            return new AIResponse
            {
                Success = true,
                Content = result?.Response ?? string.Empty,
                Duration = DateTime.UtcNow - startTime
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Errore nella chiamata a Ollama");
            return new AIResponse
            {
                Success = false,
                Error = ex.Message,
                Duration = DateTime.UtcNow - startTime
            };
        }
    }

    private string PrepareFilesSummary(List<AnalyzedFile> files)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Totale file: {files.Count}");
        sb.AppendLine();

        // Raggruppa per estensione
        var byExtension = files.GroupBy(f => f.Extension)
            .OrderByDescending(g => g.Count())
            .Take(10);

        sb.AppendLine("Per tipo:");
        foreach (var group in byExtension)
        {
            sb.AppendLine($"  {group.Key}: {group.Count()} file");
        }
        sb.AppendLine();

        // Lista file (solo nomi, limitata per velocità)
        sb.AppendLine("File presenti:");
        foreach (var file in files.Take(50))
        {
            sb.AppendLine($"  - {file.RelativePath}");
        }
        
        if (files.Count > 50)
        {
            sb.AppendLine($"  ... e altri {files.Count - 50} file");
        }

        return sb.ToString();
    }

    private string PrepareStructureSummary(ProposedFolder folder, int indent = 0)
    {
        var sb = new StringBuilder();
        var prefix = new string(' ', indent * 2);
        
        sb.AppendLine($"{prefix}📁 {folder.Name}/");
        
        foreach (var subFolder in folder.SubFolders.Take(50))
        {
            sb.Append(PrepareStructureSummary(subFolder, indent + 1));
        }

        return sb.ToString();
    }

    private string BuildReorganizationPrompt(string filesSummary, string structureSummary, 
        int proposalIndex, int totalProposals)
    {
        var style = proposalIndex switch
        {
            1 => "per TIPO di file (documenti, immagini, codice, ecc.)",
            2 => "per PROGETTO o ARGOMENTO (raggruppando file correlati)",
            3 => "per DATA o PERIODO (anno, trimestre, mese)",
            _ => "in modo ottimale secondo la tua analisi"
        };

        var jsonExample = @"{
    ""name"": ""Nome della proposta"",
    ""description"": ""Breve descrizione"",
    ""rationale"": ""Spiegazione del perché questa organizzazione è efficace"",
    ""quality_score"": 85,
    ""structure"": {
        ""name"": ""Root"",
        ""subfolders"": [
            {
                ""name"": ""NomeCartella"",
                ""description"": ""Cosa conterrà"",
                ""files"": [""percorso/relativo/file1.ext"", ""percorso/relativo/file2.ext""],
                ""subfolders"": []
            }
        ]
    }
}";

        return $@"Sei un esperto di organizzazione file e gestione documentale.
Analizza i seguenti file e proponi una riorganizzazione {style}.

STRUTTURA ATTUALE:
{structureSummary}

FILE DA ORGANIZZARE:
{filesSummary}

ISTRUZIONI:
1. Proponi una struttura di cartelle chiara e logica
2. Indica dove spostare ogni file
3. Suggerisci nomi di cartelle in italiano
4. Spiega brevemente il razionale della tua proposta

RISPONDI IN QUESTO FORMATO JSON:
{jsonExample}

Assicurati che il JSON sia valido e completo.";
    }

    private ReorganizationProposal? ParseProposalResponse(string response, List<AnalyzedFile> files, int index)
    {
        try
        {
            // Cerca il JSON nella risposta
            var jsonStart = response.IndexOf('{');
            var jsonEnd = response.LastIndexOf('}');
            
            if (jsonStart < 0 || jsonEnd < 0 || jsonEnd <= jsonStart)
            {
                _logger.LogWarning("JSON non trovato nella risposta IA");
                return CreateFallbackProposal(files, index);
            }

            var jsonString = response.Substring(jsonStart, jsonEnd - jsonStart + 1);
            var parsed = JsonSerializer.Deserialize<ProposalJsonResponse>(jsonString, 
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (parsed == null)
                return CreateFallbackProposal(files, index);

            var proposal = new ReorganizationProposal
            {
                Name = parsed.Name ?? $"Proposta {index}",
                Description = parsed.Description ?? "",
                Rationale = parsed.Rationale ?? "",
                QualityScore = parsed.QualityScore > 0 ? parsed.QualityScore : 70
            };

            // Converti la struttura
            if (parsed.Structure != null)
            {
                proposal.RootStructure = ConvertStructure(parsed.Structure);
                proposal.Operations = GenerateOperations(parsed.Structure, files, "");
            }

            return proposal;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Errore nel parsing della risposta IA");
            return CreateFallbackProposal(files, index);
        }
    }

    private ProposedFolder ConvertStructure(StructureJson structure, string parentPath = "")
    {
        var fullPath = string.IsNullOrEmpty(parentPath) 
            ? structure.Name 
            : Path.Combine(parentPath, structure.Name);

        var folder = new ProposedFolder
        {
            Name = structure.Name,
            FullPath = fullPath,
            Description = structure.Description,
            IsNew = true
        };

        if (structure.Files != null)
        {
            foreach (var file in structure.Files)
            {
                folder.Files.Add(new ProposedFile
                {
                    OriginalPath = file,
                    NewPath = Path.Combine(fullPath, Path.GetFileName(file)),
                    FileName = Path.GetFileName(file)
                });
            }
        }

        if (structure.Subfolders != null)
        {
            foreach (var sub in structure.Subfolders)
            {
                folder.SubFolders.Add(ConvertStructure(sub, fullPath));
            }
        }

        return folder;
    }

    private List<FileOperation> GenerateOperations(StructureJson structure, List<AnalyzedFile> files, string parentPath)
    {
        var operations = new List<FileOperation>();
        var fullPath = string.IsNullOrEmpty(parentPath) 
            ? structure.Name 
            : Path.Combine(parentPath, structure.Name);

        // Operazione per creare la cartella
        operations.Add(new FileOperation
        {
            Type = FileOperationType.CreateFolder,
            DestinationPath = fullPath
        });

        // Operazioni per spostare i file
        if (structure.Files != null)
        {
            foreach (var filePath in structure.Files)
            {
                var sourceFile = files.FirstOrDefault(f => 
                    f.RelativePath.Equals(filePath, StringComparison.OrdinalIgnoreCase) ||
                    f.FileName.Equals(Path.GetFileName(filePath), StringComparison.OrdinalIgnoreCase));

                if (sourceFile != null)
                {
                    operations.Add(new FileOperation
                    {
                        Type = FileOperationType.Move,
                        SourcePath = sourceFile.FullPath,
                        DestinationPath = Path.Combine(fullPath, sourceFile.FileName)
                    });
                }
            }
        }

        // Ricorsione per sottocartelle
        if (structure.Subfolders != null)
        {
            foreach (var sub in structure.Subfolders)
            {
                operations.AddRange(GenerateOperations(sub, files, fullPath));
            }
        }

        return operations;
    }

    private ReorganizationProposal CreateFallbackProposal(List<AnalyzedFile> files, int index)
    {
        // Crea una proposta di fallback basata sull'estensione
        var proposal = new ReorganizationProposal
        {
            Name = $"Organizzazione per tipo (Proposta {index})",
            Description = "Organizzazione automatica basata sul tipo di file",
            Rationale = "Raggruppamento file per estensione",
            QualityScore = 60
        };

        var root = new ProposedFolder { Name = "Root", IsNew = false };

        var byExtension = files.GroupBy(f => GetCategoryForExtension(f.Extension));
        
        foreach (var group in byExtension)
        {
            var folder = new ProposedFolder
            {
                Name = group.Key,
                IsNew = true,
                Files = group.Select(f => new ProposedFile
                {
                    OriginalPath = f.FullPath,
                    NewPath = Path.Combine(group.Key, f.FileName),
                    FileName = f.FileName
                }).ToList()
            };
            root.SubFolders.Add(folder);
        }

        proposal.RootStructure = root;
        return proposal;
    }

    private string GetCategoryForExtension(string ext)
    {
        return ext.ToLowerInvariant() switch
        {
            ".doc" or ".docx" or ".odt" or ".rtf" => "Documenti",
            ".xls" or ".xlsx" or ".ods" or ".csv" => "Fogli di calcolo",
            ".ppt" or ".pptx" or ".odp" => "Presentazioni",
            ".pdf" => "PDF",
            ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".svg" => "Immagini",
            ".mp4" or ".avi" or ".mkv" or ".mov" => "Video",
            ".mp3" or ".wav" or ".flac" or ".aac" => "Audio",
            ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => "Archivi",
            ".cs" or ".vb" or ".js" or ".ts" or ".py" or ".java" => "Codice sorgente",
            ".txt" or ".md" or ".log" => "Testo",
            _ => "Altro"
        };
    }

    #region JSON DTOs

    private class OllamaModelsResponse
    {
        [JsonPropertyName("models")]
        public List<OllamaModel>? Models { get; set; }
    }

    private class OllamaModel
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
    }

    private class OllamaGenerateRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; } = string.Empty;

        [JsonPropertyName("stream")]
        public bool Stream { get; set; }

        [JsonPropertyName("options")]
        public OllamaOptions? Options { get; set; }
    }

    private class OllamaOptions
    {
        [JsonPropertyName("temperature")]
        public double Temperature { get; set; }

        [JsonPropertyName("top_p")]
        public double TopP { get; set; }

        [JsonPropertyName("num_predict")]
        public int NumPredict { get; set; }
    }

    private class OllamaGenerateResponse
    {
        [JsonPropertyName("response")]
        public string Response { get; set; } = string.Empty;
    }

    private class CategoryResponse
    {
        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("tags")]
        public List<string>? Tags { get; set; }
    }

    private class ProposalJsonResponse
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("rationale")]
        public string? Rationale { get; set; }

        [JsonPropertyName("quality_score")]
        public int QualityScore { get; set; }

        [JsonPropertyName("structure")]
        public StructureJson? Structure { get; set; }
    }

    private class StructureJson
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("files")]
        public List<string>? Files { get; set; }

        [JsonPropertyName("subfolders")]
        public List<StructureJson>? Subfolders { get; set; }
    }

    #endregion
}
