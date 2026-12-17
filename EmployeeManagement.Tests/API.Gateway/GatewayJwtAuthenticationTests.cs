using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Employee.API.Models;
using Employee.API.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace EmployeeManagement.Tests.ApiGateway;

public class GatewayJwtAuthenticationTests
{
    private const string SecretKey = "MySuperSecureJwtSecretKey2026@DotNet!";
    private const string Issuer = "EmployeeAPI";
    private const string Audience = "EmployeeAPIUsers";

    private static async Task<IHost> StartProtectedTestHostAsync()
    {
        var host = new HostBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services
                        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                        .AddJwtBearer(options =>
                        {
                            options.TokenValidationParameters = new TokenValidationParameters
                            {
                                ValidateIssuer = true,
                                ValidateAudience = true,
                                ValidateLifetime = true,
                                ValidateIssuerSigningKey = true,
                                ValidIssuer = Issuer,
                                ValidAudience = Audience,
                                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SecretKey)),
                                ClockSkew = TimeSpan.Zero
                            };
                        });
                    services.AddAuthorization();
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapGet("/protected", () => Results.Ok("Authorized"))
                            .RequireAuthorization();
                    });
                });
            })
            .Build();

        await host.StartAsync();
        return host;
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401Unauthorized()
    {
        // Arrange
        using var host = await StartProtectedTestHostAsync();
        using var client = host.GetTestClient();

        // Act
        var response = await client.GetAsync("/protected");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithInvalidToken_Returns401Unauthorized()
    {
        // Arrange
        using var host = await StartProtectedTestHostAsync();
        using var client = host.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.jwt.token");

        // Act
        var response = await client.GetAsync("/protected");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithValidJwtFromEmployeeApi_Returns200Ok()
    {
        // Arrange
        var jwtConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = SecretKey,
                ["Jwt:Issuer"] = Issuer,
                ["Jwt:Audience"] = Audience,
                ["Jwt:ExpiryMinutes"] = "60"
            })
            .Build();

        var tokenService = new JwtTokenService(jwtConfig);
        var token = tokenService.GenerateToken(new JwtUser
        {
            UserId = 1,
            UserName = "tester",
            Email = "tester@example.com",
            Role = "User"
        });

        using var host = await StartProtectedTestHostAsync();
        using var client = host.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await client.GetAsync("/protected");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
