using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using API.Gateway.Options;
using API.Gateway.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Moq;
using Swashbuckle.AspNetCore.Swagger;
using Yarp.ReverseProxy;

namespace EmployeeManagement.Tests.ApiGateway;

public class GatewayRoutingAndSwaggerTests
{
    private static async Task<WebApplication> StartYarpAppAsync(Dictionary<string, string?> configValues)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(configValues);
        builder.Services.AddReverseProxy()
            .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
        var app = builder.Build();
        app.MapReverseProxy();
        await app.StartAsync();
        return app;
    }

    [Fact]
    public async Task ReverseProxyConfiguration_LoadsAllMicroserviceRoutesAndClusters()
    {
        // Arrange
        await using var app = await StartYarpAppAsync(new Dictionary<string, string?>
        {
            ["ReverseProxy:Routes:employee-route:ClusterId"] = "employee-cluster",
            ["ReverseProxy:Routes:employee-route:Match:Path"] = "/employee/{**catch-all}",
            ["ReverseProxy:Routes:employee-route:Transforms:0:PathRemovePrefix"] = "/employee",
            ["ReverseProxy:Clusters:employee-cluster:Destinations:destination1:Address"] = "http://localhost:5157/",

            ["ReverseProxy:Routes:department-route:ClusterId"] = "department-cluster",
            ["ReverseProxy:Routes:department-route:Match:Path"] = "/department/{**catch-all}",
            ["ReverseProxy:Routes:department-route:Transforms:0:PathRemovePrefix"] = "/department",
            ["ReverseProxy:Clusters:department-cluster:Destinations:destination1:Address"] = "http://localhost:5006/"
        });

        var lookup = app.Services.GetRequiredService<IProxyStateLookup>();

        // Act
        var hasEmployeeRoute = lookup.TryGetRoute("employee-route", out var employeeRoute);
        var hasDepartmentRoute = lookup.TryGetRoute("department-route", out var departmentRoute);
        var hasEmployeeCluster = lookup.TryGetCluster("employee-cluster", out var employeeCluster);

        // Assert
        Assert.True(hasEmployeeRoute);
        Assert.True(hasDepartmentRoute);
        Assert.True(hasEmployeeCluster);
        Assert.Equal("employee-cluster", employeeRoute!.Config.ClusterId);
        Assert.Equal("/department/{**catch-all}", departmentRoute!.Config.Match.Path);
        Assert.Equal("http://localhost:5157/", employeeCluster!.Destinations.Values.Single().Model.Config.Address);
    }

    [Fact]
    public async Task BuildAggregatedDocumentAsync_MergesAndPrefixesDownstreamPaths()
    {
        // Arrange
        await using var app = await StartYarpAppAsync(new Dictionary<string, string?>
        {
            ["ReverseProxy:Routes:employee-route:ClusterId"] = "employee-cluster",
            ["ReverseProxy:Routes:employee-route:Match:Path"] = "/employee/{**catch-all}",
            ["ReverseProxy:Routes:employee-route:Transforms:0:PathRemovePrefix"] = "/employee",
            ["ReverseProxy:Clusters:employee-cluster:Destinations:destination1:Address"] = "http://localhost:5157/"
        });

        var lookup = app.Services.GetRequiredService<IProxyStateLookup>();

        var endPoints = new List<SwaggerEndPointOptions>
        {
            new()
            {
                Key = "employee",
                Name = "Employee API",
                RouteId = "employee-route",
                Config =
                [
                    new SwaggerEndPointConfig
                    {
                        Name = "Employee API",
                        Version = "v1",
                        SwaggerPath = "/swagger/v1/swagger.json"
                    }
                ]
            }
        };

        var optionsMonitorMock = new Mock<IOptionsMonitor<List<SwaggerEndPointOptions>>>();
        optionsMonitorMock.Setup(o => o.CurrentValue).Returns(endPoints);

        var swaggerProviderMock = new Mock<ISwaggerProvider>();
        swaggerProviderMock
            .Setup(p => p.GetSwagger("v1", null, null))
            .Returns(new OpenApiDocument
            {
                Info = new OpenApiInfo { Title = "API.Gateway", Version = "1.0" },
                Paths = new OpenApiPaths()
            });

        var downstreamJson = """
        {
          "openapi": "3.0.1",
          "info": { "title": "Employee API", "version": "v1" },
          "paths": {
            "/api/v1/Employee/GetAll": { "get": { "responses": { "200": { "description": "OK" } } } }
          },
          "components": {
            "schemas": {
              "EmployeeResponseDto": { "type": "object" }
            }
          }
        }
        """;

        var httpClient = new HttpClient(new StubHttpMessageHandler(HttpStatusCode.OK, downstreamJson));
        var httpFactoryMock = new Mock<IHttpClientFactory>();
        httpFactoryMock.Setup(f => f.CreateClient(SwaggerAggregationService.HttpClientName)).Returns(httpClient);

        var service = new SwaggerAggregationService(
            optionsMonitorMock.Object,
            lookup,
            swaggerProviderMock.Object,
            httpFactoryMock.Object,
            new Mock<ILogger<SwaggerAggregationService>>().Object);

        // Act
        var aggregatedJson = await service.BuildAggregatedDocumentAsync(CancellationToken.None);

        // Assert
        var doc = JsonNode.Parse(aggregatedJson)!.AsObject();
        var paths = doc["paths"]!.AsObject();
        Assert.True(paths.ContainsKey("/employee/api/v1/Employee/GetAll"));
        Assert.NotNull(doc["components"]?["schemas"]?["EmployeeResponseDto"]);
    }

    [Fact]
    public async Task BuildServiceDocumentAsync_UnknownServiceKey_ReturnsNotFound()
    {
        // Arrange
        var optionsMonitorMock = new Mock<IOptionsMonitor<List<SwaggerEndPointOptions>>>();
        optionsMonitorMock.Setup(o => o.CurrentValue).Returns([]);

        await using var app = await StartYarpAppAsync(new Dictionary<string, string?>());

        var service = new SwaggerAggregationService(
            optionsMonitorMock.Object,
            app.Services.GetRequiredService<IProxyStateLookup>(),
            new Mock<ISwaggerProvider>().Object,
            new Mock<IHttpClientFactory>().Object,
            new Mock<ILogger<SwaggerAggregationService>>().Object);

        // Act
        var (found, json, errorMessage) = await service.BuildServiceDocumentAsync("unknown", "v1", CancellationToken.None);

        // Assert
        Assert.False(found);
        Assert.Null(json);
        Assert.Contains("not configured", errorMessage);
    }

    private sealed class StubHttpMessageHandler(HttpStatusCode statusCode, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        }
    }
}
