using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Department.API.DTOs;
using Employee.API.Models;
using Employee.API.Services;
using Microsoft.Extensions.Configuration;

namespace EmployeeManagement.IntegrationTests.DepartmentApi;

public class DepartmentEndpointsIntegrationTests : IClassFixture<DepartmentApiWebApplicationFactory>
{
    private readonly DepartmentApiWebApplicationFactory _factory;

    public DepartmentEndpointsIntegrationTests(DepartmentApiWebApplicationFactory factory)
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

        var tokenService = new JwtTokenService(config);
        return tokenService.GenerateToken(new JwtUser
        {
            UserId = 1,
            UserName = "integration_user",
            Email = "integration_user@example.com",
            Role = "User"
        });
    }

    [Fact]
    public async Task GetAll_WithoutJwtToken_Returns401Unauthorized()
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync("/api/v1/Department/GetAll");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_WithInvalidJwtToken_Returns401Unauthorized()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.jwt.token");

        // Act
        var response = await client.GetAsync("/api/v1/Department/GetAll");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DepartmentCrudEndpoints_WithValidJwt_PerformFullLifecycle()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateValidJwtToken());

        var createDto = new DepartmentRequestDto
        {
            DepartmentName = "Software Engineering",
            IsActive = true
        };

        // Act 1: Create
        var createResponse = await client.PostAsJsonAsync("/api/v1/Department/Create", createDto);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<DepartmentResponseDto>();
        Assert.NotNull(created);
        Assert.True(created.DepartmentId > 0);
        Assert.Equal("Software Engineering", created.DepartmentName);

        // Act 2: GetAll
        var getAllResponse = await client.GetAsync("/api/v1/Department/GetAll");
        Assert.Equal(HttpStatusCode.OK, getAllResponse.StatusCode);
        var list = await getAllResponse.Content.ReadFromJsonAsync<List<DepartmentResponseDto>>();
        Assert.NotNull(list);
        Assert.Contains(list, d => d.DepartmentId == created.DepartmentId);

        // Act 3: GetById
        var getByIdResponse = await client.GetAsync($"/api/v1/Department/GetById/{created.DepartmentId}");
        Assert.Equal(HttpStatusCode.OK, getByIdResponse.StatusCode);
        var fetched = await getByIdResponse.Content.ReadFromJsonAsync<DepartmentResponseDto>();
        Assert.Equal("Software Engineering", fetched!.DepartmentName);

        // Act 4: Update
        var updateDto = new DepartmentRequestDto
        {
            DepartmentName = "Cloud Platform",
            IsActive = false
        };
        var updateResponse = await client.PutAsJsonAsync($"/api/v1/Department/Update/{created.DepartmentId}", updateDto);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<DepartmentResponseDto>();
        Assert.Equal("Cloud Platform", updated!.DepartmentName);
        Assert.False(updated.IsActive);

        // Act 5: Delete
        var deleteResponse = await client.DeleteAsync($"/api/v1/Department/Delete/{created.DepartmentId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        // Verify deleted department returns 404 NotFound
        var afterDelete = await client.GetAsync($"/api/v1/Department/GetById/{created.DepartmentId}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidModelState_Returns400BadRequest()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateValidJwtToken());

        var invalidDto = new DepartmentRequestDto
        {
            DepartmentName = "A", // violates [StringLength(100, MinimumLength = 2)]
            IsActive = true
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/Department/Create", invalidDto);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MissingDepartmentId_GetUpdateDelete_Return404NotFound()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateValidJwtToken());

        // Act
        var getMissing = await client.GetAsync("/api/v1/Department/GetById/99999");
        var updateMissing = await client.PutAsJsonAsync("/api/v1/Department/Update/99999", new DepartmentRequestDto
        {
            DepartmentName = "Missing",
            IsActive = true
        });
        var deleteMissing = await client.DeleteAsync("/api/v1/Department/Delete/99999");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, getMissing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, updateMissing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deleteMissing.StatusCode);
    }
}
