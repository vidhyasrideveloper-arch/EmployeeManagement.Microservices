using Department.API.Models;

namespace Department.API.Interfaces
{
    public interface IDepartmentRepository
    {
        Task<List<DepartmentEntity>> GetAllAsync();

        Task<DepartmentEntity?> GetByIdAsync(int id);

        Task<DepartmentEntity> CreateAsync(DepartmentEntity departmentEntity);

        Task<DepartmentEntity?> UpdateAsync(DepartmentEntity departmentEntity);

        Task<string> DeleteByAsync(int id);
    }
}