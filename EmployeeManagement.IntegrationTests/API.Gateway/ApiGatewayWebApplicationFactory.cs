using API.Gateway.Services;
using EmployeeManagement.IntegrationTests.DepartmentApi;
using EmployeeManagement.IntegrationTests.EmployeeApi;
using EmployeeManagement.IntegrationTests.NotificationApi;
using EmployeeManagement.IntegrationTests.ProjectApi;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Yarp.ReverseProxy.Forwarder;

namespace EmployeeManagement.IntegrationTests.ApiGateway;

/// <summary>
/// Full end-to-end WebApplicationFactory for API.Gateway that wires YARP forwarding
/// and Swagger aggregation directly to real in-memory TestServer instances of all four microservices.
/// </summary>
public sealed class ApiGatewayWebApplicationFactory : WebApplicationFactory<SwaggerAggregationService>
{
    public EmployeeApiWebApplicationFactory EmployeeFactory { get; } = new();
    public DepartmentApiWebApplicationFactory DepartmentFactory { get; } = new();
    public ProjectApiWebApplicationFactory ProjectFactory { get; } = new();
    public NotificationApiWebApplicationFactory NotificationFactory { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        // Ensure downstream TestServers are initialized before gateway routes requests
        _ = EmployeeFactory.Server;
        _ = DepartmentFactory.Server;
        _ = ProjectFactory.Server;
        _ = NotificationFactory.Server;

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IForwarderHttpClientFactory>();
            services.AddSingleton<IForwarderHttpClientFactory>(_ =>
                new TestServerForwarderHttpClientFactory(
                    EmployeeFactory,
                    DepartmentFactory,
                    ProjectFactory,
                    NotificationFactory));

            services.RemoveAll<IHttpClientFactory>();
            services.AddSingleton<IHttpClientFactory>(_ =>
                new TestServerSwaggerHttpClientFactory());
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            EmployeeFactory.Dispose();
            DepartmentFactory.Dispose();
            ProjectFactory.Dispose();
            NotificationFactory.Dispose();
        }
    }

    private sealed class TestServerForwarderHttpClientFactory(
        EmployeeApiWebApplicationFactory employeeFactory,
        DepartmentApiWebApplicationFactory departmentFactory,
        ProjectApiWebApplicationFactory projectFactory,
        NotificationApiWebApplicationFactory notificationFactory) : IForwarderHttpClientFactory
    {
        public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context)
        {
            HttpMessageHandler handler = context.ClusterId switch
            {
                "employee-cluster" => employeeFactory.Server.CreateHandler(),
                "department-cluster" => departmentFactory.Server.CreateHandler(),
                "project-cluster" => projectFactory.Server.CreateHandler(),
                "notification-cluster" => notificationFactory.Server.CreateHandler(),
                _ => throw new InvalidOperationException($"Unknown YARP cluster '{context.ClusterId}'.")
            };

            return new HttpMessageInvoker(handler, disposeHandler: false);
        }
    }

    private sealed class TestServerSwaggerHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new StubDownstreamSwaggerHandler());
    }

    private sealed class StubDownstreamSwaggerHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.Port switch
            {
                5157 => "/api/v1/Employee/GetAll",
                5006 => "/api/v1/Department/GetAll",
                5205 => "/api/v1/Project/GetAll",
                5182 => "/api/v1/Notification/Health",
                _ => throw new InvalidOperationException($"Unexpected downstream port '{request.RequestUri}'.")
            };

            var swaggerJson = $$"""
            {
              "openapi": "3.0.1",
              "info": { "title": "Downstream Service", "version": "v1" },
              "paths": {
                "{{path}}": {
                  "get": {
                    "responses": {
                      "200": { "description": "OK" }
                    }
                  }
                }
              }
            }
            """;

            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(swaggerJson, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
