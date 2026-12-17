using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Notification.API.Services;

namespace EmployeeManagement.Tests.NotificationApi;

public class EmailServiceTests
{
    private static IConfiguration BuildEmailConfig(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public async Task SendEmailAsync_MissingSmtpConfig_ThrowsInvalidOperationException()
    {
        // Arrange
        var config = BuildEmailConfig(new Dictionary<string, string?>());
        var logger = new Mock<ILogger<EmailService>>();
        var service = new EmailService(config, logger.Object);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SendEmailAsync("user@example.com", "Welcome", "Hello"));

        Assert.Equal("Email SMTP configuration is missing.", ex.Message);
    }

    [Fact]
    public async Task SendEmailAsync_InvalidSmtpPort_ThrowsInvalidOperationException()
    {
        // Arrange
        var config = BuildEmailConfig(new Dictionary<string, string?>
        {
            ["EmailSettings:SmtpHost"] = "smtp.example.com",
            ["EmailSettings:SmtpPort"] = "0",
            ["EmailSettings:SenderEmail"] = "noreply@example.com",
            ["EmailSettings:Password"] = "secret"
        });
        var service = new EmailService(config, new Mock<ILogger<EmailService>>().Object);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SendEmailAsync("user@example.com", "Subject", "Body"));
    }

    [Fact]
    public async Task SendEmailAsync_InvalidRecipientEmail_ThrowsFormatException()
    {
        // Arrange
        var config = BuildEmailConfig(new Dictionary<string, string?>
        {
            ["EmailSettings:SmtpHost"] = "smtp.example.com",
            ["EmailSettings:SmtpPort"] = "587",
            ["EmailSettings:SenderEmail"] = "noreply@example.com",
            ["EmailSettings:Password"] = "secret"
        });
        var service = new EmailService(config, new Mock<ILogger<EmailService>>().Object);

        // Act & Assert
        await Assert.ThrowsAsync<FormatException>(() =>
            service.SendEmailAsync("not-a-valid-email", "Subject", "Body"));
    }
}
