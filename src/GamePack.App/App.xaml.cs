using System.IO;
using System.Windows;
using GamePack.App.ViewModels;
using GamePack.Application.Services;
using GamePack.Core.Interfaces;
using GamePack.Infrastructure.ArchiveEngine;
using GamePack.Infrastructure.FileSystem;
using GamePack.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GamePack.App;

public partial class App : System.Windows.Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var defaultLibraryRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "GamePack Library");
        var dbPath = Path.Combine(defaultLibraryRoot, "Database", "gamepack.db");

        _host = Host.CreateDefaultBuilder()
            .ConfigureServices((_, services) =>
            {
                services.AddSingleton(new SqliteDatabaseInitializer(dbPath));
                services.AddSingleton<IFileSystemService, WindowsFileSystemService>();
                services.AddSingleton<IGameLibraryRepository, SqliteGameLibraryRepository>();
                services.AddSingleton<IExtractionJobRepository, SqliteExtractionJobRepository>();
                services.AddSingleton<IArchiveGroupRepository, SqliteArchiveGroupRepository>();
                services.AddSingleton<ILogRepository, SqliteLogRepository>();
                services.AddSingleton<ISettingsRepository>(sp =>
                    new SqliteSettingsRepository(sp.GetRequiredService<SqliteDatabaseInitializer>(), defaultLibraryRoot));

                services.AddSingleton<IArchiveEngine>(sp =>
                {
                    var settingsRepo = sp.GetRequiredService<ISettingsRepository>();
                    return new SevenZipArchiveEngine(() =>
                        settingsRepo.GetAsync().GetAwaiter().GetResult().SevenZipExecutablePath);
                });

                services.AddSingleton<ImportService>();
                services.AddSingleton<ArchiveScannerService>();
                services.AddSingleton<ArchiveValidatorService>();
                services.AddSingleton<ExtractionWorkflowService>();
                services.AddSingleton<DiagnosticExportService>();

                services.AddSingleton<HomeViewModel>();
                services.AddSingleton<ImportViewModel>();
                services.AddSingleton<LibraryViewModel>();
                services.AddSingleton<TasksViewModel>();
                services.AddSingleton<HistoryViewModel>();
                services.AddSingleton<SettingsViewModel>();
                services.AddSingleton<AboutViewModel>();
                services.AddSingleton<MainViewModel>();
                services.AddSingleton<MainWindow>();
            })
            .Build();

        await _host.StartAsync();

        var dbInit = _host.Services.GetRequiredService<SqliteDatabaseInitializer>();
        await dbInit.InitializeAsync();

        var jobRepo = _host.Services.GetRequiredService<IExtractionJobRepository>();
        await jobRepo.MarkInProgressJobsAsInterruptedAsync();

        var mainViewModel = _host.Services.GetRequiredService<MainViewModel>();
        await mainViewModel.InitializeAsync();

        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
        base.OnExit(e);
    }
}
