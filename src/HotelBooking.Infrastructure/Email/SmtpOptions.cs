using System.ComponentModel.DataAnnotations;

namespace HotelBooking.Infrastructure.Email;

/// <summary>
/// Section « Smtp » de la configuration. UserName et Password ne figurent jamais dans les fichiers appsettings :
/// en développement ils viennent de dotnet user-secrets, en production des variables d'environnement.
/// </summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    [Required(ErrorMessage = "Smtp:Host est obligatoire.")]
    public string Host { get; set; } = string.Empty;

    [Range(1, 65535, ErrorMessage = "Smtp:Port doit être compris entre 1 et 65535.")]
    public int Port { get; set; } = 25;

    public bool EnableSsl { get; set; } = true;

    /// <summary>Facultatif : sans identifiant, l'envoi se fait sans authentification (Papercut, par exemple).</summary>
    public string? UserName { get; set; }

    public string? Password { get; set; }

    [Required(ErrorMessage = "Smtp:FromAddress est obligatoire.")]
    [EmailAddress(ErrorMessage = "Smtp:FromAddress n'est pas une adresse e-mail valide.")]
    public string FromAddress { get; set; } = string.Empty;

    public string? FromName { get; set; }

    [Range(1000, 300_000, ErrorMessage = "Smtp:TimeoutMilliseconds doit être compris entre 1000 et 300000.")]
    public int TimeoutMilliseconds { get; set; } = 30_000;

    /// <summary>Attente entre deux tentatives d'envoi d'un même e-mail.</summary>
    [Range(0, 300, ErrorMessage = "Smtp:RetryDelaySeconds doit être compris entre 0 et 300.")]
    public int RetryDelaySeconds { get; set; } = 5;
}
