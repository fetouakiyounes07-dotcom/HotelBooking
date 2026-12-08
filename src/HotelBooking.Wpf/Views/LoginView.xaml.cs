using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Views;

/// <summary>
/// PasswordBox ne se lie pas : la saisie est recopiée dans le ViewModel, et la case est vidée
/// quand le ViewModel efface le mot de passe (après chaque tentative).
/// </summary>
public partial class LoginView : UserControl
{
    private LoginViewModel? _viewModel;

    public LoginView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => EmailBox.Focus();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = e.NewValue as LoginViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.Password = PasswordBox.Password;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LoginViewModel.Password)
            && _viewModel is { Password.Length: 0 }
            && PasswordBox.Password.Length > 0)
        {
            PasswordBox.Clear();
            PasswordBox.Focus();
        }
    }
}
