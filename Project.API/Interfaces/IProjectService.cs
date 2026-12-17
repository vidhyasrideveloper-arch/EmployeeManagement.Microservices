using Project.API.DTOs;

namespace Project.API.Interfaces
{
    public interface IProjectService
    {
        Task<IEnumerable<ProjectResponseDto>> GetAllAsync();

        Task<ProjectResponseDto?> GetByIdAsync(int id);

        Task<ProjectResponseDto> CreateAsync(ProjectRequestDto request);

        Task<ProjectResponseDto?> UpdateAsync(
            int id,
            ProjectRequestDto request);

        Task<string> DeleteAsync(int id);
    }
}