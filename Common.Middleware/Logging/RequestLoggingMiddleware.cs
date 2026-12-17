
using System.Diagnostics;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Common.Middleware.Logging
{
    public class RequestLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;
        private readonly string _applicationName;

        public RequestLoggingMiddleware(
            RequestDelegate next,
            ILogger<RequestLoggingMiddleware> logger)
            : this(next, logger, null)
        {
        }

        public RequestLoggingMiddleware(
            RequestDelegate next,
            ILogger<RequestLoggingMiddleware> logger,
            string? applicationName)
        {
            _next = next;
            _logger = logger;
            _applicationName = string.IsNullOrWhiteSpace(applicationName)
                ? Assembly.GetEntryAssembly()?.GetName().Name ?? "Unknown"
                : applicationName;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var stopwatch = Stopwatch.StartNew();

            var traceId = Activity.Current?.TraceId.ToString()
                          ?? context.TraceIdentifier;

            var host = context.Request.Host.ToString();
            var method = context.Request.Method;
            var path = context.Request.Path.ToString();
            var clientIP =
                context.Connection.RemoteIpAddress?.ToString() ?? "N/A";

            var environment =
                Environment.GetEnvironmentVariable(
                    "ASPNETCORE_ENVIRONMENT") ?? "Unknown";

            var requestLog = $@"
============================================================
HTTP REQUEST
============================================================
Timestamp       : {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}
Level           : INFORMATION
Application     : {_applicationName}
Environment     : {environment}

Method          : {method}
URL             : {context.Request.Scheme}://{host}{path}
Client IP       : {clientIP}
TraceId         : {traceId}
============================================================";

            _logger.LogInformation("{RequestLog}", requestLog);

            try
            {
                await _next(context);
            }
            finally
            {
                stopwatch.Stop();

                var responseLog = $@"
============================================================
HTTP RESPONSE
============================================================
Timestamp       : {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}
Level           : INFORMATION
Application     : {_applicationName}

Method          : {method}
URL             : {path}
HTTP Status     : {context.Response.StatusCode}
Duration        : {stopwatch.ElapsedMilliseconds} ms
TraceId         : {traceId}
============================================================";

                _logger.LogInformation("{ResponseLog}", responseLog);
            }
        }
    }
}
