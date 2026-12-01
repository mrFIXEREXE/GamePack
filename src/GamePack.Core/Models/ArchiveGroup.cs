using GamePack.Core.Enums;

namespace GamePack.Core.Models;

public sealed class ArchiveGroupPart
{
    public Guid ArchiveFileId { get; set; }
    public required ArchiveFile File { get; set; }
    public int? OrderIndex { get; set; }
    public string PartLabel { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
}

public sealed class ArchiveGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string DisplayName { get; set; }
    public required string BaseName { get; set; }
    public ArchiveFormat Format { get; set; } = ArchiveFormat.Unknown;
    public List<ArchiveGroupPart> Parts { get; set; } = [];
    public DetectionConfidence DetectionConfidence { get; set; } = DetectionConfidence.Low;
    public ValidationStatus ValidationStatus { get; set; } = ValidationStatus.Unknown;
    public MissingPartStatus MissingPartStatus { get; set; } = MissingPartStatus.None;
    public List<string> MissingPartDescriptions { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public List<string> BlockingIssues { get; set; } = [];
    public int? ExpectedPartCount { get; set; }
    public long TotalArchiveBytes => Parts.Sum(p => p.File.SizeBytes);
    public long? EstimatedUncompressedBytes { get; set; }
    public bool IsEncrypted { get; set; }
    public bool IsAmbiguous { get; set; }
    public string? AmbiguityNote { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
