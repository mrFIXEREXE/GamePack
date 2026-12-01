using Microsoft.Data.Sqlite;

namespace GamePack.Infrastructure.Persistence;

public sealed class SqliteDatabaseInitializer(string databasePath)
{
    public string ConnectionString { get; } = new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        ForeignKeys = true
    }.ToString();

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var dir = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);

        const string sql = """
            PRAGMA foreign_keys = ON;
            PRAGMA journal_mode = WAL;

            CREATE TABLE IF NOT EXISTS SchemaMigrations (
                Version INTEGER PRIMARY KEY,
                AppliedAtUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS ArchiveGroups (
                Id TEXT PRIMARY KEY,
                DisplayName TEXT NOT NULL,
                BaseName TEXT NOT NULL,
                Format INTEGER NOT NULL,
                DetectionConfidence INTEGER NOT NULL,
                ValidationStatus INTEGER NOT NULL,
                MissingPartStatus INTEGER NOT NULL,
                CreatedAtUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS ArchiveFiles (
                Id TEXT PRIMARY KEY,
                FullPath TEXT NOT NULL,
                FileName TEXT NOT NULL,
                Extension TEXT NOT NULL,
                SizeBytes INTEGER NOT NULL,
                LastModifiedUtc TEXT NULL,
                DetectedFormat INTEGER NOT NULL,
                ReadabilityStatus INTEGER NOT NULL,
                ArchiveGroupId TEXT NULL,
                FOREIGN KEY (ArchiveGroupId) REFERENCES ArchiveGroups(Id) ON DELETE SET NULL
            );

            CREATE TABLE IF NOT EXISTS ArchiveGroupParts (
                ArchiveGroupId TEXT NOT NULL,
                ArchiveFileId TEXT NOT NULL,
                OrderIndex INTEGER NULL,
                PartLabel TEXT NOT NULL,
                IsPrimary INTEGER NOT NULL,
                PRIMARY KEY (ArchiveGroupId, ArchiveFileId),
                FOREIGN KEY (ArchiveGroupId) REFERENCES ArchiveGroups(Id) ON DELETE CASCADE,
                FOREIGN KEY (ArchiveFileId) REFERENCES ArchiveFiles(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS ExtractionJobs (
                Id TEXT PRIMARY KEY,
                ArchiveGroupId TEXT NOT NULL,
                DisplayName TEXT NOT NULL,
                SourceSummary TEXT NOT NULL,
                Format INTEGER NOT NULL,
                DestinationPath TEXT NOT NULL,
                TemporaryPath TEXT NULL,
                Status INTEGER NOT NULL,
                ValidationResult INTEGER NOT NULL,
                StartedAtUtc TEXT NOT NULL,
                CompletedAtUtc TEXT NULL,
                BytesProcessed INTEGER NULL,
                TotalBytes INTEGER NULL,
                FilesExtracted INTEGER NOT NULL DEFAULT 0,
                ErrorCode TEXT NULL,
                ErrorMessage TEXT NULL,
                EngineVersion TEXT NULL,
                AppVersion TEXT NOT NULL,
                WarningsJson TEXT NULL
            );

            CREATE TABLE IF NOT EXISTS LibraryEntries (
                Id TEXT PRIMARY KEY,
                DisplayName TEXT NOT NULL,
                OutputPath TEXT NOT NULL,
                ImportedAtUtc TEXT NOT NULL,
                ExtractedAtUtc TEXT NULL,
                OriginalArchiveBytes INTEGER NOT NULL,
                ExtractedBytes INTEGER NULL,
                ExtractionStatus INTEGER NOT NULL,
                SourceGroupId TEXT NOT NULL,
                Format INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS AppSettings (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS ApplicationLogs (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TimestampUtc TEXT NOT NULL,
                Level INTEGER NOT NULL,
                Category TEXT NOT NULL,
                Message TEXT NOT NULL,
                JobId TEXT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_ExtractionJobs_StartedAtUtc ON ExtractionJobs(StartedAtUtc DESC);
            CREATE INDEX IF NOT EXISTS IX_LibraryEntries_DisplayName ON LibraryEntries(DisplayName);
            CREATE INDEX IF NOT EXISTS IX_ApplicationLogs_JobId ON ApplicationLogs(JobId);
            CREATE INDEX IF NOT EXISTS IX_ApplicationLogs_TimestampUtc ON ApplicationLogs(TimestampUtc DESC);

            INSERT OR IGNORE INTO SchemaMigrations (Version, AppliedAtUtc) VALUES (1, datetime('now'));
            """;

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
