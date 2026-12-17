using System.Text.Json;
using System.Text.Json.Nodes;
using API.Gateway.Options;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Model;

namespace API.Gateway.Services;

/// <summary>
/// Resolves downstream OpenAPI documents from YARP routes/clusters and aggregates them for the gateway.
/// </summary>
public sealed class SwaggerAggregationService
{
    public const string HttpClientName = "SwaggerAggregator";
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly IOptionsMonitor<List<SwaggerEndPointOptions>> _endPoints;
    private readonly IProxyStateLookup _proxyLookup;
    private readonly ISwaggerProvider _swaggerProvider;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SwaggerAggregationService> _logger;

    public SwaggerAggregationService(
        IOptionsMonitor<List<SwaggerEndPointOptions>> endPoints,
        IProxyStateLookup proxyLookup,
        ISwaggerProvider swaggerProvider,
        IHttpClientFactory httpClientFactory,
        ILogger<SwaggerAggregationService> logger)
    {
        _endPoints = endPoints;
        _proxyLookup = proxyLookup;
        _swaggerProvider = swaggerProvider;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<string> BuildAggregatedDocumentAsync(CancellationToken cancellationToken)
    {
        var aggregatedDoc = SerializeGatewayDocument("v1");
        aggregatedDoc["info"] = new JsonObject
        {
            ["title"] = "API Gateway (Aggregated)",
            ["version"] = "v1"
        };

        var fetchTasks = _endPoints.CurrentValue
            .SelectMany(endpoint => endpoint.Config.Select(config => new
            {
                Endpoint = endpoint,
                Config = config,
                Target = ResolveTarget(endpoint, config)
            }))
            .Where(item => item.Target is not null)
            .Select(async item =>
            {
                var (doc, _) = await FetchDocumentAsync(item.Target!.SwaggerUrl, cancellationToken);
                return (item.Target.RoutePrefix, Document: doc);
            })
            .ToList();

        var results = await Task.WhenAll(fetchTasks);
        foreach (var (routePrefix, downstreamDoc) in results)
        {
            if (downstreamDoc is not null)
            {
                MergeDocument(aggregatedDoc, downstreamDoc, routePrefix);
            }
        }

        return aggregatedDoc.ToJsonString(SerializerOptions);
    }

    public async Task<(bool Found, string? Json, string? ErrorMessage)> BuildServiceDocumentAsync(
        string key,
        string version,
        CancellationToken cancellationToken)
    {
        var endpoint = _endPoints.CurrentValue.FirstOrDefault(e =>
            string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));

        var config = endpoint?.Config.FirstOrDefault(c =>
            string.Equals(c.Version, version, StringComparison.OrdinalIgnoreCase));

        if (endpoint is null || config is null)
        {
            return (false, null, $"Swagger endpoint '{key}/{version}' is not configured.");
        }

        var target = ResolveTarget(endpoint, config);
        if (target is null)
        {
            return (true, null, $"Unable to resolve YARP destination for '{endpoint.Name}'.");
        }

        var (downstreamDoc, failureReason) = await FetchDocumentAsync(target.SwaggerUrl, cancellationToken);
        if (downstreamDoc is null)
        {
            return (true, null, $"Unable to fetch Swagger document from '{target.SwaggerUrl}' ({failureReason ?? "request failed"}). Ensure {endpoint.Name} is running.");
        }

        var serviceDoc = new JsonObject
        {
            ["openapi"] = downstreamDoc["openapi"]?.DeepClone() ?? "3.0.1",
            ["info"] = new JsonObject
            {
                ["title"] = config.Name,
                ["version"] = config.Version
            },
            ["paths"] = new JsonObject(),
            ["components"] = new JsonObject()
        };

        if (downstreamDoc["security"] is JsonNode securityNode)
        {
            serviceDoc["security"] = securityNode.DeepClone();
        }

        MergeDocument(serviceDoc, downstreamDoc, target.RoutePrefix);
        return (true, serviceDoc.ToJsonString(SerializerOptions), null);
    }

    private ResolvedTarget? ResolveTarget(SwaggerEndPointOptions endpoint, SwaggerEndPointConfig config)
    {
        var routePrefix = endpoint.RoutePrefix;
        var clusterId = endpoint.ClusterId;

        if (!string.IsNullOrWhiteSpace(endpoint.RouteId) &&
            _proxyLookup.TryGetRoute(endpoint.RouteId, out var route))
        {
            clusterId ??= route.Config.ClusterId;
            if (string.IsNullOrWhiteSpace(routePrefix))
            {
                routePrefix = ExtractRoutePrefix(route);
            }
        }

        var swaggerUrl = config.Url;
        if (string.IsNullOrWhiteSpace(swaggerUrl) &&
            !string.IsNullOrWhiteSpace(clusterId) &&
            _proxyLookup.TryGetCluster(clusterId, out var cluster))
        {
            var destination = cluster.DestinationsState.AvailableDestinations.FirstOrDefault()
                ?? cluster.Destinations.Values.FirstOrDefault();

            var baseAddress = destination?.Model.Config.Address;
            if (!string.IsNullOrWhiteSpace(baseAddress))
            {
                var swaggerPath = string.IsNullOrWhiteSpace(config.SwaggerPath)
                    ? $"/swagger/{config.Version}/swagger.json"
                    : config.SwaggerPath;

                swaggerUrl = new Uri(new Uri(baseAddress.TrimEnd('/') + "/"), swaggerPath.TrimStart('/')).ToString();
            }
        }

        if (string.IsNullOrWhiteSpace(swaggerUrl))
        {
            _logger.LogWarning("Unable to resolve Swagger target for '{Key}/{Version}'.", endpoint.Key, config.Version);
            return null;
        }

        return new ResolvedTarget(swaggerUrl, routePrefix ?? string.Empty);
    }

