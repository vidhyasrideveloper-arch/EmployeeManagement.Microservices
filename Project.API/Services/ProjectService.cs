
using Project.API.DTOs;
using Project.API.Interfaces;
using Project.API.Models;

namespace Project.API.Services
{
    public class ProjectService : IProjectService
    {
        private readonly IProjectRepository _projectRepository;

        public ProjectService(IProjectRepository projectRepository)
        {
            _projectRepository = projectRepository;
        }

        // GET ALL PROJECTS
        public async Task<IEnumerable<ProjectResponseDto>> GetAllAsync()
        {
            var projects = await _projectRepository.GetAllAsync();

            return projects.Select(MapToResponse);
        }

        // GET PROJECT BY ID
        public async Task<ProjectResponseDto?> GetByIdAsync(int id)
        {
            var project = await _projectRepository.GetByIdAsync(id);

            if (project == null)
                return null;

            return MapToResponse(project);
        }

        // CREATE PROJECT
        public async Task<ProjectResponseDto> CreateAsync(
            ProjectRequestDto request)
        {
            var project = new ProjectModel
            {
                ProjectName = request.ProjectName,
                Description = request.Description,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Status = request.Status
            };

            var result = await _projectRepository.CreateAsync(project);

            return MapToResponse(result);
        }

        // UPDATE PROJECT
        public async Task<ProjectResponseDto?> UpdateAsync(
            int id,
            ProjectRequestDto request)
        {
            var project = await _projectRepository.GetByIdAsync(id);

            if (project == null)
                return null;

            project.ProjectName = request.ProjectName;
            project.Description = request.Description;
            project.StartDate = request.StartDate;
            project.EndDate = request.EndDate;
            project.Status = request.Status;

            var result = await _projectRepository.UpdateAsync(project);

            if (result == null)
                return null;

            return MapToResponse(result);
        }

        // DELETE PROJECT
        public async Task<string> DeleteAsync(int id)
        {
            return await _projectRepository.DeleteAsync(id);
        }

        // MAP MODEL TO RESPONSE DTO
        private static ProjectResponseDto MapToResponse(
            ProjectModel project)
        {
            return new ProjectResponseDto
            {
                ProjectId = project.ProjectId,
                ProjectName = project.ProjectName,
                Description = project.Description,
                StartDate = project.StartDate,
                EndDate = project.EndDate,
                Status = project.Status
            };
        }
    }
}
