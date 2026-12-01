using System.Windows;
using GamePack.App.ViewModels;

namespace GamePack.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
