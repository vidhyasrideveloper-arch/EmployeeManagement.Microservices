using Department.API.Controllers;
using Department.API.DTOs;
using Department.API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;

namespace EmployeeManagement.Tests.DepartmentApi;

public class DepartmentControllerTests
{
    private readonly Mock<IDepartmentService> _serviceMock;
    private readonly DepartmentController _controller;

    public DepartmentControllerTests()
    {
        _serviceMock = new Mock<IDepartmentService>();
        var loggerMock = new Mock<ILogger<DepartmentController>>();
        _controller = new DepartmentController(_serviceMock.Object, loggerMock.Object);
    }

    [Fact]
    public void DepartmentController_HasAuthorizeAttribute()
    {
        // Arrange & Act
        var hasAuthorize = typeof(DepartmentController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Any();

        // Assert
        Assert.True(hasAuthorize);
    }

    [Fact]
    public async Task Create_ValidRequest_ReturnsOk()
    {
        // Arrange
        var request = new DepartmentRequestDto { DepartmentName = "CSE", IsActive = true };
        var response = new DepartmentResponseDto { DepartmentId = 1, DepartmentName = "CSE", IsActive = true };
        _serviceMock.Setup(s => s.CreateAsync(request)).ReturnsAsync(response);

        // Act
        var result = await _controller.Create(request);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result);
        var dto = Assert.IsType<DepartmentResponseDto>(ok.Value);
        Assert.Equal(1, dto.DepartmentId);
    }

    [Fact]
    public async Task GetAll_ReturnsOkWithDepartments()
    {
        // Arrange
        _serviceMock.Setup(s => s.GetAllAsync()).ReturnsAsync(new List<DepartmentResponseDto>
        {
            new() { DepartmentId = 1, DepartmentName = "CSE", IsActive = true }
        });

        // Act
        var result = await _controller.GetAll();

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result);
        var items = Assert.IsAssignableFrom<List<DepartmentResponseDto>>(ok.Value);
        Assert.Single(items);
    }

    [Fact]
    public async Task GetById_ExistingId_ReturnsOk()
    {
        // Arrange
        _serviceMock.Setup(s => s.GetByIdAsync(1)).ReturnsAsync(new DepartmentResponseDto { DepartmentId = 1, DepartmentName = "CSE" });

        // Act
        var result = await _controller.GetById(1);

        // Assert
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task GetById_MissingId_ReturnsNotFound()
    {
        // Arrange
        _serviceMock.Setup(s => s.GetByIdAsync(999)).ReturnsAsync((DepartmentResponseDto?)null);

        // Act
        var result = await _controller.GetById(999);

        // Assert
        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Department not found.", notFound.Value);
    }

    [Fact]
    public async Task Update_ExistingDepartment_ReturnsOk()
    {
        // Arrange
        var request = new DepartmentRequestDto { DepartmentName = "AI", IsActive = true };
        _serviceMock.Setup(s => s.UpdateAsync(1, request))
            .ReturnsAsync(new DepartmentResponseDto { DepartmentId = 1, DepartmentName = "AI", IsActive = true });

        // Act
        var result = await _controller.Update(1, request);

        // Assert
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task Update_MissingDepartment_ReturnsNotFound()
    {
        // Arrange
        var request = new DepartmentRequestDto { DepartmentName = "Missing", IsActive = true };
        _serviceMock.Setup(s => s.UpdateAsync(99, request)).ReturnsAsync((DepartmentResponseDto?)null);

        // Act
        var result = await _controller.Update(99, request);

        // Assert
        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Delete_ExistingId_ReturnsOk()
    {
        // Arrange
        _serviceMock.Setup(s => s.DeleteByAsync(1)).ReturnsAsync("Department deleted successfully.");

        // Act
        var result = await _controller.Delete(1);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal("Department deleted successfully.", ok.Value);
    }

    [Fact]
    public async Task Delete_MissingId_ReturnsNotFound()
    {
        // Arrange
        _serviceMock.Setup(s => s.DeleteByAsync(999)).ReturnsAsync("Department not found.");

        // Act
        var result = await _controller.Delete(999);

        // Assert
        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Department not found.", notFound.Value);
    }
}
