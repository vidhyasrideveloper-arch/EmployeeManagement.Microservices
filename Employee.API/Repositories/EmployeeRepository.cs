using Employee.API.Data;
using Employee.API.Interfaces;
using Employee.API.Models;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Employee.API.Repositories
{
    public class EmployeeRepository : IEmployeeRepository
    {
        private readonly ApplicationDbContext _context;
        public EmployeeRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<EmployeeEntity> CreateAsync(EmployeeEntity employee)
        {
            _context.Employees.Add(employee);
            await _context.SaveChangesAsync();
            return employee;
        }

        public async Task<EmployeeEntity> UpdateAsync(EmployeeEntity employee)
        {
            _context.Employees.Update(employee);
            await _context.SaveChangesAsync();
            return employee;
        }

        public async Task<List<EmployeeEntity>> GetAllAsync()
        {
            return await _context.Employees.ToListAsync();
        }


        public async Task<EmployeeEntity?> GetByIdAsync(int id)
        {
            return await _context.Employees.Where(x => x.EmployeeId == id).FirstOrDefaultAsync();
        }


        public async Task<string> DeleteAsync(int id)
        {
            var employee = await _context.Employees.FindAsync(id);

            if (employee == null)
                return "Employee not found.";

            _context.Employees.Remove(employee);

            await _context.SaveChangesAsync();

            return "Employee deleted successfully.";
        }
    }
}
