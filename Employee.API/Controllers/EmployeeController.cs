
using Asp.Versioning;
using Employee.API.DTOs;
using Employee.API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Employee.API.Controllers
{
    [ApiController]
    [Authorize]
    [ApiVersion("1.0")]
    [Route("api/v{version:apiVersion}/[controller]/[action]")]
    public class EmployeeController : ControllerBase
    {
        private readonly IEmployeeService _employeeService;
        private readonly ILogger<EmployeeController> _logger;

        public EmployeeController(
            IEmployeeService employeeService,
            ILogger<EmployeeController> logger)
        {
            _employeeService = employeeService;
            _logger = logger;
        }

        // GET ALL EMPLOYEES
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                _logger.LogInformation("GetAll started");

                var employees = await _employeeService.GetAllAsync();

                return Ok(employees);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // GET EMPLOYEE BY ID
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var employee = await _employeeService.GetByIdAsync(id);

                if (employee == null)
                    return NotFound("Employee not found.");

                return Ok(employee);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // CREATE EMPLOYEE
        [HttpPost]
        public async Task<IActionResult> Create(
            [FromBody] EmployeeRequestDto dto)
        {
            try
            {
                var employee = await _employeeService.CreateAsync(dto);

                return Ok(employee);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // UPDATE EMPLOYEE
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(
            int id,
            [FromBody] EmployeeRequestDto dto)
        {
            try
            {
                var employee = await _employeeService.UpdateAsync(id, dto);

                return Ok(employee);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // DELETE EMPLOYEE
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var result = await _employeeService.DeleteAsync(id);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }
    }
}
