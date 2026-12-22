namespace Application.Push.Options;

public sealed class VapidOptions
{
    public const string SectionName = "Vapid";

    public string Subject { get; init; } = "mailto:admin@ledka.local";
    public string PublicKey { get; init; } = string.Empty;
    public string PrivateKey { get; init; } = string.Empty;
}
