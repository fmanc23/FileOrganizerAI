namespace FileOrganizerAI.Core.Models;

/// <summary>
/// Configurazione dell'applicazione
/// </summary>
public class AppConfiguration
{
    /// <summary>
    /// Estensioni considerate sensibili (non verrà letto il contenuto)
    /// </summary>
    public List<string> SensitiveExtensions { get; set; } = new()
    {
        // Certificati e chiavi
        ".key", ".pem", ".pfx", ".p12", ".cer", ".crt", ".keystore",
        // Password e credenziali
        ".kdbx", ".psafe3", ".agilekeychain", ".1pif",
        // File di configurazione sensibili
        ".env", ".secrets",
        // Database con potenziali dati sensibili
        ".mdb", ".accdb"
    };

    /// <summary>
    /// Pattern di percorsi da escludere completamente
    /// </summary>
    public List<string> ExcludedPathPatterns { get; set; } = new()
    {
        // Cartelle di sistema Windows
        @"\$Recycle.Bin\",
        @"\System Volume Information\",
        @"\Windows\",
        @"\Program Files\",
        @"\Program Files (x86)\",
        @"\ProgramData\",
        // Cartelle utente sensibili
        @"\AppData\",
        @"\.git\",
        @"\.vs\",
        @"\node_modules\",
        @"\bin\",
        @"\obj\",
        // Pattern personalizzati
        @"\Confidenziale\",
        @"\HR\",
        @"\Stipendi\",
        @"\Personale\"
    };

    /// <summary>
    /// Estensioni da escludere completamente (file di sistema)
    /// </summary>
    public List<string> SystemExtensions { get; set; } = new()
    {
        ".sys", ".dll", ".exe", ".msi", ".cab", ".drv",
        ".ocx", ".cpl", ".scr", ".ini", ".inf", ".reg"
    };

    /// <summary>
    /// Estensioni documenti supportate per estrazione contenuto
    /// </summary>
    public List<string> DocumentExtensions { get; set; } = new()
    {
        ".txt", ".md", ".rtf",
        ".doc", ".docx", ".odt",
        ".xls", ".xlsx", ".ods", ".csv",
        ".ppt", ".pptx", ".odp",
        ".pdf"
    };

    /// <summary>
    /// Estensioni codice sorgente
    /// </summary>
    public List<string> CodeExtensions { get; set; } = new()
    {
        ".cs", ".vb", ".fs",
        ".js", ".ts", ".jsx", ".tsx",
        ".py", ".rb", ".php",
        ".java", ".kt", ".scala",
        ".c", ".cpp", ".h", ".hpp",
        ".go", ".rs", ".swift",
        ".sql", ".json", ".xml", ".yaml", ".yml",
        ".html", ".css", ".scss", ".less"
    };

    /// <summary>
    /// Numero massimo di parole da estrarre per l'analisi
    /// </summary>
    public int MaxWordsToExtract { get; set; } = 500;

    /// <summary>
    /// Dimensione massima file per analisi contenuto (in MB)
    /// </summary>
    public int MaxFileSizeForContentMB { get; set; } = 50;

    /// <summary>
    /// URL del server Ollama
    /// </summary>
    public string OllamaBaseUrl { get; set; } = "http://localhost:11434";

    /// <summary>
    /// Modello Ollama da utilizzare
    /// </summary>
    public string OllamaModel { get; set; } = "mistral";

    /// <summary>
    /// Percorso per i log delle operazioni (rollback)
    /// </summary>
    public string OperationsLogPath { get; set; } = "operations_log";
}

/// <summary>
/// Lista manuale di percorsi sensibili configurata dall'utente
/// </summary>
public class SensitivePathsConfig
{
    public List<string> Paths { get; set; } = new();
    public List<string> FolderNames { get; set; } = new();
    public List<string> FileNamePatterns { get; set; } = new();
}
