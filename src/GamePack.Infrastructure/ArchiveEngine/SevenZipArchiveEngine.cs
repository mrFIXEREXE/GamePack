using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Security;

namespace GamePack.Infrastructure.ArchiveEngine;

public sealed partial class SevenZipArchiveEngine(Func<string?>? customExecutablePathProvider = null) : IArchiveEngine
{
    [GeneratedRegex(@"^\s*(\d{1,3})%", RegexOptions.Compiled)]
    private static partial Regex ProgressPercentRegex();

    private string? ResolveSevenZipPath()
    {
        var custom = customExecutablePathProvider?.Invoke();
        if (!string.IsNullOrWhiteSpace(custom) && File.Exists(custom))
        {
            return custom;
        }

        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "7z.exe"),
            Path.Combine(AppContext.BaseDirectory, "Tools", "7z.exe"),
            @"C:\Program Files\7-Zip\7z.exe",
            @"C:\Program Files (x86)\7-Zip\7z.exe"
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    public async Task<ArchiveEngineAvailability> GetAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        var exe = ResolveSevenZipPath();
        if (exe is null)
        {
            return new ArchiveEngineAvailability(
                true,
                "Built-in ZIP Engine (7-Zip not found)",
                "System.IO.Compression",
                null,
                "7-Zip (7z.exe) was not found. Standard .zip archives are supported via built-in engine; install 7-Zip for RAR, 7Z, ISO, and split archives.");
        }

