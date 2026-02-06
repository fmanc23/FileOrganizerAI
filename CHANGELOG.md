# Changelog

Tutte le modifiche rilevanti a questo progetto saranno documentate in questo file.

Il formato è basato su [Keep a Changelog](https://keepachangelog.com/it/1.0.0/),
e questo progetto aderisce al [Semantic Versioning](https://semver.org/lang/it/).

## [1.0.0] - 2025-01-26

### Aggiunto
- 🎉 Prima release pubblica
- 📁 Scansione ricorsiva di cartelle e sottocartelle
- 🤖 Integrazione con Ollama per analisi IA locale
- 📄 Estrazione contenuto da PDF, Word, Excel, PowerPoint
- 🔍 Rilevamento automatico file duplicati (basato su hash MD5)
- 🔒 Protezione file sensibili (analisi solo metadati)
- 📊 Generazione di 3 proposte di riorganizzazione diverse
- ✅ Anteprima delle modifiche prima dell'applicazione
- ↩️ Sistema di rollback per annullare le riorganizzazioni
- ⚙️ Configurazione personalizzabile via appsettings.json

### Caratteristiche Tecniche
- .NET 8.0 con WPF
- Pattern MVVM con CommunityToolkit.Mvvm
- Dependency Injection
- Async/await per operazioni non bloccanti
- Supporto per modelli Ollama: Mistral, Llama, Phi3, Mixtral

## [Unreleased]

### Pianificato
- [ ] Supporto multi-lingua per l'interfaccia
- [ ] Drag & drop per correzioni manuali delle proposte
- [ ] Integrazione con altri provider IA (OpenAI, Claude)
- [ ] Modalità "dry-run" per simulare le operazioni
- [ ] Export delle proposte in formato JSON/CSV
- [ ] Scheduler per riorganizzazioni automatiche
