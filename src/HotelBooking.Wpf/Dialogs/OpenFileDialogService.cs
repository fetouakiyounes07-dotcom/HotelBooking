using Microsoft.Win32;

namespace HotelBooking.Wpf.Dialogs;

/// <summary>Boîte « Ouvrir » du système, pour choisir un fichier d'import. Ouverte depuis le thread de l'interface.</summary>
public sealed class OpenFileDialogService : IFileOpenDialog
{
    private const string ImportFilter =
        "Fichiers CSV ou Excel (*.csv;*.xlsx)|*.csv;*.xlsx|Fichier CSV (*.csv)|*.csv|Classeur Excel (*.xlsx)|*.xlsx";

    public string? ChooseImportFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choisir le fichier à importer",
            Filter = ImportFilter,
            CheckFileExists = true,
            Multiselect = false
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
