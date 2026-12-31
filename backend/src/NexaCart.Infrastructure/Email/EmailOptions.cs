using System.ComponentModel.DataAnnotations;

namespace NexaCart.Infrastructure.Email;

/// <summary>Emails go to the SMTP server when there is one, otherwise to files.</summary>
public sealed class EmailOptions : IValidatableObject
{
    public const string SectionName = "Email";

    [Required, EmailAddress]
    public string From { get; init; } = "";

    [Required]
    public string FromName { get; init; } = "";

    /// <summary>Address of the web application, which the links in the emails open.</summary>
    [Required, Url]
    public string WebBaseUrl { get; init; } = "";

    /// <summary>Stops a stranger from filling someone's inbox with links they didn't ask for.</summary>
    [Range(0, 3600)]
    public int LinkCooldownSeconds { get; init; } = 60;

    /// <summary>How often to look for new notifications, which are sent by email too.</summary>
    [Range(1, 3600)]
    public int CheckSeconds { get; init; } = 10;

    /// <summary>For development: the folder that receives the emails as .eml files.</summary>
    public string? PickupDirectory { get; init; }

    public SmtpOptions Smtp { get; init; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrEmpty(Smtp.Host) && string.IsNullOrEmpty(PickupDirectory))
        {
            yield return new ValidationResult("Email needs either Smtp:Host or PickupDirectory.");
        }
    }
}

public sealed class SmtpOptions
{
    public string? Host { get; init; }

    public int Port { get; init; } = 587;

    public string? UserName { get; init; }

    /// <summary>Comes from appsettings.Local.json or environment variables, never from the repository.</summary>
    public string? Password { get; init; }

    /// <summary>Only turn this off for a test server on the same machine.</summary>
    public bool UseTls { get; init; } = true;
}
