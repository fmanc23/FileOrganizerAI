using System.Windows;
using FileOrganizerAI.WPF.ViewModels;

namespace FileOrganizerAI.WPF.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
