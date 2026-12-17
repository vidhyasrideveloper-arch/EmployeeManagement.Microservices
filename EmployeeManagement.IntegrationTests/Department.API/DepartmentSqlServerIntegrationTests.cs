using Department.API.Data;
using Department.API.Models;
using Department.API.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.IntegrationTests.DepartmentApi;

/// <summary>
/// Real SQL Server LocalDB integration test verifying DepartmentDbContext migrations and CRUD queries.
/// Uses an isolated temporary database that is deleted after the test completes.
/// </summary>
public class DepartmentSqlServerIntegrationTests
{
    [Fact]
    public async Task SqlServerLocalDb_MigrateAndExecuteCrud_SucceedsAndCleansUp()
    {
        // Arrange
        var dbName = $"DepartmentIntegrationTest_{Guid.NewGuid():N}";
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<DepartmentDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var context = new DepartmentDbContext(options);

        try
        {
            // Act 1: Apply real EF Core SQL Server migration
            await context.Database.MigrateAsync();

            var repository = new DepartmentRepository(context);

            // Act 2: Insert
            var created = await repository.CreateAsync(new DepartmentEntity
            {
                DepartmentName = "SQL Integration Dept",
                IsActive = true
            });

            // Assert Insert & Query
            Assert.True(created.DepartmentId > 0);
            var fetched = await repository.GetByIdAsync(created.DepartmentId);
            Assert.NotNull(fetched);
            Assert.Equal("SQL Integration Dept", fetched.DepartmentName);

            // Act 3: Update
            var updated = await repository.UpdateAsync(new DepartmentEntity
            {
                DepartmentId = created.DepartmentId,
                DepartmentName = "SQL Updated Dept",
                IsActive = false
            });
            Assert.NotNull(updated);
            Assert.Equal("SQL Updated Dept", updated.DepartmentName);

            // Act 4: Delete
            var deleteMessage = await repository.DeleteByAsync(created.DepartmentId);
            Assert.Equal("Department deleted successfully.", deleteMessage);
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }
}
