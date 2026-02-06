# 📁 File Organizer AI

[![Build](https://github.com/fmanc23/FileOrganizerAI/actions/workflows/build.yml/badge.svg)](https://github.com/fmanc23/FileOrganizerAI/actions/workflows/build.yml)
[![.NET](https://img.shields.io/badge/.NET-8.0-blue)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Ollama](https://img.shields.io/badge/AI-Ollama-orange)](https://ollama.ai/)

Un'applicazione desktop Windows che utilizza l'intelligenza artificiale locale (Ollama) per analizzare e riorganizzare automaticamente i tuoi file. **100% privacy** - nessun dato viene inviato a server esterni.

## ✨ Caratteristiche

| Feature | Descrizione |
|---------|-------------|
| 🔍 **Scansione intelligente** | Analizza ricorsivamente cartelle e sottocartelle |
| 🤖 **IA Locale** | Usa Ollama per generare proposte (100% offline) |
| 📄 **Estrazione contenuto** | Legge PDF, Word, Excel, PowerPoint, testo |
| 🔒 **File sensibili protetti** | Analisi solo metadati per file configurati |
| 🔄 **Rilevamento duplicati** | Trova file duplicati basandosi sull'hash |
| 📊 **Multiple proposte** | Genera 3 diverse organizzazioni tra cui scegliere |
| ↩️ **Rollback** | Annulla qualsiasi riorganizzazione |

## 🚀 Quick Start

### Prerequisiti

- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Ollama](https://ollama.ai/)

### Installazione

```bash
# 1. Installa Ollama e scarica un modello
ollama pull mistral

# 2. Clona il repository
git clone https://github.com/fmanc23/FileOrganizerAI.git
cd FileOrganizerAI

# 3. Compila e avvia
dotnet run --project src/FileOrganizerAI.WPF
```

Oppure usa gli script batch:
```bash
setup.bat   # Prima volta: ripristina pacchetti e compila
run.bat     # Avvia l'applicazione
```

## 📖 Utilizzo

1. **Avvia Ollama** - Assicurati che sia in esecuzione (indicatore verde in alto a destra)
2. **Seleziona cartella** - Clicca "📂 Sfoglia..." e scegli la cartella
3. **Scansiona** - Clicca "🔍 Avvia Scansione" per analizzare i file
4. **Genera proposte** - Clicca "🤖 Genera Proposte" per far lavorare l'IA
5. **Scegli e applica** - Seleziona la proposta migliore e clicca "✅ Applica"
6. **Rollback** (opzionale) - Annulla le modifiche se necessario

## ⚙️ Configurazione

Modifica `src/FileOrganizerAI.WPF/appsettings.json`:

```json
{
  "OllamaBaseUrl": "http://localhost:11434",
  "OllamaModel": "mistral",
  "SensitiveExtensions": [".key", ".pem", ".env"],
  "ExcludedPathPatterns": ["\\Confidenziale\\", "\\node_modules\\"],
  "MaxWordsToExtract": 500
}
```

### Modelli Ollama Consigliati

| Modello | RAM | Velocità | Qualità |
|---------|-----|----------|---------|
| `phi3` | 4GB | ⭐⭐⭐⭐⭐ | ⭐⭐⭐ |
| `mistral` | 8GB | ⭐⭐⭐⭐ | ⭐⭐⭐⭐ |
| `llama3.1` | 8GB | ⭐⭐⭐ | ⭐⭐⭐⭐⭐ |
| `mixtral` | 16GB | ⭐⭐ | ⭐⭐⭐⭐⭐ |

```bash
# Per cambiare modello
ollama pull phi3
# Poi modifica "OllamaModel": "phi3" in appsettings.json
```

## 🏗️ Architettura

```
FileOrganizerAI/
├── src/
│   ├── FileOrganizerAI.Core/      # Business logic
│   │   ├── Models/                 # Data models
│   │   ├── Services/               # Core services
│   │   │   ├── FileScannerService
│   │   │   ├── ContentExtractorService
│   │   │   ├── DuplicateDetectorService
│   │   │   ├── OllamaProvider
│   │   │   └── FileReorganizerService
│   │   └── Interfaces/
│   │
│   └── FileOrganizerAI.WPF/       # UI Layer
│       ├── Views/
│       ├── ViewModels/
│       └── Converters/
│
├── .github/
│   ├── workflows/                  # CI/CD
│   └── ISSUE_TEMPLATE/
│
└── docs/
```

## 🤝 Contributing

Contributi benvenuti! Leggi [CONTRIBUTING.md](CONTRIBUTING.md) per le linee guida.

1. Fork del repository
2. Crea un branch: `git checkout -b feature/nuova-feature`
3. Committa: `git commit -m 'Aggiungi nuova feature'`
4. Push: `git push origin feature/nuova-feature`
5. Apri una Pull Request

## 📋 Roadmap

- [ ] Supporto multi-lingua UI
- [ ] Drag & drop per modifiche manuali
- [ ] Provider IA alternativi (OpenAI, Claude)
- [ ] Modalità dry-run
- [ ] Export proposte JSON/CSV
- [ ] Scheduler automatico

## 🐛 Troubleshooting

<details>
<summary><b>Ollama non si connette</b></summary>

1. Verifica che Ollama sia in esecuzione: `ollama list`
2. Controlla l'URL in `appsettings.json`
3. Riavvia Ollama: `ollama serve`
</details>

<details>
<summary><b>Generazione lenta</b></summary>

1. Usa un modello più leggero: `ollama pull phi3`
2. Riduci `MaxWordsToExtract` in configurazione
3. Analizza cartelle con meno file
</details>

<details>
<summary><b>Errori di estrazione</b></summary>

- PDF protetti potrebbero non essere leggibili
- File .doc legacy hanno supporto limitato (converti a .docx)
</details>

## 📄 License

[MIT License](LICENSE) - Usa liberamente per progetti personali e commerciali.

## 🙏 Credits

- [Ollama](https://ollama.ai/) - Runtime per modelli IA locali
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) - MVVM framework
- [DocumentFormat.OpenXml](https://github.com/OfficeDev/Open-XML-SDK) - Lettura documenti Office
- [PdfPig](https://github.com/UglyToad/PdfPig) - Lettura PDF

---

<p align="center">
  Sviluppato con ❤️ da MASSINI Industries
</p>
