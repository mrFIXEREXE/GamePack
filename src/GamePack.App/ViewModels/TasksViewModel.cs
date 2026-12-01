using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamePack.App.Views;
using GamePack.Application.Services;
using GamePack.Core.Enums;
using GamePack.Core.Interfaces;
using GamePack.Core.Models;
using Microsoft.Win32;

namespace GamePack.App.ViewModels;

public sealed partial class TasksViewModel(
    ExtractionWorkflowService extractionWorkflow,
    ArchiveValidatorService validatorService,
    ISettingsRepository settingsRepository,
    IArchiveEngine archiveEngine,
    IFileSystemService fileSystem) : ObservableObject
{
    public event Func<Task>? ViewHistoryRequested;
    public event Func<Task>? ExtractionCompleted;

    private CancellationTokenSource? _cts;

    [ObservableProperty]
    private ArchiveGroup? _activeGroup;

    [ObservableProperty]
    private string _destinationRootPath = string.Empty;

    [ObservableProperty]
    private ConflictPolicy _selectedConflictPolicy = ConflictPolicy.CreateNewFolder;

    [ObservableProperty]
    private ValidationReport? _validationReport;

    [ObservableProperty]
    private bool _isSetupVisible;

    [ObservableProperty]
    private bool _isProcessing;

    [ObservableProperty]
    private bool _isResultVisible;

    [ObservableProperty]
    private double _progressPercent;

    [ObservableProperty]
    private string _progressStage = "Idle";

    [ObservableProperty]
    private string _currentFile = string.Empty;

    [ObservableProperty]
    private ExtractionOutcome? _lastOutcome;

    [ObservableProperty]
    private string _resultHeadline = string.Empty;

    [ObservableProperty]
    private string _resultDetails = string.Empty;

    public IReadOnlyList<ConflictPolicy> ConflictPolicies { get; } = Enum.GetValues<ConflictPolicy>();

    public async Task PrepareGroupAsync(ArchiveGroup group)
    {
        ActiveGroup = group;
        var settings = await settingsRepository.GetAsync();
        DestinationRootPath = settings.LibraryRootPath;
        SelectedConflictPolicy = settings.DefaultConflictPolicy;

        ValidationReport = await validatorService.ValidateAsync(
            group,
            DestinationRootPath,
            settings,
            archiveEngine,
            runEngineTest: false);

        IsSetupVisible = true;
        IsProcessing = false;
        IsResultVisible = false;
        LastOutcome = null;
    }

    [RelayCommand]
    private void BrowseDestination()
    {
        var dialog = new OpenFolderDialog { Title = "Select Output Library Folder" };
        if (dialog.ShowDialog() == true)
        {
            DestinationRootPath = dialog.FolderName;
        }
    }

    [RelayCommand]
    private async Task StartExtractionAsync()
    {
        if (ActiveGroup is null || IsProcessing) return;

        var settings = await settingsRepository.GetAsync();
        _cts = new CancellationTokenSource();

        IsSetupVisible = false;
        IsProcessing = true;
        IsResultVisible = false;
        ProgressPercent = 0;
        ProgressStage = "Validating & preparing...";
        CurrentFile = string.Empty;

        var progress = new Progress<ExtractionProgress>(p =>
        {
            ProgressPercent = p.Percent;
            ProgressStage = p.Stage;
            if (!string.IsNullOrWhiteSpace(p.CurrentFile))
            {
                CurrentFile = p.CurrentFile;
            }
        });

        try
        {
            var outcome = await extractionWorkflow.ExecuteAsync(
                ActiveGroup,
                DestinationRootPath,
                SelectedConflictPolicy,
                settings,
                archiveEngine,
                PromptPasswordAsync,
                progress,
                _cts.Token);

            LastOutcome = outcome;
            ResultHeadline = outcome.Job.Status switch
            {
                JobStatus.Completed => "Extraction Completed Successfully",
                JobStatus.CompletedWithWarnings => "Extraction Completed with Warnings",
                JobStatus.Cancelled => "Extraction Cancelled",
                _ => "Extraction Failed"
            };
            ResultDetails = outcome.Job.ErrorMessage
                ?? $"Extracted {outcome.Job.FilesExtracted:N0} file(s) to {outcome.Job.DestinationPath}";

            if (outcome.PartialFilesRetained && !string.IsNullOrWhiteSpace(outcome.PartialFilesPath))
            {
                ResultDetails += $"\nPartial temporary files were kept for review at: {outcome.PartialFilesPath}";
            }

            IsProcessing = false;
            IsResultVisible = true;

            if (ExtractionCompleted is not null)
            {
                await ExtractionCompleted.Invoke();
            }
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void CancelExtraction()
    {
        ProgressStage = "Cancelling...";
        _cts?.Cancel();
    }

    [RelayCommand]
    private void OpenOutputFolder()
    {
        if (LastOutcome?.Job.DestinationPath is { } path)
        {
            fileSystem.OpenInExplorer(path);
        }
    }

    [RelayCommand]
    private async Task ViewLogAsync()
    {
        if (ViewHistoryRequested is not null)
        {
            await ViewHistoryRequested.Invoke();
        }
    }

    [RelayCommand]
    private async Task RetryAsync()
    {
        if (ActiveGroup is not null)
        {
            await PrepareGroupAsync(ActiveGroup);
        }
    }

    private static Task<string?> PromptPasswordAsync(string archiveName, bool isRetry)
    {
        var tcs = new TaskCompletionSource<string?>();
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var dialog = new PasswordDialog(archiveName, isRetry)
            {
                Owner = System.Windows.Application.Current.MainWindow
            };
            bool? ok = dialog.ShowDialog();
            tcs.SetResult(ok == true ? dialog.Password : null);
        });
        return tcs.Task;
    }
}
