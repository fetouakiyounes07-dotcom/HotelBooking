using System.Windows;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
