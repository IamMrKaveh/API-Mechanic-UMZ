using Microsoft.AspNetCore.Antiforgery;

namespace Presentation.Common.Filters;

[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireAntiforgeryTokenAttribute : System.Attribute
{
}

public sealed class AntiforgeryValidationFilter(
    IAntiforgery antiforgery,
    ILogger<AntiforgeryValidationFilter> logger) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
            || HttpMethods.IsTrace(method))
        {
            return;
        }

        var hasAttribute = context.ActionDescriptor.EndpointMetadata
            .OfType<RequireAntiforgeryTokenAttribute>()
            .Any();

        if (!hasAttribute)
            return;

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException ex)
        {
            logger.LogWarning(
                ex,
                "Antiforgery validation failed for {Method} {Path}",
                context.HttpContext.Request.Method,
                context.HttpContext.Request.Path);
            context.Result = new Microsoft.AspNetCore.Mvc.StatusCodeResult(StatusCodes.Status400BadRequest);
        }
    }
}
