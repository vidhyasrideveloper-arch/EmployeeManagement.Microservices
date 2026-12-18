
using API.Gateway.Extensions;
using Common.Middleware.Extensions;
using Common.Middleware.Logging;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using System.Text;
using Yarp.ReverseProxy.Forwarder;

var builder = WebApplication.CreateBuilder(args);

// Bind to Render's assigned PORT when present
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// 1. JWT Configuration
var jwtSettings = builder.Configuration.GetSection("Jwt");

var secretKey = jwtSettings["SecretKey"];

if (string.IsNullOrWhiteSpace(secretKey))
{
    throw new InvalidOperationException(
        "JWT SecretKey is missing.");
}

if (Encoding.UTF8.GetByteCount(secretKey) < 32)
{
    throw new InvalidOperationException(
        "JWT SecretKey must be at least 32 bytes.");
}

var issuer = jwtSettings["Issuer"];
var audience = jwtSettings["Audience"];

if (string.IsNullOrWhiteSpace(issuer) ||
    string.IsNullOrWhiteSpace(audience))
{
    throw new InvalidOperationException(
        "JWT Issuer or Audience is missing.");
}

// 2. Serilog
builder.Host.UseSerilog((context, configuration) =>
{
    SerilogConfiguration.ConfigureLogging(
        configuration,
        "API-Gateway",
        context.HostingEnvironment.EnvironmentName);
});

// 3. JWT Authentication
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme =
            JwtBearerDefaults.AuthenticationScheme;

        options.DefaultChallengeScheme =
            JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = issuer,
                ValidAudience = audience,

                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(secretKey)),

                ClockSkew = TimeSpan.Zero
            };
    });

// 4. Authorization & CORS
builder.Services.AddAuthorization();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowSwaggerAndClients", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader());
});

// 5. Swagger with JWT Bearer
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "API Gateway",
        Version = "v1"
    });

    options.AddSecurityDefinition("Bearer",
        new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your JWT access token."
        });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(
                "Bearer", document)] = []
        });
});

// 6. YARP Reverse Proxy
builder.Services.AddReverseProxy()
    .LoadFromConfig(
        builder.Configuration.GetSection("ReverseProxy"));

// 7. Swagger Aggregation
builder.Services.AddSwaggerAggregation(
    builder.Configuration);

// Forwarded headers for reverse proxies (e.g., Render)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// 8. Build Application
var app = builder.Build();

// 9. Middleware
app.UseForwardedHeaders();

app.UseCommonMiddleware("API-Gateway");

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowSwaggerAndClients");

// Enable Swagger UI & Aggregation in Development and Production
app.UseSwagger();
app.UseSwaggerAggregation();

// 10. Authentication
app.UseAuthentication();
app.UseAuthorization();

// 11. Gateway
app.MapGet("/", () => "API Gateway is Running")
    .ExcludeFromDescription();

app.MapGet("/health", (ILogger<Program> logger) =>
{
    logger.LogInformation("Health check requested for API.Gateway.");
    return Results.Ok(new
    {
        success = true,
        service = "API.Gateway",
        status = "Running"
    });
}).AllowAnonymous().ExcludeFromDescription();

app.MapReverseProxy(proxyPipeline =>
{
    proxyPipeline.Use(async (context, next) =>
    {
        await next();

        var proxyFeature = context.Features.Get<Yarp.ReverseProxy.Model.IReverseProxyFeature>();
        var destinationAddress = proxyFeature?.ProxiedDestination?.Model.Config.Address ?? "unknown";
        var errorFeature = context.Features.Get<IForwarderErrorFeature>();

        if (errorFeature is not null)
        {
            var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
            logger.LogError(
                errorFeature.Exception,
                "YARP proxy error for {Method} {RequestPath} -> {DestinationAddress}. Error: {ForwarderError}, StatusCode: {StatusCode}",
                context.Request.Method,
                context.Request.Path.Value,
                destinationAddress,
                errorFeature.Error,
                context.Response.StatusCode);
        }
    });
});

app.Run();
