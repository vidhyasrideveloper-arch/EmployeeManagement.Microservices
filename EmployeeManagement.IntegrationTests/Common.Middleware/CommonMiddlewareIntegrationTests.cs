using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Common.Middleware.Exceptions;
using Common.Middleware.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EmployeeManagement.IntegrationTests.CommonMiddleware;

public class CommonMiddlewareIntegrationTests
{
    private static async Task<IHost> StartMiddlewareHostAsync()
    {
        var host = new HostBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureServices(services => services.AddRouting());
                webBuilder.Configure(app =>
                {
                    app.UseCommonMiddleware();
                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapGet("/ok", () => Results.Ok(new { message = "Healthy" }));

                        endpoints.MapGet("/api-error", () =>
                        {
                            throw new ApiException("Resource missing.", StatusCodes.Status404NotFound, "RESOURCE_NOT_FOUND");
                        });

                        endpoints.MapGet("/unhandled-error", () =>
                        {
                            throw new InvalidOperationException("Unexpected SQL failure");
                        });
                    });
                });
            })
            .Build();

        await host.StartAsync();
        return host;
    }

    [Fact]
    public async Task NormalRequest_PassesThroughRequestLoggingAndExceptionMiddleware()
    {
        // Arrange
        using var host = await StartMiddlewareHostAsync();
        using var client = host.GetTestClient();

        // Act
        var response = await client.GetAsync("/ok");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ApiException_ReturnsMappedStatusCodeAndProblemDetailsJson()
    {
        // Arrange
        using var host = await StartMiddlewareHostAsync();
        using var client = host.GetTestClient();

        // Act
        var response = await client.GetAsync("/api-error");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(404, json.GetProperty("status").GetInt32());
        Assert.Equal("Not Found", json.GetProperty("title").GetString());
        Assert.Equal("Resource missing.", json.GetProperty("detail").GetString());
        Assert.Equal("RESOURCE_NOT_FOUND", json.GetProperty("errorCode").GetString());
        Assert.Equal("/api-error", json.GetProperty("instance").GetString());
    }

    [Fact]
    public async Task UnhandledException_Returns500WithSanitizedProblemDetailsJson()
    {
        // Arrange
        using var host = await StartMiddlewareHostAsync();
        using var client = host.GetTestClient();

        // Act
        var response = await client.GetAsync("/unhandled-error");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(500, json.GetProperty("status").GetInt32());
        Assert.Equal("Internal Server Error", json.GetProperty("title").GetString());
        Assert.Equal("An unexpected error occurred.", json.GetProperty("detail").GetString());
        Assert.Equal("INTERNAL_SERVER_ERROR", json.GetProperty("errorCode").GetString());
    }
}
