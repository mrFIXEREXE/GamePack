namespace GamePack.Core.Enums;

public enum ArchiveFormat
{
    Unknown = 0,
    Zip = 1,
    ZipSplit = 2,
    Rar = 3,
    RarMultiVolume = 4,
    RarLegacy = 5,
    SevenZip = 6,
    SevenZipSplit = 7,
    Tar = 8,
    Gzip = 9,
    Bzip2 = 10,
    Xz = 11,
    Iso = 12
}

public enum ReadabilityStatus
{
    Pending = 0,
    Readable = 1,
    Unreadable = 2,
    NotFound = 3
}

public enum ImportStatus
{
    PendingScan = 0,
    Imported = 1,
    Unsupported = 2,
    Unreadable = 3,
    Duplicate = 4
}

public enum DetectionConfidence
{
    Low = 0,
    Medium = 1,
    High = 2
}

public enum ValidationStatus
{
    Unknown = 0,
    Ready = 1,
    Warning = 2,
    Blocked = 3
}

public enum MissingPartStatus
{
    None = 0,
    MissingConfirmed = 1,
    MissingSuspected = 2,
    Unknown = 3
}

public enum JobStatus
{
    Pending = 0,
    Scanning = 1,
    Validating = 2,
    Ready = 3,
    Extracting = 4,
    Completed = 5,
    CompletedWithWarnings = 6,
    Failed = 7,
    Cancelled = 8,
    Interrupted = 9
}

public enum ConflictPolicy
{
    CreateNewFolder = 0,
    SkipExisting = 1,
    PromptUser = 2
}

public enum PartialFilesPolicy
{
    PromptUser = 0,
    DeleteAutomatically = 1,
    KeepForReview = 2
}

public enum AppThemeMode
{
    Dark = 0,
    Light = 1,
    System = 2
}

public enum CardDensity
{
    Comfortable = 0,
    Compact = 1
}

public enum AppLogLevel
{
    Info = 0,
    Warning = 1,
    Error = 2
}
