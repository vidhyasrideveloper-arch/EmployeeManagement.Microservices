using Microsoft.EntityFrameworkCore;
using Project.API.Data;
using Project.API.Models;
using Project.API.Repositories;

namespace EmployeeManagement.IntegrationTests.ProjectApi;

/// <summary>
/// Real SQL Server LocalDB integration test verifying ProjectDbContext migrations and CRUD queries.
/// Uses an isolated temporary database that is deleted after the test completes.
/// </summary>
public class ProjectSqlServerIntegrationTests
{
    [Fact]
    public async Task SqlServerLocalDb_MigrateAndExecuteCrud_SucceedsAndCleansUp()
    {
        // Arrange
        var dbName = $"ProjectIntegrationTest_{Guid.NewGuid():N}";
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<ProjectDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var context = new ProjectDbContext(options);

        try
        {
            // Act 1: Apply real EF Core SQL Server migration
            await context.Database.MigrateAsync();

            var repository = new ProjectRepository(context);

            // Act 2: Insert
            var created = await repository.CreateAsync(new ProjectModel
            {
                ProjectName = "SQL Integration Project",
                Description = "SQL Server Migration Test",
                StartDate = new DateTime(2026, 2, 1),
                Status = "Pending"
            });

            // Assert Insert & Query
            Assert.True(created.ProjectId > 0);
            var fetched = await repository.GetByIdAsync(created.ProjectId);
            Assert.NotNull(fetched);
            Assert.Equal("SQL Integration Project", fetched.ProjectName);

            // Act 3: Update
            fetched.ProjectName = "SQL Updated Project";
            fetched.Status = "Completed";
            var updated = await repository.UpdateAsync(fetched);
            Assert.NotNull(updated);
            Assert.Equal("Completed", updated.Status);

            // Act 4: Delete
            var deleteMessage = await repository.DeleteAsync(created.ProjectId);
            Assert.Equal("Project deleted successfully.", deleteMessage);
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }
}
