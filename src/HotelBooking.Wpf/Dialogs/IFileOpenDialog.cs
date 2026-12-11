namespace HotelBooking.Wpf.Dialogs;

/// <summary>Boîte d'ouverture d'un fichier d'import (CSV ou Excel). Renvoie null si l'utilisateur annule.</summary>
public interface IFileOpenDialog
{
    string? ChooseImportFile();
}
