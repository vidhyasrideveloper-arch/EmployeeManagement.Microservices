using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Department.API.DTOs;
using Employee.API.DTOs;
using Notification.API.Models;
using Project.API.DTOs;

namespace EmployeeManagement.IntegrationTests.ApiGateway;

public class ApiGatewayIntegrationTests : IClassFixture<ApiGatewayWebApplicationFactory>
{
    private readonly ApiGatewayWebApplicationFactory _factory;

    public ApiGatewayIntegrationTests(ApiGatewayWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static async Task<string> RegisterAndLoginViaGatewayAsync(HttpClient client, string suffix)
    {
        var email = $"gw_{suffix}@example.com";
        var registerResponse = await client.PostAsJsonAsync("/employee/api/v1/Auth/Register/Register", new RegisterRequestDto
        {
            UserName = $"gw_{suffix}",
            Email = email,
            Password = "Password@123",
            Role = "User"
        });
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync("/employee/api/v1/Auth/Login/Login", new LoginRequestDto
        {
            Email = email,
            Password = "Password@123"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var payload = await loginResponse.Content.ReadFromJsonAsync<JsonElement>();
        return payload.GetProperty("accessToken").GetString()!;
    }

    [Fact]
    public async Task RootEndpoint_ReturnsGatewayRunningMessage()
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync("/");
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("API Gateway is Running", body);
    }

    [Fact]
    public async Task AggregatedSwaggerJson_DoesNotIncludeGatewayRootAndContainsAllFourMicroservices()
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync("/swagger/aggregated/v1/swagger.json");
        var json = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var paths = JsonNode.Parse(json)!["paths"]!.AsObject();
        Assert.False(paths.ContainsKey("/"));
        Assert.True(paths.ContainsKey("/employee/api/v1/Employee/GetAll"));
        Assert.True(paths.ContainsKey("/department/api/v1/Department/GetAll"));
        Assert.True(paths.ContainsKey("/project/api/v1/Project/GetAll"));
        Assert.True(paths.ContainsKey("/notification/api/v1/Notification/Health"));
    }

    [Fact]
    public async Task GatewayRoutes_WithoutJwtToken_Return401UnauthorizedForProtectedApisAnd200ForHealth()
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        var employeeResp = await client.GetAsync("/employee/api/v1/Employee/GetAll");
        var departmentResp = await client.GetAsync("/department/api/v1/Department/GetAll");
        var projectResp = await client.GetAsync("/project/api/v1/Project/GetAll");
        var healthResp = await client.GetAsync("/notification/api/v1/Notification/Health");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, employeeResp.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, departmentResp.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, projectResp.StatusCode);
        Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);
    }

    [Fact]
    public async Task GatewayRoutes_WithValidJwtToken_RouteToAllFourMicroservicesSuccessfully()
    {
        // Arrange
        using var client = _factory.CreateClient();
        var token = await RegisterAndLoginViaGatewayAsync(client, Guid.NewGuid().ToString("N")[..8]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act: Create Employee -> Department -> Project -> Send Notification through YARP Gateway
        var empCreate = await client.PostAsJsonAsync("/employee/api/v1/Employee/Create", new EmployeeRequestDto
        {
            FullName = "Gateway Employee",
            Email = "gw.emp@example.com",
            Salary = 50000m,
            DepartmentId = 1,
            IsActive = true
        });
        var deptCreate = await client.PostAsJsonAsync("/department/api/v1/Department/Create", new DepartmentRequestDto
        {
            DepartmentName = "Gateway Engineering",
            IsActive = true
        });
        var projCreate = await client.PostAsJsonAsync("/project/api/v1/Project/Create", new ProjectRequestDto
        {
            ProjectName = "Gateway Project",
            Status = "In Progress"
        });
        var notifySend = await client.PostAsJsonAsync("/notification/api/v1/Notification/Send", new Notification.API.Models.NotificationMessage
        {
            EmployeeId = 1,
            EmployeeName = "Gateway Employee",
            Email = "gw.emp@example.com",
            Subject = "Welcome",
            Message = "Created via Gateway"
        });

        // Assert
        Assert.Equal(HttpStatusCode.OK, empCreate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, deptCreate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, projCreate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, notifySend.StatusCode);
    }

    [Fact]
    public async Task UnknownGatewayRoute_Returns404NotFound()
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync("/unknown-service/api/v1/Test");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
