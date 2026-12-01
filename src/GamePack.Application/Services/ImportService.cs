using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;
using GamePack.Core.Parsing;

namespace GamePack.Application.Services;

public sealed record ImportBatchResult(
    IReadOnlyList<ArchiveFile> AddedFiles,
    int DuplicateCount,
    int UnsupportedCount,
    int UnreadableCount);

public sealed class ImportService(IFileSystemService fileSystem)
{
    public Task<ImportBatchResult> ImportPathsAsync(
        IEnumerable<string> inputPaths,
        IReadOnlyCollection<ArchiveFile> existingFiles,
        CancellationToken cancellationToken = default)
    {
        var existingPathSet = new HashSet<string>(
            existingFiles.Select(f => NormalizePath(f.FullPath)),
            StringComparer.OrdinalIgnoreCase);

        var candidatePaths = new List<string>();
        foreach (var rawPath in inputPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                continue;
            }

            if (fileSystem.DirectoryExists(rawPath))
            {
                candidatePaths.AddRange(fileSystem.EnumerateFiles(rawPath, recursive: true));
            }
            else
            {
                candidatePaths.Add(rawPath);
            }
        }

        var added = new List<ArchiveFile>();
        int duplicateCount = 0;
        int unsupportedCount = 0;
        int unreadableCount = 0;

        foreach (var path in candidatePaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var normalized = NormalizePath(path);

            if (!existingPathSet.Add(normalized))
            {
                duplicateCount++;
                continue;
            }

            var fileName = Path.GetFileName(path);
            var ext = Path.GetExtension(fileName);
            var parsed = ArchiveNameParser.Parse(fileName);
            var (readable, sizeBytes, lastModifiedUtc, error) = fileSystem.InspectFile(path);

            ImportStatus importStatus;
            ReadabilityStatus readabilityStatus;

            if (!readable)
            {
                readabilityStatus = fileSystem.FileExists(path) ? ReadabilityStatus.Unreadable : ReadabilityStatus.NotFound;
                importStatus = ImportStatus.Unreadable;
                unreadableCount++;
            }
            else if (!parsed.IsSupported)
            {
                readabilityStatus = ReadabilityStatus.Readable;
                importStatus = ImportStatus.Unsupported;
                unsupportedCount++;
            }
            else
            {
                readabilityStatus = ReadabilityStatus.Readable;
                importStatus = ImportStatus.Imported;
            }

            added.Add(new ArchiveFile
            {
                FullPath = path,
                FileName = fileName,
                Extension = ext,
                SizeBytes = sizeBytes,
                LastModifiedUtc = lastModifiedUtc,
                DetectedFormat = parsed.Format,
                ReadabilityStatus = readabilityStatus,
                ImportStatus = importStatus,
                AccessError = error,
                PartNumber = parsed.PartNumber,
                IsPrimaryVolume = parsed.IsPrimaryVolume
            });
        }

        return Task.FromResult(new ImportBatchResult(added, duplicateCount, unsupportedCount, unreadableCount));
    }

    private static string NormalizePath(string path)
    {
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return path.Trim();
        }
    }
}
