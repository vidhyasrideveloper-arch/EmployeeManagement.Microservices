using Microsoft.AspNetCore.Http;
namespace Common.Middleware.Exceptions;

public interface IExceptionLogWriter
{
    Task LogAsync(
        Exception exception,
        HttpContext context,
        int statusCode,
        string errorCode,
        CancellationToken cancellationToken);
}
