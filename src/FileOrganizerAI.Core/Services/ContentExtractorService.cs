using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using FileOrganizerAI.Core.Interfaces;
using FileOrganizerAI.Core.Models;
using Microsoft.Extensions.Logging;
using UglyToad.PdfPig;

namespace FileOrganizerAI.Core.Services;

/// <summary>
/// Servizio per l'estrazione del contenuto testuale dai file
/// </summary>
public class ContentExtractorService : IContentExtractor
{
    private readonly AppConfiguration _config;
    private readonly ILogger<ContentExtractorService> _logger;

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".csv", ".json", ".xml", ".yaml", ".yml",
        ".cs", ".vb", ".js", ".ts", ".py", ".java", ".cpp", ".c", ".h",
        ".html", ".css", ".sql", ".sh", ".bat", ".ps1", ".log"
    };

    public ContentExtractorService(AppConfiguration config, ILogger<ContentExtractorService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public IEnumerable<string> SupportedExtensions => 
        _config.DocumentExtensions.Concat(_config.CodeExtensions);

    public bool SupportsExtension(string extension)
    {
        var ext = extension.ToLowerInvariant();
        return _config.DocumentExtensions.Contains(ext) || 
               _config.CodeExtensions.Contains(ext);
    }

    public async Task<string?> ExtractContentAsync(string filePath, int maxWords = 500)
    {
        if (!File.Exists(filePath))
            return null;

        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        
        try
        {
            var content = extension switch
            {
                ".pdf" => await ExtractFromPdfAsync(filePath),
                ".docx" => ExtractFromDocx(filePath),
                ".doc" => ExtractFromDoc(filePath),
                ".xlsx" or ".xls" => ExtractFromExcel(filePath),
                ".pptx" => ExtractFromPowerPoint(filePath),
                _ when TextExtensions.Contains(extension) => await ExtractFromTextFileAsync(filePath),
                _ => null
            };

            if (string.IsNullOrWhiteSpace(content))
                return null;

            // Limita il numero di parole
            return TruncateToWords(content, maxWords);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Errore nell'estrazione del contenuto da: {Path}", filePath);
            return null;
        }
    }

    private async Task<string?> ExtractFromPdfAsync(string filePath)
    {
        try
        {
            using var document = PdfDocument.Open(filePath);
            var sb = new StringBuilder();

            foreach (var page in document.GetPages())
            {
                sb.AppendLine(page.Text);
                
                // Limita per performance
                if (sb.Length > 50000)
                    break;
            }

            return CleanText(sb.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Errore lettura PDF: {Path}", filePath);
            return null;
        }
    }

    private string? ExtractFromDocx(string filePath)
    {
        try
        {
            using var doc = WordprocessingDocument.Open(filePath, false);
            var body = doc.MainDocumentPart?.Document.Body;
            
            if (body == null)
                return null;

            return CleanText(body.InnerText);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Errore lettura DOCX: {Path}", filePath);
            return null;
        }
    }

    private string? ExtractFromDoc(string filePath)
    {
        // Per i file .doc legacy, estrai solo metadati dal nome
        // L'estrazione completa richiederebbe COM interop o librerie aggiuntive
        _logger.LogDebug("File .doc legacy - estrazione limitata: {Path}", filePath);
        return null;
    }

    private string? ExtractFromExcel(string filePath)
    {
        try
        {
            if (filePath.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                using var doc = SpreadsheetDocument.Open(filePath, false);
                var workbookPart = doc.WorkbookPart;
                
                if (workbookPart == null)
                    return null;

                var sb = new StringBuilder();
                var sharedStrings = workbookPart.SharedStringTablePart?.SharedStringTable
                    .Elements<DocumentFormat.OpenXml.Spreadsheet.SharedStringItem>()
                    .Select(s => s.InnerText)
                    .ToList() ?? new List<string>();

                // Estrai i primi N valori di stringhe condivise
                foreach (var str in sharedStrings.Take(200))
                {
                    if (!string.IsNullOrWhiteSpace(str))
                        sb.AppendLine(str);
                }

                return CleanText(sb.ToString());
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Errore lettura Excel: {Path}", filePath);
            return null;
        }
    }

    private string? ExtractFromPowerPoint(string filePath)
    {
        try
        {
            using var doc = PresentationDocument.Open(filePath, false);
            var presentationPart = doc.PresentationPart;
            
            if (presentationPart == null)
                return null;

            var sb = new StringBuilder();

            foreach (var slidePart in presentationPart.SlideParts.Take(20)) // Limita a 20 slide
            {
                var slide = slidePart.Slide;
                sb.AppendLine(slide.InnerText);
            }

            return CleanText(sb.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Errore lettura PowerPoint: {Path}", filePath);
            return null;
        }
    }

    private async Task<string?> ExtractFromTextFileAsync(string filePath)
    {
        var fileInfo = new FileInfo(filePath);
        
        // Limita dimensione per file di testo
        if (fileInfo.Length > 1024 * 1024) // 1 MB max
        {
            // Leggi solo i primi 100KB
            var buffer = new byte[100 * 1024];
            await using var stream = File.OpenRead(filePath);
            var bytesRead = await stream.ReadAsync(buffer);
            return CleanText(Encoding.UTF8.GetString(buffer, 0, bytesRead));
        }

        var content = await File.ReadAllTextAsync(filePath);
        return CleanText(content);
    }

    private static string CleanText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        // Rimuovi caratteri di controllo e normalizza spazi
        text = Regex.Replace(text, @"[\x00-\x08\x0B\x0C\x0E-\x1F]", " ");
        text = Regex.Replace(text, @"\s+", " ");
        
        return text.Trim();
    }

    private static string TruncateToWords(string text, int maxWords)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        
        if (words.Length <= maxWords)
            return text;

        return string.Join(' ', words.Take(maxWords)) + "...";
    }
}
