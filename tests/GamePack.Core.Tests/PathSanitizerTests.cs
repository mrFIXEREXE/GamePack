using GamePack.Core.Security;

namespace GamePack.Core.Tests;

public class PathSanitizerTests
{
    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("nul", "_nul")]
    [InlineData("Game: Part <1>?", "Game_ Part _1__")]
    [InlineData("  MyGame... ", "MyGame")]
    [InlineData("", "GameArchive")]
    public void SanitizeFolderName_HandlesInvalidAndReservedNames(string input, string expected)
    {
        var result = PathSanitizer.SanitizeFolderName(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData(@"..\..\Windows\System32\cmd.exe")]
    [InlineData(@"C:\Temp\evil.exe")]
    [InlineData(@"\\server\share\payload.dll")]
    public void TryResolveSafeEntryPath_RejectsTraversalAndRootedPaths(string maliciousEntry)
    {
        var root = Path.Combine(Path.GetTempPath(), "GamePackSafeRoot");
        var ok = PathSanitizer.TryResolveSafeEntryPath(root, maliciousEntry, out _, out var reason);

        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Fact]
    public void TryResolveSafeEntryPath_AllowsValidRelativePaths()
    {
        var root = Path.Combine(Path.GetTempPath(), "GamePackSafeRoot");
        var ok = PathSanitizer.TryResolveSafeEntryPath(root, "bin/win64/game.exe", out var resolved, out var reason);

        Assert.True(ok);
        Assert.Null(reason);
        Assert.StartsWith(Path.GetFullPath(root), resolved, StringComparison.OrdinalIgnoreCase);
    }
}
