
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Project.API.DTOs;
using Project.API.Interfaces;

namespace Project.API.Controllers
{
    [ApiController]
    [Authorize]
    [ApiVersion("1.0")]
    [Route("api/v{version:apiVersion}/[controller]/[action]")]
    public class ProjectController : ControllerBase
    {
        private readonly IProjectService _projectService;
        private readonly ILogger<ProjectController> _logger;

        public ProjectController(
            IProjectService projectService,
            ILogger<ProjectController> logger)
        {
            _projectService = projectService;
            _logger = logger;
        }

        // GET ALL PROJECTS
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                _logger.LogInformation("GetAll started");

                var projects = await _projectService.GetAllAsync();

                return Ok(projects);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // GET PROJECT BY ID
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var project = await _projectService.GetByIdAsync(id);

                if (project == null)
                    return NotFound("Project not found.");

                return Ok(project);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // CREATE PROJECT
        [HttpPost]
        public async Task<IActionResult> Create(
            [FromBody] ProjectRequestDto dto)
        {
            try
            {
                var project = await _projectService.CreateAsync(dto);

                return Ok(project);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // UPDATE PROJECT
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(
            int id,
            [FromBody] ProjectRequestDto dto)
        {
            try
            {
                var project = await _projectService.UpdateAsync(id, dto);

                if (project == null)
                    return NotFound("Project not found.");

                return Ok(project);
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // DELETE PROJECT
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var result = await _projectService.DeleteAsync(id);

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
