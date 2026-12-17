using Employee.API.Data;
using Employee.API.Models;
using Employee.API.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.IntegrationTests.EmployeeApi;

/// <summary>
/// Real SQL Server LocalDB integration test verifying EF Core migrations and CRUD queries.
/// Uses an isolated temporary database that is deleted after the test completes.
/// </summary>
public class EmployeeSqlServerIntegrationTests
{
    [Fact]
    public async Task SqlServerLocalDb_MigrateAndExecuteCrud_SucceedsAndCleansUp()
    {
        // Arrange
        var dbName = $"EmployeeIntegrationTest_{Guid.NewGuid():N}";
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var context = new ApplicationDbContext(options);

        try
        {
            // Act 1: Apply real EF Core SQL Server migrations (Employee + JwtUsers tables)
            await context.Database.MigrateAsync();

            var repository = new EmployeeRepository(context);

            // Act 2: Insert
            var created = await repository.CreateAsync(new EmployeeEntity
            {
                FullName = "SQL Integration Employee",
                Email = "sql.emp@example.com",
                PhoneNumber = "9876543210",
                Salary = 48000m,
                DepartmentId = 1,
                IsActive = true
            });

            // Assert Insert & Query
            Assert.True(created.EmployeeId > 0);
            var fetched = await repository.GetByIdAsync(created.EmployeeId);
            Assert.NotNull(fetched);
            Assert.Equal("SQL Integration Employee", fetched.FullName);

            // Act 3: Update
            fetched.FullName = "SQL Integration Updated";
            var updated = await repository.UpdateAsync(fetched);
            Assert.Equal("SQL Integration Updated", updated.FullName);

            // Act 4: Delete
            var deleteMessage = await repository.DeleteAsync(created.EmployeeId);
            Assert.Equal("Employee deleted successfully.", deleteMessage);
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }
}
