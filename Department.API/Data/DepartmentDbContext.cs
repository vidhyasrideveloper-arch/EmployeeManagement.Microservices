using Department.API.Models;
using Microsoft.EntityFrameworkCore;

namespace Department.API.Data
{
    public class DepartmentDbContext : DbContext
    {
        public DepartmentDbContext(DbContextOptions<DepartmentDbContext> options): base(options)
        {
            
        }

        public DbSet<DepartmentEntity> Departments{ get; set; }
    }
}