        var (exitCode, stdout, _) = await RunProcessAsync(exe, ["i"], null, cancellationToken);
        var versionLine = stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        return new ArchiveEngineAvailability(
            exitCode == 0,
            "7-Zip CLI",
            versionLine ?? "7-Zip",
            exe,
            exitCode == 0 ? null : "7-Zip executable responded with an error.");
    }

    public bool SupportsFormat(ArchiveFormat format)
    {
        if (format == ArchiveFormat.Unknown)
        {
            return false;
        }

        if (ResolveSevenZipPath() is null)
        {
            return format == ArchiveFormat.Zip;
        }

        return true;
    }

    public async Task<IReadOnlyList<ArchiveEntryInfo>> ListEntriesAsync(
        string primaryArchivePath,
        string? password = null,
        CancellationToken cancellationToken = default)
    {
        var exe = ResolveSevenZipPath();
        if (exe is null)
        {
            return ListZipEntriesFallback(primaryArchivePath);
        }

        var args = new List<string> { "l", "-slt", "-ba" };
        if (!string.IsNullOrEmpty(password))
        {
            args.Add($"-p{password}");
        }
        else
        {
            args.Add("-p-");
        }
        args.Add(primaryArchivePath);

        var (exitCode, stdout, stderr) = await RunProcessAsync(exe, args, null, cancellationToken);
        if (exitCode != 0 && !stdout.Contains("Path =", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(TranslateError(exitCode, stderr + "\n" + stdout));
        }

        return ParseSltOutput(stdout);
    }

    public async Task<ArchiveTestResult> TestArchiveAsync(
        string primaryArchivePath,
        string? password = null,
        CancellationToken cancellationToken = default)
    {
        var exe = ResolveSevenZipPath();
        if (exe is null)
        {
            return TestZipFallback(primaryArchivePath);
        }

        var args = new List<string> { "t" };
        if (!string.IsNullOrEmpty(password))
        {
            args.Add($"-p{password}");
        }
        else
        {
            args.Add("-p-");
        }
        args.Add(primaryArchivePath);

        var (exitCode, stdout, stderr) = await RunProcessAsync(exe, args, null, cancellationToken);
        var combined = stdout + "\n" + stderr;

        if (exitCode == 0)
        {
            return new ArchiveTestResult(true, false, false, "Archive integrity test passed.");
        }

        bool isEncrypted = ContainsEncryptionError(combined);
        bool missingVolume = ContainsMissingVolumeError(combined);

        return new ArchiveTestResult(
            false,
            isEncrypted,
            missingVolume,
            TranslateError(exitCode, combined),
            $"EXIT_{exitCode}");
    }

    public async Task<ExtractionEngineResult> ExtractAsync(
        string primaryArchivePath,
        string destinationDirectory,
        string? password,
        IProgress<ExtractionProgress>? progress,
        CancellationToken cancellationToken = default)
    {
        var exe = ResolveSevenZipPath();
        if (exe is null)
        {
            return await ExtractZipFallbackAsync(primaryArchivePath, destinationDirectory, progress, cancellationToken);
        }

        var args = new List<string> { "x", "-y", "-bsp1", $"-o{destinationDirectory}" };
        if (!string.IsNullOrEmpty(password))
        {
            args.Add($"-p{password}");
        }
        else
        {
            args.Add("-p-");
        }
        args.Add(primaryArchivePath);

        var (exitCode, stdout, stderr, cancelled) = await RunExtractionProcessAsync(exe, args, progress, cancellationToken);
        var combined = stdout + "\n" + stderr;

        if (cancelled)
        {
            return new ExtractionEngineResult(false, true, false, false, exitCode, 0, 0, "Extraction cancelled.", "CANCELLED");
        }

        if (exitCode == 0)
        {
            progress?.Report(new ExtractionProgress(100, "Completed", null, 0, 0, 0));
            return new ExtractionEngineResult(true, false, false, false, 0, 0, 0, "Extraction completed successfully.");
        }

        bool wrongPwd = combined.Contains("Wrong password", StringComparison.OrdinalIgnoreCase);
        bool pwdRequired = !wrongPwd && ContainsEncryptionError(combined);

        return new ExtractionEngineResult(
            false,
            false,
            pwdRequired,
            wrongPwd,
            exitCode,
            0,
            0,
            TranslateError(exitCode, combined),
            wrongPwd ? "WRONG_PASSWORD" : pwdRequired ? "PASSWORD_REQUIRED" : $"EXIT_{exitCode}");
    }

    private static IReadOnlyList<ArchiveEntryInfo> ListZipEntriesFallback(string archivePath)
    {
        using var zip = ZipFile.OpenRead(archivePath);
        return zip.Entries.Select(e => new ArchiveEntryInfo(
            e.FullName,
            e.Length,
            e.CompressedLength,
            string.IsNullOrEmpty(e.Name),
            false,
            false)).ToList();
    }

    private static ArchiveTestResult TestZipFallback(string archivePath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(archivePath);
            _ = zip.Entries.Count;
            return new ArchiveTestResult(true, false, false, "ZIP central directory verified.");
        }
        catch (Exception ex)
        {
            return new ArchiveTestResult(false, false, false, ex.Message, "ZIP_READ_ERROR");
        }
    }

    private static Task<ExtractionEngineResult> ExtractZipFallbackAsync(
        string archivePath,
        string destinationDirectory,
        IProgress<ExtractionProgress>? progress,
        CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            using var zip = ZipFile.OpenRead(archivePath);
            int total = Math.Max(1, zip.Entries.Count);
            int count = 0;
            long bytes = 0;

            foreach (var entry in zip.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!PathSanitizer.TryResolveSafeEntryPath(destinationDirectory, entry.FullName, out var safePath, out var reason))
                {
                    return new ExtractionEngineResult(false, false, false, false, 2, count, bytes, reason ?? "Unsafe path detected.", "PATH_TRAVERSAL");
                }

                if (string.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(safePath);
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(safePath)!);
                    entry.ExtractToFile(safePath, overwrite: false);
                    bytes += entry.Length;
                }

                count++;
                progress?.Report(new ExtractionProgress(count * 100.0 / total, "Extracting", entry.FullName, bytes, 0, count));
            }

            return new ExtractionEngineResult(true, false, false, false, 0, count, bytes, "Extraction completed.");
        }, cancellationToken);
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunProcessAsync(
        string exe,
        IReadOnlyList<string> args,
        IProgress<ExtractionProgress>? progress,
        CancellationToken ct)
    {
        var (exitCode, stdout, stderr, _) = await RunExtractionProcessAsync(exe, args, progress, ct);
        return (exitCode, stdout, stderr);
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr, bool Cancelled)> RunExtractionProcessAsync(
        string exe,
        IReadOnlyList<string> args,
        IProgress<ExtractionProgress>? progress,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            stdout.AppendLine(e.Data);

            if (progress is not null)
            {
                var match = ProgressPercentRegex().Match(e.Data);
                if (match.Success && double.TryParse(match.Groups[1].Value, out var pct))
                {
                    progress.Report(new ExtractionProgress(Math.Clamp(pct, 0, 100), "Extracting", e.Data.Trim(), 0, 0, 0));
                }
            }
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            stderr.AppendLine(e.Data);
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(ct);
            return (process.ExitCode, stdout.ToString(), stderr.ToString(), false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Ignore kill race conditions.
            }
            return (-1, stdout.ToString(), stderr.ToString(), true);
        }
    }

    private static IReadOnlyList<ArchiveEntryInfo> ParseSltOutput(string stdout)
    {
        var entries = new List<ArchiveEntryInfo>();
        string? path = null;
        long size = 0;
        long packed = 0;
        bool isDir = false;
        bool isEncrypted = false;
        bool isSymlink = false;

        foreach (var rawLine in stdout.Split(['\r', '\n']))
        {
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                if (!string.IsNullOrEmpty(path))
                {
                    entries.Add(new ArchiveEntryInfo(path, size, packed, isDir, isEncrypted, isSymlink));
                }
                path = null;
                size = 0;
                packed = 0;
                isDir = false;
                isEncrypted = false;
                isSymlink = false;
                continue;
            }

            var idx = rawLine.IndexOf(" = ", StringComparison.Ordinal);
            if (idx <= 0) continue;

            var key = rawLine[..idx].Trim();
            var val = rawLine[(idx + 3)..].Trim();

            switch (key)
            {
                case "Path": path = val; break;
                case "Size": long.TryParse(val, out size); break;
                case "Packed Size": long.TryParse(val, out packed); break;
                case "Folder": isDir = val == "+"; break;
                case "Encrypted": isEncrypted = val == "+"; break;
                case "Symbolic Link": isSymlink = !string.IsNullOrEmpty(val); break;
            }
        }

        if (!string.IsNullOrEmpty(path))
        {
            entries.Add(new ArchiveEntryInfo(path, size, packed, isDir, isEncrypted, isSymlink));
        }

        return entries;
    }

    private static bool ContainsEncryptionError(string output) =>
        output.Contains("Enter password", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("Encrypted", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("Can't open encrypted", StringComparison.OrdinalIgnoreCase);

    private static bool ContainsMissingVolumeError(string output) =>
        output.Contains("Missing volume", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("Can't find", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("Unexpected end of archive", StringComparison.OrdinalIgnoreCase);

    private static string TranslateError(int exitCode, string rawOutput)
    {
        if (rawOutput.Contains("Wrong password", StringComparison.OrdinalIgnoreCase))
        {
            return "The password provided is incorrect.";
        }
        if (ContainsEncryptionError(rawOutput))
        {
            return "This archive is password-protected.";
        }
        if (ContainsMissingVolumeError(rawOutput))
        {
            return "A required volume or part of this multi-part archive is missing or truncated.";
        }
        if (rawOutput.Contains("Data Error", StringComparison.OrdinalIgnoreCase) ||
            rawOutput.Contains("CRC Failed", StringComparison.OrdinalIgnoreCase))
        {
            return "Archive integrity check failed (CRC / data corruption detected).";
        }
        if (rawOutput.Contains("There is not enough space", StringComparison.OrdinalIgnoreCase))
        {
            return "Insufficient disk space to complete extraction.";
        }

        return exitCode switch
        {
            1 => "Archive operation completed with non-fatal warnings.",
            2 => "Fatal archive error: the file may be corrupted or in an unsupported format.",
            7 => "Invalid archive command parameters.",
            8 => "Not enough memory to process this archive.",
            255 => "Operation was cancelled.",
            _ => "Archive engine failed to process the file. Check the diagnostic log for details."
        };
    }
}
