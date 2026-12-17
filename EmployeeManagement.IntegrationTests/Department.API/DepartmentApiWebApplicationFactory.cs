using Department.API.Controllers;
using Department.API.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EmployeeManagement.IntegrationTests.DepartmentApi;

/// <summary>
/// Custom WebApplicationFactory for Department.API using an isolated InMemory database
/// and matching JWT configuration so HTTP endpoints, validation, and JWT auth run end-to-end.
/// </summary>
public sealed class DepartmentApiWebApplicationFactory : WebApplicationFactory<DepartmentController>
{
    private readonly string _databaseName = $"DepartmentIntegrationDb_{Guid.NewGuid()}";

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
            services.RemoveAll<IDbContextOptionsConfiguration<DepartmentDbContext>>();
            services.RemoveAll<DbContextOptions<DepartmentDbContext>>();

            services.AddDbContext<DepartmentDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));
        });
    }
}
