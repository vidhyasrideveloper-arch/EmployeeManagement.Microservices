
using Asp.Versioning;
using Department.API.DTOs;
using Department.API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Department.API.Controllers
{
    [ApiController]
    [Authorize]
    [ApiVersion("1.0")]
    [Route("api/v{version:apiVersion}/[controller]/[action]")]
    public class DepartmentController : ControllerBase
    {
        private readonly IDepartmentService _departmentService;
        private readonly ILogger<DepartmentController> _logger;

        public DepartmentController(
            IDepartmentService departmentService,
            ILogger<DepartmentController> logger)
        {
            _departmentService = departmentService;
            _logger = logger;
        }

        // CREATE
        [HttpPost]
        public async Task<IActionResult> Create(DepartmentRequestDto request)
        {
            try
            {
                var department = await _departmentService.CreateAsync(request);

                return Ok(department);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // UPDATE
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(
            int id, DepartmentRequestDto request)
        {
            try
            {
                var department = await _departmentService.UpdateAsync(id, request);

                if (department == null)
                {
                    return NotFound("Department not found.");
                }

                return Ok(department);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // GET ALL
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var departments = await _departmentService.GetAllAsync();

                return Ok(departments);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // GET BY ID
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var department = await _departmentService.GetByIdAsync(id);

                if (department == null)
                {
                    return NotFound("Department not found.");
                }

                return Ok(department);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // DELETE
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var result = await _departmentService.DeleteByAsync(id);

                if (result == "Department not found.")
                {
                    return NotFound(result);
                }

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
