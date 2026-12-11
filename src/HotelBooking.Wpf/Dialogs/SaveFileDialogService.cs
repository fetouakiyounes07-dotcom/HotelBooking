using Microsoft.Win32;

namespace HotelBooking.Wpf.Dialogs;

/// <summary>Boîte « Enregistrer sous » du système, ouverte depuis le thread de l'interface.</summary>
public sealed class SaveFileDialogService : IVoucherFileDialog, IFileSaveDialog
{
    private const string PdfFilter = "Document PDF (*.pdf)|*.pdf";

    /// <summary>Bon de réservation : document PDF.</summary>
    public string? ChooseSavePath(string suggestedFileName)
        => ChooseSavePath(suggestedFileName, PdfFilter, ".pdf");

    /// <summary>Export : filtre et extension fournis par l'appelant.</summary>
    public string? ChooseSavePath(string suggestedFileName, string filter, string extension)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Enregistrer le fichier",
            FileName = suggestedFileName,
            DefaultExt = extension,
            Filter = filter,
            AddExtension = true,
            OverwritePrompt = true
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
