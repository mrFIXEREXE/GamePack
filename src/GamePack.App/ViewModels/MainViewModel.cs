using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace GamePack.App.ViewModels;

public enum AppPage
{
    Home,
    Import,
    Library,
    Tasks,
    History,
    Settings,
    About
}

public sealed partial class MainViewModel : ObservableObject
{
    public HomeViewModel Home { get; }
    public ImportViewModel Import { get; }
    public LibraryViewModel Library { get; }
    public TasksViewModel Tasks { get; }
    public HistoryViewModel History { get; }
    public SettingsViewModel Settings { get; }
    public AboutViewModel About { get; }

    [ObservableProperty]
    private ObservableObject _currentViewModel;

    [ObservableProperty]
    private AppPage _currentPage = AppPage.Home;

    public MainViewModel(
        HomeViewModel home,
        ImportViewModel import,
        LibraryViewModel library,
        TasksViewModel tasks,
        HistoryViewModel history,
        SettingsViewModel settings,
        AboutViewModel about)
    {
        Home = home;
        Import = import;
        Library = library;
        Tasks = tasks;
        History = history;
        Settings = settings;
        About = about;

        _currentViewModel = Home;

        Home.NavigateRequested += NavigateTo;
        Home.FilesDroppedRequested += async paths =>
        {
            NavigateTo(AppPage.Import);
            await Import.ImportPathsAsync(paths);
        };
        Import.ExtractGroupRequested += async group =>
        {
            await Tasks.PrepareGroupAsync(group);
            NavigateTo(AppPage.Tasks);
        };
        Tasks.ViewHistoryRequested += async () =>
        {
            await History.LoadAsync();
            NavigateTo(AppPage.History);
        };
        Tasks.ExtractionCompleted += async () =>
        {
            await Home.RefreshAsync();
            await Library.LoadAsync();
            await History.LoadAsync();
        };
    }

    public async Task InitializeAsync()
    {
        await Settings.LoadAsync();
        await Home.RefreshAsync();
        await Library.LoadAsync();
        await History.LoadAsync();
        await About.LoadAsync();
    }

    [RelayCommand]
    public void NavigateTo(AppPage page)
    {
        CurrentPage = page;
        CurrentViewModel = page switch
        {
            AppPage.Home => Home,
            AppPage.Import => Import,
            AppPage.Library => Library,
            AppPage.Tasks => Tasks,
            AppPage.History => History,
            AppPage.Settings => Settings,
            AppPage.About => About,
            _ => Home
        };

        if (page == AppPage.Home) _ = Home.RefreshAsync();
        else if (page == AppPage.Library) _ = Library.LoadAsync();
        else if (page == AppPage.History) _ = History.LoadAsync();
    }
}
