using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamePack.Application.Services;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;
using Microsoft.Win32;

namespace GamePack.App.ViewModels;

public sealed partial class HistoryViewModel(
    IExtractionJobRepository jobRepository,
    DiagnosticExportService diagnosticExportService) : ObservableObject
{
    private List<ExtractionJob> _allJobs = [];

    public ObservableCollection<ExtractionJob> FilteredJobs { get; } = [];

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _selectedStatusFilter = "All";

    [ObservableProperty]
    private ExtractionJob? _selectedJob;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public IReadOnlyList<string> StatusFilters { get; } =
        ["All", "Completed", "CompletedWithWarnings", "Failed", "Cancelled", "Interrupted"];

    partial void OnSearchQueryChanged(string value) => ApplyFilters();
    partial void OnSelectedStatusFilterChanged(string value) => ApplyFilters();

    public async Task LoadAsync()
    {
        _allJobs = (await jobRepository.GetAllAsync()).ToList();
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        IEnumerable<ExtractionJob> query = _allJobs;

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            query = query.Where(j => j.DisplayName.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedStatusFilter != "All" && Enum.TryParse<JobStatus>(SelectedStatusFilter, out var status))
        {
            query = query.Where(j => j.Status == status);
        }

        FilteredJobs.Clear();
        foreach (var job in query)
        {
            FilteredJobs.Add(job);
        }

        if (SelectedJob is null || !FilteredJobs.Contains(SelectedJob))
        {
            SelectedJob = FilteredJobs.FirstOrDefault();
        }
    }

    [RelayCommand]
    private void CopyError()
    {
        if (SelectedJob?.ErrorMessage is { } err && !string.IsNullOrWhiteSpace(err))
        {
            Clipboard.SetText(err);
            StatusMessage = "Error message copied to clipboard.";
        }
    }

    [RelayCommand]
    private async Task ExportDiagnosticAsync()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Sanitized Diagnostic Report",
            Filter = "JSON Files|*.json",
            FileName = $"GamePack-Diagnostic-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json"
        };

        if (dialog.ShowDialog() == true)
        {
            var json = await diagnosticExportService.BuildSanitizedDiagnosticJsonAsync(SelectedJob?.Id);
            await File.WriteAllTextAsync(dialog.FileName, json);
            StatusMessage = $"Diagnostic report saved to {dialog.FileName}. Passwords are never included.";
        }
    }
}
