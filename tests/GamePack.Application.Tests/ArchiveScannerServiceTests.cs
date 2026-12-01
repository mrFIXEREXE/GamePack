using GamePack.Application.Services;
using GamePack.Core.Enums;
using GamePack.Core.Models;

namespace GamePack.Application.Tests;

public class ArchiveScannerServiceTests
{
    private static ArchiveFile MakeFile(string dir, string name, ArchiveFormat fmt, int? partNum, bool primary) => new()
    {
        FullPath = Path.Combine(dir, name),
        FileName = name,
        Extension = Path.GetExtension(name),
        SizeBytes = 1024,
        DetectedFormat = fmt,
        ImportStatus = ImportStatus.Imported,
        ReadabilityStatus = ReadabilityStatus.Readable,
        PartNumber = partNum,
        IsPrimaryVolume = primary
    };

    [Fact]
    public void GroupFiles_GroupsMultiPartRarAndDetectsGap()
    {
        var scanner = new ArchiveScannerService();
        var files = new[]
        {
            MakeFile(@"C:\Downloads", "CyberGame.part1.rar", ArchiveFormat.RarMultiVolume, 1, true),
            MakeFile(@"C:\Downloads", "CyberGame.part3.rar", ArchiveFormat.RarMultiVolume, 3, false)
        };

        var groups = scanner.GroupFiles(files);

        Assert.Single(groups);
        var group = groups[0];
        Assert.Equal(ArchiveFormat.RarMultiVolume, group.Format);
        Assert.Equal(MissingPartStatus.MissingConfirmed, group.MissingPartStatus);
        Assert.Contains(group.BlockingIssues, msg => msg.Contains("Part 2"));
    }

    [Fact]
    public void GroupFiles_DetectsMissingMainZipForSplitZip()
    {
        var scanner = new ArchiveScannerService();
        var files = new[]
        {
            MakeFile(@"C:\Downloads", "IndieGame.z01", ArchiveFormat.ZipSplit, 1, false),
            MakeFile(@"C:\Downloads", "IndieGame.z02", ArchiveFormat.ZipSplit, 2, false)
        };

        var groups = scanner.GroupFiles(files);

        Assert.Single(groups);
        Assert.Equal(MissingPartStatus.MissingConfirmed, groups[0].MissingPartStatus);
        Assert.NotEmpty(groups[0].BlockingIssues);
    }

    [Fact]
    public void GroupFiles_MarksSinglePart1RarAsMissingSuspected()
    {
        var scanner = new ArchiveScannerService();
        var files = new[]
        {
            MakeFile(@"C:\Downloads", "Quest.part1.rar", ArchiveFormat.RarMultiVolume, 1, true)
        };

        var groups = scanner.GroupFiles(files);

        Assert.Single(groups);
        Assert.Equal(MissingPartStatus.MissingSuspected, groups[0].MissingPartStatus);
        Assert.Equal(DetectionConfidence.Medium, groups[0].DetectionConfidence);
    }

    [Fact]
    public void SplitFileToNewGroup_SeparatesPartIntoOwnGroup()
    {
        var scanner = new ArchiveScannerService();
        var f1 = MakeFile(@"C:\Downloads", "Game.part1.rar", ArchiveFormat.RarMultiVolume, 1, true);
        var f2 = MakeFile(@"C:\Downloads", "Game.part2.rar", ArchiveFormat.RarMultiVolume, 2, false);

        var groups = scanner.GroupFiles([f1, f2]);
        Assert.Single(groups);

        var newGroup = scanner.SplitFileToNewGroup(f2, groups);
        Assert.Equal(2, groups.Count);
        Assert.Single(newGroup.Parts);
        Assert.Equal(f2.Id, newGroup.Parts[0].ArchiveFileId);
    }
}
