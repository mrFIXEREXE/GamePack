using GamePack.Core.Enums;

namespace GamePack.Core.Models;

public sealed class ExtractionJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ArchiveGroupId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string SourceSummary { get; set; } = string.Empty;
    public ArchiveFormat Format { get; set; } = ArchiveFormat.Unknown;
    public string DestinationPath { get; set; } = string.Empty;
    public string? TemporaryPath { get; set; }
    public JobStatus Status { get; set; } = JobStatus.Pending;
    public ValidationStatus ValidationResult { get; set; } = ValidationStatus.Unknown;
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public long? BytesProcessed { get; set; }
    public long? TotalBytes { get; set; }
    public int FilesExtracted { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public string? EngineVersion { get; set; }
    public string AppVersion { get; set; } = "1.0.0";
    public List<string> Warnings { get; set; } = [];
}

public sealed class LibraryEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string DisplayName { get; set; }
    public required string OutputPath { get; set; }
    public DateTime ImportedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ExtractedAtUtc { get; set; }
    public long OriginalArchiveBytes { get; set; }
    public long? ExtractedBytes { get; set; }
    public JobStatus ExtractionStatus { get; set; } = JobStatus.Completed;
    public Guid SourceGroupId { get; set; }
    public ArchiveFormat Format { get; set; } = ArchiveFormat.Unknown;
}

public sealed class AppSettings
{
    public string Language { get; set; } = "en";
    public bool ConfirmBeforeExtraction { get; set; } = true;
    public bool EnableNotifications { get; set; } = true;
    public string LibraryRootPath { get; set; } = string.Empty;
    public string TemporaryRootPath { get; set; } = string.Empty;
    public long MinimumFreeSpaceMb { get; set; } = 1024;
    public PartialFilesPolicy PartialFilesPolicy { get; set; } = PartialFilesPolicy.PromptUser;
    public int MaxConcurrentExtractions { get; set; } = 1;
    public AppLogLevel LogLevel { get; set; } = AppLogLevel.Info;
    public ConflictPolicy DefaultConflictPolicy { get; set; } = ConflictPolicy.CreateNewFolder;
    public bool PromptForPasswordWhenNeeded { get; set; } = true;
    public int MaxExtractedFileCount { get; set; } = 250_000;
    public long MaxExtractedSizeBytes { get; set; } = 200L * 1024 * 1024 * 1024; // 200 GB default safety cap
    public double SuspiciousCompressionRatioThreshold { get; set; } = 100.0;
    public string? SevenZipExecutablePath { get; set; }
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.Dark;
    public CardDensity CardDensity { get; set; } = CardDensity.Comfortable;
    public double FontScale { get; set; } = 1.0;
}

public sealed class ApplicationLogEntry
{
    public long Id { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public AppLogLevel Level { get; set; } = AppLogLevel.Info;
    public string Category { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public Guid? JobId { get; set; }
}
