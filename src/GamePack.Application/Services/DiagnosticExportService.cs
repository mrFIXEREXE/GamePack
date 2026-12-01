using System.Text.Json;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;

namespace GamePack.Application.Services;

public sealed class DiagnosticExportService(
    IExtractionJobRepository jobRepository,
    ILogRepository logRepository)
{
    public async Task<string> BuildSanitizedDiagnosticJsonAsync(Guid? jobId = null, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ExtractionJob> jobs = jobId.HasValue
            ? (await jobRepository.GetByIdAsync(jobId.Value, cancellationToken) is { } single ? [single] : [])
            : await jobRepository.GetAllAsync(cancellationToken);

        IReadOnlyList<ApplicationLogEntry> logs = jobId.HasValue
            ? await logRepository.GetByJobIdAsync(jobId.Value, cancellationToken)
            : await logRepository.GetRecentAsync(150, cancellationToken);

        var payload = new
        {
            exportedAtUtc = DateTime.UtcNow,
            application = "GamePack",
            version = "1.0.0",
            os = Environment.OSVersion.ToString(),
            jobs = jobs.Select(j => new
            {
                j.Id,
                j.DisplayName,
                Format = j.Format.ToString(),
                Status = j.Status.ToString(),
                ValidationResult = j.ValidationResult.ToString(),
                j.StartedAtUtc,
                j.CompletedAtUtc,
                j.FilesExtracted,
                j.BytesProcessed,
                j.TotalBytes,
                j.ErrorCode,
                j.ErrorMessage,
                j.EngineVersion,
                j.Warnings
            }),
            logs = logs.Select(l => new
            {
                l.TimestampUtc,
                Level = l.Level.ToString(),
                l.Category,
                l.Message,
                l.JobId
            })
        };

        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
    }
}
