namespace API.Gateway.Options;

/// <summary>
/// Configuration for a downstream microservice Swagger endpoint exposed through the gateway.
/// </summary>
public sealed class SwaggerEndPointOptions
{
    public const string SectionName = "SwaggerEndPoints";

    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? RouteId { get; set; }
    public string? ClusterId { get; set; }
    public string? RoutePrefix { get; set; }
    public List<SwaggerEndPointConfig> Config { get; set; } = [];
}

/// <summary>
/// Version-specific Swagger configuration for a downstream service.
/// </summary>
public sealed class SwaggerEndPointConfig
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string? SwaggerPath { get; set; }
    public string? Url { get; set; }
}
