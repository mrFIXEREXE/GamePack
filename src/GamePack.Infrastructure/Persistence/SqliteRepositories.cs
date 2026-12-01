using System.Globalization;
using System.Text.Json;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;
using Microsoft.Data.Sqlite;

namespace GamePack.Infrastructure.Persistence;

public sealed class SqliteGameLibraryRepository(SqliteDatabaseInitializer db) : IGameLibraryRepository
{
    public async Task<IReadOnlyList<LibraryEntry>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, DisplayName, OutputPath, ImportedAtUtc, ExtractedAtUtc,
                   OriginalArchiveBytes, ExtractedBytes, ExtractionStatus, SourceGroupId, Format
            FROM LibraryEntries
            ORDER BY COALESCE(ExtractedAtUtc, ImportedAtUtc) DESC;
            """;

        var list = new List<LibraryEntry>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(ReadEntry(reader));
        }

        return list;
    }

    public async Task<LibraryEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, DisplayName, OutputPath, ImportedAtUtc, ExtractedAtUtc,
                   OriginalArchiveBytes, ExtractedBytes, ExtractionStatus, SourceGroupId, Format
            FROM LibraryEntries WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadEntry(reader) : null;
    }

    public async Task UpsertAsync(LibraryEntry entry, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO LibraryEntries (
                Id, DisplayName, OutputPath, ImportedAtUtc, ExtractedAtUtc,
                OriginalArchiveBytes, ExtractedBytes, ExtractionStatus, SourceGroupId, Format
            ) VALUES (
                $id, $name, $path, $imp, $ext, $orig, $extr, $status, $src, $fmt
            )
            ON CONFLICT(Id) DO UPDATE SET
                DisplayName = excluded.DisplayName,
                OutputPath = excluded.OutputPath,
                ExtractedAtUtc = excluded.ExtractedAtUtc,
                OriginalArchiveBytes = excluded.OriginalArchiveBytes,
                ExtractedBytes = excluded.ExtractedBytes,
                ExtractionStatus = excluded.ExtractionStatus,
                Format = excluded.Format;
            """;
        cmd.Parameters.AddWithValue("$id", entry.Id.ToString());
        cmd.Parameters.AddWithValue("$name", entry.DisplayName);
        cmd.Parameters.AddWithValue("$path", entry.OutputPath);
        cmd.Parameters.AddWithValue("$imp", entry.ImportedAtUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$ext", (object?)entry.ExtractedAtUtc?.ToString("O") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$orig", entry.OriginalArchiveBytes);
        cmd.Parameters.AddWithValue("$extr", (object?)entry.ExtractedBytes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$status", (int)entry.ExtractionStatus);
        cmd.Parameters.AddWithValue("$src", entry.SourceGroupId.ToString());
        cmd.Parameters.AddWithValue("$fmt", (int)entry.Format);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task UpdateDisplayNameAsync(Guid id, string newDisplayName, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE LibraryEntries SET DisplayName = $name WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$name", newDisplayName);
        cmd.Parameters.AddWithValue("$id", id.ToString());
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM LibraryEntries WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static LibraryEntry ReadEntry(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(0)),
        DisplayName = r.GetString(1),
        OutputPath = r.GetString(2),
        ImportedAtUtc = DateTime.Parse(r.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        ExtractedAtUtc = r.IsDBNull(4) ? null : DateTime.Parse(r.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        OriginalArchiveBytes = r.GetInt64(5),
        ExtractedBytes = r.IsDBNull(6) ? null : r.GetInt64(6),
        ExtractionStatus = (JobStatus)r.GetInt32(7),
        SourceGroupId = Guid.Parse(r.GetString(8)),
        Format = (ArchiveFormat)r.GetInt32(9)
    };
}

public sealed class SqliteExtractionJobRepository(SqliteDatabaseInitializer db) : IExtractionJobRepository
{
    public async Task<IReadOnlyList<ExtractionJob>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, ArchiveGroupId, DisplayName, SourceSummary, Format, DestinationPath, TemporaryPath,
                   Status, ValidationResult, StartedAtUtc, CompletedAtUtc, BytesProcessed, TotalBytes,
                   FilesExtracted, ErrorCode, ErrorMessage, EngineVersion, AppVersion, WarningsJson
            FROM ExtractionJobs
            ORDER BY StartedAtUtc DESC;
            """;

        var list = new List<ExtractionJob>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(ReadJob(reader));
        }
        return list;
    }

    public async Task<ExtractionJob?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, ArchiveGroupId, DisplayName, SourceSummary, Format, DestinationPath, TemporaryPath,
                   Status, ValidationResult, StartedAtUtc, CompletedAtUtc, BytesProcessed, TotalBytes,
                   FilesExtracted, ErrorCode, ErrorMessage, EngineVersion, AppVersion, WarningsJson
            FROM ExtractionJobs WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadJob(reader) : null;
    }

    public async Task UpsertAsync(ExtractionJob job, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO ExtractionJobs (
                Id, ArchiveGroupId, DisplayName, SourceSummary, Format, DestinationPath, TemporaryPath,
                Status, ValidationResult, StartedAtUtc, CompletedAtUtc, BytesProcessed, TotalBytes,
                FilesExtracted, ErrorCode, ErrorMessage, EngineVersion, AppVersion, WarningsJson
            ) VALUES (
                $id, $gid, $name, $src, $fmt, $dest, $temp,
                $status, $val, $start, $comp, $bytes, $total,
                $files, $ecode, $emsg, $eng, $app, $warn
            )
            ON CONFLICT(Id) DO UPDATE SET
                DestinationPath = excluded.DestinationPath,
                TemporaryPath = excluded.TemporaryPath,
                Status = excluded.Status,
                ValidationResult = excluded.ValidationResult,
                CompletedAtUtc = excluded.CompletedAtUtc,
                BytesProcessed = excluded.BytesProcessed,
                TotalBytes = excluded.TotalBytes,
                FilesExtracted = excluded.FilesExtracted,
                ErrorCode = excluded.ErrorCode,
                ErrorMessage = excluded.ErrorMessage,
                EngineVersion = excluded.EngineVersion,
                WarningsJson = excluded.WarningsJson;
            """;

        cmd.Parameters.AddWithValue("$id", job.Id.ToString());
        cmd.Parameters.AddWithValue("$gid", job.ArchiveGroupId.ToString());
        cmd.Parameters.AddWithValue("$name", job.DisplayName);
        cmd.Parameters.AddWithValue("$src", job.SourceSummary);
        cmd.Parameters.AddWithValue("$fmt", (int)job.Format);
        cmd.Parameters.AddWithValue("$dest", job.DestinationPath);
        cmd.Parameters.AddWithValue("$temp", (object?)job.TemporaryPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$status", (int)job.Status);
        cmd.Parameters.AddWithValue("$val", (int)job.ValidationResult);
        cmd.Parameters.AddWithValue("$start", job.StartedAtUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$comp", (object?)job.CompletedAtUtc?.ToString("O") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$bytes", (object?)job.BytesProcessed ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$total", (object?)job.TotalBytes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$files", job.FilesExtracted);
        cmd.Parameters.AddWithValue("$ecode", (object?)job.ErrorCode ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$emsg", (object?)job.ErrorMessage ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$eng", (object?)job.EngineVersion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$app", job.AppVersion);
        cmd.Parameters.AddWithValue("$warn", JsonSerializer.Serialize(job.Warnings));

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> MarkInProgressJobsAsInterruptedAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE ExtractionJobs
            SET Status = $interrupted,
                CompletedAtUtc = $now,
                ErrorCode = COALESCE(ErrorCode, 'INTERRUPTED'),
                ErrorMessage = COALESCE(ErrorMessage, 'Application closed while this operation was in progress.')
            WHERE Status IN ($scanning, $validating, $extracting);
            """;
        cmd.Parameters.AddWithValue("$interrupted", (int)JobStatus.Interrupted);
        cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$scanning", (int)JobStatus.Scanning);
        cmd.Parameters.AddWithValue("$validating", (int)JobStatus.Validating);
        cmd.Parameters.AddWithValue("$extracting", (int)JobStatus.Extracting);

        return await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static ExtractionJob ReadJob(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(0)),
        ArchiveGroupId = Guid.Parse(r.GetString(1)),
        DisplayName = r.GetString(2),
        SourceSummary = r.GetString(3),
        Format = (ArchiveFormat)r.GetInt32(4),
        DestinationPath = r.GetString(5),
        TemporaryPath = r.IsDBNull(6) ? null : r.GetString(6),
        Status = (JobStatus)r.GetInt32(7),
        ValidationResult = (ValidationStatus)r.GetInt32(8),
        StartedAtUtc = DateTime.Parse(r.GetString(9), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        CompletedAtUtc = r.IsDBNull(10) ? null : DateTime.Parse(r.GetString(10), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        BytesProcessed = r.IsDBNull(11) ? null : r.GetInt64(11),
        TotalBytes = r.IsDBNull(12) ? null : r.GetInt64(12),
        FilesExtracted = r.GetInt32(13),
        ErrorCode = r.IsDBNull(14) ? null : r.GetString(14),
        ErrorMessage = r.IsDBNull(15) ? null : r.GetString(15),
        EngineVersion = r.IsDBNull(16) ? null : r.GetString(16),
        AppVersion = r.GetString(17),
        Warnings = r.IsDBNull(18) ? [] : JsonSerializer.Deserialize<List<string>>(r.GetString(18)) ?? []
    };
}

public sealed class SqliteArchiveGroupRepository(SqliteDatabaseInitializer db) : IArchiveGroupRepository
{
    public async Task SaveGroupsAsync(IEnumerable<ArchiveGroup> groups, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var tx = await conn.BeginTransactionAsync(cancellationToken);

        foreach (var group in groups)
        {
            await using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = (SqliteTransaction)tx;
                cmd.CommandText = """
                    INSERT INTO ArchiveGroups (Id, DisplayName, BaseName, Format, DetectionConfidence, ValidationStatus, MissingPartStatus, CreatedAtUtc)
                    VALUES ($id, $name, $base, $fmt, $conf, $val, $miss, $created)
                    ON CONFLICT(Id) DO UPDATE SET
                        DisplayName = excluded.DisplayName,
                        Format = excluded.Format,
                        DetectionConfidence = excluded.DetectionConfidence,
                        ValidationStatus = excluded.ValidationStatus,
                        MissingPartStatus = excluded.MissingPartStatus;
                    """;
                cmd.Parameters.AddWithValue("$id", group.Id.ToString());
                cmd.Parameters.AddWithValue("$name", group.DisplayName);
                cmd.Parameters.AddWithValue("$base", group.BaseName);
                cmd.Parameters.AddWithValue("$fmt", (int)group.Format);
                cmd.Parameters.AddWithValue("$conf", (int)group.DetectionConfidence);
                cmd.Parameters.AddWithValue("$val", (int)group.ValidationStatus);
                cmd.Parameters.AddWithValue("$miss", (int)group.MissingPartStatus);
                cmd.Parameters.AddWithValue("$created", group.CreatedAtUtc.ToString("O"));
                await cmd.ExecuteNonQueryAsync(cancellationToken);
            }

            foreach (var part in group.Parts)
            {
                await using var fileCmd = conn.CreateCommand();
                fileCmd.Transaction = (SqliteTransaction)tx;
                fileCmd.CommandText = """
                    INSERT INTO ArchiveFiles (Id, FullPath, FileName, Extension, SizeBytes, LastModifiedUtc, DetectedFormat, ReadabilityStatus, ArchiveGroupId)
                    VALUES ($id, $path, $name, $ext, $size, $mod, $fmt, $read, $gid)
                    ON CONFLICT(Id) DO UPDATE SET
                        ArchiveGroupId = excluded.ArchiveGroupId,
                        ReadabilityStatus = excluded.ReadabilityStatus;
                    """;
                fileCmd.Parameters.AddWithValue("$id", part.File.Id.ToString());
                fileCmd.Parameters.AddWithValue("$path", part.File.FullPath);
                fileCmd.Parameters.AddWithValue("$name", part.File.FileName);
                fileCmd.Parameters.AddWithValue("$ext", part.File.Extension);
                fileCmd.Parameters.AddWithValue("$size", part.File.SizeBytes);
                fileCmd.Parameters.AddWithValue("$mod", (object?)part.File.LastModifiedUtc?.ToString("O") ?? DBNull.Value);
                fileCmd.Parameters.AddWithValue("$fmt", (int)part.File.DetectedFormat);
                fileCmd.Parameters.AddWithValue("$read", (int)part.File.ReadabilityStatus);
                fileCmd.Parameters.AddWithValue("$gid", group.Id.ToString());
                await fileCmd.ExecuteNonQueryAsync(cancellationToken);

                await using var partCmd = conn.CreateCommand();
                partCmd.Transaction = (SqliteTransaction)tx;
                partCmd.CommandText = """
                    INSERT INTO ArchiveGroupParts (ArchiveGroupId, ArchiveFileId, OrderIndex, PartLabel, IsPrimary)
                    VALUES ($gid, $fid, $ord, $lbl, $pri)
                    ON CONFLICT(ArchiveGroupId, ArchiveFileId) DO UPDATE SET
                        OrderIndex = excluded.OrderIndex,
                        PartLabel = excluded.PartLabel,
                        IsPrimary = excluded.IsPrimary;
                    """;
                partCmd.Parameters.AddWithValue("$gid", group.Id.ToString());
                partCmd.Parameters.AddWithValue("$fid", part.File.Id.ToString());
                partCmd.Parameters.AddWithValue("$ord", (object?)part.OrderIndex ?? DBNull.Value);
                partCmd.Parameters.AddWithValue("$lbl", part.PartLabel);
                partCmd.Parameters.AddWithValue("$pri", part.IsPrimary ? 1 : 0);
                await partCmd.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await tx.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ArchiveGroup>> GetRecentGroupsAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, DisplayName, BaseName, Format, DetectionConfidence, ValidationStatus, MissingPartStatus, CreatedAtUtc
            FROM ArchiveGroups
            ORDER BY CreatedAtUtc DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", limit);

        var list = new List<ArchiveGroup>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(new ArchiveGroup
            {
                Id = Guid.Parse(reader.GetString(0)),
                DisplayName = reader.GetString(1),
                BaseName = reader.GetString(2),
                Format = (ArchiveFormat)reader.GetInt32(3),
                DetectionConfidence = (DetectionConfidence)reader.GetInt32(4),
                ValidationStatus = (ValidationStatus)reader.GetInt32(5),
                MissingPartStatus = (MissingPartStatus)reader.GetInt32(6),
                CreatedAtUtc = DateTime.Parse(reader.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return list;
    }
}

public sealed class SqliteSettingsRepository(SqliteDatabaseInitializer db, string defaultLibraryRoot) : ISettingsRepository
{
    private const string SettingsKey = "AppSettingsJson";

    public async Task<AppSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Value FROM AppSettings WHERE Key = $key;";
        cmd.Parameters.AddWithValue("$key", SettingsKey);
        var raw = await cmd.ExecuteScalarAsync(cancellationToken) as string;

        AppSettings settings = string.IsNullOrWhiteSpace(raw)
            ? new AppSettings()
            : JsonSerializer.Deserialize<AppSettings>(raw) ?? new AppSettings();

        if (string.IsNullOrWhiteSpace(settings.LibraryRootPath))
        {
            settings.LibraryRootPath = defaultLibraryRoot;
        }
        if (string.IsNullOrWhiteSpace(settings.TemporaryRootPath))
        {
            settings.TemporaryRootPath = Path.Combine(settings.LibraryRootPath, "Temporary");
        }

        return settings;
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO AppSettings (Key, Value) VALUES ($key, $val)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value;
            """;
        cmd.Parameters.AddWithValue("$key", SettingsKey);
        cmd.Parameters.AddWithValue("$val", json);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}

public sealed class SqliteLogRepository(SqliteDatabaseInitializer db) : ILogRepository
{
    public async Task AddAsync(ApplicationLogEntry entry, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO ApplicationLogs (TimestampUtc, Level, Category, Message, JobId)
            VALUES ($ts, $lvl, $cat, $msg, $jid);
            """;
        cmd.Parameters.AddWithValue("$ts", entry.TimestampUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$lvl", (int)entry.Level);
        cmd.Parameters.AddWithValue("$cat", entry.Category);
        cmd.Parameters.AddWithValue("$msg", entry.Message);
        cmd.Parameters.AddWithValue("$jid", (object?)entry.JobId?.ToString() ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ApplicationLogEntry>> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, TimestampUtc, Level, Category, Message, JobId
            FROM ApplicationLogs WHERE JobId = $jid ORDER BY TimestampUtc ASC;
            """;
        cmd.Parameters.AddWithValue("$jid", jobId.ToString());
        return await ReadLogsAsync(cmd, cancellationToken);
    }

    public async Task<IReadOnlyList<ApplicationLogEntry>> GetRecentAsync(int limit = 200, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(db.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, TimestampUtc, Level, Category, Message, JobId
            FROM ApplicationLogs ORDER BY TimestampUtc DESC LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", limit);
        return await ReadLogsAsync(cmd, cancellationToken);
    }

    private static async Task<IReadOnlyList<ApplicationLogEntry>> ReadLogsAsync(SqliteCommand cmd, CancellationToken ct)
    {
        var list = new List<ApplicationLogEntry>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(new ApplicationLogEntry
            {
                Id = reader.GetInt64(0),
                TimestampUtc = DateTime.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                Level = (AppLogLevel)reader.GetInt32(2),
                Category = reader.GetString(3),
                Message = reader.GetString(4),
                JobId = reader.IsDBNull(5) ? null : Guid.Parse(reader.GetString(5))
            });
        }
        return list;
    }
}
