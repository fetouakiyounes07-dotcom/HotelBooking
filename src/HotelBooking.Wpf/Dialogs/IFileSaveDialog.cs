namespace HotelBooking.Wpf.Dialogs;

/// <summary>Boîte d'enregistrement générique (exports). Renvoie null si l'utilisateur annule.</summary>
public interface IFileSaveDialog
{
    string? ChooseSavePath(string suggestedFileName, string filter, string extension);
}
