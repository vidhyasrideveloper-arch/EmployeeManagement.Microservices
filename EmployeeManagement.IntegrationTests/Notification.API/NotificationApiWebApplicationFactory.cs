using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Moq;
using Notification.API.Consumers;
using Notification.API.Controllers;
using Notification.API.Interfaces;

namespace EmployeeManagement.IntegrationTests.NotificationApi;

/// <summary>
/// Custom WebApplicationFactory for Notification.API with JWT config and a mocked IEmailService
/// so HTTP endpoints, authorization, validation, and exception middleware run end-to-end.
/// </summary>
public sealed class NotificationApiWebApplicationFactory : WebApplicationFactory<NotificationController>
{
    public Mock<IEmailService> EmailServiceMock { get; } = new();
    public List<(string ToEmail, string Subject, string Message)> SentEmails { get; } = [];

    public NotificationApiWebApplicationFactory()
    {
        EmailServiceMock
            .Setup(s => s.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Callback<string, string, string>((to, subject, body) =>
            {
                if (to == "invalid-email")
                {
                    throw new FormatException("Invalid email format.");
                }

                SentEmails.Add((to, subject, body));
            })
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
            // Prevent background RabbitMQ connection attempts from slowing HTTP test teardown
            var consumerDescriptor = services.FirstOrDefault(d =>
                d.ServiceType == typeof(IHostedService) &&
                d.ImplementationType == typeof(EmployeeCreatedConsumer));

            if (consumerDescriptor is not null)
            {
                services.Remove(consumerDescriptor);
            }

            services.RemoveAll<IEmailService>();
            services.AddScoped(_ => EmailServiceMock.Object);
        });
    }
}
