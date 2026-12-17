
using Common.Middleware.Exceptions;
using Common.Middleware.Logging;
using Microsoft.AspNetCore.Builder;

namespace Common.Middleware.Extensions;

public static class MiddlewareExtensions
{
    public static IApplicationBuilder UseCommonMiddleware(
        this IApplicationBuilder app)
    {
        app.UseMiddleware<RequestLoggingMiddleware>();

        app.UseMiddleware<GlobalExceptionMiddleware>();

        return app;
    }
}
