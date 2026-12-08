using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace HotelBooking.Wpf.Configuration;

/// <summary>
/// La chaîne de connexion des fichiers appsettings ne doit contenir aucun mot de passe en clair :
/// authentification Windows (Trusted_Connection) dans les fichiers, ou chaîne complète fournie par
/// dotnet user-secrets (développement) ou la variable d'environnement ConnectionStrings__HotelBooking.
/// </summary>
public static class ConnectionStringGuard
{
    public const string ConnectionStringName = "HotelBooking";
    private const string Key = "ConnectionStrings:" + ConnectionStringName;

    /// <summary>Renvoie la chaîne de connexion effective, ou lève InvalidOperationException avec un message clair.</summary>
    public static string GetConnectionString(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"Chaîne de connexion « {Key} » introuvable.");
        }

        if (configuration is IConfigurationRoot root)
        {
            foreach (var provider in root.Providers.OfType<FileConfigurationProvider>())
            {
                if (provider.TryGet(Key, out var fromFile) && ContainsPassword(fromFile))
                {
                    throw new InvalidOperationException(
                        $"La chaîne de connexion « {Key} » du fichier {provider.Source.Path} contient un mot de passe en clair. " +
                        "Utilisez l'authentification Windows, ou placez la chaîne complète dans dotnet user-secrets " +
                        "ou dans la variable d'environnement ConnectionStrings__HotelBooking.");
                }
            }
        }

        return connectionString;
    }

    /// <summary>Vrai si la chaîne renseigne un mot de passe (Password ou Pwd).</summary>
    public static bool ContainsPassword(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return false;
        }

        try
        {
            return !string.IsNullOrEmpty(new SqlConnectionStringBuilder(connectionString).Password);
        }
        catch (ArgumentException)
        {
            // Chaîne illisible : on ne peut pas prouver l'absence de mot de passe.
            return true;
        }
    }
}
