@echo off
title File Organizer AI

:: Verifica Ollama
curl -s http://localhost:11434/api/tags > nul 2>&1
if errorlevel 1 (
    echo.
    echo ==========================================
    echo  ATTENZIONE: Ollama non e' in esecuzione!
    echo ==========================================
    echo.
    echo L'applicazione si avviera', ma l'analisi IA
    echo non funzionera' finche' Ollama non e' attivo.
    echo.
    echo Per avviare Ollama, apri un altro terminale ed esegui:
    echo   ollama serve
    echo.
    echo Se non hai ancora scaricato il modello:
    echo   ollama pull mistral
    echo.
    timeout /t 5
)

:: Avvia l'applicazione
echo Avvio File Organizer AI...
dotnet run --project src/FileOrganizerAI.WPF -c Release
