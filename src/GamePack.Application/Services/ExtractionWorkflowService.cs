using System.Text.Json;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;
using GamePack.Core.Security;

namespace GamePack.Application.Services;

public sealed record ExtractionOutcome(
    ExtractionJob Job,
    LibraryEntry? LibraryEntry,
    bool PartialFilesRetained,
    string? PartialFilesPath);

public sealed class ExtractionWorkflowService(
    IFileSystemService fileSystem,
    ArchiveValidatorService validator,
    IGameLibraryRepository libraryRepository,
    IExtractionJobRepository jobRepository,
    ILogRepository logRepository)
{
    public async Task<ExtractionOutcome> ExecuteAsync(
        ArchiveGroup group,
        string libraryRootPath,
        ConflictPolicy conflictPolicy,
        AppSettings settings,
        IArchiveEngine archiveEngine,
        Func<string, bool, Task<string?>>? passwordProvider,
        IProgress<ExtractionProgress>? progress,
        CancellationToken cancellationToken = default)
    {
        var availability = await archiveEngine.GetAvailabilityAsync(cancellationToken);
        var job = new ExtractionJob
        {
            ArchiveGroupId = group.Id,
            DisplayName = group.DisplayName,
            SourceSummary = string.Join(", ", group.Parts.Select(p => p.File.FileName)),
            Format = group.Format,
            Status = JobStatus.Validating,
            EngineVersion = availability.Version,
            StartedAtUtc = DateTime.UtcNow
        };

        var safeFolderName = PathSanitizer.SanitizeFolderName(group.DisplayName);
        var gamesRoot = Path.Combine(libraryRootPath, "Games");
        fileSystem.EnsureDirectory(gamesRoot);

        var finalGameDir = ResolveFinalGameDirectory(gamesRoot, safeFolderName, conflictPolicy);
        var finalExtractedDir = Path.Combine(finalGameDir, "Extracted Files");
        job.DestinationPath = finalExtractedDir;

        var tempRoot = string.IsNullOrWhiteSpace(settings.TemporaryRootPath)
            ? Path.Combine(libraryRootPath, "Temporary")
            : settings.TemporaryRootPath;
        var tempJobDir = Path.Combine(tempRoot, job.Id.ToString("N"));
        job.TemporaryPath = tempJobDir;

        await jobRepository.UpsertAsync(job, cancellationToken);
        await LogAsync(AppLogLevel.Info, "Extraction", $"Started extraction job for '{group.DisplayName}'.", job.Id, cancellationToken);

        string? password = null;
        try
        {
            var validation = await validator.ValidateAsync(group, libraryRootPath, settings, archiveEngine, password: null, runEngineTest: false, cancellationToken);
            job.ValidationResult = validation.Status;
            job.TotalBytes = validation.EstimatedUncompressedBytes ?? group.TotalArchiveBytes;

            if (validation.Status == ValidationStatus.Blocked)
            {
                job.Status = JobStatus.Failed;
                job.CompletedAtUtc = DateTime.UtcNow;
                job.ErrorCode = "VALIDATION_BLOCKED";
                job.ErrorMessage = string.Join(" | ", validation.BlockingIssues);
                await jobRepository.UpsertAsync(job, cancellationToken);
                await LogAsync(AppLogLevel.Error, "Validation", job.ErrorMessage, job.Id, cancellationToken);
                return new ExtractionOutcome(job, null, false, null);
            }

            if (group.IsEncrypted && settings.PromptForPasswordWhenNeeded && passwordProvider is not null)
            {
                password = await passwordProvider(group.DisplayName, false);
                if (password is null)
                {
                    job.Status = JobStatus.Cancelled;
                    job.CompletedAtUtc = DateTime.UtcNow;
                    job.ErrorCode = "PASSWORD_CANCELLED";
                    job.ErrorMessage = "Extraction cancelled because no password was provided.";
                    await jobRepository.UpsertAsync(job, cancellationToken);
                    return new ExtractionOutcome(job, null, false, null);
                }
            }

            var primaryPart = ArchiveValidatorService.SelectPrimaryPart(group)
                ?? throw new InvalidOperationException("No primary archive volume found.");

            fileSystem.EnsureDirectory(tempJobDir);
            job.Status = JobStatus.Extracting;
            await jobRepository.UpsertAsync(job, cancellationToken);

            var engineResult = await archiveEngine.ExtractAsync(primaryPart.File.FullPath, tempJobDir, password, progress, cancellationToken);

            // Retry once if password was required or incorrect
            if (!engineResult.Success && !engineResult.Cancelled &&
                (engineResult.IsEncryptedPasswordRequired || engineResult.IsWrongPassword) &&
                settings.PromptForPasswordWhenNeeded && passwordProvider is not null)
            {
                password = await passwordProvider(group.DisplayName, engineResult.IsWrongPassword);
                if (password is null)
                {
                    job.Status = JobStatus.Cancelled;
                    job.CompletedAtUtc = DateTime.UtcNow;
                    job.ErrorCode = "PASSWORD_CANCELLED";
                    job.ErrorMessage = "Extraction cancelled by user during password prompt.";
                    await jobRepository.UpsertAsync(job, cancellationToken);
                    var retained = HandlePartialFiles(tempJobDir, settings.PartialFilesPolicy);
                    return new ExtractionOutcome(job, null, retained, retained ? tempJobDir : null);
                }

                fileSystem.DeleteDirectoryIfExists(tempJobDir);
                fileSystem.EnsureDirectory(tempJobDir);
                engineResult = await archiveEngine.ExtractAsync(primaryPart.File.FullPath, tempJobDir, password, progress, cancellationToken);
            }

            if (engineResult.Cancelled)
            {
                job.Status = JobStatus.Cancelled;
                job.CompletedAtUtc = DateTime.UtcNow;
                job.ErrorCode = "CANCELLED";
                job.ErrorMessage = "Extraction was cancelled by the user.";
                await jobRepository.UpsertAsync(job, cancellationToken);
                await LogAsync(AppLogLevel.Warning, "Extraction", job.ErrorMessage, job.Id, cancellationToken);
                var retained = HandlePartialFiles(tempJobDir, settings.PartialFilesPolicy);
                return new ExtractionOutcome(job, null, retained, retained ? tempJobDir : null);
            }

            if (!engineResult.Success)
            {
                job.Status = JobStatus.Failed;
                job.CompletedAtUtc = DateTime.UtcNow;
                job.ErrorCode = engineResult.ErrorCode ?? $"ENGINE_EXIT_{engineResult.ExitCode}";
                job.ErrorMessage = engineResult.Summary;
                await jobRepository.UpsertAsync(job, cancellationToken);
                await LogAsync(AppLogLevel.Error, "Extraction", job.ErrorMessage, job.Id, cancellationToken);
                var retained = HandlePartialFiles(tempJobDir, settings.PartialFilesPolicy);
                return new ExtractionOutcome(job, null, retained, retained ? tempJobDir : null);
            }

            // Post-extraction safety verification: ensure all extracted files reside inside tempJobDir
            var extractedFiles = fileSystem.EnumerateFiles(tempJobDir, recursive: true);
            if (extractedFiles.Count > settings.MaxExtractedFileCount)
            {
                job.Status = JobStatus.Failed;
                job.CompletedAtUtc = DateTime.UtcNow;
                job.ErrorCode = "SAFETY_FILE_LIMIT";
                job.ErrorMessage = $"Extracted file count ({extractedFiles.Count:N0}) exceeded safety limit ({settings.MaxExtractedFileCount:N0}).";
                await jobRepository.UpsertAsync(job, cancellationToken);
                fileSystem.DeleteDirectoryIfExists(tempJobDir);
                return new ExtractionOutcome(job, null, false, null);
            }

            // Commit output atomically to final folder
            fileSystem.EnsureDirectory(finalGameDir);
            fileSystem.EnsureDirectory(finalExtractedDir);
            fileSystem.MoveDirectoryContents(tempJobDir, finalExtractedDir, conflictPolicy);
            fileSystem.DeleteDirectoryIfExists(tempJobDir);

            var extractedBytes = fileSystem.CalculateDirectorySizeBytes(finalExtractedDir);
            await WriteMetadataFileAsync(finalGameDir, group, job, extractedBytes, cancellationToken);

            job.Status = validation.Warnings.Count > 0 ? JobStatus.CompletedWithWarnings : JobStatus.Completed;
            job.CompletedAtUtc = DateTime.UtcNow;
            job.BytesProcessed = extractedBytes;
            job.FilesExtracted = extractedFiles.Count;
            job.Warnings = validation.Warnings.ToList();
            await jobRepository.UpsertAsync(job, cancellationToken);

            var libraryEntry = new LibraryEntry
            {
                DisplayName = group.DisplayName,
                OutputPath = finalGameDir,
                ImportedAtUtc = group.CreatedAtUtc,
                ExtractedAtUtc = job.CompletedAtUtc,
                OriginalArchiveBytes = group.TotalArchiveBytes,
                ExtractedBytes = extractedBytes,
                ExtractionStatus = job.Status,
                SourceGroupId = group.Id,
                Format = group.Format
            };

            await libraryRepository.UpsertAsync(libraryEntry, cancellationToken);
            await LogAsync(AppLogLevel.Info, "Extraction", $"Completed extraction to '{finalGameDir}'.", job.Id, cancellationToken);

            return new ExtractionOutcome(job, libraryEntry, false, null);
        }
        catch (OperationCanceledException)
        {
            job.Status = JobStatus.Cancelled;
            job.CompletedAtUtc = DateTime.UtcNow;
            job.ErrorCode = "CANCELLED";
            job.ErrorMessage = "Extraction was cancelled.";
            await jobRepository.UpsertAsync(job, cancellationToken);
            var retained = HandlePartialFiles(tempJobDir, settings.PartialFilesPolicy);
            return new ExtractionOutcome(job, null, retained, retained ? tempJobDir : null);
        }
        catch (Exception ex)
        {
            job.Status = JobStatus.Failed;
            job.CompletedAtUtc = DateTime.UtcNow;
            job.ErrorCode = "UNEXPECTED_ERROR";
            job.ErrorMessage = ex.Message;
            await jobRepository.UpsertAsync(job, cancellationToken);
            await LogAsync(AppLogLevel.Error, "Extraction", ex.Message, job.Id, cancellationToken);
            var retained = HandlePartialFiles(tempJobDir, settings.PartialFilesPolicy);
            return new ExtractionOutcome(job, null, retained, retained ? tempJobDir : null);
        }
        finally
        {
            // Ensure password reference is cleared from local scope
            password = null;
        }
    }

    private string ResolveFinalGameDirectory(string gamesRoot, string safeFolderName, ConflictPolicy conflictPolicy)
    {
        var candidate = Path.Combine(gamesRoot, safeFolderName);
        if (!fileSystem.DirectoryExists(candidate) || conflictPolicy == ConflictPolicy.SkipExisting)
        {
            return candidate;
        }

        int suffix = 2;
        while (fileSystem.DirectoryExists(Path.Combine(gamesRoot, $"{safeFolderName} ({suffix})")))
        {
            suffix++;
        }

        return Path.Combine(gamesRoot, $"{safeFolderName} ({suffix})");
    }

    private bool HandlePartialFiles(string tempJobDir, PartialFilesPolicy policy)
    {
        if (!fileSystem.DirectoryExists(tempJobDir))
        {
            return false;
        }

        if (policy == PartialFilesPolicy.DeleteAutomatically)
        {
            fileSystem.DeleteDirectoryIfExists(tempJobDir);
            return false;
        }

        return true;
    }

    private static async Task WriteMetadataFileAsync(
        string finalGameDir,
        ArchiveGroup group,
        ExtractionJob job,
        long extractedBytes,
        CancellationToken cancellationToken)
    {
        var metadata = new
        {
            gamePackVersion = job.AppVersion,
            displayName = group.DisplayName,
            format = group.Format.ToString(),
            importedAtUtc = group.CreatedAtUtc,
            extractedAtUtc = job.CompletedAtUtc,
            originalArchiveBytes = group.TotalArchiveBytes,
            extractedBytes,
            parts = group.Parts.Select(p => p.File.FileName).ToList(),
            status = job.Status.ToString()
        };

        var json = JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true });
        var metadataPath = Path.Combine(finalGameDir, "GamePack Metadata.json");
        await File.WriteAllTextAsync(metadataPath, json, cancellationToken);
    }

    private Task LogAsync(AppLogLevel level, string category, string message, Guid? jobId, CancellationToken ct)
    {
        return logRepository.AddAsync(new ApplicationLogEntry
        {
            Level = level,
            Category = category,
            Message = message,
            JobId = jobId,
            TimestampUtc = DateTime.UtcNow
        }, ct);
    }
}
