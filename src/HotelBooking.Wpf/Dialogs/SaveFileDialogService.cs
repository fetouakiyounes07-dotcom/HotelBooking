using Microsoft.Win32;

namespace HotelBooking.Wpf.Dialogs;

/// <summary>Boîte « Enregistrer sous » du système, ouverte depuis le thread de l'interface.</summary>
public sealed class SaveFileDialogService : IVoucherFileDialog
{
    public string? ChooseSavePath(string suggestedFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Enregistrer le bon de réservation",
            FileName = suggestedFileName,
            DefaultExt = ".pdf",
            Filter = "Document PDF (*.pdf)|*.pdf",
            AddExtension = true,
            OverwritePrompt = true
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
