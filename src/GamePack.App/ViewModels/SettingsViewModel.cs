using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamePack.App.Services;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;
using Microsoft.Win32;

namespace GamePack.App.ViewModels;

public sealed partial class SettingsViewModel(ISettingsRepository settingsRepository) : ObservableObject
{
    [ObservableProperty]
    private string _libraryRootPath = string.Empty;

    [ObservableProperty]
    private string _temporaryRootPath = string.Empty;

    [ObservableProperty]
    private long _minimumFreeSpaceMb = 1024;

    [ObservableProperty]
    private PartialFilesPolicy _partialFilesPolicy = PartialFilesPolicy.PromptUser;

    [ObservableProperty]
    private ConflictPolicy _defaultConflictPolicy = ConflictPolicy.CreateNewFolder;

    [ObservableProperty]
    private bool _promptForPasswordWhenNeeded = true;

    [ObservableProperty]
    private bool _confirmBeforeExtraction = true;

    [ObservableProperty]
    private int _maxExtractedFileCount = 250_000;

    [ObservableProperty]
    private string? _sevenZipExecutablePath;

    [ObservableProperty]
    private AppThemeMode _themeMode = AppThemeMode.Dark;

    [ObservableProperty]
    private CardDensity _cardDensity = CardDensity.Comfortable;

    [ObservableProperty]
    private string _saveStatusMessage = string.Empty;

    public IReadOnlyList<PartialFilesPolicy> PartialFilesPolicies { get; } = Enum.GetValues<PartialFilesPolicy>();
    public IReadOnlyList<ConflictPolicy> ConflictPolicies { get; } = Enum.GetValues<ConflictPolicy>();
    public IReadOnlyList<AppThemeMode> ThemeModes { get; } = Enum.GetValues<AppThemeMode>();
    public IReadOnlyList<CardDensity> CardDensities { get; } = Enum.GetValues<CardDensity>();

    partial void OnThemeModeChanged(AppThemeMode value)
    {
        ThemeManager.ApplyTheme(value);
    }

    public async Task LoadAsync()
    {
        var s = await settingsRepository.GetAsync();
        LibraryRootPath = s.LibraryRootPath;
        TemporaryRootPath = s.TemporaryRootPath;
        MinimumFreeSpaceMb = s.MinimumFreeSpaceMb;
        PartialFilesPolicy = s.PartialFilesPolicy;
        DefaultConflictPolicy = s.DefaultConflictPolicy;
        PromptForPasswordWhenNeeded = s.PromptForPasswordWhenNeeded;
        ConfirmBeforeExtraction = s.ConfirmBeforeExtraction;
        MaxExtractedFileCount = s.MaxExtractedFileCount;
        SevenZipExecutablePath = s.SevenZipExecutablePath;
        ThemeMode = s.ThemeMode;
        CardDensity = s.CardDensity;
        ThemeManager.ApplyTheme(ThemeMode);
    }

    [RelayCommand]
    private void BrowseLibraryRoot()
    {
        var dialog = new OpenFolderDialog { Title = "Select Default GamePack Library Folder" };
        if (dialog.ShowDialog() == true)
        {
            LibraryRootPath = dialog.FolderName;
        }
    }

    [RelayCommand]
    private void BrowseTempRoot()
    {
        var dialog = new OpenFolderDialog { Title = "Select Temporary Extraction Folder" };
        if (dialog.ShowDialog() == true)
        {
            TemporaryRootPath = dialog.FolderName;
        }
    }

    [RelayCommand]
    private void BrowseSevenZip()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select 7z.exe Executable",
            Filter = "7-Zip CLI (7z.exe)|7z.exe|Executable|*.exe"
        };
        if (dialog.ShowDialog() == true)
        {
            SevenZipExecutablePath = dialog.FileName;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var settings = new AppSettings
        {
            LibraryRootPath = LibraryRootPath.Trim(),
            TemporaryRootPath = TemporaryRootPath.Trim(),
            MinimumFreeSpaceMb = Math.Max(100, MinimumFreeSpaceMb),
            PartialFilesPolicy = PartialFilesPolicy,
            DefaultConflictPolicy = DefaultConflictPolicy,
            PromptForPasswordWhenNeeded = PromptForPasswordWhenNeeded,
            ConfirmBeforeExtraction = ConfirmBeforeExtraction,
            MaxExtractedFileCount = Math.Max(1000, MaxExtractedFileCount),
            SevenZipExecutablePath = string.IsNullOrWhiteSpace(SevenZipExecutablePath) ? null : SevenZipExecutablePath.Trim(),
            ThemeMode = ThemeMode,
            CardDensity = CardDensity
        };

        await settingsRepository.SaveAsync(settings);
        SaveStatusMessage = "Settings saved successfully.";
    }
}
