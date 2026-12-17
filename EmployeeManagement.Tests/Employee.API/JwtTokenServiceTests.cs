using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Employee.API.Models;
using Employee.API.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace EmployeeManagement.Tests.EmployeeApi;

public class JwtTokenServiceTests
{
    private static IConfiguration BuildJwtConfiguration(
        string? secretKey = "MySuperSecureJwtSecretKey2026@DotNet!",
        string? issuer = "EmployeeAPI",
        string? audience = "EmployeeAPIUsers",
        string? expiryMinutes = "60")
    {
        var values = new Dictionary<string, string?>();
        if (secretKey is not null) values["Jwt:SecretKey"] = secretKey;
        if (issuer is not null) values["Jwt:Issuer"] = issuer;
        if (audience is not null) values["Jwt:Audience"] = audience;
        if (expiryMinutes is not null) values["Jwt:ExpiryMinutes"] = expiryMinutes;

        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }

    [Fact]
    public void GenerateToken_ValidUserAndConfig_ReturnsValidSignedJwtWithExpectedClaims()
    {
        // Arrange
        var secret = "MySuperSecureJwtSecretKey2026@DotNet!";
        var config = BuildJwtConfiguration(secretKey: secret);
        var tokenService = new JwtTokenService(config);
        var user = new JwtUser
        {
            UserId = 42,
            UserName = "vidhya",
            Email = "vidhya@example.com",
            Role = "User"
        };

        // Act
        var tokenString = tokenService.GenerateToken(user);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(tokenString));

        var handler = new JwtSecurityTokenHandler();
        var principal = handler.ValidateToken(
            tokenString,
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = "EmployeeAPI",
                ValidAudience = "EmployeeAPIUsers",
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                ClockSkew = TimeSpan.Zero
            },
            out var validatedToken);

        Assert.NotNull(validatedToken);
        Assert.Equal("42", principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.Equal("vidhya", principal.FindFirst(ClaimTypes.Name)?.Value);
        Assert.Equal("vidhya@example.com", principal.FindFirst(ClaimTypes.Email)?.Value);
        Assert.Equal("User", principal.FindFirst(ClaimTypes.Role)?.Value);
    }

    [Fact]
    public void GenerateToken_SecretKeyTooShort_ThrowsInvalidOperationException()
    {
        // Arrange
        var config = BuildJwtConfiguration(secretKey: "short-key");
        var tokenService = new JwtTokenService(config);
        var user = new JwtUser { UserId = 1, UserName = "u", Email = "u@example.com", Role = "User" };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => tokenService.GenerateToken(user));
    }

    [Fact]
    public void GenerateToken_MissingSecretKey_ThrowsInvalidOperationException()
    {
        // Arrange
        var config = BuildJwtConfiguration(secretKey: null);
        var tokenService = new JwtTokenService(config);
        var user = new JwtUser { UserId = 1, UserName = "u", Email = "u@example.com", Role = "User" };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => tokenService.GenerateToken(user));
    }

    [Fact]
    public void GenerateToken_NullUser_ThrowsArgumentNullException()
    {
        // Arrange
        var config = BuildJwtConfiguration();
        var tokenService = new JwtTokenService(config);

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => tokenService.GenerateToken(null!));
    }

    [Fact]
    public void GenerateToken_MissingUserRole_ThrowsInvalidOperationException()
    {
        // Arrange
        var config = BuildJwtConfiguration();
        var tokenService = new JwtTokenService(config);
        var user = new JwtUser { UserId = 1, UserName = "u", Email = "u@example.com", Role = "" };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => tokenService.GenerateToken(user));
    }
}
