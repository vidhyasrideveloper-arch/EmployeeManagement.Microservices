using Employee.API.Controllers;
using Employee.API.Data;
using Employee.API.DTOs;
using Employee.API.Models;
using Employee.API.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace EmployeeManagement.Tests.EmployeeApi;

public class AuthControllerTests
{
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task Register_ValidUserRequest_CreatesUserAndReturnsOk()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var hasher = new PasswordHasher<JwtUser>();
        var tokenServiceMock = new Mock<IJwtTokenService>();
        var controller = new AuthController(context, hasher, tokenServiceMock.Object);

        var request = new RegisterRequestDto
        {
            UserName = "vidhya",
            Email = "Vidhya@Example.com",
            Password = "Password@123",
            Role = "User"
        };

        // Act
        var result = await controller.Register(request);

        // Assert
        Assert.IsType<OkObjectResult>(result);
        var saved = await context.JwtUsers.FirstOrDefaultAsync(u => u.Email == "vidhya@example.com");
        Assert.NotNull(saved);
        Assert.Equal("User", saved.Role);
        Assert.NotEqual(request.Password, saved.PasswordHash);
    }

    [Fact]
    public async Task Register_NonUserRole_ReturnsBadRequest()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var controller = new AuthController(
            context,
            new PasswordHasher<JwtUser>(),
            new Mock<IJwtTokenService>().Object);

        var request = new RegisterRequestDto
        {
            UserName = "admin",
            Email = "admin@example.com",
            Password = "Password@123",
            Role = "Admin"
        };

        // Act
        var result = await controller.Register(request);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        context.JwtUsers.Add(new JwtUser
        {
            UserName = "existing",
            Email = "dup@example.com",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var controller = new AuthController(
            context,
            new PasswordHasher<JwtUser>(),
            new Mock<IJwtTokenService>().Object);

        var request = new RegisterRequestDto
        {
            UserName = "newuser",
            Email = "dup@example.com",
            Password = "Password@123",
            Role = "User"
        };

        // Act
        var result = await controller.Register(request);

        // Assert
        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsOkWithAccessToken()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var hasher = new PasswordHasher<JwtUser>();
        var user = new JwtUser
        {
            UserId = 7,
            UserName = "vidhya",
            Email = "vidhya@example.com",
            Role = "User",
            IsActive = true
        };
        user.PasswordHash = hasher.HashPassword(user, "Password@123");
        context.JwtUsers.Add(user);
        await context.SaveChangesAsync();

        var tokenServiceMock = new Mock<IJwtTokenService>();
        tokenServiceMock.Setup(s => s.GenerateToken(It.IsAny<JwtUser>())).Returns("jwt-token-value");

        var controller = new AuthController(context, hasher, tokenServiceMock.Object);
        var loginDto = new LoginRequestDto { Email = "vidhya@example.com", Password = "Password@123" };

        // Act
        var result = await controller.Login(loginDto);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var tokenProp = okResult.Value!.GetType().GetProperty("accessToken")?.GetValue(okResult.Value) as string;
        Assert.Equal("jwt-token-value", tokenProp);
        tokenServiceMock.Verify(s => s.GenerateToken(It.Is<JwtUser>(u => u.UserId == 7)), Times.Once);
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsUnauthorized()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var hasher = new PasswordHasher<JwtUser>();
        var user = new JwtUser
        {
            UserName = "vidhya",
            Email = "vidhya@example.com",
            Role = "User",
            IsActive = true
        };
        user.PasswordHash = hasher.HashPassword(user, "Correct@123");
        context.JwtUsers.Add(user);
        await context.SaveChangesAsync();

        var controller = new AuthController(context, hasher, new Mock<IJwtTokenService>().Object);
        var loginDto = new LoginRequestDto { Email = "vidhya@example.com", Password = "WrongPassword" };

        // Act
        var result = await controller.Login(loginDto);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Login_InactiveUser_ReturnsUnauthorized()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var hasher = new PasswordHasher<JwtUser>();
        var user = new JwtUser
        {
            UserName = "inactive",
            Email = "inactive@example.com",
            Role = "User",
            IsActive = false
        };
        user.PasswordHash = hasher.HashPassword(user, "Password@123");
        context.JwtUsers.Add(user);
        await context.SaveChangesAsync();

        var controller = new AuthController(context, hasher, new Mock<IJwtTokenService>().Object);
        var loginDto = new LoginRequestDto { Email = "inactive@example.com", Password = "Password@123" };

        // Act
        var result = await controller.Login(loginDto);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Login_MissingFields_ReturnsBadRequest()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var controller = new AuthController(
            context,
            new PasswordHasher<JwtUser>(),
            new Mock<IJwtTokenService>().Object);

        // Act
        var result = await controller.Login(new LoginRequestDto { Email = "", Password = "" });

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Register_DuplicateUsernameDifferentCase_ReturnsConflict()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        context.JwtUsers.Add(new JwtUser
        {
            UserName = "Vidhya",
            Email = "first@example.com",
            PasswordHash = "hash",
            Role = "User"
        });
        await context.SaveChangesAsync();

        var controller = new AuthController(
            context,
            new PasswordHasher<JwtUser>(),
            new Mock<IJwtTokenService>().Object);

        var request = new RegisterRequestDto
        {
            UserName = "vidhya",
            Email = "second@example.com",
            Password = "Password@123",
            Role = "User"
        };

        // Act
        var result = await controller.Register(request);

        // Assert
        Assert.IsType<ConflictObjectResult>(result);
    }
}
