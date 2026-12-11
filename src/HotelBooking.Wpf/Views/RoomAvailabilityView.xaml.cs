using System.Windows;
using System.Windows.Controls;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Views;

public partial class RoomAvailabilityView : UserControl
{
    public RoomAvailabilityView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    /// <summary>Branche la confirmation de suppression, affichée par la fenêtre plutôt que par le ViewModel.</summary>
    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is RoomAvailabilityViewModel viewModel)
        {
            viewModel.ConfirmRemove = reason => MessageBox.Show(
                $"Supprimer le blocage « {reason} » ? La chambre redeviendra disponible sur ces dates.",
                "HotelBooking – Back-office",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) == MessageBoxResult.Yes;
        }
    }
}
