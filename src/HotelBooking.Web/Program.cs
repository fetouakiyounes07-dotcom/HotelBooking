using HotelBooking.Infrastructure;
using HotelBooking.Infrastructure.Email;
using HotelBooking.Web.Logging;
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
    var logDirectory = FrontOfficeLogging.LogDirectory(builder.Environment.ContentRootPath);
    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .WriteTo.AddDailyFile(logDirectory));

    var connectionString = builder.Configuration.GetConnectionString("HotelBooking");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException("Chaîne de connexion « ConnectionStrings:HotelBooking » introuvable.");
    }

    var publicBaseUrl = builder.Configuration["Vouchers:PublicBaseUrl"];
    builder.Services.AddInfrastructure(
        connectionString,
        string.IsNullOrWhiteSpace(publicBaseUrl)
            ? HotelBooking.Infrastructure.Vouchers.ReservationVoucherService.DefaultPublicBaseUrl
            : publicBaseUrl);

    // E-mails (confirmation de réservation, décision sur une demande de soin) : la requête ne fait que déposer
    // le type et l'identifiant dans la file, l'envoi SMTP se fait en arrière-plan. Configuration validée dès le démarrage.
    // Smtp:UserName et Smtp:Password viennent de dotnet user-secrets (ou de l'environnement), jamais d'appsettings.
    builder.Services.AddOptions<SmtpOptions>()
        .Bind(builder.Configuration.GetSection(SmtpOptions.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();
    builder.Services.AddEmailNotifications();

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

    app.UseStatusCodePagesWithReExecute("/Home/StatusCodePage", "?code={0}");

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
