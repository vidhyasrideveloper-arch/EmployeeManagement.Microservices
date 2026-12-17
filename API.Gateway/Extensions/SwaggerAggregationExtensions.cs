using API.Gateway.Options;
using API.Gateway.Services;
using Microsoft.Extensions.Options;

namespace API.Gateway.Extensions;

/// <summary>
/// Registers and maps Swagger aggregation endpoints and UI for the API Gateway.
/// </summary>
public static class SwaggerAggregationExtensions
{
    public static IServiceCollection AddSwaggerAggregation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<List<SwaggerEndPointOptions>>(
            configuration.GetSection(SwaggerEndPointOptions.SectionName));

        services.AddHttpClient(SwaggerAggregationService.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(45);
        });

        services.AddTransient<SwaggerAggregationService>();

        return services;
    }

    public static WebApplication UseSwaggerAggregation(this WebApplication app)
    {
        app.MapGet("/swagger/aggregated/v1/swagger.json", async (
            SwaggerAggregationService aggregator,
            CancellationToken cancellationToken) =>
        {
            var json = await aggregator.BuildAggregatedDocumentAsync(cancellationToken);
            return Results.Content(json, "application/json");
        }).ExcludeFromDescription();

        app.MapGet("/swagger/{key}/{version}/swagger.json", async (
            string key,
            string version,
            SwaggerAggregationService aggregator,
            CancellationToken cancellationToken) =>
        {
            var (found, json, errorMessage) = await aggregator.BuildServiceDocumentAsync(
                key,
                version,
                cancellationToken);

            if (!found)
            {
                return Results.NotFound(errorMessage);
            }

            if (json is null)
            {
                return Results.Problem(detail: errorMessage, statusCode: StatusCodes.Status502BadGateway);
            }

            return Results.Content(json, "application/json");
        }).ExcludeFromDescription();

        var endPoints = app.Services
            .GetRequiredService<IOptions<List<SwaggerEndPointOptions>>>()
            .Value;

        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint(
                "/swagger/aggregated/v1/swagger.json",
                "API Gateway (Aggregated) v1");

            options.SwaggerEndpoint(
                "/swagger/v1/swagger.json",
                "API Gateway v1");

            foreach (var endpoint in endPoints)
            {
                foreach (var config in endpoint.Config)
                {
                    options.SwaggerEndpoint(
                        $"/swagger/{endpoint.Key}/{config.Version}/swagger.json",
                        config.Name);
                }
            }

            options.RoutePrefix = "swagger";
        });

        return app;
    }
}
