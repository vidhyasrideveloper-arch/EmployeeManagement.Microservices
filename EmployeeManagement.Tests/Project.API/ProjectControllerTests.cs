using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Project.API.Controllers;
using Project.API.DTOs;
using Project.API.Interfaces;

namespace EmployeeManagement.Tests.ProjectApi;

public class ProjectControllerTests
{
    private readonly Mock<IProjectService> _serviceMock;
    private readonly ProjectController _controller;

    public ProjectControllerTests()
    {
        _serviceMock = new Mock<IProjectService>();
        var loggerMock = new Mock<ILogger<ProjectController>>();
        _controller = new ProjectController(_serviceMock.Object, loggerMock.Object);
    }

    [Fact]
    public void ProjectController_HasAuthorizeAttribute()
    {
        // Arrange & Act
        var hasAuthorize = typeof(ProjectController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Any();

        // Assert
        Assert.True(hasAuthorize);
    }

    [Fact]
    public async Task GetAll_ReturnsOkWithProjects()
    {
        // Arrange
        _serviceMock.Setup(s => s.GetAllAsync()).ReturnsAsync(new List<ProjectResponseDto>
        {
            new() { ProjectId = 1, ProjectName = "Billing" }
        });

        // Act
        var result = await _controller.GetAll();

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result);
        var items = Assert.IsAssignableFrom<IEnumerable<ProjectResponseDto>>(ok.Value);
        Assert.Single(items);
    }

    [Fact]
    public async Task GetById_ExistingId_ReturnsOk()
    {
        // Arrange
        _serviceMock.Setup(s => s.GetByIdAsync(1)).ReturnsAsync(new ProjectResponseDto { ProjectId = 1, ProjectName = "Billing" });

        // Act
        var result = await _controller.GetById(1);

        // Assert
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task GetById_MissingId_ReturnsNotFound()
    {
        // Arrange
        _serviceMock.Setup(s => s.GetByIdAsync(999)).ReturnsAsync((ProjectResponseDto?)null);

        // Act
        var result = await _controller.GetById(999);

        // Assert
        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Project not found.", notFound.Value);
    }

    [Fact]
    public async Task Create_ValidRequest_ReturnsOk()
    {
        // Arrange
        var request = new ProjectRequestDto { ProjectName = "Portal", Status = "Pending" };
        var response = new ProjectResponseDto { ProjectId = 5, ProjectName = "Portal", Status = "Pending" };
        _serviceMock.Setup(s => s.CreateAsync(request)).ReturnsAsync(response);

        // Act
        var result = await _controller.Create(request);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result);
        var dto = Assert.IsType<ProjectResponseDto>(ok.Value);
        Assert.Equal(5, dto.ProjectId);
    }

    [Fact]
    public async Task Update_MissingProject_ReturnsNotFound()
    {
        // Arrange
        var request = new ProjectRequestDto { ProjectName = "Missing" };
        _serviceMock.Setup(s => s.UpdateAsync(99, request)).ReturnsAsync((ProjectResponseDto?)null);

        // Act
        var result = await _controller.Update(99, request);

        // Assert
        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Project not found.", notFound.Value);
    }

    [Fact]
    public async Task Delete_ValidId_ReturnsOk()
    {
        // Arrange
        _serviceMock.Setup(s => s.DeleteAsync(1)).ReturnsAsync("Project deleted successfully.");

        // Act
        var result = await _controller.Delete(1);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal("Project deleted successfully.", ok.Value);
    }
}
