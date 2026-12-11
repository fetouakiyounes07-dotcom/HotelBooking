using FluentAssertions;
using HotelBooking.Web.Logging;
using Serilog;

namespace HotelBooking.Web.Tests;

public sealed class FrontOfficeLoggingTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "hb-web-logs-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Dossier temporaire : un verrou résiduel n'est pas une erreur du test.
        }
    }

    [Fact]
    public void Logs_live_in_a_logs_folder_under_the_content_root()
    {
        FrontOfficeLogging.LogDirectory(Path.Combine("site", "racine")).Should().Be(Path.Combine("site", "racine", "logs"));
    }

    [Fact]
    public void Retention_is_fourteen_days_like_the_back_office()
    {
        FrontOfficeLogging.RetainedFileCount.Should().Be(14);
        FrontOfficeLogging.FilePattern.Should().Be("frontoffice-.log");
    }

    [Fact]
    public void A_daily_file_receives_the_identifiers_logged_by_services()
    {
        using (var logger = new LoggerConfiguration().WriteTo.AddDailyFile(_directory).CreateLogger())
        {
            logger.Information("Réservation {ReservationId} confirmée pour le compte {UserId}", 42, 7);
        }

        var files = Directory.GetFiles(_directory, "frontoffice-*.log");
        files.Should().ContainSingle();
        Path.GetFileName(files[0]).Should().MatchRegex(@"^frontoffice-\d{8}\.log$");
        File.ReadAllText(files[0]).Should().Contain("Réservation 42 confirmée pour le compte 7");
    }
}
