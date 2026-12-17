
using Employee.API.Models;

namespace Employee.API.Interfaces;

public interface IEmployeeRepository
{
    Task<List<EmployeeEntity>> GetAllAsync();

    Task<EmployeeEntity?> GetByIdAsync(int id);

    Task<EmployeeEntity> CreateAsync(EmployeeEntity employee);

    Task<EmployeeEntity> UpdateAsync(EmployeeEntity employee);

    Task<string> DeleteAsync(int id);
}
