using GamePack.Core.Enums;
using GamePack.Core.Models;

namespace GamePack.Core.Interfaces;

public sealed record ArchiveEntryInfo(
    string RelativePath,
    long UncompressedSizeBytes,
    long CompressedSizeBytes,
    bool IsDirectory,
    bool IsEncrypted,
    bool IsSymbolicLink);

public sealed record ArchiveEngineAvailability(
    bool IsAvailable,
    string EngineName,
    string? Version,
    string? ExecutablePath,
    string? Message);

public sealed record ArchiveTestResult(
    bool Success,
    bool IsEncrypted,
    bool MissingVolumeDetected,
    string Summary,
    string? ErrorCode = null);

public sealed record ExtractionProgress(
    double Percent,
    string Stage,
    string? CurrentFile,
    long BytesProcessed,
    long TotalBytes,
    int FilesProcessed);

public sealed record ExtractionEngineResult(
    bool Success,
    bool Cancelled,
    bool IsEncryptedPasswordRequired,
    bool IsWrongPassword,
    int ExitCode,
    int FilesExtracted,
    long BytesExtracted,
    string Summary,
    string? ErrorCode = null);

public interface IArchiveEngine
{
    Task<ArchiveEngineAvailability> GetAvailabilityAsync(CancellationToken cancellationToken = default);
    bool SupportsFormat(ArchiveFormat format);
    Task<IReadOnlyList<ArchiveEntryInfo>> ListEntriesAsync(string primaryArchivePath, string? password = null, CancellationToken cancellationToken = default);
    Task<ArchiveTestResult> TestArchiveAsync(string primaryArchivePath, string? password = null, CancellationToken cancellationToken = default);
    Task<ExtractionEngineResult> ExtractAsync(
        string primaryArchivePath,
        string destinationDirectory,
        string? password,
        IProgress<ExtractionProgress>? progress,
        CancellationToken cancellationToken = default);
}

public interface IFileSystemService
{
    bool FileExists(string path);
    bool DirectoryExists(string path);
    IReadOnlyList<string> EnumerateFiles(string folderPath, bool recursive = true);
    (bool Readable, long SizeBytes, DateTime? LastModifiedUtc, string? Error) InspectFile(string path);
    long? GetAvailableFreeSpaceBytes(string path);
    void EnsureDirectory(string path);
    void MoveDirectoryContents(string sourceDir, string destinationDir, ConflictPolicy conflictPolicy);
    void DeleteDirectoryIfExists(string path);
    long CalculateDirectorySizeBytes(string path);
    void OpenInExplorer(string path);
}

public interface IGameLibraryRepository
{
    Task<IReadOnlyList<LibraryEntry>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<LibraryEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task UpsertAsync(LibraryEntry entry, CancellationToken cancellationToken = default);
    Task UpdateDisplayNameAsync(Guid id, string newDisplayName, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface IExtractionJobRepository
{
    Task<IReadOnlyList<ExtractionJob>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ExtractionJob?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task UpsertAsync(ExtractionJob job, CancellationToken cancellationToken = default);
    Task<int> MarkInProgressJobsAsInterruptedAsync(CancellationToken cancellationToken = default);
}

public interface IArchiveGroupRepository
{
    Task SaveGroupsAsync(IEnumerable<ArchiveGroup> groups, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ArchiveGroup>> GetRecentGroupsAsync(int limit = 50, CancellationToken cancellationToken = default);
}

public interface ISettingsRepository
{
    Task<AppSettings> GetAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}

public interface ILogRepository
{
    Task AddAsync(ApplicationLogEntry entry, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApplicationLogEntry>> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApplicationLogEntry>> GetRecentAsync(int limit = 200, CancellationToken cancellationToken = default);
}
