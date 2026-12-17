using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Common.Middleware.Exceptions;
namespace Common.Middleware.Exceptions;

public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException)
            when (context.RequestAborted.IsCancellationRequested)
        {
            // Client cancelled the request.
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                _logger.LogError(
                    exception,
                    "Response already started. TraceId: {TraceId}",
                    context.TraceIdentifier);

                throw;
            }

            await HandleExceptionAsync(context, exception);
        }
    }


    private async Task HandleExceptionAsync(
        HttpContext context,
        Exception exception)
    {
        var statusCode = exception is ApiException apiException
            ? apiException.StatusCode
            : StatusCodes.Status500InternalServerError;

        var errorCode = exception is ApiException customException
            ? customException.ErrorCode
            : "INTERNAL_SERVER_ERROR";

        var message = exception is ApiException knownException
            ? knownException.Message
            : "An unexpected error occurred.";

        // Log exception
        _logger.LogError(
            exception,
            "API Exception. StatusCode: {StatusCode}, ErrorCode: {ErrorCode}, TraceId: {TraceId}",
            statusCode,
            errorCode,
            context.TraceIdentifier);

        // Create standard error response
        var errorResponse = new
        {
            type = "about:blank",
            title = GetTitle(statusCode),
            status = statusCode,
            detail = message,
            instance = context.Request.Path.Value,
            errorCode = errorCode,
            traceId = context.TraceIdentifier
        };

        // Prepare HTTP response
        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        // Serialize response without WriteAsJsonAsync
        await JsonSerializer.SerializeAsync(
            context.Response.Body,
            errorResponse,
            cancellationToken: context.RequestAborted);
    }


    private static string GetTitle(int statusCode)
    {
        return statusCode switch
        {
            400 => "Bad Request",
            401 => "Unauthorized",
            403 => "Forbidden",
            404 => "Not Found",
            405 => "Method Not Allowed",
            408 => "Request Timeout",
            409 => "Conflict",
            410 => "Gone",
            413 => "Payload Too Large",
            415 => "Unsupported Media Type",
            422 => "Unprocessable Entity",
            429 => "Too Many Requests",
            500 => "Internal Server Error",
            501 => "Not Implemented",
            502 => "Bad Gateway",
            503 => "Service Unavailable",
            504 => "Gateway Timeout",
            _ => "Request Failed"
        };
    }
}
