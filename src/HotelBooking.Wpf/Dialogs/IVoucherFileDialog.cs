namespace HotelBooking.Wpf.Dialogs;

/// <summary>Choix de l'emplacement d'enregistrement d'un bon PDF. Renvoie null si l'utilisateur annule.</summary>
public interface IVoucherFileDialog
{
    string? ChooseSavePath(string suggestedFileName);
}
