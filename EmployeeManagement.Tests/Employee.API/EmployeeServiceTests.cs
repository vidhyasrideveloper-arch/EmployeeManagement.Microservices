using Employee.API.DTOs;
using Employee.API.Interfaces;
using Employee.API.Models;
using Employee.API.Services;
using Moq;

namespace EmployeeManagement.Tests.EmployeeApi;

public class EmployeeServiceTests
{
    private readonly Mock<IEmployeeRepository> _repositoryMock;
    private readonly Mock<IEmployeeCreatedPublisher> _publisherMock;
    private readonly EmployeeService _service;

    public EmployeeServiceTests()
    {
        _repositoryMock = new Mock<IEmployeeRepository>();
        _publisherMock = new Mock<IEmployeeCreatedPublisher>();
        _service = new EmployeeService(_repositoryMock.Object, _publisherMock.Object);
    }

    [Fact]
    public async Task CreateAsync_ValidDto_CreatesEmployeeAndPublishesNotification()
    {
        // Arrange
        var request = new EmployeeRequestDto
        {
            FullName = "Vidhya Sri",
            Email = "vidhya@example.com",
            PhoneNumber = "9876543210",
            Salary = 50000m,
            DepartmentId = 1,
            IsActive = true
        };

        var savedEntity = new EmployeeEntity
        {
            EmployeeId = 10,
            FullName = request.FullName,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber,
            Salary = request.Salary,
            DepartmentId = request.DepartmentId,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _repositoryMock
            .Setup(r => r.CreateAsync(It.IsAny<EmployeeEntity>()))
            .ReturnsAsync(savedEntity);

        _publisherMock
            .Setup(p => p.PublishAsync(It.IsAny<NotificationMessage>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _service.CreateAsync(request);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(10, result.EmployeeId);
        Assert.Equal(request.FullName, result.FullName);
        Assert.Equal(request.Email, result.Email);
        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<EmployeeEntity>()), Times.Once);
        _publisherMock.Verify(p => p.PublishAsync(It.Is<NotificationMessage>(m =>
            m.EmployeeId == 10 &&
            m.EmployeeName == "Vidhya Sri" &&
            m.Email == "vidhya@example.com")), Times.Once);
    }

    [Fact]
    public async Task GetAllAsync_EmployeesExist_ReturnsMappedEmployeeResponseDtos()
    {
        // Arrange
        var entities = new List<EmployeeEntity>
        {
            new() { EmployeeId = 1, FullName = "Alice", Email = "alice@example.com", Salary = 40000m, DepartmentId = 1, IsActive = true },
            new() { EmployeeId = 2, FullName = "Bob", Email = "bob@example.com", Salary = 45000m, DepartmentId = 2, IsActive = true }
        };

        _repositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(entities);

        // Act
        var result = await _service.GetAllAsync();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal("Alice", result[0].FullName);
        Assert.Equal("Bob", result[1].FullName);
    }

    [Fact]
    public async Task GetByIdAsync_EmployeeExists_ReturnsEmployeeResponseDto()
    {
        // Arrange
        var entity = new EmployeeEntity
        {
            EmployeeId = 5,
            FullName = "Arun",
            Email = "arun@example.com",
            Salary = 35000m,
            DepartmentId = 1,
            IsActive = true
        };

        _repositoryMock.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(entity);

        // Act
        var result = await _service.GetByIdAsync(5);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(5, result.EmployeeId);
        Assert.Equal("Arun", result.FullName);
    }

    [Fact]
    public async Task GetByIdAsync_EmployeeDoesNotExist_ReturnsNull()
    {
        // Arrange
        _repositoryMock.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((EmployeeEntity?)null);

        // Act
        var result = await _service.GetByIdAsync(999);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_EmployeeExists_UpdatesAndReturnsEmployeeResponseDto()
    {
        // Arrange
        var existing = new EmployeeEntity
        {
            EmployeeId = 3,
            FullName = "Old Name",
            Email = "old@example.com",
            Salary = 30000m,
            DepartmentId = 1,
            IsActive = true
        };

        var updateDto = new EmployeeRequestDto
        {
            FullName = "New Name",
            Email = "new@example.com",
            PhoneNumber = "9999999999",
            Salary = 60000m,
            DepartmentId = 2,
            IsActive = false
        };

        _repositoryMock.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(existing);
        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<EmployeeEntity>()))
            .ReturnsAsync((EmployeeEntity e) => e);

        // Act
        var result = await _service.UpdateAsync(3, updateDto);

        // Assert
        Assert.Equal(3, result.EmployeeId);
        Assert.Equal("New Name", result.FullName);
        Assert.Equal("new@example.com", result.Email);
        Assert.Equal(60000m, result.Salary);
        Assert.False(result.IsActive);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<EmployeeEntity>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_EmployeeDoesNotExist_ThrowsKeyNotFoundException()
    {
        // Arrange
        var updateDto = new EmployeeRequestDto
        {
            FullName = "Ghost",
            Email = "ghost@example.com",
            Salary = 10000m,
            DepartmentId = 1
        };

        _repositoryMock.Setup(r => r.GetByIdAsync(404)).ReturnsAsync((EmployeeEntity?)null);

        // Act & Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.UpdateAsync(404, updateDto));
    }

    [Fact]
    public async Task DeleteAsync_ValidId_ReturnsRepositoryResult()
    {
        // Arrange
        _repositoryMock.Setup(r => r.DeleteAsync(1)).ReturnsAsync("Employee deleted successfully.");

        // Act
        var result = await _service.DeleteAsync(1);

        // Assert
        Assert.Equal("Employee deleted successfully.", result);
        _repositoryMock.Verify(r => r.DeleteAsync(1), Times.Once);
    }
}
