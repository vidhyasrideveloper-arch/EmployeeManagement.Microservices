using Microsoft.EntityFrameworkCore;
using Project.API.Data;
using Project.API.Models;
using Project.API.Repositories;

namespace EmployeeManagement.Tests.ProjectApi;

public class ProjectRepositoryTests
{
    private static ProjectDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ProjectDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ProjectDbContext(options);
    }

    [Fact]
    public async Task CreateAsync_ValidProject_PersistsRecord()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var repository = new ProjectRepository(context);
        var model = new ProjectModel { ProjectName = "HRMS", Status = "Pending", StartDate = DateTime.UtcNow };

        // Act
        var created = await repository.CreateAsync(model);

        // Assert
        Assert.True(created.ProjectId > 0);
        Assert.Equal(1, await context.projectModels.CountAsync());
    }

    [Fact]
    public async Task UpdateAsync_ExistingProject_UpdatesRecord()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var existing = new ProjectModel { ProjectName = "Before", Status = "Pending", StartDate = DateTime.UtcNow };
        context.projectModels.Add(existing);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var repository = new ProjectRepository(context);

        // Act
        var updated = await repository.UpdateAsync(new ProjectModel
        {
            ProjectId = existing.ProjectId,
            ProjectName = "After",
            Status = "Completed",
            StartDate = existing.StartDate
        });

        // Assert
        Assert.NotNull(updated);
        Assert.Equal("After", updated.ProjectName);
        Assert.Equal("Completed", updated.Status);
    }

    [Fact]
    public async Task DeleteAsync_MissingProject_ReturnsNotFoundMessage()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var repository = new ProjectRepository(context);

        // Act
        var message = await repository.DeleteAsync(999);

        // Assert
        Assert.Equal("Project not found.", message);
    }
}
