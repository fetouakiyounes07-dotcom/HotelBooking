using HotelBooking.AdminSetup;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Accounts;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

// Création du premier administrateur. Aucun argument accepté : le mot de passe est uniquement saisi au clavier, sans écho.
const int ExitSuccess = 0;
const int ExitRefused = 1;
const int ExitError = 2;

if (args.Length > 0)
{
    Console.Error.WriteLine("Cet outil n'accepte aucun argument : toutes les informations sont saisies de manière interactive.");
    return ExitError;
}

if (Console.IsInputRedirected)
{
    Console.Error.WriteLine("Cet outil doit être lancé dans un terminal interactif : l'entrée standard ne peut pas être redirigée.");
    return ExitError;
}

// Niveau Warning : les logs ne se mélangent pas aux invites de saisie. Aucune donnée personnelle n'est journalisée.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Warning()
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Error)
    .WriteTo.Console(standardErrorFromLevel: LogEventLevel.Verbose)
    .CreateLogger();

try
{
    var configuration = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: false)
        .AddUserSecrets<Program>(optional: true)
        .AddEnvironmentVariables(prefix: "HOTELBOOKING_")
        .Build();

    var connectionString = configuration.GetConnectionString("HotelBooking");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        Console.Error.WriteLine("Chaîne de connexion « ConnectionStrings:HotelBooking » introuvable.");
        return ExitError;
    }

    var services = new ServiceCollection();
    services.AddLogging(builder => builder.ClearProviders().AddSerilog(dispose: false));
    services.AddInfrastructure(connectionString);

    await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

    Console.WriteLine("Création du premier administrateur HotelBooking");
    Console.WriteLine();

    var email = Prompt("E-mail : ");
    var firstName = Prompt("Prénom : ");
    var lastName = Prompt("Nom : ");

    Console.WriteLine($"Mot de passe : entre {UserAccountRules.MinPasswordLength} et {UserAccountRules.MaxPasswordLength} caractères (la saisie n'est pas affichée).");
    var password = ConsolePasswordReader.Read("Mot de passe : ");
    var confirmation = ConsolePasswordReader.Read("Confirmation : ");

    if (!string.Equals(password, confirmation, StringComparison.Ordinal))
    {
        Console.Error.WriteLine("Les deux saisies du mot de passe sont différentes. Aucun compte n'a été créé.");
        return ExitRefused;
    }

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cts.Cancel();
    };

    await using var scope = provider.CreateAsyncScope();
    var bootstrap = scope.ServiceProvider.GetRequiredService<IAdminBootstrapService>();
    var result = await bootstrap.CreateFirstAdminAsync(email, password, firstName, lastName, cts.Token);

    Console.WriteLine();
    switch (result.Status)
    {
        case CreateFirstAdminStatus.Created:
            Console.WriteLine($"Administrateur créé : compte {result.User!.Id}, e-mail {result.User.Email}, " +
                              $"{result.User.FirstName} {result.User.LastName}.");
            return ExitSuccess;

        case CreateFirstAdminStatus.AdminAlreadyExists:
            Console.Error.WriteLine("Un administrateur existe déjà. Aucun compte n'a été créé.");
            return ExitRefused;

        default:
            Console.Error.WriteLine($"Compte refusé : {Describe(result.Error)}");
            return ExitRefused;
    }
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Opération annulée. Aucun compte n'a été créé.");
    return ExitError;
}
catch (SqlException ex)
{
    // Message SQL Server uniquement : il ne contient pas les données saisies.
    Console.Error.WriteLine($"Base de données inaccessible ou non migrée (SQL {ex.Number}) : {ex.Message}");
    Console.Error.WriteLine("Vérifiez la chaîne de connexion et appliquez les migrations (dotnet ef database update).");
    return ExitError;
}
catch (Exception ex)
{
    Log.Error(ex, "Erreur inattendue pendant la création du premier administrateur");
    return ExitError;
}
finally
{
    await Log.CloseAndFlushAsync();
}

static string Prompt(string label)
{
    Console.Write(label);
    return Console.ReadLine() ?? string.Empty;
}

static string Describe(UserAccountError? error) => error switch
{
    UserAccountError.InvalidEmail => "adresse e-mail invalide.",
    UserAccountError.EmailAlreadyUsed => "cette adresse e-mail est déjà utilisée.",
    UserAccountError.PasswordTooShort => $"mot de passe trop court (minimum {UserAccountRules.MinPasswordLength} caractères).",
    UserAccountError.PasswordTooLong => $"mot de passe trop long (maximum {UserAccountRules.MaxPasswordLength} caractères).",
    UserAccountError.RoleRequired => "rôle invalide.",
    UserAccountError.NameRequired => "prénom et nom obligatoires (100 caractères au maximum chacun).",
    _ => "motif inconnu."
};
