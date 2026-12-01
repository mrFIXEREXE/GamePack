using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamePack.Application.Services;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;
using Microsoft.Win32;

namespace GamePack.App.ViewModels;

public sealed partial class ImportViewModel(
    ImportService importService,
    ArchiveScannerService scannerService,
    ArchiveValidatorService validatorService,
    ISettingsRepository settingsRepository,
    IArchiveEngine archiveEngine) : ObservableObject
{
    public event Func<ArchiveGroup, Task>? ExtractGroupRequested;

    public ObservableCollection<ArchiveFile> ImportedFiles { get; } = [];
    public ObservableCollection<ArchiveFile> UnsupportedOrUnreadableFiles { get; } = [];
    public ObservableCollection<ArchiveGroup> DetectedGroups { get; } = [];

    [ObservableProperty]
    private ArchiveGroup? _selectedGroup;

    [ObservableProperty]
    private string _statusMessage = "Drag and drop archive files or folders here, or use the buttons above to begin.";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _hasImportedFiles;

    [ObservableProperty]
    private bool _hasUnsupportedFiles;

    [ObservableProperty]
    private bool _hasGroups;

    [RelayCommand]
    private async Task BrowseFilesAsync()
    {
        var dialog = new OpenFileDialog
        {
            Multiselect = true,
            Title = "Select Game Archive Files",
            Filter = "Archive Files|*.zip;*.z01;*.z02;*.rar;*.r00;*.7z;*.7z.001;*.tar;*.gz;*.tgz;*.bz2;*.xz;*.iso|All Files|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            await ImportPathsAsync(dialog.FileNames);
        }
    }

    [RelayCommand]
    private async Task BrowseFolderAsync()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select Folder Containing Game Archives"
        };

        if (dialog.ShowDialog() == true)
        {
            await ImportPathsAsync([dialog.FolderName]);
        }
    }

    public async Task ImportPathsAsync(IEnumerable<string> paths)
    {
        IsBusy = true;
        try
        {
            var existing = ImportedFiles.Concat(UnsupportedOrUnreadableFiles).ToList();
            var result = await Task.Run(() => importService.ImportPathsAsync(paths, existing));

            foreach (var file in result.AddedFiles)
            {
                if (file.ImportStatus == ImportStatus.Imported)
                {
                    ImportedFiles.Add(file);
                }
                else
                {
                    UnsupportedOrUnreadableFiles.Add(file);
                }
            }

            HasImportedFiles = ImportedFiles.Count > 0;
            HasUnsupportedFiles = UnsupportedOrUnreadableFiles.Count > 0;

            StatusMessage = $"Imported {result.AddedFiles.Count(f => f.ImportStatus == ImportStatus.Imported)} archive file(s). " +
                            $"Skipped {result.DuplicateCount} duplicate(s), {result.UnsupportedCount} unsupported, {result.UnreadableCount} unreadable.";

            await ScanAndGroupAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task ScanAndGroupAsync()
    {
        var groups = scannerService.GroupFiles(ImportedFiles);
        DetectedGroups.Clear();
        foreach (var g in groups)
        {
            DetectedGroups.Add(g);
        }

        HasGroups = DetectedGroups.Count > 0;
        SelectedGroup = DetectedGroups.FirstOrDefault();

        if (HasGroups)
        {
            StatusMessage = $"Detected {DetectedGroups.Count} archive group(s). Review parts and warnings before extracting.";
        }
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void RemoveFile(ArchiveFile? file)
    {
        if (file is null) return;
        ImportedFiles.Remove(file);
        UnsupportedOrUnreadableFiles.Remove(file);
        HasImportedFiles = ImportedFiles.Count > 0;
        HasUnsupportedFiles = UnsupportedOrUnreadableFiles.Count > 0;
        _ = ScanAndGroupAsync();
    }

    [RelayCommand]
    private void ClearAll()
    {
        ImportedFiles.Clear();
        UnsupportedOrUnreadableFiles.Clear();
        DetectedGroups.Clear();
        SelectedGroup = null;
        HasImportedFiles = false;
        HasUnsupportedFiles = false;
        HasGroups = false;
        StatusMessage = "Import list cleared.";
    }

    [RelayCommand]
    private async Task TestSelectedGroupAsync()
    {
        if (SelectedGroup is null) return;
        IsBusy = true;
        StatusMessage = $"Testing '{SelectedGroup.DisplayName}'...";
        try
        {
            var settings = await settingsRepository.GetAsync();
            var report = await validatorService.ValidateAsync(SelectedGroup, settings.LibraryRootPath, settings, archiveEngine, runEngineTest: true);
            StatusMessage = $"{SelectedGroup.DisplayName}: {report.Summary}";
            // Refresh selection binding
            var current = SelectedGroup;
            SelectedGroup = null;
            SelectedGroup = current;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void SplitPartToNewGroup(ArchiveGroupPart? part)
    {
        if (part is null) return;
        var list = DetectedGroups.ToList();
        var created = scannerService.SplitFileToNewGroup(part.File, list);
        DetectedGroups.Clear();
        foreach (var g in list)
        {
            DetectedGroups.Add(g);
        }
        SelectedGroup = created;
        StatusMessage = $"Moved '{part.File.FileName}' into its own group '{created.DisplayName}'.";
    }

    [RelayCommand]
    private async Task ProceedToExtractAsync()
    {
        if (SelectedGroup is null || ExtractGroupRequested is null) return;
        await ExtractGroupRequested.Invoke(SelectedGroup);
    }
}
