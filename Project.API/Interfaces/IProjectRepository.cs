
using Project.API.Models;

namespace Project.API.Interfaces
{
    public interface IProjectRepository
    {
        Task<IEnumerable<ProjectModel>> GetAllAsync();

        Task<ProjectModel?> GetByIdAsync(int id);

        Task<ProjectModel> CreateAsync(ProjectModel project);

        Task<ProjectModel?> UpdateAsync(ProjectModel project);

        Task<string> DeleteAsync(int id);
    }
}
