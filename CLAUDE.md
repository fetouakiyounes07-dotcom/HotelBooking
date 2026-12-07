\# HotelBooking : instructions pour Claude Code



\## Architecture

\- Solution : HotelBooking.sln

\- src/HotelBooking.Domain : entités, énums, règles métier. AUCUNE dépendance externe.

\- src/HotelBooking.Application : interfaces, DTO, services, PagedResult<T>. Dépend de Domain uniquement.

\- src/HotelBooking.Infrastructure : EF Core, configurations, migrations, email, Serilog. Dépend de Application.

\- src/HotelBooking.Wpf : back-office (Windows uniquement). Dépend de Application et Infrastructure.

\- src/HotelBooking.Web : front-office ASP.NET Core MVC. Dépend de Application et Infrastructure.

\- tests/HotelBooking.Domain.Tests : xUnit + FluentAssertions.



\## Règles de code

\- Cible : .NET 8, C# 12, nullable activé. Code complet et compilable, pas de pseudo-code.

\- Règles métier écrites UNE seule fois dans Domain/Rules et réutilisées partout.

\- Intervalles de séjour demi-ouverts \[CheckIn, CheckOut). Utiliser DateOnly.

\- Chevauchement : toute création ou modification de réservation vérifie la disponibilité

&#x20; (Reservations occupantes + RoomBlocks) dans une transaction Serializable.

\- Tarifs figés dans la réservation (NightlyPrice, TotalAmount). Jamais recalculés à l'affichage.

\- Listes : filtrage, tri et pagination côté serveur (ToPagedResultAsync).

\- Emails : asynchrones (async/await), jamais bloquants pour la requête HTTP.

\- Logs : Serilog structuré, jamais de données personnelles en clair dans les logs.

\- Mots de passe : PasswordHasher<User> uniquement, jamais en clair ni en base.


## Développement

- Le cookie d'authentification du front-office (HotelBooking.Web) est Secure : lancer le site en HTTPS (profil « https » de launchSettings.json).
- Une fois par poste, faire confiance au certificat de développement HTTPS : `dotnet dev-certs https --trust`
