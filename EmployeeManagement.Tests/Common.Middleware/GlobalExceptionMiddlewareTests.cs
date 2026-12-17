using System.Text.Json;
using Common.Middleware.Exceptions;
using Common.Middleware.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;

namespace EmployeeManagement.Tests.CommonMiddleware;

public class GlobalExceptionMiddlewareTests
{
    private static DefaultHttpContext CreateHttpContext(string path = "/api/v1/Employee/GetAll")
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.Method = "GET";
        context.Response.Body = new MemoryStream();
        context.TraceIdentifier = "trace-123";
        return context;
    }

    private static async Task<JsonElement> ReadResponseJsonAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    [Fact]
    public async Task InvokeAsync_NoException_CallsNextAndKeeps200Status()
    {
        // Arrange
        var context = CreateHttpContext();
        var middleware = new GlobalExceptionMiddleware(
            ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                return Task.CompletedTask;
            },
            new Mock<ILogger<GlobalExceptionMiddleware>>().Object);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_ApiExceptionThrown_ReturnsExpectedStatusCodeAndProblemJson()
    {
        // Arrange
        var context = CreateHttpContext("/api/v1/Employee/GetById/99");
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new ApiException("Employee not found.", StatusCodes.Status404NotFound, "EMPLOYEE_NOT_FOUND"),
            new Mock<ILogger<GlobalExceptionMiddleware>>().Object);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);

        var json = await ReadResponseJsonAsync(context);
        Assert.Equal("Not Found", json.GetProperty("title").GetString());
        Assert.Equal(404, json.GetProperty("status").GetInt32());
        Assert.Equal("Employee not found.", json.GetProperty("detail").GetString());
        Assert.Equal("EMPLOYEE_NOT_FOUND", json.GetProperty("errorCode").GetString());
        Assert.Equal("/api/v1/Employee/GetById/99", json.GetProperty("instance").GetString());
        Assert.Equal("trace-123", json.GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task InvokeAsync_UnhandledExceptionThrown_Returns500InternalServerError()
    {
        // Arrange
        var context = CreateHttpContext();
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("Database down"),
            new Mock<ILogger<GlobalExceptionMiddleware>>().Object);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);

        var json = await ReadResponseJsonAsync(context);
        Assert.Equal("Internal Server Error", json.GetProperty("title").GetString());
        Assert.Equal(500, json.GetProperty("status").GetInt32());
        Assert.Equal("An unexpected error occurred.", json.GetProperty("detail").GetString());
        Assert.Equal("INTERNAL_SERVER_ERROR", json.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task InvokeAsync_RequestAbortedCancellation_DoesNotWriteErrorResponse()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var context = CreateHttpContext();
        context.RequestAborted = cts.Token;

        var middleware = new GlobalExceptionMiddleware(
            _ => throw new OperationCanceledException(cts.Token),
            new Mock<ILogger<GlobalExceptionMiddleware>>().Object);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(0, context.Response.Body.Length);
    }

    [Fact]
    public void ApiException_InvalidStatusCode_ThrowsArgumentOutOfRangeException()
    {
        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ApiException("Invalid", 200, "OK_ERR"));
    }

    [Fact]
    public void ApiException_EmptyErrorCode_ThrowsArgumentException()
    {
        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            new ApiException("Invalid", 400, ""));
    }

    [Fact]
    public async Task RequestLoggingMiddleware_ExecutesNextAndPreservesStatusCode()
    {
        // Arrange
        var context = CreateHttpContext();
        var middleware = new RequestLoggingMiddleware(
            ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status201Created;
                return Task.CompletedTask;
            },
            new Mock<ILogger<RequestLoggingMiddleware>>().Object);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status201Created, context.Response.StatusCode);
    }
}
