using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;

namespace GamePack.App.ViewModels;

public sealed partial class LibraryViewModel(
    IGameLibraryRepository libraryRepository,
    IFileSystemService fileSystem) : ObservableObject
{
    private List<LibraryEntry> _allEntries = [];

    public ObservableCollection<LibraryEntry> FilteredEntries { get; } = [];

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _selectedStatusFilter = "All";

    [ObservableProperty]
    private string _selectedSort = "Newest";

    [ObservableProperty]
    private LibraryEntry? _selectedEntry;

    [ObservableProperty]
    private string _renameText = string.Empty;

    [ObservableProperty]
    private bool _hasEntries;

    public IReadOnlyList<string> StatusFilters { get; } = ["All", "Completed", "CompletedWithWarnings", "Failed"];
    public IReadOnlyList<string> SortOptions { get; } = ["Newest", "Name (A-Z)", "Size (Largest)"];

    partial void OnSearchQueryChanged(string value) => ApplyFilters();
    partial void OnSelectedStatusFilterChanged(string value) => ApplyFilters();
    partial void OnSelectedSortChanged(string value) => ApplyFilters();
    partial void OnSelectedEntryChanged(LibraryEntry? value)
    {
        RenameText = value?.DisplayName ?? string.Empty;
    }

    public async Task LoadAsync()
    {
        _allEntries = (await libraryRepository.GetAllAsync()).ToList();
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        IEnumerable<LibraryEntry> query = _allEntries;

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            query = query.Where(e => e.DisplayName.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedStatusFilter != "All" && Enum.TryParse<JobStatus>(SelectedStatusFilter, out var status))
        {
            query = query.Where(e => e.ExtractionStatus == status);
        }

        query = SelectedSort switch
        {
            "Name (A-Z)" => query.OrderBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase),
            "Size (Largest)" => query.OrderByDescending(e => e.ExtractedBytes ?? e.OriginalArchiveBytes),
            _ => query.OrderByDescending(e => e.ExtractedAtUtc ?? e.ImportedAtUtc)
        };

        FilteredEntries.Clear();
        foreach (var item in query)
        {
            FilteredEntries.Add(item);
        }

        HasEntries = FilteredEntries.Count > 0;
        if (SelectedEntry is null || !FilteredEntries.Contains(SelectedEntry))
        {
            SelectedEntry = FilteredEntries.FirstOrDefault();
        }
    }

    [RelayCommand]
    private void OpenFolder(LibraryEntry? entry)
    {
        var target = entry ?? SelectedEntry;
        if (target is not null)
        {
            fileSystem.OpenInExplorer(target.OutputPath);
        }
    }

    [RelayCommand]
    private async Task RenameSelectedAsync()
    {
        if (SelectedEntry is null || string.IsNullOrWhiteSpace(RenameText)) return;
        await libraryRepository.UpdateDisplayNameAsync(SelectedEntry.Id, RenameText.Trim());
        await LoadAsync();
    }

    [RelayCommand]
    private async Task RemoveFromLibraryAsync(LibraryEntry? entry)
    {
        var target = entry ?? SelectedEntry;
        if (target is null) return;
        await libraryRepository.DeleteAsync(target.Id);
        await LoadAsync();
    }
}
