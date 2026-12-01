using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;
using GamePack.Core.Security;

namespace GamePack.Application.Services;

public sealed record ValidationReport(
    ValidationStatus Status,
    bool IsEncrypted,
    long? EstimatedUncompressedBytes,
    int? EntryCount,
    IReadOnlyList<string> BlockingIssues,
    IReadOnlyList<string> Warnings,
    string Summary);

public sealed class ArchiveValidatorService(IFileSystemService fileSystem)
{
    public async Task<ValidationReport> ValidateAsync(
        ArchiveGroup group,
        string destinationRoot,
        AppSettings settings,
        IArchiveEngine archiveEngine,
        string? password = null,
        bool runEngineTest = true,
        CancellationToken cancellationToken = default)
    {
        var blocking = new List<string>(group.BlockingIssues);
        var warnings = new List<string>(group.Warnings);
        bool isEncrypted = group.IsEncrypted;
        long? estimatedUncompressed = null;
        int? entryCount = null;

        if (group.Parts.Count == 0)
        {
            blocking.Add("No archive parts are assigned to this group.");
        }

        // 1. Existence & Readability Check
        foreach (var part in group.Parts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (readable, _, _, error) = fileSystem.InspectFile(part.File.FullPath);
            if (!readable)
            {
                blocking.Add($"Cannot read '{part.File.FileName}': {error ?? "File is missing or inaccessible."}");
            }
        }

        // 2. Destination & Free Space Check
        if (string.IsNullOrWhiteSpace(destinationRoot))
        {
            blocking.Add("Destination folder is not configured.");
        }
        else
        {
            var freeBytes = fileSystem.GetAvailableFreeSpaceBytes(destinationRoot);
            var minRequiredBytes = settings.MinimumFreeSpaceMb * 1024L * 1024L;
            if (freeBytes.HasValue && freeBytes.Value < minRequiredBytes)
            {
                blocking.Add($"Insufficient disk space on destination drive. Available: {freeBytes.Value / (1024 * 1024)} MB, minimum required: {settings.MinimumFreeSpaceMb} MB.");
            }
        }

        // 3. Engine availability & Metadata / Integrity Test
        var primaryPart = SelectPrimaryPart(group);
        if (primaryPart is null)
        {
            blocking.Add("Unable to determine the primary archive volume for extraction.");
        }
        else if (blocking.Count == 0)
        {
            var availability = await archiveEngine.GetAvailabilityAsync(cancellationToken);
            if (!availability.IsAvailable || !archiveEngine.SupportsFormat(group.Format))
            {
                blocking.Add(availability.Message ?? $"Archive engine '{availability.EngineName}' is not available or does not support {group.Format}.");
            }
            else
            {
                try
                {
                    var entries = await archiveEngine.ListEntriesAsync(primaryPart.File.FullPath, password, cancellationToken);
                    entryCount = entries.Count;
                    estimatedUncompressed = entries.Sum(e => e.UncompressedSizeBytes);
                    isEncrypted = isEncrypted || entries.Any(e => e.IsEncrypted);

                    if (entries.Count > settings.MaxExtractedFileCount)
                    {
                        blocking.Add($"Archive contains {entries.Count:N0} entries, exceeding the configured safety limit of {settings.MaxExtractedFileCount:N0}.");
                    }

                    if (estimatedUncompressed > settings.MaxExtractedSizeBytes)
                    {
                        blocking.Add($"Estimated uncompressed size exceeds the configured safety limit ({settings.MaxExtractedSizeBytes / (1024L * 1024 * 1024)} GB).");
                    }

                    if (group.TotalArchiveBytes > 0 && estimatedUncompressed > 0)
                    {
                        var ratio = (double)estimatedUncompressed.Value / group.TotalArchiveBytes;
                        if (ratio > settings.SuspiciousCompressionRatioThreshold)
                        {
                            warnings.Add($"Unusually high compression ratio ({ratio:F1}x). Verify archive contents before extracting.");
                        }
                    }

                    // Check Path Traversal and symlinks on entries
                    foreach (var entry in entries)
                    {
                        if (!PathSanitizer.TryResolveSafeEntryPath(destinationRoot, entry.RelativePath, out _, out var reason))
                        {
                            blocking.Add($"Security check failed: {reason}");
                            break;
                        }

                        if (entry.IsSymbolicLink)
                        {
                            warnings.Add($"Archive contains symbolic link '{entry.RelativePath}'. Symbolic links are not executed.");
                        }
                    }

                    if (estimatedUncompressed.HasValue && !string.IsNullOrWhiteSpace(destinationRoot))
                    {
                        var freeBytes = fileSystem.GetAvailableFreeSpaceBytes(destinationRoot);
                        if (freeBytes.HasValue && freeBytes.Value < estimatedUncompressed.Value)
                        {
                            blocking.Add("Destination drive does not have enough free space for the estimated uncompressed size.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    warnings.Add($"Could not inspect archive metadata: {ex.Message}");
                }

                if (runEngineTest)
                {
                    var testResult = await archiveEngine.TestArchiveAsync(primaryPart.File.FullPath, password, cancellationToken);
                    if (testResult.IsEncrypted)
                    {
                        isEncrypted = true;
                        warnings.Add("Archive is password-protected. You will be prompted for the password during extraction.");
                    }
                    else if (testResult.MissingVolumeDetected)
                    {
                        group.MissingPartStatus = MissingPartStatus.MissingConfirmed;
                        blocking.Add(testResult.Summary);
                    }
                    else if (!testResult.Success)
                    {
                        blocking.Add($"Archive integrity test failed: {testResult.Summary}");
                    }
                }
            }
        }

        group.IsEncrypted = isEncrypted;
        group.EstimatedUncompressedBytes = estimatedUncompressed;
        group.Warnings = warnings.Distinct().ToList();
        group.BlockingIssues = blocking.Distinct().ToList();

        var status = blocking.Count > 0
            ? ValidationStatus.Blocked
            : warnings.Count > 0
                ? ValidationStatus.Warning
                : ValidationStatus.Ready;

        group.ValidationStatus = status;

        var summary = status switch
        {
            ValidationStatus.Ready => "All checks passed. Ready to extract.",
            ValidationStatus.Warning => $"Ready with {group.Warnings.Count} warning(s). Review before extracting.",
            ValidationStatus.Blocked => $"Blocked by {group.BlockingIssues.Count} issue(s). Resolve before extracting.",
            _ => "Validation status unknown."
        };

        return new ValidationReport(status, isEncrypted, estimatedUncompressed, entryCount, group.BlockingIssues, group.Warnings, summary);
    }

    public static ArchiveGroupPart? SelectPrimaryPart(ArchiveGroup group)
    {
        return group.Parts.FirstOrDefault(p => p.IsPrimary)
            ?? group.Parts.OrderBy(p => p.OrderIndex ?? int.MaxValue).FirstOrDefault();
    }
}
