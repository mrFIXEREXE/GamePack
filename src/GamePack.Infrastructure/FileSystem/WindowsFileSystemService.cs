using System.Diagnostics;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;

namespace GamePack.Infrastructure.FileSystem;

public sealed class WindowsFileSystemService : IFileSystemService
{
    public bool FileExists(string path) => !string.IsNullOrWhiteSpace(path) && File.Exists(path);

    public bool DirectoryExists(string path) => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path);

    public IReadOnlyList<string> EnumerateFiles(string folderPath, bool recursive = true)
    {
        if (!Directory.Exists(folderPath))
        {
            return [];
        }

        var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        return Directory.EnumerateFiles(folderPath, "*", option).ToList();
    }

    public (bool Readable, long SizeBytes, DateTime? LastModifiedUtc, string? Error) InspectFile(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return (false, 0, null, "File does not exist.");
            }

            var info = new FileInfo(path);
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return (true, info.Length, info.LastWriteTimeUtc, null);
        }
        catch (UnauthorizedAccessException)
        {
            return (false, 0, null, "Access denied.");
        }
        catch (IOException ex)
        {
            return (false, 0, null, ex.Message);
        }
        catch (Exception ex)
        {
            return (false, 0, null, ex.Message);
        }
    }

    public long? GetAvailableFreeSpaceBytes(string path)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(path));
            if (string.IsNullOrWhiteSpace(root))
            {
                return null;
            }

            var drive = new DriveInfo(root);
            return drive.IsReady ? drive.AvailableFreeSpace : null;
        }
        catch
        {
            return null;
        }
    }

    public void EnsureDirectory(string path)
    {
        if (!string.IsNullOrWhiteSpace(path) && !Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }
    }

    public void MoveDirectoryContents(string sourceDir, string destinationDir, ConflictPolicy conflictPolicy)
    {
        EnsureDirectory(destinationDir);

        foreach (var dirPath in Directory.GetDirectories(sourceDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(sourceDir, dirPath);
            EnsureDirectory(Path.Combine(destinationDir, rel));
        }

        foreach (var filePath in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(sourceDir, filePath);
            var targetPath = Path.Combine(destinationDir, rel);
            EnsureDirectory(Path.GetDirectoryName(targetPath)!);

            if (File.Exists(targetPath))
            {
                if (conflictPolicy == ConflictPolicy.SkipExisting)
                {
                    continue;
                }

                targetPath = ResolveUniqueFilePath(targetPath);
            }

            File.Move(filePath, targetPath);
        }
    }

    public void DeleteDirectoryIfExists(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup for temporary directories.
        }
    }

    public long CalculateDirectorySizeBytes(string path)
    {
        if (!Directory.Exists(path))
        {
            return 0;
        }

        long total = 0;
        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            try
            {
                total += new FileInfo(file).Length;
            }
            catch
            {
                // Ignore inaccessible file during size calculation.
            }
        }
        return total;
    }

    public void OpenInExplorer(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        if (Directory.Exists(path))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        else if (File.Exists(path))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
    }

    private static string ResolveUniqueFilePath(string targetPath)
    {
        var dir = Path.GetDirectoryName(targetPath)!;
        var name = Path.GetFileNameWithoutExtension(targetPath);
        var ext = Path.GetExtension(targetPath);
        int i = 2;
        string candidate;
        do
        {
            candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            i++;
        } while (File.Exists(candidate));
        return candidate;
    }
}
