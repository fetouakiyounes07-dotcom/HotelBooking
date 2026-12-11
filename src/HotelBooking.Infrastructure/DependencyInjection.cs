using HotelBooking.Application.Abstractions;
using HotelBooking.Domain.Entities;
using HotelBooking.Infrastructure.Accounts;
using HotelBooking.Infrastructure.Availability;
using HotelBooking.Infrastructure.Customers;
using HotelBooking.Infrastructure.Exports;
using HotelBooking.Infrastructure.Email;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Reservations;
using HotelBooking.Infrastructure.Restaurant;
using HotelBooking.Infrastructure.Rooms;
using HotelBooking.Infrastructure.Payments;
using HotelBooking.Infrastructure.Alerts;
using HotelBooking.Infrastructure.Spa;
using HotelBooking.Infrastructure.Vouchers;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HotelBooking.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Enregistre la persistance et les services de réservation, tous dans la même portée
    /// pour partager le DbContext (et donc la transaction) de la requête.
    /// Pas d'EnableRetryOnFailure : il est incompatible avec les transactions ouvertes par le code,
    /// les relances sont gérées par ReservationRepository et RestaurantBookingService.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, string publicBaseUrl = ReservationVoucherService.DefaultPublicBaseUrl)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        VoucherPdfSettings.Configure();

        services.AddDbContext<HotelDbContext>(options => options.UseSqlServer(connectionString));

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IReferenceGenerator, SqlReferenceGenerator>();
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IRestaurantReferenceGenerator, SqlReferenceGenerator>();
        services.AddScoped<IRestaurantAvailabilityService, RestaurantAvailabilityService>();
        services.AddScoped<IRestaurantBookingService, RestaurantBookingService>();
        services.AddScoped<IRestaurantTableManagement, RestaurantTableManagement>();
        services.AddScoped<IRoomCatalog, RoomCatalog>();
        services.AddScoped<IRoomTypeManagement, RoomTypeManagement>();
        services.AddScoped<IRoomAvailabilityManagement, RoomAvailabilityManagement>();
        services.AddScoped<IPaymentManagement, PaymentManagement>();
        services.AddScoped<IDashboardQueries, HotelBooking.Infrastructure.Dashboard.DashboardQueries>();
        services.AddScoped<IStaffManagement, HotelBooking.Infrastructure.Staff.StaffManagement>();
        services.AddScoped<IRoomImportService, HotelBooking.Infrastructure.Imports.RoomImportService>();
        services.AddScoped<IOperationalAlerts, OperationalAlerts>();
        services.AddScoped<ISpaCatalog, SpaCatalog>();
        services.AddScoped<ISpaBookingRequestRepository, SpaBookingRequestRepository>();
        services.AddScoped<ISpaRequestDecisionService, SpaRequestDecisionService>();
        services.AddScoped<ICustomerDirectory, CustomerDirectory>();
        services.AddScoped<ICustomerBackOffice, CustomerBackOffice>();
        services.AddScoped<IReservationBackOffice, ReservationBackOffice>();
        services.AddScoped<IReservationVoucherService>(sp => new ReservationVoucherService(
            sp.GetRequiredService<HotelDbContext>(),
            sp.GetRequiredService<ILogger<ReservationVoucherService>>(),
            publicBaseUrl));
        services.AddScoped<IReservationExportService, ReservationExportService>();

        services.TryAddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<IUserAccountService, UserAccountService>();
        services.AddScoped<IAdminBootstrapService, AdminBootstrapService>();
        services.AddScoped<IRegistrationService, RegistrationService>();

        return services;
    }

    /// <summary>
    /// E-mails en arrière-plan (confirmation de réservation, décision sur une demande de soin) : file bornée
    /// dans la table OutboxMessages (même transaction que la décision), worker qui l'envoie, SMTP et composition dans la portée du DbContext.
    /// Utilisé par le front-office et le back-office. L'appelant enregistre et valide SmtpOptions (section « Smtp »).
    /// </summary>
    public static IServiceCollection AddEmailNotifications(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddHostedService<OutboxWorker>();

        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<ReservationConfirmationEmailProcessor>();
        services.AddScoped<SpaRequestDecisionEmailProcessor>();
        services.AddScoped<RestaurantBookingEmailProcessor>();

        return services;
    }
}
