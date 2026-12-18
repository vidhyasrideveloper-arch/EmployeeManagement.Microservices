using Asp.Versioning;
using Common.Middleware.Exceptions;
using Common.Middleware.Extensions;
using Common.Middleware.Logging;
using Employee.API.Data;
using Employee.API.Interfaces;
using Employee.API.Models;
using Employee.API.Publishers;
using Employee.API.Repositories;
using Employee.API.Services;
using Employee.API.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using System.Text;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Bind to Render's assigned PORT when present
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}
// Read JWT settings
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

builder.Services.AddAuthorization();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowSwaggerAndClients", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader());
});

builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();

builder.Services.AddScoped<
    Microsoft.AspNetCore.Identity.IPasswordHasher<JwtUser>,
    Microsoft.AspNetCore.Identity.PasswordHasher<JwtUser>>();

// Add services to the container.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlOptions => sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorNumbersToAdd: null)));

// API Versioning
builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion = new ApiVersion(1, 0);
        options.AssumeDefaultVersionWhenUnspecified = false;
        options.ReportApiVersions = true;

        // URL-based versioning
        options.ApiVersionReader = new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";
        options.SubstituteApiVersionInUrl = true;
    });


builder.Services.AddScoped<
    IEmployeeCreatedPublisher,
    EmployeeCreatedPublisher>();

builder.Host.UseSerilog((context, configuration) =>
{
    SerilogConfiguration.ConfigureLogging(
        configuration,
        "Employee.API",
        context.HostingEnvironment.EnvironmentName);
});


builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// 2. Register Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Swagger document
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Employee API",
        Version = "v1"
    });

    // JWT Bearer Authentication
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
        
    // Security Requirement
    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(
                "Bearer", document)] = []
        });
});
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();


//app.UseMiddleware<GlobalExceptionMiddleware>();

