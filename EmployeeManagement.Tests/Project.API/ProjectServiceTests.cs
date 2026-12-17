using Moq;
using Project.API.DTOs;
using Project.API.Interfaces;
using Project.API.Models;
using Project.API.Services;

namespace EmployeeManagement.Tests.ProjectApi;

public class ProjectServiceTests
{
    private readonly Mock<IProjectRepository> _repositoryMock;
    private readonly ProjectService _service;

    public ProjectServiceTests()
    {
        _repositoryMock = new Mock<IProjectRepository>();
        _service = new ProjectService(_repositoryMock.Object);
    }

    [Fact]
    public async Task CreateAsync_ValidRequest_ReturnsProjectResponseDto()
    {
        // Arrange
        var start = new DateTime(2026, 1, 1);
        var request = new ProjectRequestDto
        {
            ProjectName = "CRM Portal",
            Description = "Customer portal",
            StartDate = start,
            Status = "Pending"
        };

        var created = new ProjectModel
        {
            ProjectId = 1,
            ProjectName = request.ProjectName,
            Description = request.Description,
            StartDate = start,
            Status = "Pending"
        };

        _repositoryMock.Setup(r => r.CreateAsync(It.IsAny<ProjectModel>())).ReturnsAsync(created);

        // Act
        var result = await _service.CreateAsync(request);

        // Assert
        Assert.Equal(1, result.ProjectId);
        Assert.Equal("CRM Portal", result.ProjectName);
        Assert.Equal("Pending", result.Status);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllMappedProjects()
    {
        // Arrange
        _repositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<ProjectModel>
        {
            new() { ProjectId = 1, ProjectName = "P1", Status = "Pending" },
            new() { ProjectId = 2, ProjectName = "P2", Status = "In Progress" }
        });

        // Act
        var result = (await _service.GetAllAsync()).ToList();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal("P1", result[0].ProjectName);
        Assert.Equal("In Progress", result[1].Status);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingId_ReturnsProjectResponseDto()
    {
        // Arrange
        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new ProjectModel { ProjectId = 1, ProjectName = "ERP" });

        // Act
        var result = await _service.GetByIdAsync(1);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("ERP", result.ProjectName);
    }

    [Fact]
    public async Task GetByIdAsync_MissingId_ReturnsNull()
    {
        // Arrange
        _repositoryMock.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((ProjectModel?)null);

        // Act
        var result = await _service.GetByIdAsync(999);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_ExistingProject_UpdatesAndReturnsDto()
    {
        // Arrange
        var existing = new ProjectModel { ProjectId = 1, ProjectName = "Old", Status = "Pending" };
        var request = new ProjectRequestDto { ProjectName = "New", Description = "Desc", Status = "Completed" };

        _repositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(existing);
        _repositoryMock.Setup(r => r.UpdateAsync(It.IsAny<ProjectModel>())).ReturnsAsync((ProjectModel p) => p);

        // Act
        var result = await _service.UpdateAsync(1, request);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("New", result.ProjectName);
        Assert.Equal("Completed", result.Status);
    }

    [Fact]
    public async Task UpdateAsync_MissingProject_ReturnsNull()
    {
        // Arrange
        _repositoryMock.Setup(r => r.GetByIdAsync(404)).ReturnsAsync((ProjectModel?)null);

        // Act
        var result = await _service.UpdateAsync(404, new ProjectRequestDto { ProjectName = "X" });

        // Assert
        Assert.Null(result);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<ProjectModel>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_ValidId_ReturnsRepositoryResult()
    {
        // Arrange
        _repositoryMock.Setup(r => r.DeleteAsync(1)).ReturnsAsync("Project deleted successfully.");

        // Act
        var result = await _service.DeleteAsync(1);

        // Assert
        Assert.Equal("Project deleted successfully.", result);
    }
}
