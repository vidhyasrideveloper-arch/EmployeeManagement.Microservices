using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Project.API.Controllers;
using Project.API.Data;

namespace EmployeeManagement.IntegrationTests.ProjectApi;

/// <summary>
/// Custom WebApplicationFactory for Project.API using an isolated InMemory database
/// and matching JWT configuration so HTTP endpoints, validation, and JWT auth run end-to-end.
/// </summary>
public sealed class ProjectApiWebApplicationFactory : WebApplicationFactory<ProjectController>
{
    private readonly string _databaseName = $"ProjectIntegrationDb_{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = "MySuperSecureJwtSecretKey2026@DotNet!",
                ["Jwt:Issuer"] = "EmployeeAPI",
                ["Jwt:Audience"] = "EmployeeAPIUsers",
                ["Jwt:ExpiryMinutes"] = "60"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<ProjectDbContext>>();
            services.RemoveAll<DbContextOptions<ProjectDbContext>>();

            services.AddDbContext<ProjectDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));
        });
    }
}
