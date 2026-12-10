using System.Windows;
using System.Windows.Controls;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Views;

public partial class RestaurantTablesView : UserControl
{
    public RestaurantTablesView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    /// <summary>Branche la confirmation de suppression, affichée par la fenêtre plutôt que par le ViewModel.</summary>
    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is RestaurantTablesViewModel viewModel)
        {
            viewModel.ConfirmDelete = name => MessageBox.Show(
                $"Supprimer la table {name} ? Cette action est définitive.",
                "HotelBooking – Back-office",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) == MessageBoxResult.Yes;
        }
    }
}
