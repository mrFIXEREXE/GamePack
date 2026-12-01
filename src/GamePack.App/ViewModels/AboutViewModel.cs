using CommunityToolkit.Mvvm.ComponentModel;
using GamePack.Core.Interfaces;

namespace GamePack.App.ViewModels;

public sealed partial class AboutViewModel(IArchiveEngine archiveEngine) : ObservableObject
{
    [ObservableProperty]
    private string _appVersion = "1.0.0";

    [ObservableProperty]
    private string _engineName = "Checking...";

    [ObservableProperty]
    private string _engineVersion = string.Empty;

    [ObservableProperty]
    private string _enginePath = string.Empty;

    [ObservableProperty]
    private string _engineMessage = string.Empty;

    public async Task LoadAsync()
    {
        var availability = await archiveEngine.GetAvailabilityAsync();
        EngineName = availability.EngineName;
        EngineVersion = availability.Version ?? "N/A";
        EnginePath = availability.ExecutablePath ?? "Built-in .NET ZipArchive";
        EngineMessage = availability.Message ?? "Archive engine is ready.";
    }
}
