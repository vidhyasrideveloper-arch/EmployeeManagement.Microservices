using Department.API.Data;
using Department.API.Models;
using Department.API.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Tests.DepartmentApi;

public class DepartmentRepositoryTests
{
    private static DepartmentDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<DepartmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new DepartmentDbContext(options);
    }

    [Fact]
    public async Task CreateAsync_ValidEntity_PersistsDepartment()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var repository = new DepartmentRepository(context);

        // Act
        var created = await repository.CreateAsync(new DepartmentEntity { DepartmentName = "IT", IsActive = true });

        // Assert
        Assert.True(created.DepartmentId > 0);
        Assert.Equal(1, await context.Departments.CountAsync());
    }

    [Fact]
    public async Task UpdateAsync_ExistingEntity_UpdatesFields()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var entity = new DepartmentEntity { DepartmentName = "Old", IsActive = true };
        context.Departments.Add(entity);
        await context.SaveChangesAsync();

        var repository = new DepartmentRepository(context);

        // Act
        var updated = await repository.UpdateAsync(new DepartmentEntity
        {
            DepartmentId = entity.DepartmentId,
            DepartmentName = "New",
            IsActive = false
        });

        // Assert
        Assert.NotNull(updated);
        Assert.Equal("New", updated.DepartmentName);
        Assert.False(updated.IsActive);
    }

    [Fact]
    public async Task DeleteByAsync_MissingId_ReturnsNotFoundMessage()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var repository = new DepartmentRepository(context);

        // Act
        var result = await repository.DeleteByAsync(999);

        // Assert
        Assert.Equal("Department not found.", result);
    }
}
