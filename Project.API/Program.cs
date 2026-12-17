using Asp.Versioning;
using Common.Middleware.Extensions;
using Common.Middleware.Logging;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Project.API.Data;
using Project.API.Interfaces;
using Project.API.Repositories;
using Project.API.Services;
using Serilog;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Bind to Render's assigned PORT when present
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// Read JWT settings
var jwtSettings = builder.Configuration.GetSection("Jwt");

var secretKey = jwtSettings["SecretKey"]
    ?? throw new InvalidOperationException("JWT SecretKey is missing.");

builder.Services.AddAuthentication(
    JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = jwtSettings["Issuer"],
                ValidAudience = jwtSettings["Audience"],

                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(secretKey)
                ),

                ClockSkew = TimeSpan.Zero
            };
    });

builder.Services.AddAuthorization();

// Add services to the container.

// API Versioning
builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion = new ApiVersion(1, 0);

        options.AssumeDefaultVersionWhenUnspecified = true;

        options.ReportApiVersions = true;

        options.ApiVersionReader =
            new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";

        options.SubstituteApiVersionInUrl = true;
    });

builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
builder.Services.AddScoped<IProjectService, ProjectService>();

builder.Services.AddDbContext<ProjectDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlOptions => sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorNumbersToAdd: null)));

builder.Host.UseSerilog((context, configuration) =>
{
    SerilogConfiguration.ConfigureLogging(
        configuration,
        "Project.API",
        context.HostingEnvironment.EnvironmentName);
});


builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Project API",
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
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
});
builder.Services.AddEndpointsApiExplorer();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

// Apply EF Core migrations for relational SQL Server connections without blocking startup if unreachable
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (!string.IsNullOrWhiteSpace(connectionString) &&
    !connectionString.Contains("(localdb)", StringComparison.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ProjectDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    if (dbContext.Database.IsRelational())
    {
        const int maxAttempts = 5;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                dbContext.Database.Migrate();
                logger.LogInformation("Database migration succeeded for Project.API.");
                break;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                logger.LogWarning(ex, "Waiting for SQL Server to become ready (attempt {Attempt}/{MaxAttempts})...", attempt, maxAttempts);
                Thread.Sleep(TimeSpan.FromSeconds(3));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Database migration failed for Project.API after {MaxAttempts} attempts. Check ConnectionStrings__DefaultConnection and firewall rules.", maxAttempts);
            }
        }
    }
}

app.UseForwardedHeaders();

// Configure the HTTP request pipeline in Development and Production.
app.MapOpenApi();
app.UseSwagger();
app.UseSwaggerUI();

app.UseCommonMiddleware();

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", (ILogger<Program> logger) =>
{
    logger.LogInformation("Health check requested for Project.API.");
    return Results.Ok(new
    {
        success = true,
        service = "Project.API",
        status = "Running"
    });
}).AllowAnonymous().ExcludeFromDescription();

app.MapGet("/health/db", async (ProjectDbContext dbContext, ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    try
    {
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        if (!canConnect)
        {
            logger.LogWarning("Project.API database health check returned false.");
            return Results.Json(new
            {
                success = false,
                service = "Project.API",
                database = "Disconnected",
                error = "Unable to connect to SQL Server."
            }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        logger.LogInformation("Project.API database health check succeeded.");
        return Results.Ok(new
        {
            success = true,
            service = "Project.API",
            database = "Connected"
        });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Project.API database health check failed: {Message}", ex.Message);
        return Results.Json(new
        {
            success = false,
            service = "Project.API",
            database = "Disconnected",
            error = ex.Message
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous().ExcludeFromDescription();

app.MapControllers();

app.Run();
