namespace Presentation.Common.Options;

/// <summary>
/// Limits enforced by <c>RateLimitMiddleware</c> per window. Defaults keep
/// the long-standing values; raise them via configuration (for example
/// <c>RateLimitMiddleware__AuthenticatedMaxAttempts</c>) for local/e2e runs
/// where a single browser drives far more requests per minute than a real
/// user session.
/// </summary>
public class RateLimitMiddlewareOptions
{
    public const string SectionName = "RateLimitMiddleware";

    public int AuthenticatedMaxAttempts { get; set; } = 200;

    public int AnonymousMaxAttempts { get; set; } = 100;

    public int UnknownIpMaxAttempts { get; set; } = 30;

    public int WindowMinutes { get; set; } = 1;
}
