using Employee.API.Controllers;
using Employee.API.DTOs;
using Employee.API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;

namespace EmployeeManagement.Tests.EmployeeApi;

public class EmployeeControllerTests
{
    private readonly Mock<IEmployeeService> _serviceMock;
    private readonly EmployeeController _controller;

    public EmployeeControllerTests()
    {
        _serviceMock = new Mock<IEmployeeService>();
        var loggerMock = new Mock<ILogger<EmployeeController>>();
        _controller = new EmployeeController(_serviceMock.Object, loggerMock.Object);
    }

    [Fact]
    public void EmployeeController_HasAuthorizeAttribute()
    {
        // Arrange
        var type = typeof(EmployeeController);

        // Act
        var hasAuthorize = type.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).Any();

        // Assert
        Assert.True(hasAuthorize);
    }

    [Fact]
    public async Task GetAll_ReturnsOkWithEmployees()
    {
        // Arrange
        var employees = new List<EmployeeResponseDto>
        {
            new() { EmployeeId = 1, FullName = "Vidhya", Email = "vidhya@example.com" }
        };
        _serviceMock.Setup(s => s.GetAllAsync()).ReturnsAsync(employees);

        // Act
        var result = await _controller.GetAll();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var returned = Assert.IsAssignableFrom<List<EmployeeResponseDto>>(okResult.Value);
        Assert.Single(returned);
    }

    [Fact]
    public async Task GetById_EmployeeExists_ReturnsOk()
    {
        // Arrange
        var employee = new EmployeeResponseDto { EmployeeId = 1, FullName = "Vidhya" };
        _serviceMock.Setup(s => s.GetByIdAsync(1)).ReturnsAsync(employee);

        // Act
        var result = await _controller.GetById(1);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var dto = Assert.IsType<EmployeeResponseDto>(okResult.Value);
        Assert.Equal(1, dto.EmployeeId);
    }

    [Fact]
    public async Task GetById_EmployeeDoesNotExist_ReturnsNotFound()
    {
        // Arrange
        _serviceMock.Setup(s => s.GetByIdAsync(99)).ReturnsAsync((EmployeeResponseDto?)null);

        // Act
        var result = await _controller.GetById(99);

        // Assert
        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Employee not found.", notFound.Value);
    }

    [Fact]
    public async Task Create_ValidRequest_ReturnsOkWithCreatedEmployee()
    {
        // Arrange
        var request = new EmployeeRequestDto { FullName = "Kavya", Email = "kavya@example.com", DepartmentId = 1, Salary = 40000m };
        var response = new EmployeeResponseDto { EmployeeId = 2, FullName = "Kavya", Email = "kavya@example.com" };
        _serviceMock.Setup(s => s.CreateAsync(request)).ReturnsAsync(response);

        // Act
        var result = await _controller.Create(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var dto = Assert.IsType<EmployeeResponseDto>(okResult.Value);
        Assert.Equal(2, dto.EmployeeId);
    }

    [Fact]
    public async Task Update_ValidRequest_ReturnsOkWithUpdatedEmployee()
    {
        // Arrange
        var request = new EmployeeRequestDto { FullName = "Updated", Email = "updated@example.com", DepartmentId = 1, Salary = 55000m };
        var response = new EmployeeResponseDto { EmployeeId = 2, FullName = "Updated" };
        _serviceMock.Setup(s => s.UpdateAsync(2, request)).ReturnsAsync(response);

        // Act
        var result = await _controller.Update(2, request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var dto = Assert.IsType<EmployeeResponseDto>(okResult.Value);
        Assert.Equal("Updated", dto.FullName);
    }

    [Fact]
    public async Task Delete_ValidId_ReturnsOkWithStatusMessage()
    {
        // Arrange
        _serviceMock.Setup(s => s.DeleteAsync(2)).ReturnsAsync("Employee deleted successfully.");

        // Act
        var result = await _controller.Delete(2);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.Equal("Employee deleted successfully.", okResult.Value);
    }
}
