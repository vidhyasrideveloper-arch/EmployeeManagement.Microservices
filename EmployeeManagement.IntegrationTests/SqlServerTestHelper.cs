using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.IntegrationTests;

internal static class SqlServerTestHelper
{
    public static DbContextOptions<TContext> CreateOptions<TContext>(string databaseName)
        where TContext : DbContext
    {
        var template = Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION_TEMPLATE")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database={0};Trusted_Connection=True;TrustServerCertificate=True;";

        var connectionString = string.Format(template, databaseName);

        return new DbContextOptionsBuilder<TContext>()
            .UseSqlServer(connectionString, sql =>
                sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null))
            .Options;
    }

    public static async Task TryEnsureDeletedAsync(DbContext context)
    {
        try
        {
            await context.Database.EnsureDeletedAsync();
        }
        catch
        {
            // Ignore cleanup errors if database creation failed
        }
    }
}
