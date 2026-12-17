using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Notification.API.Controllers;
using Notification.API.Interfaces;
using Notification.API.Models;

namespace EmployeeManagement.Tests.NotificationApi;

public class NotificationControllerTests
{
    private readonly Mock<IEmailService> _emailServiceMock;
    private readonly NotificationController _controller;

    public NotificationControllerTests()
    {
        _emailServiceMock = new Mock<IEmailService>();
        var loggerMock = new Mock<ILogger<NotificationController>>();
        _controller = new NotificationController(_emailServiceMock.Object, loggerMock.Object);
    }

    [Fact]
    public void NotificationController_HasAuthorizeAndHealthAllowsAnonymous()
    {
        // Arrange
        var controllerType = typeof(NotificationController);
        var healthMethod = controllerType.GetMethod(nameof(NotificationController.Health));

        // Act
        var hasAuthorize = controllerType.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).Any();
        var healthAllowsAnonymous = healthMethod!.GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true).Any();

        // Assert
        Assert.True(hasAuthorize);
        Assert.True(healthAllowsAnonymous);
    }

    [Fact]
    public async Task Send_ValidRequest_CallsEmailServiceAndReturnsOk()
    {
        // Arrange
        var message = new NotificationMessage
        {
            EmployeeId = 10,
            EmployeeName = "Vidhya",
            Email = "vidhya@example.com",
            Subject = "Welcome",
            Message = "Registration successful."
        };

        _emailServiceMock
            .Setup(s => s.SendEmailAsync(message.Email, message.Subject, message.Message))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _controller.Send(message);

        // Assert
        Assert.IsType<OkObjectResult>(result);
        _emailServiceMock.Verify(
            s => s.SendEmailAsync("vidhya@example.com", "Welcome", "Registration successful."),
            Times.Once);
    }

    [Fact]
    public async Task Send_NullOrEmptyFields_ReturnsBadRequestWithoutSendingEmail()
    {
        // Arrange
        var invalidMessage = new NotificationMessage
        {
            EmployeeId = 1,
            Email = "",
            Subject = "Subject",
            Message = "Body"
        };

        // Act
        var result = await _controller.Send(invalidMessage);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
        _emailServiceMock.Verify(
            s => s.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task Send_InvalidEmailFormatException_PropagatesException()
    {
        // Arrange
        var message = new NotificationMessage
        {
            EmployeeId = 5,
            Email = "bad-email",
            Subject = "Hello",
            Message = "Test"
        };

        _emailServiceMock
            .Setup(s => s.SendEmailAsync("bad-email", "Hello", "Test"))
            .ThrowsAsync(new FormatException("The specified string is not in the form required for an e-mail address."));

        // Act & Assert
        await Assert.ThrowsAsync<FormatException>(() => _controller.Send(message));
    }

    [Fact]
    public void Health_ReturnsOkWithRunningStatus()
    {
        // Act
        var result = _controller.Health();

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result);
        var status = ok.Value!.GetType().GetProperty("Status")?.GetValue(ok.Value) as string;
        Assert.Equal("Running", status);
    }
}
