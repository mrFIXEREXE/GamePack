using System.Text.RegularExpressions;
using GamePack.Core.Enums;

namespace GamePack.Core.Parsing;

public sealed record ParsedArchiveName(
    bool IsSupported,
    ArchiveFormat Format,
    string NormalizedBaseName,
    string DisplayName,
    int? PartNumber,
    bool IsPrimaryVolume,
    string PartLabel,
    bool IsMultiPartPattern);

public static partial class ArchiveNameParser
{
    [GeneratedRegex(@"^(?<base>.+?)\.part(?<num>\d+)\.rar$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex RarPartRegex();

    [GeneratedRegex(@"^(?<base>.+?)\.r(?<num>\d{2,3})$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex RarLegacyRegex();

    [GeneratedRegex(@"^(?<base>.+?)\.z(?<num>\d{2,3})$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ZipSplitRegex();

    [GeneratedRegex(@"^(?<base>.+?)\.7z\.(?<num>\d{3,4})$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SevenZipSplitRegex();

    [GeneratedRegex(@"^(?<base>.+?)\.zip\.(?<num>\d{3,4})$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ZipNumericSplitRegex();

    [GeneratedRegex(@"^(?<base>.+?)\.(?<compound>tar\.gz|tar\.bz2|tar\.xz)$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex CompoundTarRegex();

    public static ParsedArchiveName Parse(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return new ParsedArchiveName(false, ArchiveFormat.Unknown, string.Empty, string.Empty, null, false, string.Empty, false);
        }

        var name = Path.GetFileName(fileName.Trim());

        var rarPartMatch = RarPartRegex().Match(name);
        if (rarPartMatch.Success && int.TryParse(rarPartMatch.Groups["num"].Value, out var rarPartNum))
        {
            var baseName = rarPartMatch.Groups["base"].Value;
            return new ParsedArchiveName(
                true,
                ArchiveFormat.RarMultiVolume,
                NormalizeKey(baseName),
                CleanDisplayName(baseName),
                rarPartNum,
                rarPartNum == 1,
                $"Part {rarPartNum}",
                true);
        }

        var sevenZipSplitMatch = SevenZipSplitRegex().Match(name);
        if (sevenZipSplitMatch.Success && int.TryParse(sevenZipSplitMatch.Groups["num"].Value, out var szPartNum))
        {
            var baseName = sevenZipSplitMatch.Groups["base"].Value;
            return new ParsedArchiveName(
                true,
                ArchiveFormat.SevenZipSplit,
                NormalizeKey(baseName),
                CleanDisplayName(baseName),
                szPartNum,
                szPartNum == 1,
                $"Volume {szPartNum:D3}",
                true);
        }

        var zipNumericSplitMatch = ZipNumericSplitRegex().Match(name);
        if (zipNumericSplitMatch.Success && int.TryParse(zipNumericSplitMatch.Groups["num"].Value, out var zipNumPart))
        {
            var baseName = zipNumericSplitMatch.Groups["base"].Value;
            return new ParsedArchiveName(
                true,
                ArchiveFormat.ZipSplit,
                NormalizeKey(baseName),
                CleanDisplayName(baseName),
                zipNumPart,
                zipNumPart == 1,
                $"Volume {zipNumPart:D3}",
                true);
        }

        var rarLegacyMatch = RarLegacyRegex().Match(name);
        if (rarLegacyMatch.Success && int.TryParse(rarLegacyMatch.Groups["num"].Value, out var rarLegacyNum))
        {
            var baseName = rarLegacyMatch.Groups["base"].Value;
            // .r00 is index 2 when paired with .rar (index 1)
            return new ParsedArchiveName(
                true,
                ArchiveFormat.RarLegacy,
                NormalizeKey(baseName),
                CleanDisplayName(baseName),
                rarLegacyNum + 2,
                false,
                $".r{rarLegacyNum:D2}",
                true);
        }

        var zipSplitMatch = ZipSplitRegex().Match(name);
        if (zipSplitMatch.Success && int.TryParse(zipSplitMatch.Groups["num"].Value, out var zNum))
        {
            var baseName = zipSplitMatch.Groups["base"].Value;
            return new ParsedArchiveName(
                true,
                ArchiveFormat.ZipSplit,
                NormalizeKey(baseName),
                CleanDisplayName(baseName),
                zNum,
                false,
                $".z{zNum:D2}",
                true);
        }

        var compoundTarMatch = CompoundTarRegex().Match(name);
        if (compoundTarMatch.Success)
        {
            var baseName = compoundTarMatch.Groups["base"].Value;
            var compoundExt = compoundTarMatch.Groups["compound"].Value.ToLowerInvariant();
            var format = compoundExt switch
            {
                "tar.gz" => ArchiveFormat.Gzip,
                "tar.bz2" => ArchiveFormat.Bzip2,
                "tar.xz" => ArchiveFormat.Xz,
                _ => ArchiveFormat.Tar
            };
            return new ParsedArchiveName(true, format, NormalizeKey(baseName), CleanDisplayName(baseName), null, true, "Single Archive", false);
        }

        var ext = Path.GetExtension(name).ToLowerInvariant();
        var stem = Path.GetFileNameWithoutExtension(name);

        return ext switch
        {
            ".zip" => new ParsedArchiveName(true, ArchiveFormat.Zip, NormalizeKey(stem), CleanDisplayName(stem), null, true, "Main / Single", false),
            ".rar" => new ParsedArchiveName(true, ArchiveFormat.Rar, NormalizeKey(stem), CleanDisplayName(stem), 1, true, "Main / Single", false),
            ".7z" => new ParsedArchiveName(true, ArchiveFormat.SevenZip, NormalizeKey(stem), CleanDisplayName(stem), null, true, "Single Archive", false),
            ".tar" => new ParsedArchiveName(true, ArchiveFormat.Tar, NormalizeKey(stem), CleanDisplayName(stem), null, true, "Single Archive", false),
            ".gz" or ".tgz" => new ParsedArchiveName(true, ArchiveFormat.Gzip, NormalizeKey(stem), CleanDisplayName(stem), null, true, "Single Archive", false),
            ".bz2" or ".tbz2" => new ParsedArchiveName(true, ArchiveFormat.Bzip2, NormalizeKey(stem), CleanDisplayName(stem), null, true, "Single Archive", false),
            ".xz" or ".txz" => new ParsedArchiveName(true, ArchiveFormat.Xz, NormalizeKey(stem), CleanDisplayName(stem), null, true, "Single Archive", false),
            ".iso" => new ParsedArchiveName(true, ArchiveFormat.Iso, NormalizeKey(stem), CleanDisplayName(stem), null, true, "Disc Image", false),
            _ => new ParsedArchiveName(false, ArchiveFormat.Unknown, NormalizeKey(stem), CleanDisplayName(stem), null, false, "Unsupported", false)
        };
    }

    public static string NormalizeKey(string baseName)
    {
        return baseName.Trim().ToLowerInvariant();
    }

    public static string CleanDisplayName(string baseName)
    {
        return string.IsNullOrWhiteSpace(baseName)
            ? "Unnamed Archive"
            : baseName.Replace('_', ' ').Trim();
    }
}
