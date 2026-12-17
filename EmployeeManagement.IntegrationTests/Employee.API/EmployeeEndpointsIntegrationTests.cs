using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Employee.API.DTOs;
using Moq;

namespace EmployeeManagement.IntegrationTests.EmployeeApi;

public class EmployeeEndpointsIntegrationTests : IClassFixture<EmployeeApiWebApplicationFactory>
{
    private readonly EmployeeApiWebApplicationFactory _factory;

    public EmployeeEndpointsIntegrationTests(EmployeeApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<string> RegisterAndLoginAsync(HttpClient client, string uniqueSuffix)
    {
        var email = $"user_{uniqueSuffix}@example.com";
        var registerDto = new RegisterRequestDto
        {
            UserName = $"user_{uniqueSuffix}",
            Email = email,
            Password = "Password@123",
            Role = "User"
        };

        var registerResponse = await client.PostAsJsonAsync("/api/v1/Auth/Register/Register", registerDto);
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var loginDto = new LoginRequestDto
        {
            Email = email,
            Password = "Password@123"
        };

        var loginResponse = await client.PostAsJsonAsync("/api/v1/Auth/Login/Login", loginDto);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var payload = await loginResponse.Content.ReadFromJsonAsync<JsonElement>();
        return payload.GetProperty("accessToken").GetString()!;
    }

    [Fact]
    public async Task GetAll_WithoutJwtToken_Returns401Unauthorized()
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/v1/Employee/GetAll");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_WithInvalidJwtToken_Returns401Unauthorized()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.token.value");

        // Act
        var response = await client.GetAsync("/api/v1/Employee/GetAll");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Auth_RegisterDuplicateOrAdminRoleAndWrongPassword_ReturnExpectedErrors()
    {
        // Arrange
        using var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"dup_{suffix}@example.com";

        var validRegister = new RegisterRequestDto
        {
            UserName = $"dup_{suffix}",
            Email = email,
            Password = "Password@123",
            Role = "User"
        };

        // Act & Assert: first registration succeeds
        var first = await client.PostAsJsonAsync("/api/v1/Auth/Register/Register", validRegister);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // Duplicate registration returns 409 Conflict
        var duplicate = await client.PostAsJsonAsync("/api/v1/Auth/Register/Register", validRegister);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        // Public registration with non-User role returns 400 BadRequest
        var adminRegister = new RegisterRequestDto
        {
            UserName = $"admin_{suffix}",
            Email = $"admin_{suffix}@example.com",
            Password = "Password@123",
            Role = "Admin"
        };
        var adminResponse = await client.PostAsJsonAsync("/api/v1/Auth/Register/Register", adminRegister);
        Assert.Equal(HttpStatusCode.BadRequest, adminResponse.StatusCode);

        // Wrong password returns 401 Unauthorized
        var badLogin = await client.PostAsJsonAsync("/api/v1/Auth/Login/Login", new LoginRequestDto
        {
            Email = email,
            Password = "WrongPassword@123"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);
    }

    [Fact]
    public async Task EmployeeCrudEndpoints_WithValidJwt_PerformFullLifecycleAndPublishNotification()
    {
        // Arrange
        using var client = _factory.CreateClient();
        var token = await RegisterAndLoginAsync(client, Guid.NewGuid().ToString("N")[..8]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var createDto = new EmployeeRequestDto
        {
            FullName = "Integration Test Employee",
            Email = "integration.emp@example.com",
            PhoneNumber = "9876543210",
            Salary = 55000m,
            DepartmentId = 1,
            IsActive = true
        };

        // Act 1: Create
        var createResponse = await client.PostAsJsonAsync("/api/v1/Employee/Create", createDto);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<EmployeeResponseDto>();
        Assert.NotNull(created);
        Assert.True(created.EmployeeId > 0);
        Assert.Equal("Integration Test Employee", created.FullName);

        // Assert RabbitMQ publisher was triggered by HTTP Create
        Assert.Contains(_factory.PublishedMessages, m =>
            m.EmployeeId == created.EmployeeId &&
            m.Email == "integration.emp@example.com");

        // Act 2: GetAll
        var getAllResponse = await client.GetAsync("/api/v1/Employee/GetAll");
        Assert.Equal(HttpStatusCode.OK, getAllResponse.StatusCode);
        var allEmployees = await getAllResponse.Content.ReadFromJsonAsync<List<EmployeeResponseDto>>();
        Assert.NotNull(allEmployees);
        Assert.Contains(allEmployees, e => e.EmployeeId == created.EmployeeId);

        // Act 3: GetById
        var getByIdResponse = await client.GetAsync($"/api/v1/Employee/GetById/{created.EmployeeId}");
        Assert.Equal(HttpStatusCode.OK, getByIdResponse.StatusCode);
        var fetched = await getByIdResponse.Content.ReadFromJsonAsync<EmployeeResponseDto>();
        Assert.Equal("integration.emp@example.com", fetched!.Email);

        // Act 4: Update
        var updateDto = new EmployeeRequestDto
        {
            FullName = "Updated Employee",
            Email = "updated.emp@example.com",
            PhoneNumber = "9123456780",
            Salary = 65000m,
            DepartmentId = 2,
            IsActive = true
        };
        var updateResponse = await client.PutAsJsonAsync($"/api/v1/Employee/Update/{created.EmployeeId}", updateDto);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<EmployeeResponseDto>();
        Assert.Equal("Updated Employee", updated!.FullName);
        Assert.Equal(65000m, updated.Salary);

        // Act 5: Delete
        var deleteResponse = await client.DeleteAsync($"/api/v1/Employee/Delete/{created.EmployeeId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        // Verify deleted employee returns 404 NotFound
        var afterDelete = await client.GetAsync($"/api/v1/Employee/GetById/{created.EmployeeId}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidModelState_Returns400BadRequest()
    {
        // Arrange
        using var client = _factory.CreateClient();
        var token = await RegisterAndLoginAsync(client, Guid.NewGuid().ToString("N")[..8]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var invalidDto = new EmployeeRequestDto
        {
            FullName = "",
            Email = "not-an-email",
            Salary = -100m,
            DepartmentId = 1
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/Employee/Create", invalidDto);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetById_MissingId_Returns404NotFound()
    {
        // Arrange
        using var client = _factory.CreateClient();
        var token = await RegisterAndLoginAsync(client, Guid.NewGuid().ToString("N")[..8]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await client.GetAsync("/api/v1/Employee/GetById/99999");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_MissingId_Returns500ProblemDetailsFromGlobalExceptionMiddleware()
    {
        // Arrange
        using var client = _factory.CreateClient();
        var token = await RegisterAndLoginAsync(client, Guid.NewGuid().ToString("N")[..8]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var updateDto = new EmployeeRequestDto
        {
            FullName = "Ghost",
            Email = "ghost@example.com",
            Salary = 30000m,
            DepartmentId = 1
        };

        // Act
        var response = await client.PutAsJsonAsync("/api/v1/Employee/Update/99999", updateDto);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
