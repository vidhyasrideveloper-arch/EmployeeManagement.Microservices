using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Employee.API.Models;
using Employee.API.Services;
using Microsoft.Extensions.Configuration;
using Notification.API.Models;

namespace EmployeeManagement.IntegrationTests.NotificationApi;

public class NotificationEndpointsIntegrationTests : IClassFixture<NotificationApiWebApplicationFactory>
{
    private readonly NotificationApiWebApplicationFactory _factory;

    public NotificationEndpointsIntegrationTests(NotificationApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static string GenerateValidJwtToken()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = "MySuperSecureJwtSecretKey2026@DotNet!",
                ["Jwt:Issuer"] = "EmployeeAPI",
                ["Jwt:Audience"] = "EmployeeAPIUsers",
                ["Jwt:ExpiryMinutes"] = "60"
            })
            .Build();

        return new JwtTokenService(config).GenerateToken(new JwtUser
        {
            UserId = 1,
            UserName = "notification_tester",
            Email = "tester@example.com",
            Role = "User"
        });
    }

    [Fact]
    public async Task Health_WithoutJwtToken_Returns200Ok()
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/v1/Notification/Health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Running", json.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Send_WithoutJwtToken_Returns401Unauthorized()
    {
        // Arrange
        using var client = _factory.CreateClient();
        var message = new NotificationMessage
        {
            EmployeeId = 1,
            EmployeeName = "Vidhya",
            Email = "vidhya@example.com",
            Subject = "Test",
            Message = "Hello"
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/Notification/Send", message);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Send_WithInvalidJwtToken_Returns401Unauthorized()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.jwt.token");

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/Notification/Send", new NotificationMessage
        {
            Email = "vidhya@example.com",
            Subject = "Test",
            Message = "Hello"
        });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Send_WithValidJwtAndPayload_Returns200OkAndSendsEmail()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateValidJwtToken());

        var message = new NotificationMessage
        {
            EmployeeId = 42,
            EmployeeName = "Vidhya Sri",
            Email = "vidhya@example.com",
            Subject = "Onboarding",
            Message = "Welcome aboard!"
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/Notification/Send", message);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal(42, json.GetProperty("employeeId").GetInt32());
        Assert.Contains(_factory.SentEmails, e =>
            e.ToEmail == "vidhya@example.com" &&
            e.Subject == "Onboarding");
    }

    [Fact]
    public async Task Send_MissingRequiredFields_Returns400BadRequest()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateValidJwtToken());

        var invalidMessage = new NotificationMessage
        {
            EmployeeId = 1,
            Email = "",
            Subject = "",
            Message = ""
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/Notification/Send", invalidMessage);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Send_InvalidEmailFormatException_Returns500ProblemDetailsFromGlobalExceptionMiddleware()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateValidJwtToken());

        var message = new NotificationMessage
        {
            EmployeeId = 1,
            Email = "invalid-email",
            Subject = "Test",
            Message = "Body"
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/Notification/Send", message);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
