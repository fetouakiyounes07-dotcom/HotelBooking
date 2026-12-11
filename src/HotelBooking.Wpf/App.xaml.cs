using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using HotelBooking.Infrastructure;
using HotelBooking.Infrastructure.Email;
using HotelBooking.Wpf.Configuration;
using HotelBooking.Wpf.Dialogs;
using HotelBooking.Wpf.Session;
using HotelBooking.Wpf.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Serilog;

namespace HotelBooking.Wpf;

/// <summary>
/// Démarrage du back-office avec l'hébergement générique : configuration (appsettings, user-secrets en
/// développement, variables d'environnement), Serilog, AddInfrastructure et envoi des e-mails en arrière-plan.
/// </summary>
public partial class App : System.Windows.Application
{
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(10);

    private IHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Dates et heures affichées à la française dans toutes les liaisons.
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("fr-FR")));

        var logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HotelBooking", "Logs");
        var logPath = Path.Combine(logDirectory, "backoffice-.log");

        Log.Logger = new LoggerConfiguration()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14, shared: true)
            .CreateBootstrapLogger();

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        try
        {
            _host = BuildHost(e.Args, logPath);

            // Hors du thread de l'interface : le worker d'e-mails ne capture pas le contexte WPF.
            Task.Run(() => _host.StartAsync()).GetAwaiter().GetResult();

            var window = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Échec du démarrage du back-office");
            MessageBox.Show(
                $"Le back-office n'a pas pu démarrer.\n\n{ex.Message}\n\nJournal : {logDirectory}",
                "HotelBooking – Back-office", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            try
            {
                Task.Run(() => _host.StopAsync(ShutdownTimeout)).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Erreur à l'arrêt du back-office");
            }
            finally
            {
                _host.Dispose();
            }
        }

        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static IHost BuildHost(string[] args, string logPath)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory
        });

        // Serilog structuré dans un fichier local. Rien de personnel n'est journalisé : identifiants uniquement.
        builder.Services.AddSerilog((services, configuration) => configuration
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14, shared: true));

        builder.Services.AddInfrastructure(ConnectionStringGuard.GetConnectionString(builder.Configuration));

        // E-mails de décision sur les demandes de soins : file en mémoire et worker, comme au front-office.
        // Smtp:UserName et Smtp:Password viennent de dotnet user-secrets ou de l'environnement, jamais d'appsettings.
        builder.Services.AddOptions<SmtpOptions>()
            .Bind(builder.Configuration.GetSection(SmtpOptions.SectionName))
            .Validate(IsValid, "Section « Smtp » invalide : Host et FromAddress sont obligatoires.")
            .ValidateOnStart();
        builder.Services.AddEmailNotifications();

        builder.Services.AddSingleton<IStaffSession, StaffSession>();
        builder.Services.AddSingleton<IVoucherFileDialog, SaveFileDialogService>();
        builder.Services.AddSingleton<IFileSaveDialog, SaveFileDialogService>();
        builder.Services.AddSingleton<IFileOpenDialog, OpenFileDialogService>();
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<SpaRequestsViewModel>();
        builder.Services.AddTransient<RestaurantTablesViewModel>();
        builder.Services.AddTransient<CustomersViewModel>();
        builder.Services.AddTransient<ReservationsViewModel>();
        builder.Services.AddTransient<RoomTypesViewModel>();
        builder.Services.AddTransient<RoomAvailabilityViewModel>();
        builder.Services.AddTransient<PaymentsViewModel>();
        builder.Services.AddTransient<DashboardViewModel>();
        builder.Services.AddTransient<StaffViewModel>();
        builder.Services.AddTransient<ImportViewModel>();
        builder.Services.AddSingleton<Func<LoginViewModel>>(sp => sp.GetRequiredService<LoginViewModel>);
        builder.Services.AddSingleton<Func<SpaRequestsViewModel>>(sp => sp.GetRequiredService<SpaRequestsViewModel>);
        builder.Services.AddSingleton<Func<RestaurantTablesViewModel>>(sp => sp.GetRequiredService<RestaurantTablesViewModel>);
        builder.Services.AddSingleton<Func<CustomersViewModel>>(sp => sp.GetRequiredService<CustomersViewModel>);
        builder.Services.AddSingleton<Func<ReservationsViewModel>>(sp => sp.GetRequiredService<ReservationsViewModel>);
        builder.Services.AddSingleton<Func<RoomTypesViewModel>>(sp => sp.GetRequiredService<RoomTypesViewModel>);
        builder.Services.AddSingleton<Func<RoomAvailabilityViewModel>>(sp => sp.GetRequiredService<RoomAvailabilityViewModel>);
        builder.Services.AddSingleton<Func<PaymentsViewModel>>(sp => sp.GetRequiredService<PaymentsViewModel>);
        builder.Services.AddSingleton<Func<DashboardViewModel>>(sp => sp.GetRequiredService<DashboardViewModel>);
        builder.Services.AddSingleton<Func<StaffViewModel>>(sp => sp.GetRequiredService<StaffViewModel>);
        builder.Services.AddSingleton<Func<ImportViewModel>>(sp => sp.GetRequiredService<ImportViewModel>);
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        return builder.Build();
    }

    private static bool IsValid(SmtpOptions options)
        => Validator.TryValidateObject(options, new ValidationContext(options), null, validateAllProperties: true);

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Erreur inattendue dans l'interface du back-office");
        MessageBox.Show(
            "Une erreur inattendue s'est produite. L'opération en cours n'a peut-être pas abouti.",
            "HotelBooking – Back-office", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
