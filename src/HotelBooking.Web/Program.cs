using HotelBooking.Application.Abstractions;
using HotelBooking.Infrastructure;
using HotelBooking.Infrastructure.Email;
using HotelBooking.Web.Email;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Serilog;

// Journal de démarrage, remplacé par la configuration lue dans appsettings.json une fois l'hôte construit.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Serilog structuré. Rien de personnel n'est journalisé : les services ne loguent que des identifiants,
    // et la journalisation des requêtes ne garde que la méthode, le chemin (sans query string) et le statut.
    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services));

    var connectionString = builder.Configuration.GetConnectionString("HotelBooking");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException("Chaîne de connexion « ConnectionStrings:HotelBooking » introuvable.");
    }

    builder.Services.AddInfrastructure(connectionString);

    // E-mail de confirmation : la requête ne fait que déposer l'identifiant de la réservation dans la file,
    // l'envoi SMTP se fait en arrière-plan. Configuration validée dès le démarrage.
    // Smtp:UserName et Smtp:Password viennent de dotnet user-secrets (ou de l'environnement), jamais d'appsettings.
    builder.Services.AddOptions<SmtpOptions>()
        .Bind(builder.Configuration.GetSection(SmtpOptions.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();
    builder.Services.AddReservationConfirmationEmail();
    builder.Services.AddSingleton<ReservationEmailQueue>();
    builder.Services.AddSingleton<IReservationEmailQueue>(sp => sp.GetRequiredService<ReservationEmailQueue>());
    builder.Services.AddHostedService<ReservationEmailWorker>();

    // Anti-forgery validé sur toutes les requêtes non sûres (POST...), même si un attribut manque sur une action.
    builder.Services.AddControllersWithViews(options =>
    {
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

        // Messages de liaison en français (valeur illisible dans un formulaire ou une query string).
        var messages = options.ModelBindingMessageProvider;
        messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"La valeur « {value} » n'est pas valide pour {field}.");
        messages.SetValueIsInvalidAccessor(value => $"La valeur « {value} » n'est pas valide.");
        messages.SetValueMustBeANumberAccessor(field => $"{field} doit être un nombre.");
        messages.SetValueMustNotBeNullAccessor(field => $"{field} est obligatoire.");
        messages.SetMissingBindRequiredValueAccessor(field => $"{field} est obligatoire.");
    });

    builder.Services.AddAntiforgery(options =>
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
    });

    builder.Services
        .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie(options =>
        {
            options.LoginPath = "/Account/Login";
            options.LogoutPath = "/Account/Logout";
            options.AccessDeniedPath = "/Account/AccessDenied";
            options.Cookie.Name = "HotelBooking.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
        });

    builder.Services.AddAuthorization();

    var app = builder.Build();

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Home/Error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    app.UseStaticFiles();

    app.UseSerilogRequestLogging();

    app.UseRouting();

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}");

    app.Run();
    return 0;
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Arrêt inattendu du front-office");
    return 1;
}
finally
{
    Log.CloseAndFlush();
}
