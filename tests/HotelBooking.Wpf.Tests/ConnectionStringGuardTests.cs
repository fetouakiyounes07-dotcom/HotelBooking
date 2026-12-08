using System.IO;
using FluentAssertions;
using HotelBooking.Wpf.Configuration;
using Microsoft.Extensions.Configuration;

namespace HotelBooking.Wpf.Tests;

public sealed class ConnectionStringGuardTests : IDisposable
{
    private const string Trusted = @"Server=localhost\SQLEXPRESS;Database=HotelBookingDb;Trusted_Connection=True;TrustServerCertificate=True";
    private const string WithPassword = @"Server=localhost\SQLEXPRESS;Database=HotelBookingDb;User Id=app;Password=Secret123!;TrustServerCertificate=True";

    private readonly string _directory = Directory.CreateTempSubdirectory("hotelbooking-wpf-tests-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private IConfigurationRoot BuildFromFile(string connectionString, IDictionary<string, string?>? overrides = null)
    {
        var path = Path.Combine(_directory, "appsettings.json");
        File.WriteAllText(path, $$"""{ "ConnectionStrings": { "HotelBooking": "{{connectionString.Replace(@"\", @"\\")}}" } }""");

        var builder = new ConfigurationBuilder().AddJsonFile(path, optional: false);
        if (overrides is not null)
        {
            builder.AddInMemoryCollection(overrides);
        }

        return builder.Build();
    }

    [Fact]
    public void Windows_authentication_in_appsettings_is_accepted()
    {
        ConnectionStringGuard.GetConnectionString(BuildFromFile(Trusted)).Should().Be(Trusted);
    }

    [Fact]
    public void Password_in_appsettings_is_refused()
    {
        var act = () => ConnectionStringGuard.GetConnectionString(BuildFromFile(WithPassword));

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*mot de passe en clair*")
            .Which.Message.Should().NotContain("Secret123!");
    }

    [Fact]
    public void Password_from_user_secrets_or_environment_is_accepted()
    {
        // Les user-secrets et l'environnement ne sont pas des fichiers appsettings.
        var configuration = BuildFromFile(Trusted, new Dictionary<string, string?>
        {
            ["ConnectionStrings:HotelBooking"] = WithPassword
        });

        ConnectionStringGuard.GetConnectionString(configuration).Should().Be(WithPassword);
    }

    [Fact]
    public void Missing_connection_string_is_refused()
    {
        var act = () => ConnectionStringGuard.GetConnectionString(new ConfigurationBuilder().Build());

        act.Should().Throw<InvalidOperationException>().WithMessage("*ConnectionStrings:HotelBooking*");
    }

    [Theory]
    [InlineData(Trusted, false)]
    [InlineData(WithPassword, true)]
    [InlineData("Server=x;Database=y;Pwd=abc", true)]
    [InlineData("", false)]
    public void ContainsPassword_detects_password_and_pwd(string connectionString, bool expected)
    {
        ConnectionStringGuard.ContainsPassword(connectionString).Should().Be(expected);
    }
}
