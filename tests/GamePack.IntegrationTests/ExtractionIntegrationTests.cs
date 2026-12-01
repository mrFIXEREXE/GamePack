using System.IO.Compression;
using GamePack.Application.Services;
using GamePack.Core.Enums;
using GamePack.Core.Models;
using GamePack.Infrastructure.ArchiveEngine;
using GamePack.Infrastructure.FileSystem;
using GamePack.Infrastructure.Persistence;

namespace GamePack.IntegrationTests;

public class ExtractionIntegrationTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "GamePackTests_" + Guid.NewGuid().ToString("N"));

    public ExtractionIntegrationTests()
    {
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Best-effort test cleanup.
        }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task EndToEnd_ValidZip_ExtractsAndPersistsToSqliteAndLibrary()
    {
        var sourceZip = Path.Combine(_tempRoot, "SampleGame.zip");
        using (var zip = ZipFile.Open(sourceZip, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("bin/readme.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("Hello GamePack!");
        }

        var libraryRoot = Path.Combine(_tempRoot, "Library");
        var dbPath = Path.Combine(libraryRoot, "Database", "test.db");
        var dbInit = new SqliteDatabaseInitializer(dbPath);
        await dbInit.InitializeAsync();

        var fs = new WindowsFileSystemService();
        var libRepo = new SqliteGameLibraryRepository(dbInit);
        var jobRepo = new SqliteExtractionJobRepository(dbInit);
        var logRepo = new SqliteLogRepository(dbInit);
        var importSvc = new ImportService(fs);
        var scannerSvc = new ArchiveScannerService();
        var validatorSvc = new ArchiveValidatorService(fs);
        var workflowSvc = new ExtractionWorkflowService(fs, validatorSvc, libRepo, jobRepo, logRepo);
        var engine = new SevenZipArchiveEngine();

        var imported = await importSvc.ImportPathsAsync([sourceZip], []);
        var groups = scannerSvc.GroupFiles(imported.AddedFiles);
        Assert.Single(groups);

        var settings = new AppSettings
        {
            LibraryRootPath = libraryRoot,
            TemporaryRootPath = Path.Combine(libraryRoot, "Temporary"),
            MinimumFreeSpaceMb = 10
        };

        var outcome = await workflowSvc.ExecuteAsync(
            groups[0],
            libraryRoot,
            ConflictPolicy.CreateNewFolder,
            settings,
            engine,
            passwordProvider: null,
            progress: null);

        Assert.Equal(JobStatus.Completed, outcome.Job.Status);
        Assert.NotNull(outcome.LibraryEntry);
        var extractedFile = Path.Combine(outcome.LibraryEntry!.OutputPath, "Extracted Files", "bin", "readme.txt");
        Assert.True(File.Exists(extractedFile));
        Assert.Equal("Hello GamePack!", await File.ReadAllTextAsync(extractedFile));
        Assert.True(File.Exists(Path.Combine(outcome.LibraryEntry.OutputPath, "GamePack Metadata.json")));

        var allLibrary = await libRepo.GetAllAsync();
        Assert.Single(allLibrary);
    }

    [Fact]
    public async Task Validator_BlocksZipWithPathTraversalEntry()
    {
        var maliciousZip = Path.Combine(_tempRoot, "TraversalTest.zip");
        using (var zip = ZipFile.Open(maliciousZip, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("../outside.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("malicious");
        }

        var fs = new WindowsFileSystemService();
        var importSvc = new ImportService(fs);
        var scannerSvc = new ArchiveScannerService();
        var validatorSvc = new ArchiveValidatorService(fs);
        var engine = new SevenZipArchiveEngine();

        var imported = await importSvc.ImportPathsAsync([maliciousZip], []);
        var groups = scannerSvc.GroupFiles(imported.AddedFiles);
        var settings = new AppSettings
        {
            LibraryRootPath = Path.Combine(_tempRoot, "Library"),
            MinimumFreeSpaceMb = 10
        };

        var report = await validatorSvc.ValidateAsync(groups[0], settings.LibraryRootPath, settings, engine, runEngineTest: false);

        Assert.Equal(ValidationStatus.Blocked, report.Status);
        Assert.Contains(report.BlockingIssues, msg => msg.Contains("Security check failed", StringComparison.OrdinalIgnoreCase));
    }
}
