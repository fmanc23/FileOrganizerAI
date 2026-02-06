@echo off
title File Organizer AI - Setup

echo ==========================================
echo    File Organizer AI - Setup Iniziale
echo ==========================================
echo.

:: Verifica .NET 8
echo [1/4] Verifico .NET 8...
dotnet --version > nul 2>&1
if errorlevel 1 (
    echo ERRORE: .NET SDK non trovato!
    echo Scaricalo da: https://dotnet.microsoft.com/download/dotnet/8.0
    pause
    exit /b 1
)
echo OK - .NET installato

:: Verifica Ollama
echo.
echo [2/4] Verifico Ollama...
curl -s http://localhost:11434/api/tags > nul 2>&1
if errorlevel 1 (
    echo ATTENZIONE: Ollama non sembra essere in esecuzione
    echo Scaricalo da: https://ollama.ai
    echo Dopo l'installazione, esegui: ollama pull mistral
    echo.
    echo Premi un tasto per continuare comunque...
    pause > nul
) else (
    echo OK - Ollama in esecuzione
)

:: Ripristina pacchetti
echo.
echo [3/4] Ripristino pacchetti NuGet...
dotnet restore
if errorlevel 1 (
    echo ERRORE: Impossibile ripristinare i pacchetti
    pause
    exit /b 1
)
echo OK - Pacchetti ripristinati

:: Compila
echo.
echo [4/4] Compilo il progetto...
dotnet build -c Release
if errorlevel 1 (
    echo ERRORE: Compilazione fallita
    pause
    exit /b 1
)
echo OK - Compilazione completata

echo.
echo ==========================================
echo    Setup completato con successo!
echo ==========================================
echo.
echo Per avviare l'applicazione:
echo   dotnet run --project src/FileOrganizerAI.WPF -c Release
echo.
echo Oppure esegui direttamente:
echo   src\FileOrganizerAI.WPF\bin\Release\net8.0-windows\FileOrganizerAI.WPF.exe
echo.
pause
