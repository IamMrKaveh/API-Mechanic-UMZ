using System.ComponentModel.DataAnnotations;

namespace Application.Passkey.Options;

public sealed class PasskeyOptions
{
    public const string SectionName = "Passkey";

    [Required]
    public string RpId { get; init; } = "localhost";

    [Required]
    public string RpName { get; init; } = "Ledka";

    [MinLength(1)]
    public string[] AllowedOrigins { get; init; } = ["http://localhost:4200"];

    [Range(1, 60)]
    public int ChallengeTtlMinutes { get; init; } = 5;

    [Range(1, 60)]
    public int ReauthWindowMinutes { get; init; } = 5;

    [Range(1, 1000)]
    public int LoginRateLimitAttempts { get; init; } = 20;

    [Range(1, 1440)]
    public int LoginRateLimitWindowMinutes { get; init; } = 5;
}
