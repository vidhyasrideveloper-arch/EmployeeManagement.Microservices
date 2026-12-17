using Employee.API.Data;
using Employee.API.Models;
using Employee.API.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Tests.EmployeeApi;

public class EmployeeRepositoryTests
{
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task CreateAsync_ValidEntity_PersistsEmployee()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var repository = new EmployeeRepository(context);
        var entity = new EmployeeEntity
        {
            FullName = "Test Employee",
            Email = "test@example.com",
            Salary = 35000m,
            DepartmentId = 1,
            IsActive = true
        };

        // Act
        var created = await repository.CreateAsync(entity);

        // Assert
        Assert.True(created.EmployeeId > 0);
        Assert.Equal(1, await context.Employees.CountAsync());
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllPersistedEmployees()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        context.Employees.AddRange(
            new EmployeeEntity { FullName = "Emp 1", Email = "e1@example.com", DepartmentId = 1 },
            new EmployeeEntity { FullName = "Emp 2", Email = "e2@example.com", DepartmentId = 2 });
        await context.SaveChangesAsync();
        var repository = new EmployeeRepository(context);

        // Act
        var list = await repository.GetAllAsync();

        // Assert
        Assert.Equal(2, list.Count);
    }

    [Fact]
    public async Task GetByIdAsync_MissingId_ReturnsNull()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var repository = new EmployeeRepository(context);

        // Act
        var found = await repository.GetByIdAsync(123);

        // Assert
        Assert.Null(found);
    }

    [Fact]
    public async Task UpdateAsync_ExistingEntity_UpdatesPersistedRecord()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var entity = new EmployeeEntity { FullName = "Before", Email = "before@example.com", DepartmentId = 1 };
        context.Employees.Add(entity);
        await context.SaveChangesAsync();

        var repository = new EmployeeRepository(context);
        entity.FullName = "After";

        // Act
        var updated = await repository.UpdateAsync(entity);

        // Assert
        Assert.Equal("After", updated.FullName);
        var fromDb = await context.Employees.FindAsync(entity.EmployeeId);
        Assert.Equal("After", fromDb!.FullName);
    }

    [Fact]
    public async Task DeleteAsync_MissingId_ReturnsNotFoundMessage()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var repository = new EmployeeRepository(context);

        // Act
        var message = await repository.DeleteAsync(999);

        // Assert
        Assert.Equal("Employee not found.", message);
    }

    [Fact]
    public async Task DeleteAsync_ExistingId_RemovesEmployee()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var entity = new EmployeeEntity { FullName = "ToDelete", Email = "del@example.com", DepartmentId = 1 };
        context.Employees.Add(entity);
        await context.SaveChangesAsync();
        var repository = new EmployeeRepository(context);

        // Act
        var message = await repository.DeleteAsync(entity.EmployeeId);

        // Assert
        Assert.Equal("Employee deleted successfully.", message);
        Assert.Empty(await context.Employees.ToListAsync());
    }
}
