using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using FileOrganizerAI.Core.Interfaces;
using FileOrganizerAI.Core.Models;
using FileOrganizerAI.Core.Services;
using FileOrganizerAI.WPF.ViewModels;
using FileOrganizerAI.WPF.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FileOrganizerAI.WPF;

public partial class App : Application
{
    private IServiceProvider? _serviceProvider;

    public App()
    {
        // Gestione errori globale
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ShowError("Errore UI", e.Exception);
        e.Handled = true;
    }

    private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        ShowError("Errore critico", e.ExceptionObject as Exception);
    }

    private void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        ShowError("Errore Task", e.Exception);
        e.SetObserved();
    }

    private void ShowError(string title, Exception? ex)
    {
        var message = ex?.ToString() ?? "Errore sconosciuto";
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        
        // Scrivi anche su file
        try
        {
            File.WriteAllText("error_log.txt", $"{DateTime.Now}\n{title}\n{message}");
        }
        catch { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var services = new ServiceCollection();
            ConfigureServices(services);
            _serviceProvider = services.BuildServiceProvider();

            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            ShowError("Errore all'avvio", ex);
        }
    }

    private void ConfigureServices(IServiceCollection services)
    {
        // Configurazione
        var config = LoadConfiguration();
        services.AddSingleton(config);

        // Logging
        services.AddLogging(builder =>
        {
            builder.AddDebug();
            builder.SetMinimumLevel(LogLevel.Debug);
        });

        // HTTP Client per Ollama
        services.AddHttpClient<OllamaProvider>();

        // Servizi Core
        services.AddSingleton<FileScannerService>();
        services.AddSingleton<ContentExtractorService>();
        services.AddSingleton<DuplicateDetectorService>();
        services.AddSingleton<IAIProvider, OllamaProvider>();
        services.AddSingleton<FileReorganizerService>();

        // ViewModels
        services.AddTransient<MainViewModel>();

        // Views
        services.AddTransient<MainWindow>();
    }

    private AppConfiguration LoadConfiguration()
    {
        var configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");
        
        if (File.Exists(configPath))
        {
            try
            {
                var json = File.ReadAllText(configPath);
                var config = JsonSerializer.Deserialize<AppConfiguration>(json);
                if (config != null)
                    return config;
            }
            catch
            {
                // Usa configurazione di default
            }
        }

        // Configurazione di default
        return new AppConfiguration();
    }
}
