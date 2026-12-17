using Department.API.Data;
using Department.API.Interfaces;
using Department.API.Models;
using Microsoft.EntityFrameworkCore;

namespace Department.API.Repositories
{
    public class DepartmentRepository : IDepartmentRepository
    {
        private readonly DepartmentDbContext _departmentDbContext;

        public DepartmentRepository(DepartmentDbContext departmentDbContext)
        {
            _departmentDbContext = departmentDbContext;
        }

        // CREATE
        public async Task<DepartmentEntity> CreateAsync(DepartmentEntity departmentEntity)
        {
            _departmentDbContext.Departments.Add(departmentEntity);

            await _departmentDbContext.SaveChangesAsync();

            return departmentEntity;
        }

        // UPDATE
        public async Task<DepartmentEntity?> UpdateAsync(DepartmentEntity departmentEntity)
        {
            var department = await _departmentDbContext.Departments
                .FirstOrDefaultAsync(x => x.DepartmentId == departmentEntity.DepartmentId);

            if (department == null)
            {
                return null;
            }

            department.DepartmentName = departmentEntity.DepartmentName;
            department.IsActive = departmentEntity.IsActive;

            await _departmentDbContext.SaveChangesAsync();

            return department;
        }

        // GET ALL
        public async Task<List<DepartmentEntity>> GetAllAsync()
        {
            return await _departmentDbContext.Departments.ToListAsync();
        }

        // GET BY ID
        public async Task<DepartmentEntity?> GetByIdAsync(int id)
        {
            return await _departmentDbContext.Departments
                .FirstOrDefaultAsync(x => x.DepartmentId == id);
        }

        // DELETE
        public async Task<string> DeleteByAsync(int id)
        {
            var department = await _departmentDbContext.Departments.FindAsync(id);

            if (department == null)
            {
                return "Department not found.";
            }

            _departmentDbContext.Departments.Remove(department);

            await _departmentDbContext.SaveChangesAsync();

            return "Department deleted successfully.";
        }
    }
}