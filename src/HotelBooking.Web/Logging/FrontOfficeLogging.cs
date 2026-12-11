using Serilog;
using Serilog.Configuration;

namespace HotelBooking.Web.Logging;

/// <summary>
/// Journal de fichiers du front-office : un fichier par jour, 14 jours conservés, comme le back-office.
/// Ne contient que ce que les services écrivent : identifiants, statuts, durées. Aucune donnée personnelle.
/// </summary>
public static class FrontOfficeLogging
{
    public const string FilePattern = "frontoffice-.log";

    public const int RetainedFileCount = 14;

    public const string DirectoryName = "logs";

    /// <summary>Dossier des journaux, à côté du site (ContentRoot).</summary>
    public static string LogDirectory(string contentRootPath) => Path.Combine(contentRootPath, DirectoryName);

    /// <summary>Ajoute le fichier quotidien du front-office dans le dossier donné.</summary>
    public static LoggerConfiguration AddDailyFile(this LoggerSinkConfiguration sinks, string logDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logDirectory);

        return sinks.File(
            Path.Combine(logDirectory, FilePattern),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: RetainedFileCount,
            shared: true);
    }
}
