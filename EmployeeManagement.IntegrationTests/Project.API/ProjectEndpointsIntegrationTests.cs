using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Employee.API.Models;
using Employee.API.Services;
using Microsoft.Extensions.Configuration;
using Project.API.DTOs;

namespace EmployeeManagement.IntegrationTests.ProjectApi;

public class ProjectEndpointsIntegrationTests : IClassFixture<ProjectApiWebApplicationFactory>
{
    private readonly ProjectApiWebApplicationFactory _factory;

    public ProjectEndpointsIntegrationTests(ProjectApiWebApplicationFactory factory)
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
        var response = await client.GetAsync("/api/v1/Project/GetAll");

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
        var response = await client.GetAsync("/api/v1/Project/GetAll");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProjectCrudEndpoints_WithValidJwt_PerformFullLifecycle()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateValidJwtToken());

        var createDto = new ProjectRequestDto
        {
            ProjectName = "Microservices Gateway",
            Description = "YARP Gateway Integration",
            StartDate = new DateTime(2026, 1, 10),
            EndDate = new DateTime(2026, 6, 30),
            Status = "In Progress"
        };

        // Act 1: Create
        var createResponse = await client.PostAsJsonAsync("/api/v1/Project/Create", createDto);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ProjectResponseDto>();
        Assert.NotNull(created);
        Assert.True(created.ProjectId > 0);
        Assert.Equal("Microservices Gateway", created.ProjectName);

        // Act 2: GetAll
        var getAllResponse = await client.GetAsync("/api/v1/Project/GetAll");
        Assert.Equal(HttpStatusCode.OK, getAllResponse.StatusCode);
        var list = await getAllResponse.Content.ReadFromJsonAsync<List<ProjectResponseDto>>();
        Assert.NotNull(list);
        Assert.Contains(list, p => p.ProjectId == created.ProjectId);

        // Act 3: GetById
        var getByIdResponse = await client.GetAsync($"/api/v1/Project/GetById/{created.ProjectId}");
        Assert.Equal(HttpStatusCode.OK, getByIdResponse.StatusCode);
        var fetched = await getByIdResponse.Content.ReadFromJsonAsync<ProjectResponseDto>();
        Assert.Equal("In Progress", fetched!.Status);

        // Act 4: Update
        var updateDto = new ProjectRequestDto
        {
            ProjectName = "Microservices Gateway v2",
            Description = "Updated description",
            StartDate = new DateTime(2026, 1, 10),
            EndDate = new DateTime(2026, 8, 15),
            Status = "Completed"
        };
        var updateResponse = await client.PutAsJsonAsync($"/api/v1/Project/Update/{created.ProjectId}", updateDto);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ProjectResponseDto>();
        Assert.Equal("Microservices Gateway v2", updated!.ProjectName);
        Assert.Equal("Completed", updated.Status);

        // Act 5: Delete
        var deleteResponse = await client.DeleteAsync($"/api/v1/Project/Delete/{created.ProjectId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        // Verify deleted project returns 404 NotFound
        var afterDelete = await client.GetAsync($"/api/v1/Project/GetById/{created.ProjectId}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidModelState_Returns400BadRequest()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateValidJwtToken());

        var invalidDto = new ProjectRequestDto
        {
            ProjectName = "", // violates [Required]
            Status = "Pending"
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/Project/Create", invalidDto);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MissingProjectId_GetAndUpdate_Return404NotFound()
    {
        // Arrange
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateValidJwtToken());

        // Act
        var getMissing = await client.GetAsync("/api/v1/Project/GetById/99999");
        var updateMissing = await client.PutAsJsonAsync("/api/v1/Project/Update/99999", new ProjectRequestDto
        {
            ProjectName = "Missing",
            Status = "Pending"
        });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, getMissing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, updateMissing.StatusCode);
    }
}
