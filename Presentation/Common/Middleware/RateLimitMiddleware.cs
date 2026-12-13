using Application.Common.Interfaces;
using Application.Security.Contracts;
using Presentation.Common.Options;
using System.Globalization;

namespace Presentation.Common.Middleware;

public class RateLimitMiddleware(
    RequestDelegate next,
    ILogger<RateLimitMiddleware> logger,
    IServiceScopeFactory scopeFactory,
    IOptions<RateLimitMiddlewareOptions> options)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<RateLimitMiddleware> _logger = logger;
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly RateLimitMiddlewareOptions _options = options.Value;

    public async Task InvokeAsync(HttpContext context)
    {
        // A missing client IP must not bypass limiting: such callers share a
        // strict "unknown" bucket instead of being waved through.
        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        using var scope = _scopeFactory.CreateScope();
        var rateLimitService = scope.ServiceProvider.GetRequiredService<IRateLimitService>();
        var currentUserService = scope.ServiceProvider.GetRequiredService<ICurrentUserService>();

        var (key, maxAttempts) = ResolveRateLimitPolicy(currentUserService, clientIp);

        var (isLimited, retryAfter) = await rateLimitService.IsLimitedAsync(key, maxAttempts, _options.WindowMinutes);

        if (isLimited)
        {
            _logger.LogWarning("Rate limit exceeded for {Key}", key);
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.Append(
                "Retry-After",
                ((int)Math.Ceiling((retryAfter ?? TimeSpan.Zero).TotalSeconds)).ToString(CultureInfo.InvariantCulture));
            await context.Response.WriteAsync("Too many requests. Please try again later.");
            return;
        }

        await _next(context);
    }

    private (string key, int maxAttempts) ResolveRateLimitPolicy(
        ICurrentUserService currentUserService,
        string clientIp)
    {
        if (currentUserService.IsAuthenticated)
            return ($"rl_user_{currentUserService.UserId!.Value}", _options.AuthenticatedMaxAttempts);

        var (key, limit) = ($"rl_ip_{clientIp}", _options.AnonymousMaxAttempts);

        // Tighten the shared bucket for callers we cannot identify.
        return clientIp == "unknown"
            ? ($"rl_ip_unknown", _options.UnknownIpMaxAttempts)
            : (key, limit);
    }
}
