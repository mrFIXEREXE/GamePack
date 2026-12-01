using GamePack.Core.Enums;

namespace GamePack.Core.Models;

public sealed class ArchiveFile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string FullPath { get; set; }
    public required string FileName { get; set; }
    public required string Extension { get; set; }
    public long SizeBytes { get; set; }
    public DateTime? LastModifiedUtc { get; set; }
    public ArchiveFormat DetectedFormat { get; set; } = ArchiveFormat.Unknown;
    public ReadabilityStatus ReadabilityStatus { get; set; } = ReadabilityStatus.Pending;
    public ImportStatus ImportStatus { get; set; } = ImportStatus.PendingScan;
    public string? AccessError { get; set; }
    public Guid? ArchiveGroupId { get; set; }
    public int? PartNumber { get; set; }
    public bool IsPrimaryVolume { get; set; }
}
