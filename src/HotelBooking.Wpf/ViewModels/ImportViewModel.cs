using System.IO;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Imports;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Wpf.Dialogs;
using HotelBooking.Wpf.Mvvm;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.ViewModels;

/// <summary>
/// Import de chambres depuis un CSV ou un classeur Excel. Réservé aux comptes Admin ; l'import est tout ou rien,
/// et chaque erreur est listée par numéro de ligne. Le fichier n'est jamais journalisé.
/// </summary>
public sealed class ImportViewModel : ObservableObject
{
    public const string NotAdminMessage = "L'import de chambres est réservé aux administrateurs.";
    public const string UnsupportedFileMessage = "Format non pris en charge : choisissez un fichier .csv ou .xlsx.";
    public const string TooLargeMessage = "Le fichier dépasse 2 Mo.";
    public const string RejectedMessage =
        "Import annulé : aucune chambre n'a été créée. Corrigez les lignes ci-dessous, puis relancez l'import.";
    public const string TechnicalErrorMessage =
        "L'import n'a pas abouti pour une raison technique. Aucune chambre n'a été créée.";

    public const int MaxIssuesShown = 20;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IStaffSession _session;
    private readonly IFileOpenDialog _fileDialog;
    private readonly ILogger<ImportViewModel> _logger;

    private string? _errorMessage;
    private string? _statusMessage;
    private string _issuesText = string.Empty;
    private bool _isBusy;

    public ImportViewModel(
        IServiceScopeFactory scopeFactory,
        IStaffSession session,
        IFileOpenDialog fileDialog,
        ILogger<ImportViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _session = session;
        _fileDialog = fileDialog;
        _logger = logger;

        ImportCommand = new AsyncRelayCommand(ImportAsync, () => IsAdmin && !IsBusy);
    }

    public AsyncRelayCommand ImportCommand { get; }

    /// <summary>Ce qu'il faut mettre dans le fichier. Affiché en permanence sur l'écran.</summary>
    public string Instructions =>
        "En-têtes attendus sur la première ligne : Numéro, Étage, Type de chambre, et Actif (facultatif). "
        + "Séparateur point-virgule ou virgule. Le type de chambre doit déjà exister, avec le même nom. "
        + "Actif : oui ou non, vide = oui. Étage : nombre entier de 0 à 50. "
        + "L'import est tout ou rien : une seule ligne en erreur annule tout le fichier.";

    /// <summary>Vrai pour le compte Admin connecté. Lu à chaque appel.</summary>
    public bool IsAdmin => _session.Current?.Role == UserRole.Admin;

    public string? AccessMessage => IsAdmin ? null : NotAdminMessage;

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    /// <summary>Erreurs de l'import refusé, une par ligne, dans l'ordre du fichier.</summary>
    public string IssuesText
    {
        get => _issuesText;
        private set => SetProperty(ref _issuesText, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                ImportCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Format déduit de l'extension, sans tenir compte de la casse. Null pour toute autre extension.</summary>
    public static ImportFileFormat? FormatFor(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension == ".csv")
        {
            return ImportFileFormat.Csv;
        }

        if (extension == ".xlsx")
        {
            return ImportFileFormat.Excel;
        }

        return null;
    }

    /// <summary>Une erreur par ligne, avec un plafond d'affichage. Line 0 désigne le fichier entier.</summary>
    public static string DescribeIssues(IReadOnlyList<RoomImportIssue> issues)
    {
        var lines = issues
            .Take(MaxIssuesShown)
            .Select(issue => issue.Line == 0 ? issue.Message : $"Ligne {issue.Line} : {issue.Message}")
            .ToList();

        if (issues.Count > MaxIssuesShown)
        {
            lines.Add($"… et {issues.Count - MaxIssuesShown} autre(s) erreur(s).");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private async Task ImportAsync()
    {
        var staff = _session.Current;
        if (staff is null || staff.Role != UserRole.Admin)
        {
            return;
        }

        ErrorMessage = null;
        StatusMessage = null;
        IssuesText = string.Empty;

        var path = _fileDialog.ChooseImportFile();
        if (path is null)
        {
            return;
        }

        var format = FormatFor(path);
        if (format is null)
        {
            ErrorMessage = UnsupportedFileMessage;
            return;
        }

        IsBusy = true;
        try
        {
            if (new FileInfo(path).Length > RoomImportRules.MaxFileBytes)
            {
                ErrorMessage = TooLargeMessage;
                return;
            }

            var content = await File.ReadAllBytesAsync(path);

            await using var scope = _scopeFactory.CreateAsyncScope();
            var importer = scope.ServiceProvider.GetRequiredService<IRoomImportService>();
            var outcome = await importer.ImportAsync(staff.UserId, format.Value, content);

            ShowOutcome(outcome, Path.GetFileName(path));
            _logger.LogInformation("Import de chambres ({Format}) : {Status}", format.Value, outcome.Status);
        }
        catch (Exception ex)
        {
            // Seul le type d'exception est journalisé : le message peut contenir le chemin du fichier.
            _logger.LogError("Échec technique de l'import des chambres ({Format}) : {ErrorType}", format.Value, ex.GetType().Name);
            ErrorMessage = TechnicalErrorMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowOutcome(RoomImportOutcome outcome, string fileName)
    {
        switch (outcome.Status)
        {
            case RoomImportStatus.Imported:
                StatusMessage = $"{outcome.CreatedCount} chambre(s) importée(s) depuis {fileName}.";
                break;
            case RoomImportStatus.NotAuthorized:
                ErrorMessage = NotAdminMessage;
                break;
            case RoomImportStatus.FileUnreadable:
                ErrorMessage = outcome.FileMessage ?? TechnicalErrorMessage;
                break;
            case RoomImportStatus.Rejected:
                ErrorMessage = RejectedMessage;
                IssuesText = DescribeIssues(outcome.Issues);
                break;
        }
    }
}