    private static string ExtractRoutePrefix(RouteModel route)
    {
        if (route.Config.Transforms is not null)
        {
            foreach (var transform in route.Config.Transforms)
            {
                if (transform.TryGetValue("PathRemovePrefix", out var removePrefix) &&
                    !string.IsNullOrWhiteSpace(removePrefix))
                {
                    return removePrefix;
                }
            }
        }

        var matchPath = route.Config.Match?.Path;
        if (string.IsNullOrWhiteSpace(matchPath))
        {
            return string.Empty;
        }

        var wildcardIndex = matchPath.IndexOf("/{", StringComparison.Ordinal);
        return wildcardIndex > 0 ? matchPath[..wildcardIndex] : matchPath.TrimEnd('/');
    }

    private JsonObject SerializeGatewayDocument(string documentName)
    {
        var document = _swaggerProvider.GetSwagger(documentName);
        using var writerBuffer = new StringWriter();
        document.SerializeAsV3(new OpenApiJsonWriter(writerBuffer));
        return JsonNode.Parse(writerBuffer.ToString())?.AsObject() ?? new JsonObject();
    }

    private async Task<(JsonObject? Document, string? FailureReason)> FetchDocumentAsync(
        string url,
        CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);
            _logger.LogInformation("Fetching downstream Swagger JSON from {SwaggerUrl}", url);

            using var response = await client.GetAsync(url, cancellationToken);
            var statusCode = (int)response.StatusCode;

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Downstream Swagger request to {SwaggerUrl} returned HTTP {StatusCode} ({ReasonPhrase})",
                    url,
                    statusCode,
                    response.ReasonPhrase);

                return (null, $"HTTP {statusCode} {response.ReasonPhrase}".Trim());
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var parsed = JsonNode.Parse(json)?.AsObject();
            if (parsed is null)
            {
                _logger.LogWarning("Downstream Swagger JSON from {SwaggerUrl} was empty or not a JSON object", url);
                return (null, "Invalid OpenAPI JSON payload");
            }

            _logger.LogInformation(
                "Fetched downstream Swagger JSON from {SwaggerUrl} with HTTP {StatusCode}",
                url,
                statusCode);

            return (parsed, null);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Downstream Swagger request timed out for {SwaggerUrl}", url);
            return (null, "Request timed out");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                ex,
                "Downstream Swagger connection/TLS/DNS failure for {SwaggerUrl}: {ErrorMessage}",
                url,
                ex.Message);
            return (null, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch downstream Swagger JSON from {SwaggerUrl}", url);
            return (null, ex.Message);
        }
    }

    private static void MergeDocument(JsonObject target, JsonObject source, string routePrefix)
    {
        var normalizedPrefix = string.IsNullOrWhiteSpace(routePrefix)
            ? string.Empty
            : "/" + routePrefix.Trim('/');

        if (source["openapi"] is not null && target["openapi"] is null)
        {
            target["openapi"] = source["openapi"]!.DeepClone();
        }

        MergePaths(target, source, normalizedPrefix);
        MergeComponents(target, source);
        MergeTags(target, source);
    }

    private static void MergePaths(JsonObject target, JsonObject source, string prefix)
    {
        if (source["paths"] is not JsonObject sourcePaths)
        {
            return;
        }

        var targetPaths = target["paths"] as JsonObject ?? new JsonObject();
        target["paths"] = targetPaths;

        foreach (var (path, pathItem) in sourcePaths)
        {
            if (pathItem is null)
            {
                continue;
            }

            var prefixedPath = string.IsNullOrEmpty(prefix)
                ? path
                : $"{prefix}{(path.StartsWith('/') ? path : "/" + path)}";

            targetPaths[prefixedPath] = pathItem.DeepClone();
        }
    }

    private static void MergeComponents(JsonObject target, JsonObject source)
    {
        if (source["components"] is not JsonObject sourceComponents)
        {
            return;
        }

        var targetComponents = target["components"] as JsonObject ?? new JsonObject();
        target["components"] = targetComponents;

        foreach (var (sectionName, sectionNode) in sourceComponents)
        {
            if (sectionNode is not JsonObject sourceSection)
            {
                continue;
            }

            var targetSection = targetComponents[sectionName] as JsonObject ?? new JsonObject();
            targetComponents[sectionName] = targetSection;

            foreach (var (itemKey, itemValue) in sourceSection)
            {
                if (itemValue is not null)
                {
                    targetSection[itemKey] = itemValue.DeepClone();
                }
            }
        }
    }

    private static void MergeTags(JsonObject target, JsonObject source)
    {
        if (source["tags"] is not JsonArray sourceTags)
        {
            return;
        }

        var targetTags = target["tags"] as JsonArray ?? new JsonArray();
        target["tags"] = targetTags;

        var existingNames = targetTags
            .Select(t => t?["name"]?.GetValue<string>())
            .Where(n => !string.IsNullOrEmpty(n))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var tag in sourceTags)
        {
            var name = tag?["name"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(name) && existingNames.Add(name))
            {
                targetTags.Add(tag!.DeepClone());
            }
        }
    }

    private sealed record ResolvedTarget(string SwaggerUrl, string RoutePrefix);
}
