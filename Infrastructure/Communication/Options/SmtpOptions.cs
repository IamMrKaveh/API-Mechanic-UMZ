using System.ComponentModel.DataAnnotations;

namespace Infrastructure.Communication.Options;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    [Required(AllowEmptyStrings = false)]
    public string Host { get; init; } = "localhost";

    [Range(1, 65535)]
    public int Port { get; init; } = 587;

    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string FromEmail { get; init; } = "no-reply@ledka.local";

    public string FromName { get; init; } = "Ledka";

    public bool EnableSsl { get; init; } = true;
}