// Log safe SQL Server target diagnostics without credentials, and verify connectivity / controlled migrations
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    if (string.IsNullOrWhiteSpace(connectionString))
    {
        const string missingMessage =
            "ConnectionStrings:DefaultConnection is missing. Set ConnectionStrings__DefaultConnection in environment variables.";
        logger.LogError("{Message} Environment={Environment}", missingMessage, app.Environment.EnvironmentName);

        if (app.Environment.IsProduction())
        {
            throw new InvalidOperationException(missingMessage);
        }
    }
    else
    {
        SqlConnectionStringBuilder csb;
        try
        {
            csb = new SqlConnectionStringBuilder(connectionString);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ConnectionStrings:DefaultConnection has an invalid format for Employee.API.");
            if (app.Environment.IsProduction())
            {
                throw new InvalidOperationException(
                    "ConnectionStrings:DefaultConnection has an invalid format. Check ConnectionStrings__DefaultConnection.",
                    ex);
            }
            csb = null!;
        }

        if (csb != null)
        {
            logger.LogInformation(
                "SQL Server target configured for Employee.API ({Environment}): DataSource={DataSource}, Database={Database}, Encrypt={Encrypt}, TrustServerCertificate={TrustServerCertificate}, ConnectTimeout={ConnectTimeout}s",
                app.Environment.EnvironmentName,
                csb.DataSource,
                csb.InitialCatalog,
                csb.Encrypt,
                csb.TrustServerCertificate,
                csb.ConnectTimeout);

            var dataSourceHost = csb.DataSource.Split(',')[0].Trim();
            var isLocalTarget =
                csb.DataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase) ||
                dataSourceHost.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                dataSourceHost.StartsWith("127.0.0.1", StringComparison.OrdinalIgnoreCase);
            var isInternalDatabaseAspHost =
                dataSourceHost.EndsWith(".databaseasp.net", StringComparison.OrdinalIgnoreCase) &&
                !dataSourceHost.EndsWith(".public.databaseasp.net", StringComparison.OrdinalIgnoreCase);

            if (!app.Environment.IsDevelopment() && (isLocalTarget || isInternalDatabaseAspHost))
            {
                var invalidHostReason = isInternalDatabaseAspHost
                    ? $"Invalid internal SQL Server host '{csb.DataSource}' for {app.Environment.EnvironmentName}. Use Remote Access host (for example, db88853.public.databaseasp.net) with Encrypt=True;TrustServerCertificate=True."
                    : $"Invalid local SQL Server DataSource '{csb.DataSource}' for {app.Environment.EnvironmentName}. Set ConnectionStrings__DefaultConnection to a reachable remote SQL Server hostname.";

                logger.LogError("{Reason}", invalidHostReason);

                if (app.Environment.IsProduction())
                {
                    throw new InvalidOperationException(invalidHostReason);
                }
            }

            if (dbContext.Database.IsRelational() && !isLocalTarget)
            {
                var runMigrationsOnStartup =
                    builder.Configuration.GetValue<bool?>("Database:RunMigrationsOnStartup")
                    ?? app.Environment.IsDevelopment();

                try
                {
                    if (runMigrationsOnStartup)
                    {
                        logger.LogInformation(
                            "Applying EF Core migrations on startup for DataSource={DataSource}, Database={Database}...",
                            csb.DataSource,
                            csb.InitialCatalog);
                        dbContext.Database.Migrate();
                        logger.LogInformation(
                            "MigrationStatus=Succeeded for DataSource={DataSource}, Database={Database}.",
                            csb.DataSource,
                            csb.InitialCatalog);
                    }
                    else if (dbContext.Database.CanConnect())
                    {
                        var pendingCount = dbContext.Database.GetPendingMigrations().Count();
                        logger.LogInformation(
                            "ConnectionStatus=Connected, MigrationStatus={MigrationStatus}, PendingMigrations={PendingMigrations} for DataSource={DataSource}, Database={Database}.",
                            pendingCount == 0 ? "UpToDate" : "Pending",
                            pendingCount,
                            csb.DataSource,
                            csb.InitialCatalog);
                    }
                    else
                    {
                        logger.LogError(
                            "ConnectionStatus=Failed, MigrationStatus=Skipped for DataSource={DataSource}, Database={Database}. CanConnect() returned false.",
                            csb.DataSource,
                            csb.InitialCatalog);
                    }
                }
                catch (SqlException sqlEx)
                {
                    logger.LogError(
                        sqlEx,
                        "ConnectionStatus=Failed, MigrationStatus={MigrationStatus}, SqlErrorNumber={SqlErrorNumber}, DataSource={DataSource}, Database={Database}, InnerError={InnerError}",
                        runMigrationsOnStartup ? "Failed" : "NotChecked",
                        sqlEx.Number,
                        csb.DataSource,
                        csb.InitialCatalog,
                        sqlEx.InnerException?.Message ?? "None");
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "ConnectionStatus=Failed, MigrationStatus={MigrationStatus}, DataSource={DataSource}, Database={Database}, InnerError={InnerError}",
                        runMigrationsOnStartup ? "Failed" : "NotChecked",
                        csb.DataSource,
                        csb.InitialCatalog,
                        ex.InnerException?.Message ?? "None");
                }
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

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowSwaggerAndClients");

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", (ILogger<Program> logger) =>
{
    logger.LogInformation("Health check requested for Employee.API.");
    return Results.Ok(new
    {
        success = true,
        service = "Employee.API",
        status = "Running"
    });
}).AllowAnonymous().ExcludeFromDescription();

app.MapGet("/health/db", async (ApplicationDbContext dbContext, ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    try
    {
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        if (!canConnect)
        {
            logger.LogWarning("Employee.API database health check returned false.");
            return Results.Json(new
            {
                success = false,
                service = "Employee.API",
                database = "Disconnected",
                error = "Unable to connect to SQL Server."
            }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        logger.LogInformation("Employee.API database health check succeeded.");
        return Results.Ok(new
        {
            success = true,
            service = "Employee.API",
            database = "Connected"
        });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Employee.API database health check failed: {Message}", ex.Message);
        return Results.Json(new
        {
            success = false,
            service = "Employee.API",
            database = "Disconnected",
            error = ex.Message
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous().ExcludeFromDescription();

app.MapControllers();

app.Run();
