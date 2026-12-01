using GamePack.Core.Enums;
using GamePack.Core.Parsing;

namespace GamePack.Core.Tests;

public class ArchiveNameParserTests
{
    [Theory]
    [InlineData("MyGame.zip", ArchiveFormat.Zip, "mygame", null, true)]
    [InlineData("MyGame.z01", ArchiveFormat.ZipSplit, "mygame", 1, false)]
    [InlineData("MyGame.part1.rar", ArchiveFormat.RarMultiVolume, "mygame", 1, true)]
    [InlineData("MyGame.part02.rar", ArchiveFormat.RarMultiVolume, "mygame", 2, false)]
    [InlineData("MyGame.rar", ArchiveFormat.Rar, "mygame", 1, true)]
    [InlineData("MyGame.r00", ArchiveFormat.RarLegacy, "mygame", 2, false)]
    [InlineData("MyGame.7z", ArchiveFormat.SevenZip, "mygame", null, true)]
    [InlineData("MyGame.7z.001", ArchiveFormat.SevenZipSplit, "mygame", 1, true)]
    [InlineData("MyGame.7z.002", ArchiveFormat.SevenZipSplit, "mygame", 2, false)]
    [InlineData("MyGame.tar", ArchiveFormat.Tar, "mygame", null, true)]
    [InlineData("MyGame.tar.gz", ArchiveFormat.Gzip, "mygame", null, true)]
    [InlineData("MyGame.tar.bz2", ArchiveFormat.Bzip2, "mygame", null, true)]
    [InlineData("MyGame.tar.xz", ArchiveFormat.Xz, "mygame", null, true)]
    [InlineData("MyGame.iso", ArchiveFormat.Iso, "mygame", null, true)]
    public void Parse_RecognizesSupportedArchivePatterns(
        string fileName,
        ArchiveFormat expectedFormat,
        string expectedBase,
        int? expectedPart,
        bool expectedPrimary)
    {
        var parsed = ArchiveNameParser.Parse(fileName);

        Assert.True(parsed.IsSupported);
        Assert.Equal(expectedFormat, parsed.Format);
        Assert.Equal(expectedBase, parsed.NormalizedBaseName);
        Assert.Equal(expectedPart, parsed.PartNumber);
        Assert.Equal(expectedPrimary, parsed.IsPrimaryVolume);
    }

    [Theory]
    [InlineData("readme.txt")]
    [InlineData("setup.exe")]
    [InlineData("cover.png")]
    public void Parse_MarksUnsupportedExtensions(string fileName)
    {
        var parsed = ArchiveNameParser.Parse(fileName);
        Assert.False(parsed.IsSupported);
        Assert.Equal(ArchiveFormat.Unknown, parsed.Format);
    }
}
