using GamePack.Core.Enums;
using GamePack.Core.Models;
using GamePack.Core.Parsing;

namespace GamePack.Application.Services;

public sealed class ArchiveScannerService
{
    public List<ArchiveGroup> GroupFiles(IEnumerable<ArchiveFile> importedFiles)
    {
        var eligible = importedFiles
            .Where(f => f.ImportStatus == ImportStatus.Imported && f.DetectedFormat != ArchiveFormat.Unknown)
            .ToList();

        var buckets = new Dictionary<string, List<(ArchiveFile File, ParsedArchiveName Parsed)>>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in eligible)
        {
            var parsed = ArchiveNameParser.Parse(file.FileName);
            var directory = Path.GetDirectoryName(file.FullPath) ?? string.Empty;
            var family = GetFormatFamily(parsed.Format);
            var key = $"{directory}|{family}|{parsed.NormalizedBaseName}";

            if (!buckets.TryGetValue(key, out var list))
            {
                list = [];
                buckets[key] = list;
            }

            list.Add((file, parsed));
        }

        var groups = new List<ArchiveGroup>();
        foreach (var (_, items) in buckets)
        {
            groups.Add(BuildGroup(items));
        }

        return groups.OrderBy(g => g.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public void MoveFileToGroup(ArchiveFile file, ArchiveGroup targetGroup, IList<ArchiveGroup> allGroups)
    {
        foreach (var group in allGroups.ToList())
        {
            var removed = group.Parts.RemoveAll(p => p.ArchiveFileId == file.Id);
            if (removed > 0)
            {
                if (group.Parts.Count == 0 && group.Id != targetGroup.Id)
                {
                    allGroups.Remove(group);
                }
                else
                {
                    ReevaluateGroup(group);
                }
            }
        }

        var parsed = ArchiveNameParser.Parse(file.FileName);
        file.ArchiveGroupId = targetGroup.Id;
        targetGroup.Parts.Add(new ArchiveGroupPart
        {
            ArchiveFileId = file.Id,
            File = file,
            OrderIndex = parsed.PartNumber,
            PartLabel = parsed.PartLabel,
            IsPrimary = parsed.IsPrimaryVolume
        });

        ReevaluateGroup(targetGroup);
    }

    public ArchiveGroup SplitFileToNewGroup(ArchiveFile file, IList<ArchiveGroup> allGroups)
    {
        foreach (var group in allGroups.ToList())
        {
            var removed = group.Parts.RemoveAll(p => p.ArchiveFileId == file.Id);
            if (removed > 0)
            {
                if (group.Parts.Count == 0)
                {
                    allGroups.Remove(group);
                }
                else
                {
                    ReevaluateGroup(group);
                }
            }
        }

        var parsed = ArchiveNameParser.Parse(file.FileName);
        var newGroup = BuildGroup([(file, parsed)]);
        allGroups.Add(newGroup);
        return newGroup;
    }

    private static ArchiveGroup BuildGroup(List<(ArchiveFile File, ParsedArchiveName Parsed)> items)
    {
        var first = items[0].Parsed;
        var groupId = Guid.NewGuid();

        var group = new ArchiveGroup
        {
            Id = groupId,
            DisplayName = first.DisplayName,
            BaseName = first.NormalizedBaseName,
            Format = ResolveGroupFormat(items),
            Parts = items.Select(i =>
            {
                i.File.ArchiveGroupId = groupId;
                return new ArchiveGroupPart
                {
                    ArchiveFileId = i.File.Id,
                    File = i.File,
                    OrderIndex = i.Parsed.PartNumber,
                    PartLabel = i.Parsed.PartLabel,
                    IsPrimary = i.Parsed.IsPrimaryVolume
                };
            }).ToList()
        };

        ReevaluateGroup(group);
        return group;
    }

    public static void ReevaluateGroup(ArchiveGroup group)
    {
        group.Warnings.Clear();
        group.BlockingIssues.Clear();
        group.MissingPartDescriptions.Clear();
        group.IsAmbiguous = false;
        group.AmbiguityNote = null;
        group.MissingPartStatus = MissingPartStatus.None;

        var parsedParts = group.Parts
            .Select(p => (Part: p, Parsed: ArchiveNameParser.Parse(p.File.FileName)))
            .ToList();

        group.Format = ResolveGroupFormat(parsedParts.Select(x => (x.Part.File, x.Parsed)).ToList());

        // Order parts logically: primary or lowest part number first
        group.Parts = group.Parts
            .OrderBy(p => p.OrderIndex ?? int.MaxValue)
            .ThenBy(p => p.File.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Check for duplicate part numbers
        var duplicateNumbers = group.Parts
            .Where(p => p.OrderIndex.HasValue)
            .GroupBy(p => p.OrderIndex!.Value)
            .Where(g => g.Count() > 1)
            .ToList();

        if (duplicateNumbers.Count > 0)
        {
            group.IsAmbiguous = true;
            group.AmbiguityNote = $"Duplicate part numbers detected: {string.Join(", ", duplicateNumbers.Select(d => d.Key))}.";
            group.Warnings.Add(group.AmbiguityNote);
            group.DetectionConfidence = DetectionConfidence.Low;
        }

        switch (group.Format)
        {
            case ArchiveFormat.ZipSplit:
                EvaluateZipSplit(group, parsedParts);
                break;
            case ArchiveFormat.RarMultiVolume:
                EvaluateRarMultiVolume(group, parsedParts);
                break;
            case ArchiveFormat.RarLegacy:
                EvaluateRarLegacy(group, parsedParts);
                break;
            case ArchiveFormat.SevenZipSplit:
                EvaluateSevenZipSplit(group, parsedParts);
                break;
            default:
                if (group.Parts.Count == 1)
                {
                    group.DetectionConfidence = DetectionConfidence.High;
                    group.ExpectedPartCount = 1;
                }
                else
                {
                    group.IsAmbiguous = true;
                    group.AmbiguityNote = "Multiple single-archive files share the same base name. Verify whether they should be separated.";
                    group.Warnings.Add(group.AmbiguityNote);
                    group.DetectionConfidence = DetectionConfidence.Low;
                }
                break;
        }
    }

    private static void EvaluateZipSplit(ArchiveGroup group, List<(ArchiveGroupPart Part, ParsedArchiveName Parsed)> items)
    {
        bool hasMainZip = items.Any(x => x.Part.File.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase));
        bool hasNumeric001 = items.Any(x => x.Part.File.FileName.EndsWith(".zip.001", StringComparison.OrdinalIgnoreCase));
        var partNums = items.Where(x => x.Parsed.PartNumber.HasValue).Select(x => x.Parsed.PartNumber!.Value).Distinct().OrderBy(n => n).ToList();

        if (!hasMainZip && !hasNumeric001)
        {
            group.MissingPartStatus = MissingPartStatus.MissingConfirmed;
            group.MissingPartDescriptions.Add("Main .zip central directory file is missing.");
            group.BlockingIssues.Add("Split ZIP archives require the main .zip file alongside .z01/.z02 parts.");
        }

        CheckSequenceGaps(group, partNums, expectedStart: 1, labelPrefix: hasNumeric001 ? "Volume " : ".z", padWidth: hasNumeric001 ? 3 : 2);

        if (group.MissingPartStatus == MissingPartStatus.None && !group.IsAmbiguous)
        {
            group.DetectionConfidence = DetectionConfidence.High;
        }
        else if (group.MissingPartStatus == MissingPartStatus.MissingConfirmed)
        {
            group.DetectionConfidence = DetectionConfidence.Medium;
        }
    }

    private static void EvaluateRarMultiVolume(ArchiveGroup group, List<(ArchiveGroupPart Part, ParsedArchiveName Parsed)> items)
    {
        var partNums = items.Where(x => x.Parsed.PartNumber.HasValue).Select(x => x.Parsed.PartNumber!.Value).Distinct().OrderBy(n => n).ToList();
        if (partNums.Count == 0)
        {
            return;
        }

        if (partNums[0] != 1)
        {
            group.MissingPartStatus = MissingPartStatus.MissingConfirmed;
            group.MissingPartDescriptions.Add("Part 1 (.part1.rar / .part01.rar) is missing.");
            group.BlockingIssues.Add("Cannot start extraction without Part 1.");
        }

        CheckSequenceGaps(group, partNums, expectedStart: 1, labelPrefix: "Part ", padWidth: 1);

        if (partNums.Count == 1 && partNums[0] == 1)
        {
            group.MissingPartStatus = MissingPartStatus.MissingSuspected;
            group.MissingPartDescriptions.Add("Only Part 1 was imported. Additional parts (Part 2+) may be required.");
            group.Warnings.Add("Only Part 1 was found; run Archive Test to confirm whether additional parts are needed.");
            group.DetectionConfidence = DetectionConfidence.Medium;
        }
        else if (group.MissingPartStatus == MissingPartStatus.None && !group.IsAmbiguous)
        {
            group.DetectionConfidence = DetectionConfidence.High;
        }
        else
        {
            group.DetectionConfidence = DetectionConfidence.Medium;
        }
    }

    private static void EvaluateRarLegacy(ArchiveGroup group, List<(ArchiveGroupPart Part, ParsedArchiveName Parsed)> items)
    {
        bool hasMainRar = items.Any(x => x.Part.File.Extension.Equals(".rar", StringComparison.OrdinalIgnoreCase));
        var partNums = items.Where(x => x.Parsed.PartNumber.HasValue).Select(x => x.Parsed.PartNumber!.Value).Distinct().OrderBy(n => n).ToList();

        if (!hasMainRar)
        {
            group.MissingPartStatus = MissingPartStatus.MissingConfirmed;
            group.MissingPartDescriptions.Add("Main .rar volume is missing.");
            group.BlockingIssues.Add("Legacy RAR multi-volume archives require the main .rar file.");
        }

        CheckSequenceGaps(group, partNums, expectedStart: 1, labelPrefix: "Volume #", padWidth: 1);
        group.DetectionConfidence = group.MissingPartStatus == MissingPartStatus.None && !group.IsAmbiguous
            ? DetectionConfidence.High
            : DetectionConfidence.Medium;
    }

    private static void EvaluateSevenZipSplit(ArchiveGroup group, List<(ArchiveGroupPart Part, ParsedArchiveName Parsed)> items)
    {
        var partNums = items.Where(x => x.Parsed.PartNumber.HasValue).Select(x => x.Parsed.PartNumber!.Value).Distinct().OrderBy(n => n).ToList();
        if (partNums.Count == 0)
        {
            return;
        }

        if (partNums[0] != 1)
        {
            group.MissingPartStatus = MissingPartStatus.MissingConfirmed;
            group.MissingPartDescriptions.Add("First volume (.7z.001) is missing.");
            group.BlockingIssues.Add("Split 7-Zip archives require the .7z.001 starting volume.");
        }

        CheckSequenceGaps(group, partNums, expectedStart: 1, labelPrefix: ".7z.", padWidth: 3);

        if (partNums.Count == 1 && partNums[0] == 1)
        {
            group.MissingPartStatus = MissingPartStatus.MissingSuspected;
            group.MissingPartDescriptions.Add("Only .7z.001 was imported. Additional .7z.002+ volumes may be required.");
            group.Warnings.Add("Only .7z.001 was found; run Archive Test to verify if more volumes are required.");
            group.DetectionConfidence = DetectionConfidence.Medium;
        }
        else if (group.MissingPartStatus == MissingPartStatus.None && !group.IsAmbiguous)
        {
            group.DetectionConfidence = DetectionConfidence.High;
        }
        else
        {
            group.DetectionConfidence = DetectionConfidence.Medium;
        }
    }

    private static void CheckSequenceGaps(ArchiveGroup group, List<int> sortedNumbers, int expectedStart, string labelPrefix, int padWidth)
    {
        if (sortedNumbers.Count == 0)
        {
            return;
        }

        int max = sortedNumbers[^1];
        group.ExpectedPartCount = max;

        var present = sortedNumbers.ToHashSet();
        for (int i = expectedStart; i <= max; i++)
        {
            if (!present.Contains(i))
            {
                group.MissingPartStatus = MissingPartStatus.MissingConfirmed;
                var label = padWidth > 1 ? $"{labelPrefix}{i.ToString($"D{padWidth}")}" : $"{labelPrefix}{i}";
                var msg = $"Missing expected part: {label}.";
                if (!group.MissingPartDescriptions.Contains(msg))
                {
                    group.MissingPartDescriptions.Add(msg);
                }
                if (!group.BlockingIssues.Contains(msg))
                {
                    group.BlockingIssues.Add(msg);
                }
            }
        }
    }

    private static ArchiveFormat ResolveGroupFormat(List<(ArchiveFile File, ParsedArchiveName Parsed)> items)
    {
        if (items.Any(x => x.Parsed.Format == ArchiveFormat.ZipSplit))
        {
            return ArchiveFormat.ZipSplit;
        }
        if (items.Any(x => x.Parsed.Format == ArchiveFormat.RarMultiVolume))
        {
            return ArchiveFormat.RarMultiVolume;
        }
        if (items.Any(x => x.Parsed.Format == ArchiveFormat.RarLegacy))
        {
            return ArchiveFormat.RarLegacy;
        }
        if (items.Any(x => x.Parsed.Format == ArchiveFormat.SevenZipSplit))
        {
            return ArchiveFormat.SevenZipSplit;
        }

        return items[0].Parsed.Format;
    }

    private static string GetFormatFamily(ArchiveFormat format)
    {
        return format switch
        {
            ArchiveFormat.Zip or ArchiveFormat.ZipSplit => "ZIP",
            ArchiveFormat.Rar or ArchiveFormat.RarLegacy => "RAR_LEGACY",
            ArchiveFormat.RarMultiVolume => "RAR_PART",
            ArchiveFormat.SevenZip or ArchiveFormat.SevenZipSplit => "7Z",
            _ => format.ToString().ToUpperInvariant()
        };
    }
}
