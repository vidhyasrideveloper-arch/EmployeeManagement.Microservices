
using Microsoft.EntityFrameworkCore;
using Project.API.Data;
using Project.API.Interfaces;
using Project.API.Models;

namespace Project.API.Repositories
{
    public class ProjectRepository : IProjectRepository
    {
        private readonly ProjectDbContext _context;

        public ProjectRepository(ProjectDbContext context)
        {
            _context = context;
        }

        // Create Project
        public async Task<ProjectModel> CreateAsync(ProjectModel project)
        {
            await _context.projectModels.AddAsync(project);

            await _context.SaveChangesAsync();

            return project;
        }

        // Update Project
        public async Task<ProjectModel?> UpdateAsync(ProjectModel project)
        {
            var existingProject = await _context.projectModels
                .FirstOrDefaultAsync(x => x.ProjectId == project.ProjectId);

            if (existingProject == null)
            {
                return null;
            }

            existingProject.ProjectName = project.ProjectName;
            existingProject.Description = project.Description;
            existingProject.StartDate = project.StartDate;
            existingProject.EndDate = project.EndDate;
            existingProject.Status = project.Status;

            await _context.SaveChangesAsync();

            return existingProject;
        }

        // Get All Projects
        public async Task<IEnumerable<ProjectModel>> GetAllAsync()
        {
            return await _context.projectModels
                .AsNoTracking()
                .ToListAsync();
        }

        // Get Project By ID
        public async Task<ProjectModel?> GetByIdAsync(int id)
        {
            return await _context.projectModels
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.ProjectId == id);
        }

        // Delete Project
        public async Task<string> DeleteAsync(int id)
        {
            var project = await _context.projectModels.FindAsync(id);

            if (project == null)
            {
                return "Project not found.";
            }

            _context.projectModels.Remove(project);

            await _context.SaveChangesAsync();

            return "Project deleted successfully.";
        }
    }
}
