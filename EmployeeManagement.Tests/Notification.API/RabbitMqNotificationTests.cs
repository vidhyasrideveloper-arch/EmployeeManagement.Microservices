using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using Notification.API.Consumers;
using Notification.API.Models;
using PublisherNotificationMessage = Employee.API.DTOs.NotificationMessage;

namespace EmployeeManagement.Tests.NotificationApi;

public class RabbitMqNotificationTests
{
    [Fact]
    public void NotificationMessage_CrossServiceSerialization_PreservesAllFields()
    {
        // Arrange
        var published = new PublisherNotificationMessage
        {
            EmployeeId = 15,
            EmployeeName = "Arun",
            Email = "arun@example.com",
            Subject = "Employee Created Successfully",
            Message = "Hello Arun"
        };

        // Act
        var json = JsonSerializer.Serialize(published);
        var consumed = JsonSerializer.Deserialize<NotificationMessage>(json);

        // Assert
        Assert.NotNull(consumed);
        Assert.Equal(15, consumed.EmployeeId);
        Assert.Equal("Arun", consumed.EmployeeName);
        Assert.Equal("arun@example.com", consumed.Email);
        Assert.Equal("Employee Created Successfully", consumed.Subject);
        Assert.Equal("Hello Arun", consumed.Message);
    }

    [Fact]
    public async Task EmployeeCreatedConsumer_WhenRabbitMqUnavailable_StopsGracefullyOnCancellation()
    {
        // Arrange
        var scopeFactoryMock = new Mock<IServiceScopeFactory>();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RabbitMQ:HostName"] = "127.0.0.1",
                ["RabbitMQ:Port"] = "59999"
            })
            .Build();
        var loggerMock = new Mock<ILogger<EmployeeCreatedConsumer>>();

        using var consumer = new EmployeeCreatedConsumer(scopeFactoryMock.Object, config, loggerMock.Object);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        // Act
        await consumer.StartAsync(cts.Token);
        await Task.Delay(350);
        await consumer.StopAsync(CancellationToken.None);

        // Assert (did not throw unhandled exception during lifecycle)
        Assert.True(true);
    }

    [Fact]
    public async Task EmployeeCreatedConsumer_InProductionWithoutRabbitMqConfig_IdlesGracefullyWithoutConnectingToLocalhost()
    {
        // Arrange
        var scopeFactoryMock = new Mock<IServiceScopeFactory>();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();
        var loggerMock = new Mock<ILogger<EmployeeCreatedConsumer>>();
        var envMock = new Mock<IHostEnvironment>();
        envMock.Setup(e => e.EnvironmentName).Returns(Environments.Production);

        using var consumer = new EmployeeCreatedConsumer(scopeFactoryMock.Object, config, loggerMock.Object, envMock.Object);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        // Act
        await consumer.StartAsync(cts.Token);
        await Task.Delay(150);
        await consumer.StopAsync(CancellationToken.None);

        // Assert
        loggerMock.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("RabbitMQ is not configured", StringComparison.Ordinal)),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
