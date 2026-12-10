using Application.Auth.Features.Shared;
using Application.Security.Contracts;
using Microsoft.Extensions.Options;

namespace Presentation.Common.Filters;

[AttributeUsage(AttributeTargets.Method)]
public sealed class OtpRateLimitAttribute : System.Attribute
{ }

public sealed class OtpRateLimitFilter(
    IRateLimitService rateLimitService,
    ILogger<OtpRateLimitFilter> logger,
    IOptions<AuthOptions> authOptions) : IAsyncActionFilter
{
    private readonly AuthOptions _options = authOptions.Value;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var hasAttribute = context.ActionDescriptor.EndpointMetadata
            .OfType<OtpRateLimitAttribute>()
            .Any();

        if (!hasAttribute)
        {
            await next();
            return;
        }

        var ip = context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var key = $"otp_rl_{ip}";

        var (isLimited, retryAfter) = await rateLimitService.IsLimitedAsync(
            key, _options.OtpIpRateLimitMaxAttempts, _options.OtpRateLimitWindowMinutes);

        if (isLimited)
        {
            logger.LogWarning("OTP rate limit exceeded for IP {Ip}", ip);
            context.HttpContext.Response.Headers.Append("Retry-After", retryAfter.ToString());
            context.Result = new ObjectResult(new { message = "تعداد درخواست‌های OTP بیش از حد مجاز است." })
            {
                StatusCode = StatusCodes.Status429TooManyRequests
            };
            return;
        }

        await next();
    }
}