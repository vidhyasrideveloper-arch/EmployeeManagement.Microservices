
using Common.Middleware.Exceptions;
using Common.Middleware.Logging;
using Microsoft.AspNetCore.Builder;

namespace Common.Middleware.Extensions;

public static class MiddlewareExtensions
{
    public static IApplicationBuilder UseCommonMiddleware(
        this IApplicationBuilder app,
        string? applicationName = null)
    {
        if (string.IsNullOrWhiteSpace(applicationName))
        {
            app.UseMiddleware<RequestLoggingMiddleware>();
        }
        else
        {
            app.UseMiddleware<RequestLoggingMiddleware>(applicationName);
        }

        app.UseMiddleware<GlobalExceptionMiddleware>();

        return app;
    }
}
