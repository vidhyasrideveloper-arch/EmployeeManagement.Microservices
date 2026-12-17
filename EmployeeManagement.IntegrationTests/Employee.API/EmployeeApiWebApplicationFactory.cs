using Employee.API.Controllers;
using Employee.API.Data;
using Employee.API.DTOs;
using Employee.API.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace EmployeeManagement.IntegrationTests.EmployeeApi;

/// <summary>
/// Custom WebApplicationFactory for Employee.API using an isolated InMemory database
/// and a mocked RabbitMQ publisher so HTTP, routing, validation, and JWT pipelines run end-to-end.
/// </summary>
public sealed class EmployeeApiWebApplicationFactory : WebApplicationFactory<EmployeeController>
{
    private readonly string _databaseName = $"EmployeeIntegrationDb_{Guid.NewGuid()}";

    public Mock<IEmployeeCreatedPublisher> PublisherMock { get; } = new();
    public List<NotificationMessage> PublishedMessages { get; } = [];

    public EmployeeApiWebApplicationFactory()
    {
        PublisherMock
            .Setup(p => p.PublishAsync(It.IsAny<NotificationMessage>()))
            .Callback<NotificationMessage>(msg => PublishedMessages.Add(msg))
            .Returns(Task.CompletedTask);
    }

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
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<IEmployeeCreatedPublisher>();
            services.AddScoped(_ => PublisherMock.Object);
        });
    }
}
