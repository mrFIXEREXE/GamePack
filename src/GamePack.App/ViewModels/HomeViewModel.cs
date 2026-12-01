using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;

namespace GamePack.App.ViewModels;

public sealed partial class HomeViewModel(
    IGameLibraryRepository libraryRepository,
    IExtractionJobRepository jobRepository) : ObservableObject
{
    public event Action<AppPage>? NavigateRequested;
    public event Func<string[], Task>? FilesDroppedRequested;

    [ObservableProperty]
    private int _registeredGamesCount;

    [ObservableProperty]
    private int _completedJobsCount;

    [ObservableProperty]
    private int _attentionJobsCount;

    [ObservableProperty]
    private bool _hasAnyData;

    public ObservableCollection<ExtractionJob> RecentJobs { get; } = [];

    public async Task RefreshAsync()
    {
        var entries = await libraryRepository.GetAllAsync();
        var jobs = await jobRepository.GetAllAsync();

        RegisteredGamesCount = entries.Count;
        CompletedJobsCount = jobs.Count(j => j.Status == JobStatus.Completed);
        AttentionJobsCount = jobs.Count(j => j.Status is JobStatus.Failed or JobStatus.Interrupted or JobStatus.CompletedWithWarnings);
        HasAnyData = entries.Count > 0 || jobs.Count > 0;

        RecentJobs.Clear();
        foreach (var job in jobs.Take(8))
        {
            RecentJobs.Add(job);
        }
    }

    [RelayCommand]
    private void GoToImport() => NavigateRequested?.Invoke(AppPage.Import);

    [RelayCommand]
    private void GoToLibrary() => NavigateRequested?.Invoke(AppPage.Library);

    [RelayCommand]
    private void GoToSettings() => NavigateRequested?.Invoke(AppPage.Settings);

    [RelayCommand]
    private void OpenHistory() => NavigateRequested?.Invoke(AppPage.History);

    public Task HandleDropAsync(string[] paths)
    {
        return FilesDroppedRequested?.Invoke(paths) ?? Task.CompletedTask;
    }
}
