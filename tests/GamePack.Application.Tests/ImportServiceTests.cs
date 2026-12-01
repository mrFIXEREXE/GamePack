using GamePack.Application.Services;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;

namespace GamePack.Application.Tests;

public class ImportServiceTests
{
    private sealed class FakeFileSystem : IFileSystemService
    {
        public Dictionary<string, (bool Readable, long Size, string? Error)> Files { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool FileExists(string path) => Files.ContainsKey(path);
        public bool DirectoryExists(string path) => false;
        public IReadOnlyList<string> EnumerateFiles(string folderPath, bool recursive = true) => [];
        public (bool Readable, long SizeBytes, DateTime? LastModifiedUtc, string? Error) InspectFile(string path) =>
            Files.TryGetValue(path, out var v) ? (v.Readable, v.Size, DateTime.UtcNow, v.Error) : (false, 0, null, "Not found");
        public long? GetAvailableFreeSpaceBytes(string path) => 100L * 1024 * 1024 * 1024;
        public void EnsureDirectory(string path) { }
        public void MoveDirectoryContents(string sourceDir, string destinationDir, ConflictPolicy conflictPolicy) { }
        public void DeleteDirectoryIfExists(string path) { }
        public long CalculateDirectorySizeBytes(string path) => 0;
        public void OpenInExplorer(string path) { }
    }

    [Fact]
    public async Task ImportPathsAsync_DeduplicatesAndCategorizesFiles()
    {
        var fs = new FakeFileSystem();
        fs.Files[@"C:\Games\Alpha.zip"] = (true, 5000, null);
        fs.Files[@"C:\Games\notes.txt"] = (true, 100, null);
        fs.Files[@"C:\Games\locked.7z"] = (false, 0, "Access denied");

        var svc = new ImportService(fs);
        var existing = new List<ArchiveFile>();

        var first = await svc.ImportPathsAsync(
            [@"C:\Games\Alpha.zip", @"C:\Games\notes.txt", @"C:\Games\locked.7z", @"C:\Games\Alpha.zip"],
            existing);

        Assert.Equal(3, first.AddedFiles.Count);
        Assert.Equal(1, first.DuplicateCount);
        Assert.Equal(1, first.UnsupportedCount);
        Assert.Equal(1, first.UnreadableCount);
        Assert.Equal(ImportStatus.Imported, first.AddedFiles[0].ImportStatus);
        Assert.Equal(ImportStatus.Unsupported, first.AddedFiles[1].ImportStatus);
        Assert.Equal(ImportStatus.Unreadable, first.AddedFiles[2].ImportStatus);
    }
}
