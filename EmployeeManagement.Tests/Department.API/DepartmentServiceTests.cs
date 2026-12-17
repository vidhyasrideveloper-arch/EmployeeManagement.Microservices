using Department.API.DTOs;
using Department.API.Interfaces;
using Department.API.Models;
using Department.API.Services;
using Moq;

namespace EmployeeManagement.Tests.DepartmentApi;

public class DepartmentServiceTests
{
    private readonly Mock<IDepartmentRepository> _repositoryMock;
    private readonly DepartmentService _service;

    public DepartmentServiceTests()
    {
        _repositoryMock = new Mock<IDepartmentRepository>();
        _service = new DepartmentService(_repositoryMock.Object);
    }

    [Fact]
    public async Task CreateAsync_ValidRequest_ReturnsDepartmentResponseDto()
    {
        // Arrange
        var request = new DepartmentRequestDto { DepartmentName = "Engineering", IsActive = true };
        var saved = new DepartmentEntity { DepartmentId = 1, DepartmentName = "Engineering", IsActive = true };

        _repositoryMock
            .Setup(r => r.CreateAsync(It.IsAny<DepartmentEntity>()))
            .ReturnsAsync(saved);

        // Act
        var result = await _service.CreateAsync(request);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(1, result.DepartmentId);
        Assert.Equal("Engineering", result.DepartmentName);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsMappedDepartmentList()
    {
        // Arrange
        var entities = new List<DepartmentEntity>
        {
            new() { DepartmentId = 1, DepartmentName = "HR", IsActive = true },
            new() { DepartmentId = 2, DepartmentName = "Finance", IsActive = false }
        };
        _repositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(entities);

        // Act
        var result = await _service.GetAllAsync();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal("HR", result[0].DepartmentName);
        Assert.False(result[1].IsActive);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingId_ReturnsDepartmentResponseDto()
    {
        // Arrange
        _repositoryMock
            .Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new DepartmentEntity { DepartmentId = 1, DepartmentName = "IT", IsActive = true });

        // Act
        var result = await _service.GetByIdAsync(1);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("IT", result.DepartmentName);
    }

    [Fact]
    public async Task GetByIdAsync_MissingId_ReturnsNull()
    {
        // Arrange
        _repositoryMock.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((DepartmentEntity?)null);

        // Act
        var result = await _service.GetByIdAsync(999);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_ExistingDepartment_ReturnsUpdatedDto()
    {
        // Arrange
        var request = new DepartmentRequestDto { DepartmentName = "Updated Dept", IsActive = false };
        _repositoryMock
            .Setup(r => r.UpdateAsync(It.Is<DepartmentEntity>(d => d.DepartmentId == 1)))
            .ReturnsAsync(new DepartmentEntity { DepartmentId = 1, DepartmentName = "Updated Dept", IsActive = false });

        // Act
        var result = await _service.UpdateAsync(1, request);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Updated Dept", result.DepartmentName);
        Assert.False(result.IsActive);
    }

    [Fact]
    public async Task UpdateAsync_MissingDepartment_ReturnsNull()
    {
        // Arrange
        var request = new DepartmentRequestDto { DepartmentName = "Missing", IsActive = true };
        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<DepartmentEntity>()))
            .ReturnsAsync((DepartmentEntity?)null);

        // Act
        var result = await _service.UpdateAsync(404, request);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteByAsync_ValidId_ReturnsRepositoryMessage()
    {
        // Arrange
        _repositoryMock.Setup(r => r.DeleteByAsync(1)).ReturnsAsync("Department deleted successfully.");

        // Act
        var result = await _service.DeleteByAsync(1);

        // Assert
        Assert.Equal("Department deleted successfully.", result);
    }
}
