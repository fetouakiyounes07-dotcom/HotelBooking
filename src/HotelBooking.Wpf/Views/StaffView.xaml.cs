using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Views;

/// <summary>
/// PasswordBox ne se lie pas : le mot de passe saisi est recopié dans le ViewModel, et la case est vidée
/// quand le ViewModel l'efface après une création réussie.
/// </summary>
public partial class StaffView : UserControl
{
    private StaffViewModel? _viewModel;

    public StaffView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = e.NewValue as StaffViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnNewPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.NewPassword = NewPasswordBox.Password;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StaffViewModel.NewPassword)
            && _viewModel is { NewPassword.Length: 0 }
            && NewPasswordBox.Password.Length > 0)
        {
            NewPasswordBox.Clear();
        }
    }
}
