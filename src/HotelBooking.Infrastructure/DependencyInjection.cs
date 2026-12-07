using HotelBooking.Application.Abstractions;
using HotelBooking.Domain.Entities;
using HotelBooking.Infrastructure.Accounts;
using HotelBooking.Infrastructure.Availability;
using HotelBooking.Infrastructure.Customers;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Reservations;
using HotelBooking.Infrastructure.Rooms;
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
    /// les relances sont gérées par ReservationRepository.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<HotelDbContext>(options => options.UseSqlServer(connectionString));

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IReferenceGenerator, SqlReferenceGenerator>();
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IRoomCatalog, RoomCatalog>();
        services.AddScoped<ICustomerDirectory, CustomerDirectory>();

        services.TryAddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<IUserAccountService, UserAccountService>();
        services.AddScoped<IAdminBootstrapService, AdminBootstrapService>();
        services.AddScoped<IRegistrationService, RegistrationService>();

        return services;
    }
}
