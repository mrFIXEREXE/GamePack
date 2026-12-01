namespace GamePack.Core.Security;

public static class PathSanitizer
{
    private static readonly HashSet<string> ReservedWindowsNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars()
        .Concat(['<', '>', ':', '"', '/', '\\', '|', '?', '*'])
        .Distinct()
        .ToArray();

    /// <summary>
    /// Sanitizes a display name into a safe Windows folder name, rejecting reserved device names and traversal segments.
    /// </summary>
    public static string SanitizeFolderName(string? rawName, string fallback = "GameArchive")
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return fallback;
        }

        var cleaned = rawName.Trim();
        foreach (var ch in InvalidFileNameChars)
        {
            cleaned = cleaned.Replace(ch, '_');
        }

        // Collapse trailing dots/spaces which Windows disallows on folder names.
        cleaned = cleaned.TrimEnd('.', ' ');

        if (string.IsNullOrWhiteSpace(cleaned) || cleaned is "." or "..")
        {
            return fallback;
        }

        var baseName = Path.GetFileNameWithoutExtension(cleaned);
        if (ReservedWindowsNames.Contains(cleaned) || ReservedWindowsNames.Contains(baseName))
        {
            cleaned = $"_{cleaned}";
        }

        if (cleaned.Length > 120)
        {
            cleaned = cleaned[..120].TrimEnd('.', ' ');
        }

        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }

    /// <summary>
    /// Validates an archive entry path to ensure it cannot escape the extraction root directory.
    /// </summary>
    public static bool TryResolveSafeEntryPath(string destinationRoot, string entryRelativePath, out string resolvedFullPath, out string? rejectionReason)
    {
        resolvedFullPath = string.Empty;
        rejectionReason = null;

        if (string.IsNullOrWhiteSpace(destinationRoot))
        {
            rejectionReason = "Destination root path is empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(entryRelativePath))
        {
            rejectionReason = "Archive entry path is empty.";
            return false;
        }

        var normalizedEntry = entryRelativePath.Replace('/', '\\').TrimStart('\\');

        // Reject Windows drive roots, UNC paths, or rooted paths.
        if (Path.IsPathRooted(entryRelativePath) ||
            entryRelativePath.StartsWith("\\\\", StringComparison.Ordinal) ||
            (entryRelativePath.Length >= 2 && entryRelativePath[1] == ':'))
        {
            rejectionReason = $"Archive entry '{entryRelativePath}' uses an absolute or rooted path.";
            return false;
        }

        var segments = normalizedEntry.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        foreach (var segment in segments)
        {
            if (segment == "..")
            {
                rejectionReason = $"Archive entry '{entryRelativePath}' contains parent directory traversal ('..').";
                return false;
            }
        }

        var fullRoot = Path.GetFullPath(destinationRoot);
        if (!fullRoot.EndsWith(Path.DirectorySeparatorChar))
        {
            fullRoot += Path.DirectorySeparatorChar;
        }

        var candidate = Path.GetFullPath(Path.Combine(fullRoot, normalizedEntry));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (!candidate.StartsWith(fullRoot, comparison))
        {
            rejectionReason = $"Archive entry '{entryRelativePath}' resolves outside the destination folder.";
            return false;
        }

        resolvedFullPath = candidate;
        return true;
    }
}
